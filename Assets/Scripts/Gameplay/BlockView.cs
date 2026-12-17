using System.Collections;
using UnityEngine;
using BlockOut.Data;

namespace BlockOut.Gameplay
{
    /// <summary>
    /// Visual representation of a single movable color block.
    /// Handles lift feedback, smooth grid gliding, and exit-gate consumption animation.
    /// </summary>
    public class BlockView : MonoBehaviour
    {
        private const float PickupScaleMultiplier = 1.07f;
        private const int PickupSortingOffset = 10;
        private const float PickupZOffset = -0.15f;
        private const float ConsumeDuration = 0.18f;

        private SpriteRenderer[] _spriteRenderers;
        private int[] _baseSortingOrders;
        private Collider2D[] _colliders;

        private Vector3 _baseScale;
        private float _baseZ;
        private float _moveSpeed = 35f;
        private Vector3 _targetPosition;
        private bool _isConsuming;
        private bool _isPickedUp;

        public int BlockId { get; private set; }
        public BlockColor BlockColor { get; private set; }
        public bool IsConsuming => _isConsuming;

        public void Initialize(int blockId, BlockColor color, float moveSpeed)
        {
            BlockId = blockId;
            BlockColor = color;
            _moveSpeed = Mathf.Max(1f, moveSpeed);
            _baseScale = transform.localScale;
            _baseZ = transform.position.z;
            _targetPosition = transform.position;
            _isConsuming = false;
            _isPickedUp = false;

            _spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            _baseSortingOrders = new int[_spriteRenderers.Length];
            for (int i = 0; i < _spriteRenderers.Length; i++)
            {
                _baseSortingOrders[i] = _spriteRenderers[i].sortingOrder;
            }

            _colliders = GetComponentsInChildren<Collider2D>(true);
        }

        public void SetPickedUp(bool pickedUp)
        {
            if (_isConsuming || _isPickedUp == pickedUp)
            {
                return;
            }

            _isPickedUp = pickedUp;
            transform.localScale = pickedUp ? _baseScale * PickupScaleMultiplier : _baseScale;

            float z = pickedUp ? _baseZ + PickupZOffset : _baseZ;
            transform.position = new Vector3(transform.position.x, transform.position.y, z);
            _targetPosition.z = z;

            for (int i = 0; i < _spriteRenderers.Length; i++)
            {
                if (_spriteRenderers[i] != null)
                {
                    _spriteRenderers[i].sortingOrder = pickedUp
                        ? _baseSortingOrders[i] + PickupSortingOffset
                        : _baseSortingOrders[i];
                }
            }
        }

        public void SetTargetWorldPosition(Vector3 worldPos)
        {
            if (_isConsuming)
            {
                return;
            }

            float z = _isPickedUp ? _baseZ + PickupZOffset : _baseZ;
            _targetPosition = new Vector3(worldPos.x, worldPos.y, z);
        }

        public void PlayConsumeAnimation(Vector3 gateAnchorWorld, Vector2Int outwardDir, float slideDistance)
        {
            if (_isConsuming)
            {
                return;
            }

            _isConsuming = true;
            _isPickedUp = false;

            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null)
                {
                    _colliders[i].enabled = false;
                }
            }

            StartCoroutine(ConsumeRoutine(gateAnchorWorld, outwardDir, slideDistance));
        }

        private void Update()
        {
            if (_isConsuming)
            {
                return;
            }

            if ((transform.position - _targetPosition).sqrMagnitude > 0.00001f)
            {
                transform.position = Vector3.MoveTowards(transform.position, _targetPosition, _moveSpeed * Time.deltaTime);
            }
        }

        private IEnumerator ConsumeRoutine(Vector3 gateAnchorWorld, Vector2Int outwardDir, float slideDistance)
        {
            // First glide cleanly onto the gate-aligned grid cell so exit never looks offset
            Vector3 alignedStart = new Vector3(gateAnchorWorld.x, gateAnchorWorld.y, transform.position.z);
            while ((transform.position - alignedStart).sqrMagnitude > 0.0001f)
            {
                transform.position = Vector3.MoveTowards(transform.position, alignedStart, _moveSpeed * Time.deltaTime);
                yield return null;
            }
            transform.position = alignedStart;

            Vector3 endPos = alignedStart + new Vector3(outwardDir.x, outwardDir.y, 0f) * slideDistance;
            Vector3 startScale = transform.localScale;

            float elapsed = 0f;
            while (elapsed < ConsumeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / ConsumeDuration);
                float eased = t * t;

                transform.position = Vector3.Lerp(alignedStart, endPos, eased);
                transform.localScale = Vector3.Lerp(startScale, Vector3.zero, eased);
                yield return null;
            }

            gameObject.SetActive(false);
        }
    }
}
