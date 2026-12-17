using UnityEngine;
using BlockOut.Core;
using BlockOut.Gameplay;
using BlockOut.Managers;

namespace BlockOut.InputSystem
{
    /// <summary>
    /// Handles picking up, dragging, and releasing blocks using mouse/touch input,
    /// forwarding interactions to <see cref="GameManager"/> through <see cref="GameEvents"/>.
    /// </summary>
    public class BlockController : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private BoardManager boardManager;
        [SerializeField] [Range(0.1f, 0.8f)] private float gatePushThreshold = 0.30f;

        private BlockView _activeBlock;
        private Vector2 _grabOffset;
        private bool _canControl;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (boardManager == null)
            {
                boardManager = FindFirstObjectByType<BoardManager>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
        }

        private void Update()
        {
            if (!_canControl || targetCamera == null || boardManager == null)
            {
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                TryPickUpBlock(GetPointerWorldPosition());
            }
            else if (Input.GetMouseButton(0) && _activeBlock != null)
            {
                DragActiveBlock(GetPointerWorldPosition());
            }
            else if (Input.GetMouseButtonUp(0) && _activeBlock != null)
            {
                ReleaseActiveBlock();
            }
        }

        private void HandleGameStateChanged(GameState newState)
        {
            _canControl = newState == GameState.Playing;
            if (!_canControl && _activeBlock != null)
            {
                _activeBlock.SetPickedUp(false);
                _activeBlock = null;
            }
        }

        private Vector2 GetPointerWorldPosition()
        {
            Vector3 screenPos = Input.mousePosition;
            screenPos.z = Mathf.Abs(targetCamera.transform.position.z);
            Vector3 world = targetCamera.ScreenToWorldPoint(screenPos);
            return new Vector2(world.x, world.y);
        }

        private void TryPickUpBlock(Vector2 pointerWorld)
        {
            Collider2D[] hits = Physics2D.OverlapPointAll(pointerWorld);
            for (int i = 0; i < hits.Length; i++)
            {
                BlockView view = hits[i].GetComponentInParent<BlockView>();
                if (view == null || view.IsConsuming)
                {
                    continue;
                }

                if (!boardManager.CanPickUpBlock(view.BlockId))
                {
                    continue;
                }

                _activeBlock = view;
                _activeBlock.SetPickedUp(true);
                _grabOffset = (Vector2)view.transform.position - pointerWorld;
                return;
            }
        }

        private void DragActiveBlock(Vector2 pointerWorld)
        {
            if (_activeBlock.IsConsuming)
            {
                _activeBlock = null;
                return;
            }

            Vector3 desiredAnchorWorld = pointerWorld + _grabOffset;
            Vector2Int targetGrid = boardManager.WorldToGrid(desiredAnchorWorld);
            Vector2Int pushDirection = ComputePushDirection(desiredAnchorWorld, _activeBlock.BlockId);

            GameEvents.RaisePlayerInteracted(new PlayerInteractionData
            {
                Type = InteractionType.MoveToward,
                BlockId = _activeBlock.BlockId,
                TargetGrid = targetGrid,
                PushDirection = pushDirection
            });

            if (_activeBlock != null && _activeBlock.IsConsuming)
            {
                _activeBlock = null;
            }
        }

        private void ReleaseActiveBlock()
        {
            int blockId = _activeBlock.BlockId;
            _activeBlock.SetPickedUp(false);
            _activeBlock = null;

            GameEvents.RaisePlayerInteracted(new PlayerInteractionData
            {
                Type = InteractionType.Release,
                BlockId = blockId
            });
        }

        private Vector2Int ComputePushDirection(Vector3 desiredAnchorWorld, int blockId)
        {
            if (!boardManager.TryGetBlockWorldPosition(blockId, out Vector3 currentAnchorWorld))
            {
                return Vector2Int.zero;
            }

            Vector2 delta = desiredAnchorWorld - currentAnchorWorld;
            float threshold = boardManager.StepSize * gatePushThreshold;

            if (Mathf.Abs(delta.x) < threshold && Mathf.Abs(delta.y) < threshold)
            {
                return Vector2Int.zero;
            }

            return Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                ? new Vector2Int(delta.x > 0f ? 1 : -1, 0)
                : new Vector2Int(0, delta.y > 0f ? 1 : -1);
        }
    }
}
