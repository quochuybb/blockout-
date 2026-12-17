using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BlockOut.UI
{
    /// <summary>
    /// Dynamically adapts <see cref="CanvasScaler"/> between portrait and landscape Android form factors
    /// (phones, foldables, tablets, Resizable AVD) and fits designated HUD panels inside <see cref="Screen.safeArea"/>.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public class ResponsiveCanvasController : MonoBehaviour
    {
        [Header("Reference Resolutions")]
        [SerializeField] private Vector2 portraitReference = new Vector2(1080f, 1920f);
        [SerializeField] private Vector2 landscapeReference = new Vector2(1920f, 1080f);
        [SerializeField] [Range(0f, 1f)] private float matchWidthOrHeight = 0.5f;

        [Header("Safe Area Panels (Avoid Notch / Gesture Bar)")]
        [SerializeField] private List<RectTransform> safeAreaPanels = new List<RectTransform>();

        private CanvasScaler _canvasScaler;
        private int _lastWidth = -1;
        private int _lastHeight = -1;
        private Rect _lastSafeArea;

        private void Awake()
        {
            _canvasScaler = GetComponent<CanvasScaler>();
            ApplyResponsiveLayout();
        }

        private void Update()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight || Screen.safeArea != _lastSafeArea)
            {
                ApplyResponsiveLayout();
            }
        }

        public void SetSafeAreaPanels(IEnumerable<RectTransform> panels)
        {
            safeAreaPanels.Clear();
            if (panels != null)
            {
                safeAreaPanels.AddRange(panels);
            }
            ApplySafeArea();
        }

        public void ApplyResponsiveLayout()
        {
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _lastSafeArea = Screen.safeArea;

            if (_canvasScaler == null)
            {
                _canvasScaler = GetComponent<CanvasScaler>();
            }

            if (_canvasScaler != null)
            {
                bool isPortrait = Screen.height >= Screen.width;
                _canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                _canvasScaler.referenceResolution = isPortrait ? portraitReference : landscapeReference;
                _canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                _canvasScaler.matchWidthOrHeight = matchWidthOrHeight;
            }

            ApplySafeArea();
        }

        private void ApplySafeArea()
        {
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            for (int i = 0; i < safeAreaPanels.Count; i++)
            {
                RectTransform panel = safeAreaPanels[i];
                if (panel == null)
                {
                    continue;
                }

                panel.anchorMin = anchorMin;
                panel.anchorMax = anchorMax;
                panel.offsetMin = Vector2.zero;
                panel.offsetMax = Vector2.zero;
            }
        }
    }
}
