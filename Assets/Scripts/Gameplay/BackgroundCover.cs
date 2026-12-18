using UnityEngine;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Sizes the game background (inside the PlayArea) so it just covers the visible screen at its own aspect: never
    /// squashed and never blown up more than needed. Its bottom edge sits on the screen's bottom, so the grass stays
    /// under the course; extra height on wide phones is cropped from the sky.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class BackgroundCover : MonoBehaviour
    {
        [SerializeField] private float aspect = 16f / 9f;   // width / height of the picture

        private RectTransform self, parent, canvasRect;
        private Vector2 lastCanvas;
        private Vector3 lastScale;

        private void OnEnable()
        {
            self = (RectTransform)transform;
            parent = (RectTransform)self.parent;
            Canvas c = GetComponentInParent<Canvas>();
            canvasRect = c != null ? (RectTransform)c.rootCanvas.transform : null;
            var img = GetComponent<UnityEngine.UI.Image>();
            if (img != null && img.sprite != null) aspect = img.sprite.rect.width / img.sprite.rect.height;
            Fit();
        }

        private void LateUpdate()
        {
            if (canvasRect == null) return;
            if (canvasRect.rect.size != lastCanvas || parent.lossyScale != lastScale) Fit();
        }

        private void Fit()
        {
            if (canvasRect == null || parent == null) return;
            lastCanvas = canvasRect.rect.size; lastScale = parent.lossyScale;
            // the canvas corners in the parent's local space = the visible area
            var corners = new Vector3[4];
            canvasRect.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]), max = parent.InverseTransformPoint(corners[2]);
            Vector2 size = max - min;
            float w = Mathf.Max(size.x, size.y * aspect), h = w / aspect;
            self.anchorMin = self.anchorMax = new Vector2(0.5f, 0.5f);
            self.pivot = new Vector2(0.5f, 0f);
            Vector2 centre = parent.rect.center;
            self.sizeDelta = new Vector2(w + 2f, h + 2f);
            self.anchoredPosition = new Vector2((min.x + max.x) * 0.5f - centre.x, min.y - centre.y - 1f);
        }
    }
}
