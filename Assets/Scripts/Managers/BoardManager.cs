using System.Collections.Generic;
using UnityEngine;
using BlockOut.Core;
using BlockOut.Data;
using BlockOut.Gameplay;
using BlockOut.InputSystem;

namespace BlockOut.Managers
{
    public class BoardManager : MonoBehaviour
    {
        [SerializeField] private LoadMapManager loadMapManager;

        private readonly BoardLogic _logic = new BoardLogic();

        public float StepSize => loadMapManager != null && loadMapManager.ActiveBoardConfig != null
            ? loadMapManager.ActiveBoardConfig.StepSize
            : 1f;

        private void Awake()
        {
            if (loadMapManager == null)
            {
                loadMapManager = FindFirstObjectByType<LoadMapManager>(FindObjectsInactive.Include);
            }

            if (FindFirstObjectByType<BlockController>(FindObjectsInactive.Include) == null)
            {
                gameObject.AddComponent<BlockController>();
            }
        }

        public void InitializeBoard(LevelDataSO levelData)
        {
            _logic.Initialize(levelData);
        }

        public bool HasActiveBlocks() => _logic.ActiveBlockCount > 0;

        public bool CanPickUpBlock(int blockId)
        {
            return _logic.CanPickUpBlock(blockId);
        }

        public bool TryGetBlockWorldPosition(int blockId, out Vector3 worldPos)
        {
            if (_logic.TryGetBlockAnchor(blockId, out Vector2Int anchor) &&
                loadMapManager != null &&
                loadMapManager.ActiveBoardConfig != null &&
                loadMapManager.CurrentLevelData != null)
            {
                worldPos = loadMapManager.ActiveBoardConfig.GridToWorld(
                    anchor,
                    loadMapManager.CurrentLevelData.rows,
                    loadMapManager.CurrentLevelData.cols);
                return true;
            }

            worldPos = Vector3.zero;
            return false;
        }

        public Vector2Int WorldToGrid(Vector3 worldPos)
        {
            if (loadMapManager != null &&
                loadMapManager.ActiveBoardConfig != null &&
                loadMapManager.CurrentLevelData != null)
            {
                return loadMapManager.ActiveBoardConfig.WorldToGrid(
                    worldPos,
                    loadMapManager.CurrentLevelData.rows,
                    loadMapManager.CurrentLevelData.cols);
            }

            return new Vector2Int(Mathf.RoundToInt(worldPos.x), Mathf.RoundToInt(worldPos.y));
        }

        public MoveResult ProcessInteraction(PlayerInteractionData interaction)
        {
            MoveResult result = _logic.TryExecuteMove(interaction);
            SyncMoveVisual(result);
            return result;
        }

        public bool ForceConsumeOneBlock()
        {
            if (!_logic.TryForceConsumeOneBlock(out MoveResult result))
            {
                return false;
            }

            SyncMoveVisual(result);
            return true;
        }

        public bool TryExecuteHintMove()
        {
            if (loadMapManager == null || loadMapManager.CurrentLevelData == null)
            {
                return false;
            }

            LevelDataSO snapshot = _logic.CreateRuntimeSnapshot(loadMapManager.CurrentLevelData, out List<int> realBlockIds);
            try
            {
                SolveResult solveResult = LevelSolver.Solve(snapshot);
                if (!solveResult.IsSolvable || solveResult.Steps.Count == 0)
                {
                    return false;
                }

                SolveStep nextStep = solveResult.Steps[0];
                int realBlockId = realBlockIds[nextStep.BlockId];

                if (!_logic.TryApplySolvedStep(realBlockId, nextStep.ToAnchor, nextStep.ExitedThroughGate, nextStep.ExitWall, out MoveResult moveResult))
                {
                    return false;
                }

                SyncMoveVisual(moveResult);
                return true;
            }
            finally
            {
                Destroy(snapshot);
            }
        }

        public bool IsLevelWon() => _logic.CheckWin();
        public bool IsLevelLost() => _logic.CheckLose();

        private void SyncMoveVisual(MoveResult result)
        {
            if (!result.IsValid || loadMapManager == null)
            {
                return;
            }

            if (loadMapManager.SpawnedBlocks.TryGetValue(result.BlockId, out BlockView view) && view != null)
            {
                if (loadMapManager.ActiveBoardConfig != null && loadMapManager.CurrentLevelData != null)
                {
                    Vector3 targetWorld = loadMapManager.ActiveBoardConfig.GridToWorld(
                        result.NewAnchor,
                        loadMapManager.CurrentLevelData.rows,
                        loadMapManager.CurrentLevelData.cols);

                    if (result.IsConsumed)
                    {
                        Vector2Int outward = LevelDataSO.GetOutwardDirection(result.ExitWall);
                        view.PlayConsumeAnimation(targetWorld, outward, StepSize * 1.4f);
                        RefreshBlockLockVisuals();
                        GameEvents.RaiseBlockMoved(true);
                    }
                    else
                    {
                        view.SetTargetWorldPosition(targetWorld);
                        GameEvents.RaiseBlockMoved(false);
                    }
                }
            }
        }

        private void RefreshBlockLockVisuals()
        {
            if (loadMapManager == null)
            {
                return;
            }

            foreach (KeyValuePair<int, BlockView> kvp in loadMapManager.SpawnedBlocks)
            {
                BlockView blockView = kvp.Value;
                if (blockView != null && !blockView.IsConsuming)
                {
                    blockView.SetLocked(!_logic.CanPickUpBlock(kvp.Key));
                }
            }
        }
    }
}
