using System;
using System.Collections.Generic;
using UnityEngine;
using BlockOut.Data;

namespace BlockOut.Gameplay
{
    public struct SolveStep
    {
        public int BlockId;
        public BlockColor Color;
        public Vector2Int FromAnchor;
        public Vector2Int ToAnchor;
        public bool ExitedThroughGate;
        public WallDirection ExitWall;

        public override string ToString()
        {
            return ExitedThroughGate
                ? $"Block #{BlockId} ({Color}): {FromAnchor} -> {ToAnchor} -> Exit {ExitWall}"
                : $"Block #{BlockId} ({Color}): {FromAnchor} -> {ToAnchor}";
        }
    }

    public class SolveResult
    {
        public string LevelName;
        public bool IsValidData;
        public string ValidationError;
        public bool IsSolvable;
        public bool LimitReached;
        public int MinMoves;
        public int MaxMovesAllowed;
        public bool WithinMaxMoves;
        public int ExploredStates;
        public List<SolveStep> Steps = new List<SolveStep>();
    }

    /// <summary>
    /// Pure C# Breadth-First Search (BFS) solver for <see cref="LevelDataSO"/>.
    /// Verifies whether a level is solvable and computes the minimum number of player drag moves.
    /// </summary>
    public static class LevelSolver
    {
        private const int ConsumedSentinel = -999;

        private sealed class BlockDef
        {
            public int BlockId;
            public BlockShapeSO Shape;
            public BlockColor Color;
            public int UnlockCount;
        }

        private sealed class BfsNode
        {
            public int[] Anchors;
            public int ConsumedCount;
            public int ActiveCount;
            public int Depth;
            public BfsNode Parent;
            public SolveStep StepFromParent;
        }

