using System;
using UnityEngine;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Detects phone vs tablet and fits the gameplay to the view (landscape).
    /// The canvas reference is 1920x1080 and matches HEIGHT, so every phone (16:9 and wider) is exactly 1080 units tall and
    /// the 1280x720 play area, drawn at 1.5x, fills it; wider screens just show more background. Tablets (4:3, 3:2, 16:10, or a
    /// large physical screen) have less width, so the play area is scaled down until it fits inside the safe area.
    /// HUD buttons stay anchored to the screen corners. Re-applies whenever the resolution changes (rotation, editor Game view).
    /// </summary>
    [ExecuteAlways]
    public class TabSwitcher : MonoBehaviour
    {
        public enum DeviceKind { Mobile, Tablet }
        public enum ForceMode { Auto, Mobile, Tablet }

        [Tooltip("Gameplay roots designed at 1280x720 game units. Scaled uniformly to fit.")]
        [SerializeField] private RectTransform[] scaleTargets;
        [SerializeField] private RectTransform canvasRect;
        [Tooltip("Canvas units the play area fills on a 16:9 phone (the canvas reference resolution).")]
        [SerializeField] private Vector2 designSize = new Vector2(1920f, 1080f);

        [Header("Detection")]
        [Tooltip("Width/height below this is treated as a tablet (16:9 = 1.78, 16:10 = 1.6, 3:2 = 1.5, 4:3 = 1.33).")]
        [SerializeField] private float tabletAspectThreshold = 1.7f;
        [Tooltip("Screens with a diagonal at least this big (inches, when the device reports its DPI) are tablets.")]
        [SerializeField] private float tabletDiagonalInches = 7f;
        [SerializeField] private ForceMode forceMode = ForceMode.Auto;

        [Header("Scaling")]
        [Tooltip("Extra margin on tablets so nothing touches the screen edge.")]
        [SerializeField, Range(0.8f, 1f)] private float tabletFitPadding = 0.97f;
        [SerializeField, Range(0.5f, 1f)] private float minScale = 0.6f;

        public static DeviceKind Current { get; private set; } = DeviceKind.Mobile;
        public static float CurrentScale { get; private set; } = 1f;
        public static event Action<DeviceKind> OnDeviceChanged;

        private Vector2Int lastScreen;
        private Vector2 lastCanvasSize;
        private Rect lastSafe;

        private void OnEnable() => Apply(true);

        private void Update()
        {
            Vector2 canvasSize = canvasRect != null ? canvasRect.rect.size : Vector2.zero;
            if (lastScreen.x != Screen.width || lastScreen.y != Screen.height || canvasSize != lastCanvasSize || Screen.safeArea != lastSafe)
                Apply(false);
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled) Apply(false);
        }

        public void Apply(bool force)
        {
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            lastSafe = Screen.safeArea;
            lastCanvasSize = canvasRect != null ? canvasRect.rect.size : Vector2.zero;

            DeviceKind kind = Detect();

            // Canvas units available inside the safe area (the canvas matches height, so width varies with aspect).
            Vector2 available = lastCanvasSize.x > 0f ? lastCanvasSize : new Vector2(designSize.y * Aspect, designSize.y);
            if (Screen.width > 0 && Screen.height > 0)
            {
                Rect safe = Screen.safeArea;
                available.x *= safe.width / Screen.width;
                available.y *= safe.height / Screen.height;
            }
            float fit = Mathf.Min(available.x / designSize.x, available.y / designSize.y);

            // Phones keep scale 1 unless a notch eats into the play area; tablets always fit with a margin.
            float scale = kind == DeviceKind.Tablet
                ? Mathf.Clamp(fit * tabletFitPadding, minScale, 1f)
                : Mathf.Clamp(fit, minScale, 1f);

            if (scaleTargets != null)
            {
                foreach (RectTransform target in scaleTargets)
                {
                    if (target == null) continue;
                    // 1280x720 game units drawn at designSize / size (1.5x) on a 16:9 phone.
                    float baseScale = target.rect.width > 0f ? designSize.x / target.rect.width : 1f;
                    float s = baseScale * scale;
                    target.localScale = new Vector3(s, s, 1f);
                }
            }

            bool changed = kind != Current || !Mathf.Approximately(scale, CurrentScale);
            Current = kind;
            CurrentScale = scale;
            if ((changed || force) && Application.isPlaying)
            {
                Debug.Log($"[TabSwitcher] {Screen.width}x{Screen.height} aspect {Aspect:0.00} dpi {Screen.dpi:0} -> {kind}, play area scale {scale:0.00}");
                OnDeviceChanged?.Invoke(kind);
            }
        }

        private static float Aspect
        {
            get
            {
                float w = Mathf.Max(Screen.width, Screen.height);
                float h = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
                return w / h;
            }
        }

        private DeviceKind Detect()
        {
            if (forceMode == ForceMode.Mobile) return DeviceKind.Mobile;
            if (forceMode == ForceMode.Tablet) return DeviceKind.Tablet;

            if (Aspect < tabletAspectThreshold) return DeviceKind.Tablet;
            // The editor reports the monitor's DPI, not the simulated device's, so only trust it on device.
            if (!Application.isEditor && Screen.dpi > 0f)
            {
                float inches = Mathf.Sqrt(Screen.width * Screen.width + Screen.height * Screen.height) / Screen.dpi;
                if (inches >= tabletDiagonalInches) return DeviceKind.Tablet;
            }
            return DeviceKind.Mobile;
        }
    }
}
