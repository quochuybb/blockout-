using UnityEngine;
using BlockOut.Core;
using BlockOut.Data;

namespace BlockOut.Managers
{
    /// <summary>
    /// Automatically adjusts the orthographic camera size and position so the loaded board
    /// and its cell/wall/gate objects always fit cleanly on any Android screen or Resizable AVD window.
    /// </summary>
    public class BoardCameraFitter : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private LoadMapManager loadMapManager;

        [Header("Board Screen Framing")]
        [SerializeField] [Range(0.5f, 0.98f)] private float maxWidthOccupancy = 0.90f;
        [SerializeField] [Range(0.4f, 0.95f)] private float maxHeightOccupancy = 0.66f;
        [SerializeField] [Range(0f, 0.25f)] private float topHudMarginRatio = 0.14f;
        [SerializeField] [Range(0f, 0.20f)] private float bottomMarginRatio = 0.12f;
        [SerializeField] private float extraBoardPaddingCells = 0.85f;
        [SerializeField] private float minOrthographicSize = 3.2f;

        private LevelDataSO _activeLevel;
        private int _lastWidth = -1;
        private int _lastHeight = -1;
        private Rect _lastSafeArea;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
                if (targetCamera == null)
                {
                    targetCamera = Camera.main;
                }
            }

            if (loadMapManager == null)
            {
                loadMapManager = FindFirstObjectByType<LoadMapManager>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnLevelLoaded += HandleLevelLoaded;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelLoaded -= HandleLevelLoaded;
        }

        private void Update()
        {
            if (_activeLevel == null)
            {
                return;
            }

            if (Screen.width != _lastWidth || Screen.height != _lastHeight || Screen.safeArea != _lastSafeArea)
            {
                FitBoardToScreen();
            }
        }

        private void HandleLevelLoaded(LevelDataSO levelData)
        {
            _activeLevel = levelData;
            FitBoardToScreen();
        }

        public void FitBoardToScreen()
        {
            if (_activeLevel == null || targetCamera == null || !targetCamera.orthographic)
            {
                return;
            }

            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _lastSafeArea = Screen.safeArea;

            float stepSize = loadMapManager != null && loadMapManager.ActiveBoardConfig != null
                ? loadMapManager.ActiveBoardConfig.StepSize
                : (_activeLevel.boardConfig != null ? _activeLevel.boardConfig.StepSize : 1.05f);

            float boardWidth = _activeLevel.cols * stepSize + stepSize * extraBoardPaddingCells;
            float boardHeight = _activeLevel.rows * stepSize + stepSize * extraBoardPaddingCells;

            Rect safeArea = Screen.safeArea;
            float safeWidthRatio = Mathf.Clamp(safeArea.width / Screen.width, 0.2f, 1f);
            float safeHeightRatio = Mathf.Clamp(safeArea.height / Screen.height, 0.2f, 1f);

            float usableWidthRatio = safeWidthRatio * maxWidthOccupancy;
            float usableHeightRatio = safeHeightRatio * maxHeightOccupancy;

            float aspect = Mathf.Max(0.1f, (float)Screen.width / Screen.height);
            float orthoByWidth = boardWidth / (2f * aspect * usableWidthRatio);
            float orthoByHeight = boardHeight / (2f * usableHeightRatio);
            float orthoSize = Mathf.Max(minOrthographicSize, orthoByWidth, orthoByHeight);

            targetCamera.orthographicSize = orthoSize;

            // Shift camera slightly upward so the board sits centered below the top HUD and safe-area cutout
            float topCutoutRatio = 1f - (safeArea.yMax / Screen.height);
            float bottomCutoutRatio = safeArea.yMin / Screen.height;
            float topTotal = topCutoutRatio + topHudMarginRatio;
            float bottomTotal = bottomCutoutRatio + bottomMarginRatio;
            float playableCenterNormalized = (bottomTotal + (1f - topTotal)) * 0.5f;
            float offsetNormalized = 0.5f - playableCenterNormalized;

            Vector3 camPos = targetCamera.transform.position;
            targetCamera.transform.position = new Vector3(0f, offsetNormalized * (2f * orthoSize), camPos.z);
        }
    }
}
