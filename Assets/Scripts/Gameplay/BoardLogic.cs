using System.Collections.Generic;
using UnityEngine;
using BlockOut.Core;
using BlockOut.Data;

namespace BlockOut.Gameplay
{
    /// <summary>
    /// Pure C# board state and rule engine for Block Out!
    /// Handles grid collision, multi-cell shapes, unlock counts, and matching-color gate exits.
    /// </summary>
    public class BoardLogic
    {
        private sealed class RuntimeBlock
        {
            public int BlockId;
            public BlockShapeSO Shape;
            public BlockColor Color;
            public Vector2Int Anchor;
            public int UnlockCount;
        }

        private readonly Dictionary<int, RuntimeBlock> _activeBlocks = new Dictionary<int, RuntimeBlock>();
        private readonly HashSet<Vector2Int> _voidCells = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> _blockedCells = new HashSet<Vector2Int>();
        private readonly List<ExitGateData> _exits = new List<ExitGateData>();

        private bool _hasInitializedWithBlocks;
        private int _movedBlockIdInTurn = -1;
        private Vector2Int _anchorAtTurnStart;

        public int Rows { get; private set; }
        public int Cols { get; private set; }
        public bool HasMoveLimit { get; private set; }
        public int RemainingMoves { get; private set; }
        public int ConsumedCount { get; private set; }
        public int ActiveBlockCount => _activeBlocks.Count;

        public void Initialize(LevelDataSO levelData)
        {
            _activeBlocks.Clear();
            _voidCells.Clear();
            _blockedCells.Clear();
            _exits.Clear();

            ConsumedCount = 0;
            _movedBlockIdInTurn = -1;
            _hasInitializedWithBlocks = false;

            if (levelData == null)
            {
                return;
            }

            Rows = levelData.rows;
            Cols = levelData.cols;
            HasMoveLimit = levelData.maxMoves > 0;
            RemainingMoves = levelData.maxMoves;

            for (int i = 0; i < levelData.voidCells.Count; i++)
            {
                _voidCells.Add(levelData.voidCells[i]);
            }

            for (int i = 0; i < levelData.blockedCells.Count; i++)
            {
                _blockedCells.Add(levelData.blockedCells[i]);
            }

            for (int i = 0; i < levelData.exits.Count; i++)
            {
                _exits.Add(levelData.exits[i]);
            }

            for (int i = 0; i < levelData.blocks.Count; i++)
            {
                BlockPlacementData data = levelData.blocks[i];
                if (data.shape == null)
                {
                    continue;
                }

                _activeBlocks[i] = new RuntimeBlock
                {
                    BlockId = i,
                    Shape = data.shape,
                    Color = data.color,
                    Anchor = data.anchor,
                    UnlockCount = data.unlockCount
                };
            }

            _hasInitializedWithBlocks = _activeBlocks.Count > 0;
        }

        public bool CanPickUpBlock(int blockId)
        {
            return _activeBlocks.TryGetValue(blockId, out RuntimeBlock block) && ConsumedCount >= block.UnlockCount;
        }

        public bool TryGetBlockAnchor(int blockId, out Vector2Int anchor)
        {
            if (_activeBlocks.TryGetValue(blockId, out RuntimeBlock block))
            {
                anchor = block.Anchor;
                return true;
            }

            anchor = default;
            return false;
        }

