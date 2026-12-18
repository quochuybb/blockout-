using System.Collections;
using UnityEngine;
using BlockOut.Data;

namespace BlockOut.Gameplay
{
    public class BlockView : MonoBehaviour
    {
        private const float PickupScaleMultiplier = 1.07f;
        private const int PickupSortingOffset = 10;
        private const float PickupZOffset = -0.15f;
        private const float ConsumeDuration = 0.18f;

        private SpriteRenderer[] _spriteRenderers;
        private int[] _baseSortingOrders;
        private Color[] _baseColors;
        private Collider2D[] _colliders;
        private GameObject _lockOverlayRoot;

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

            if (_lockOverlayRoot != null)
            {
                Destroy(_lockOverlayRoot);
                _lockOverlayRoot = null;
            }

            _spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            _baseSortingOrders = new int[_spriteRenderers.Length];
            _baseColors = new Color[_spriteRenderers.Length];
            for (int i = 0; i < _spriteRenderers.Length; i++)
            {
                _baseSortingOrders[i] = _spriteRenderers[i].sortingOrder;
                _baseColors[i] = _spriteRenderers[i].color;
            }

            _colliders = GetComponentsInChildren<Collider2D>(true);
            BuildLockOverlay();
            SetLocked(false);
        }

        public void SetLocked(bool locked)
        {
            if (_lockOverlayRoot != null)
            {
                _lockOverlayRoot.SetActive(locked && !_isConsuming);
            }

            if (_spriteRenderers == null || _baseColors == null)
            {
                return;
            }

            Color dimTarget = new Color(0.16f, 0.16f, 0.20f, 1f);
            for (int i = 0; i < _spriteRenderers.Length; i++)
            {
                if (_spriteRenderers[i] != null)
                {
                    _spriteRenderers[i].color = locked
                        ? Color.Lerp(_baseColors[i], dimTarget, 0.42f)
                        : _baseColors[i];
                }
            }
        }

        private void BuildLockOverlay()
        {
            if (_spriteRenderers == null || _spriteRenderers.Length == 0)
            {
                return;
            }

            _lockOverlayRoot = new GameObject("LockXOverlay");
            _lockOverlayRoot.transform.SetParent(transform, false);

            for (int i = 0; i < _spriteRenderers.Length; i++)
            {
                SpriteRenderer part = _spriteRenderers[i];
                if (part == null || part.sprite == null)
                {
                    continue;
                }

                Vector2 spriteSize = part.sprite.bounds.size;
                float minDim = Mathf.Min(spriteSize.x, spriteSize.y);
                if (minDim <= 0.001f)
                {
                    continue;
                }

                var cellMarker = new GameObject($"LockCell_{i}");
                cellMarker.transform.SetParent(_lockOverlayRoot.transform, false);
                cellMarker.transform.localPosition = part.transform == transform
                    ? Vector3.zero
                    : transform.InverseTransformPoint(part.transform.position);
                cellMarker.transform.localRotation = part.transform == transform
                    ? Quaternion.identity
                    : Quaternion.Inverse(transform.rotation) * part.transform.rotation;
                cellMarker.transform.localScale = part.transform == transform
                    ? Vector3.one
                    : part.transform.localScale;

                float barLength = minDim * 0.72f;
                float barThickness = minDim * 0.15f;
                int baseOrder = _baseSortingOrders[i];

                CreateCrossBar(cellMarker.transform, part.sprite, spriteSize, barLength * 1.08f, barThickness * 1.45f, 45f, new Color(0.10f, 0.10f, 0.12f, 0.92f), baseOrder + 2);
                CreateCrossBar(cellMarker.transform, part.sprite, spriteSize, barLength * 1.08f, barThickness * 1.45f, -45f, new Color(0.10f, 0.10f, 0.12f, 0.92f), baseOrder + 2);
                CreateCrossBar(cellMarker.transform, part.sprite, spriteSize, barLength, barThickness, 45f, Color.white, baseOrder + 3);
                CreateCrossBar(cellMarker.transform, part.sprite, spriteSize, barLength, barThickness, -45f, Color.white, baseOrder + 3);
            }
        }

        private static void CreateCrossBar(
            Transform parent,
            Sprite sprite,
            Vector2 spriteSize,
            float length,
            float thickness,
            float angleDeg,
            Color tint,
            int sortingOrder)
        {
            var bar = new GameObject($"Bar_{angleDeg}");
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            bar.transform.localScale = new Vector3(length / spriteSize.x, thickness / spriteSize.y, 1f);

            SpriteRenderer sr = bar.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingOrder = sortingOrder;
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
            SetLocked(false);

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