        private sealed class IntArrayComparer : IEqualityComparer<int[]>
        {
            public bool Equals(int[] a, int[] b)
            {
                if (ReferenceEquals(a, b)) return true;
                if (a == null || b == null || a.Length != b.Length) return false;
                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i] != b[i]) return false;
                }
                return true;
            }

            public int GetHashCode(int[] obj)
            {
                unchecked
                {
                    int hash = 17;
                    for (int i = 0; i < obj.Length; i++)
                    {
                        hash = hash * 31 + obj[i];
                    }
                    return hash;
                }
            }
        }

        private static readonly Vector2Int[] OrthogonalDirs =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        public static SolveResult Solve(LevelDataSO levelData, int maxStates = 50000)
        {
            var result = new SolveResult
            {
                LevelName = levelData != null ? levelData.name : "Null",
                MaxMovesAllowed = levelData != null ? levelData.maxMoves : 0
            };

            if (levelData == null)
            {
                result.IsValidData = false;
                result.ValidationError = "LevelDataSO is null.";
                return result;
            }

            if (!levelData.ValidateLevel(out string validationError))
            {
                result.IsValidData = false;
                result.ValidationError = validationError;
                return result;
            }

            result.IsValidData = true;

            if (levelData.blocks.Count == 0)
            {
                result.IsSolvable = false;
                result.ValidationError = "Level has no blocks.";
                return result;
            }

            var blockDefs = new List<BlockDef>(levelData.blocks.Count);
            var initialAnchors = new int[levelData.blocks.Count * 2];

            for (int i = 0; i < levelData.blocks.Count; i++)
            {
                BlockPlacementData placement = levelData.blocks[i];
                blockDefs.Add(new BlockDef
                {
                    BlockId = i,
                    Shape = placement.shape,
                    Color = placement.color,
                    UnlockCount = placement.unlockCount
                });
                initialAnchors[i * 2] = placement.anchor.x;
                initialAnchors[i * 2 + 1] = placement.anchor.y;
            }

            var voidSet = new HashSet<Vector2Int>(levelData.voidCells);
            var blockedSet = new HashSet<Vector2Int>(levelData.blockedCells);

            var startNode = new BfsNode
            {
                Anchors = initialAnchors,
                ConsumedCount = 0,
                ActiveCount = blockDefs.Count,
                Depth = 0
            };

            var visited = new HashSet<int[]>(new IntArrayComparer()) { initialAnchors };
            var queue = new Queue<BfsNode>();
            queue.Enqueue(startNode);

            var occupiedCells = new HashSet<Vector2Int>();

            while (queue.Count > 0)
            {
                if (result.ExploredStates >= maxStates)
                {
                    result.LimitReached = true;
                    break;
                }

                BfsNode current = queue.Dequeue();
                result.ExploredStates++;

                if (current.ActiveCount == 0)
                {
                    result.IsSolvable = true;
                    result.MinMoves = current.Depth;
                    result.WithinMaxMoves = levelData.maxMoves == 0 || current.Depth <= levelData.maxMoves;
                    result.Steps = ReconstructSteps(current);
                    return result;
                }

                // First pass: check if any unlocked block can exit in 1 drag move (strictly dominant transition)
                bool foundImmediateExit = false;
                var dragMoves = new List<(int blockId, Vector2Int targetAnchor, bool exits, WallDirection wall)>();

                for (int b = 0; b < blockDefs.Count; b++)
                {
                    if (!IsBlockActive(current.Anchors, b) || current.ConsumedCount < blockDefs[b].UnlockCount)
                    {
                        continue;
                    }

                    BuildOccupiedSetExcept(current.Anchors, blockDefs, b, occupiedCells);
                    Vector2Int startAnchor = GetAnchor(current.Anchors, b);

                    List<(Vector2Int anchor, bool exits, WallDirection wall)> reachable = FindReachableTargets(
                        levelData,
                        blockDefs[b],
                        startAnchor,
                        voidSet,
                        blockedSet,
                        occupiedCells);

                    for (int r = 0; r < reachable.Count; r++)
                    {
                        if (reachable[r].exits)
                        {
                            dragMoves.Clear();
                            dragMoves.Add((b, reachable[r].anchor, true, reachable[r].wall));
                            foundImmediateExit = true;
                            break;
                        }
                        dragMoves.Add((b, reachable[r].anchor, false, default));
                    }

                    if (foundImmediateExit)
                    {
                        break;
                    }
                }

                for (int m = 0; m < dragMoves.Count; m++)
                {
                    var move = dragMoves[m];
                    int[] nextAnchors = (int[])current.Anchors.Clone();
                    Vector2Int fromAnchor = GetAnchor(current.Anchors, move.blockId);

                    if (move.exits)
                    {
                        nextAnchors[move.blockId * 2] = ConsumedSentinel;
                        nextAnchors[move.blockId * 2 + 1] = ConsumedSentinel;
                    }
                    else
                    {
                        nextAnchors[move.blockId * 2] = move.targetAnchor.x;
                        nextAnchors[move.blockId * 2 + 1] = move.targetAnchor.y;
                    }

                    if (!visited.Add(nextAnchors))
                    {
                        continue;
                    }

                    queue.Enqueue(new BfsNode
                    {
                        Anchors = nextAnchors,
                        ConsumedCount = move.exits ? current.ConsumedCount + 1 : current.ConsumedCount,
                        ActiveCount = move.exits ? current.ActiveCount - 1 : current.ActiveCount,
                        Depth = current.Depth + 1,
                        Parent = current,
                        StepFromParent = new SolveStep
                        {
                            BlockId = move.blockId,
                            Color = blockDefs[move.blockId].Color,
                            FromAnchor = fromAnchor,
                            ToAnchor = move.targetAnchor,
                            ExitedThroughGate = move.exits,
                            ExitWall = move.wall
                        }
                    });
                }
            }

            result.IsSolvable = false;
            return result;
        }

        private static List<(Vector2Int anchor, bool exits, WallDirection wall)> FindReachableTargets(
            LevelDataSO levelData,
            BlockDef block,
            Vector2Int startAnchor,
            HashSet<Vector2Int> voidSet,
            HashSet<Vector2Int> blockedSet,
            HashSet<Vector2Int> otherOccupied)
        {
            var results = new List<(Vector2Int anchor, bool exits, WallDirection wall)>();
            var visitedAnchors = new HashSet<Vector2Int> { startAnchor };
            var bfs = new Queue<Vector2Int>();
            bfs.Enqueue(startAnchor);

            while (bfs.Count > 0)
            {
                Vector2Int anchor = bfs.Dequeue();

                if (TryFindMatchingExit(levelData, block, anchor, voidSet, blockedSet, otherOccupied, out WallDirection exitWall))
                {
                    results.Clear();
                    results.Add((anchor, true, exitWall));
                    return results;
                }

                if (anchor != startAnchor)
                {
                    results.Add((anchor, false, default));
                }

                for (int d = 0; d < OrthogonalDirs.Length; d++)
                {
                    Vector2Int nextAnchor = anchor + OrthogonalDirs[d];
                    if (visitedAnchors.Contains(nextAnchor))
                    {
                        continue;
                    }

                    if (CanPlaceShape(levelData, block.Shape, nextAnchor, voidSet, blockedSet, otherOccupied))
                    {
                        visitedAnchors.Add(nextAnchor);
                        bfs.Enqueue(nextAnchor);
                    }
                }
            }

            return results;
        }

        private static bool CanPlaceShape(
            LevelDataSO levelData,
            BlockShapeSO shape,
            Vector2Int anchor,
            HashSet<Vector2Int> voidSet,
            HashSet<Vector2Int> blockedSet,
            HashSet<Vector2Int> otherOccupied)
        {
            List<Vector2Int> cells = shape.GetOccupiedCells(anchor);
            for (int i = 0; i < cells.Count; i++)
            {
                if (!IsCellFree(levelData, cells[i], voidSet, blockedSet, otherOccupied))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsCellFree(
            LevelDataSO levelData,
            Vector2Int cell,
            HashSet<Vector2Int> voidSet,
            HashSet<Vector2Int> blockedSet,
            HashSet<Vector2Int> otherOccupied)
        {
            return levelData.IsInsideGrid(cell) &&
                   !voidSet.Contains(cell) &&
                   !blockedSet.Contains(cell) &&
                   !otherOccupied.Contains(cell);
        }

        private static bool TryFindMatchingExit(
            LevelDataSO levelData,
            BlockDef block,
            Vector2Int anchor,
            HashSet<Vector2Int> voidSet,
            HashSet<Vector2Int> blockedSet,
            HashSet<Vector2Int> otherOccupied,
            out WallDirection matchedWall)
        {
            for (int i = 0; i < levelData.exits.Count; i++)
            {
                ExitGateData exit = levelData.exits[i];
                if (exit.color != block.Color)
                {
                    continue;
                }

                if (CanExitThroughGate(levelData, block.Shape, anchor, exit, voidSet, blockedSet, otherOccupied))
                {
                    matchedWall = exit.wall;
                    return true;
                }
            }

            matchedWall = default;
            return false;
        }

        private static bool CanExitThroughGate(
            LevelDataSO levelData,
            BlockShapeSO shape,
            Vector2Int anchor,
            ExitGateData exit,
            HashSet<Vector2Int> voidSet,
            HashSet<Vector2Int> blockedSet,
            HashSet<Vector2Int> otherOccupied)
        {
            var gateCells = new HashSet<Vector2Int>();
            for (int k = 0; k < exit.length; k++)
            {
                gateCells.Add(LevelDataSO.GetGateCell(exit, k));
            }

            Vector2Int outward = LevelDataSO.GetOutwardDirection(exit.wall);
            List<Vector2Int> outerEdgeCells = shape.GetOuterEdgeCells(anchor, exit.wall);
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

                for (int step = 1; step <= dist; step++)
                {
                    if (!IsCellFree(levelData, edgeCell + outward * step, voidSet, blockedSet, otherOccupied))
                    {
                        return false;
                    }
                }
            }

            return isTouchingGate;
        }

        private static void BuildOccupiedSetExcept(
            int[] anchors,
            List<BlockDef> defs,
            int ignoredBlockId,
            HashSet<Vector2Int> occupiedOut)
        {
            occupiedOut.Clear();
            for (int i = 0; i < defs.Count; i++)
            {
                if (i == ignoredBlockId || !IsBlockActive(anchors, i))
                {
                    continue;
                }

                List<Vector2Int> cells = defs[i].Shape.GetOccupiedCells(GetAnchor(anchors, i));
                for (int c = 0; c < cells.Count; c++)
                {
                    occupiedOut.Add(cells[c]);
                }
            }
        }

        private static bool IsBlockActive(int[] anchors, int blockId)
        {
            return anchors[blockId * 2] != ConsumedSentinel;
        }

        private static Vector2Int GetAnchor(int[] anchors, int blockId)
        {
            return new Vector2Int(anchors[blockId * 2], anchors[blockId * 2 + 1]);
        }

        private static List<SolveStep> ReconstructSteps(BfsNode goalNode)
        {
            var steps = new List<SolveStep>(goalNode.Depth);
            BfsNode cursor = goalNode;
            while (cursor != null && cursor.Parent != null)
            {
                steps.Add(cursor.StepFromParent);
                cursor = cursor.Parent;
            }
            steps.Reverse();
            return steps;
        }
    }
}