        public MoveResult TryExecuteMove(PlayerInteractionData interaction)
        {
            if (interaction.Type == InteractionType.Release)
            {
                return HandleRelease(interaction.BlockId);
            }

            if (!CanPickUpBlock(interaction.BlockId))
            {
                return new MoveResult { IsValid = false, BlockId = interaction.BlockId };
            }

            RuntimeBlock block = _activeBlocks[interaction.BlockId];

            if (_movedBlockIdInTurn != block.BlockId)
            {
                _movedBlockIdInTurn = block.BlockId;
                _anchorAtTurnStart = block.Anchor;
            }

            bool movedAnyStep = false;
            int safetySteps = 16;

            while (safetySteps-- > 0 && block.Anchor != interaction.TargetGrid)
            {
                Vector2Int delta = interaction.TargetGrid - block.Anchor;
                if (!TryChooseStep(block, delta, out Vector2Int stepDir))
                {
                    // Blocked in desired direction: check if pushing straight into a matching exit gate
                    Vector2Int primaryPush = GetPrimaryDirection(delta);
                    Vector2Int secondaryPush = GetSecondaryDirection(delta);
                    if ((primaryPush != Vector2Int.zero && TryConsumeAtGate(block, primaryPush, out WallDirection exitWall)) ||
                        (secondaryPush != Vector2Int.zero && TryConsumeAtGate(block, secondaryPush, out exitWall)))
                    {
                        return CompleteConsume(block, exitWall);
                    }
                    break;
                }

                block.Anchor += stepDir;
                movedAnyStep = true;

                if (TryConsumeAnyMatchingGate(block, out WallDirection autoExitWall))
                {
                    return CompleteConsume(block, autoExitWall);
                }
            }

            // Also allow consuming when block is already at the gate and player pushes outward past the border
            if (interaction.PushDirection != Vector2Int.zero &&
                !CanPlaceBlockAt(block.BlockId, block.Anchor + interaction.PushDirection) &&
                TryConsumeAtGate(block, interaction.PushDirection, out WallDirection gateWall))
            {
                return CompleteConsume(block, gateWall);
            }

            if (!movedAnyStep)
            {
                return new MoveResult
                {
                    IsValid = false,
                    BlockId = block.BlockId,
                    NewAnchor = block.Anchor,
                    HasMoveLimit = HasMoveLimit,
                    RemainingMoves = RemainingMoves
                };
            }

            return new MoveResult
            {
                IsValid = true,
                BlockId = block.BlockId,
                NewAnchor = block.Anchor,
                IsConsumed = false,
                HasMoveLimit = HasMoveLimit,
                RemainingMoves = RemainingMoves
            };
        }

        public bool CheckWin()
        {
            return _hasInitializedWithBlocks && _activeBlocks.Count == 0;
        }

        public bool CheckLose()
        {
            return HasMoveLimit && RemainingMoves <= 0 && !CheckWin();
        }

        public bool TryForceConsumeOneBlock(out MoveResult result)
        {
            RuntimeBlock chosen = null;
            foreach (KeyValuePair<int, RuntimeBlock> kvp in _activeBlocks)
            {
                if (ConsumedCount >= kvp.Value.UnlockCount)
                {
                    chosen = kvp.Value;
                    break;
                }
                if (chosen == null)
                {
                    chosen = kvp.Value;
                }
            }

            if (chosen == null)
            {
                result = default;
                return false;
            }

            WallDirection exitWall = WallDirection.Top;
            for (int i = 0; i < _exits.Count; i++)
            {
                if (_exits[i].color == chosen.Color)
                {
                    exitWall = _exits[i].wall;
                    break;
                }
            }

            result = CompleteConsume(chosen, exitWall);
            return true;
        }

        public bool TryApplySolvedStep(int realBlockId, Vector2Int targetAnchor, bool exitsThroughGate, WallDirection exitWall, out MoveResult result)
        {
            if (!_activeBlocks.TryGetValue(realBlockId, out RuntimeBlock block))
            {
                result = default;
                return false;
            }

            if (!CanPlaceBlockAt(realBlockId, targetAnchor))
            {
                result = default;
                return false;
            }

            block.Anchor = targetAnchor;

            if (exitsThroughGate)
            {
                result = CompleteConsume(block, exitWall);
                return true;
            }

            if (HasMoveLimit)
            {
                RemainingMoves = Mathf.Max(0, RemainingMoves - 1);
            }

            result = new MoveResult
            {
                IsValid = true,
                BlockId = block.BlockId,
                NewAnchor = block.Anchor,
                IsConsumed = false,
                HasMoveLimit = HasMoveLimit,
                RemainingMoves = RemainingMoves
            };
            return true;
        }

        public LevelDataSO CreateRuntimeSnapshot(LevelDataSO template, out List<int> snapshotToRealBlockIds)
        {
            var snapshot = ScriptableObject.CreateInstance<LevelDataSO>();
            snapshot.rows = Rows;
            snapshot.cols = Cols;
            snapshot.maxMoves = 0;
            snapshot.voidCells.AddRange(_voidCells);
            snapshot.blockedCells.AddRange(_blockedCells);
            snapshot.exits.AddRange(_exits);

            snapshotToRealBlockIds = new List<int>(_activeBlocks.Count);
            foreach (KeyValuePair<int, RuntimeBlock> kvp in _activeBlocks)
            {
                RuntimeBlock block = kvp.Value;
                snapshotToRealBlockIds.Add(block.BlockId);
                snapshot.blocks.Add(new BlockPlacementData
                {
                    shape = block.Shape,
                    color = block.Color,
                    anchor = block.Anchor,
                    unlockCount = Mathf.Max(0, block.UnlockCount - ConsumedCount)
                });
            }

            return snapshot;
        }

        private MoveResult HandleRelease(int blockId)
        {
            bool countedMove = false;
            if (_movedBlockIdInTurn == blockId &&
                _activeBlocks.TryGetValue(blockId, out RuntimeBlock block) &&
                block.Anchor != _anchorAtTurnStart)
            {
                countedMove = true;
                if (HasMoveLimit)
                {
                    RemainingMoves = Mathf.Max(0, RemainingMoves - 1);
                }
            }

            _movedBlockIdInTurn = -1;

            return new MoveResult
            {
                IsValid = countedMove,
                BlockId = blockId,
                NewAnchor = _activeBlocks.TryGetValue(blockId, out RuntimeBlock b) ? b.Anchor : default,
                HasMoveLimit = HasMoveLimit,
                RemainingMoves = RemainingMoves
            };
        }

        private MoveResult CompleteConsume(RuntimeBlock block, WallDirection exitWall)
        {
            _activeBlocks.Remove(block.BlockId);
            ConsumedCount++;
            _movedBlockIdInTurn = -1;

            if (HasMoveLimit)
            {
                RemainingMoves = Mathf.Max(0, RemainingMoves - 1);
            }

            return new MoveResult
            {
                IsValid = true,
                BlockId = block.BlockId,
                NewAnchor = block.Anchor,
                IsConsumed = true,
                ExitWall = exitWall,
                HasMoveLimit = HasMoveLimit,
                RemainingMoves = RemainingMoves
            };
        }

        private bool TryChooseStep(RuntimeBlock block, Vector2Int delta, out Vector2Int stepDir)
        {
            Vector2Int stepX = delta.x != 0 ? new Vector2Int(delta.x > 0 ? 1 : -1, 0) : Vector2Int.zero;
            Vector2Int stepY = delta.y != 0 ? new Vector2Int(0, delta.y > 0 ? 1 : -1) : Vector2Int.zero;

            bool preferX = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y);
            Vector2Int first = preferX ? stepX : stepY;
            Vector2Int second = preferX ? stepY : stepX;

            if (first != Vector2Int.zero && CanPlaceBlockAt(block.BlockId, block.Anchor + first))
            {
                stepDir = first;
                return true;
            }

            if (second != Vector2Int.zero && CanPlaceBlockAt(block.BlockId, block.Anchor + second))
            {
                stepDir = second;
                return true;
            }

            stepDir = Vector2Int.zero;
            return false;
        }

        private static Vector2Int GetPrimaryDirection(Vector2Int delta)
        {
            if (delta == Vector2Int.zero)
            {
                return Vector2Int.zero;
            }

            return Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                ? new Vector2Int(delta.x > 0 ? 1 : -1, 0)
                : new Vector2Int(0, delta.y > 0 ? 1 : -1);
        }

        private static Vector2Int GetSecondaryDirection(Vector2Int delta)
        {
            if (delta.x == 0 || delta.y == 0)
            {
                return Vector2Int.zero;
            }

            return Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                ? new Vector2Int(0, delta.y > 0 ? 1 : -1)
                : new Vector2Int(delta.x > 0 ? 1 : -1, 0);
        }

        private bool CanPlaceBlockAt(int movingBlockId, Vector2Int candidateAnchor)
        {
            if (!_activeBlocks.TryGetValue(movingBlockId, out RuntimeBlock movingBlock))
            {
                return false;
            }

            List<Vector2Int> targetCells = movingBlock.Shape.GetOccupiedCells(candidateAnchor);
            for (int i = 0; i < targetCells.Count; i++)
            {
                Vector2Int cell = targetCells[i];
                if (!IsCellFree(cell, movingBlockId))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsCellFree(Vector2Int cell, int ignoredBlockId)
        {
            if (cell.x < 0 || cell.x >= Cols || cell.y < 0 || cell.y >= Rows)
            {
                return false;
            }

            if (_voidCells.Contains(cell) || _blockedCells.Contains(cell))
            {
                return false;
            }

            foreach (KeyValuePair<int, RuntimeBlock> kvp in _activeBlocks)
            {
                if (kvp.Key == ignoredBlockId)
                {
                    continue;
                }

                List<Vector2Int> occupied = kvp.Value.Shape.GetOccupiedCells(kvp.Value.Anchor);
                if (occupied.Contains(cell))
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryConsumeAnyMatchingGate(RuntimeBlock block, out WallDirection matchedWall)
        {
            for (int i = 0; i < _exits.Count; i++)
            {
                ExitGateData exit = _exits[i];
                if (exit.color != block.Color)
                {
                    continue;
                }

                Vector2Int outward = LevelDataSO.GetOutwardDirection(exit.wall);
                if (CanExitThroughGate(block, exit, outward))
                {
                    matchedWall = exit.wall;
                    return true;
                }
            }

            matchedWall = default;
            return false;
        }

        private bool TryConsumeAtGate(RuntimeBlock block, Vector2Int pushDir, out WallDirection matchedWall)
        {
            for (int i = 0; i < _exits.Count; i++)
            {
                ExitGateData exit = _exits[i];
                if (exit.color != block.Color)
                {
                    continue;
                }

                Vector2Int outward = LevelDataSO.GetOutwardDirection(exit.wall);
                if (outward != pushDir)
                {
                    continue;
                }

                if (CanExitThroughGate(block, exit, outward))
                {
                    matchedWall = exit.wall;
                    return true;
                }
            }

            matchedWall = default;
            return false;
        }

        private bool CanExitThroughGate(RuntimeBlock block, ExitGateData exit, Vector2Int outward)
        {
            var gateCells = new HashSet<Vector2Int>();
            for (int k = 0; k < exit.length; k++)
            {
                gateCells.Add(LevelDataSO.GetGateCell(exit, k));
            }

            List<Vector2Int> outerEdgeCells = block.Shape.GetOuterEdgeCells(block.Anchor, exit.wall);
            if (outerEdgeCells.Count == 0)
            {
                return false;
            }

            bool isTouchingGate = false;
            bool isHorizontalGate = exit.wall == WallDirection.Top || exit.wall == WallDirection.Bottom;

            for (int i = 0; i < outerEdgeCells.Count; i++)
            {
                Vector2Int edgeCell = outerEdgeCells[i];
                Vector2Int projectedGateCell = isHorizontalGate
                    ? new Vector2Int(edgeCell.x, exit.wallCoord)
                    : new Vector2Int(exit.wallCoord, edgeCell.y);

                if (!gateCells.Contains(projectedGateCell))
                {
                    return false;
                }

                Vector2Int toGate = projectedGateCell - edgeCell;
                int dist = toGate.x * outward.x + toGate.y * outward.y;
                if (dist < 0)
                {
                    return false;
                }

                if (dist == 0)
                {
                    isTouchingGate = true;
                    continue;
                }

                // Ensure every cell between this concave edge cell and the gate edge is unobstructed
                for (int step = 1; step <= dist; step++)
                {
                    if (!IsCellFree(edgeCell + outward * step, block.BlockId))
                    {
                        return false;
                    }
                }
            }

            return isTouchingGate;
        }
    }
}
