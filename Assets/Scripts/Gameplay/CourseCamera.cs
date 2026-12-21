using UnityEngine;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// A UI "camera" for the level intro: zooms / pans LevelMain (the background, clouds and course; the HUD is not under it)
    /// so a course point (game units) sits at the screen centre at a given zoom. The view is clamped so it never shows past
    /// the edges of the normal full view. Zoom 1 at the full view = identity (what the game plays at).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class CourseCamera : MonoBehaviour
    {
        [SerializeField] private CourseView course;

        private RectTransform self;
        public Vector2 Focus { get; private set; }
        public float Zoom { get; private set; } = 1f;

        private void Awake() => self = (RectTransform)transform;

        /// <summary>The course point at the centre of the normal full view.</summary>
        public Vector2 HomeFocus
        {
            get
            {
                Reset();
                Rect r = course.VisibleCourseRect();
                return r.center;
            }
        }

        public void Reset()
        {
            if (self == null) self = (RectTransform)transform;
            self.localScale = Vector3.one;
            self.anchoredPosition = Vector2.zero;
            Zoom = 1f;
        }

        public void Set(Vector2 focus, float zoom)
        {
            if (self == null) self = (RectTransform)transform;
            zoom = Mathf.Max(1f, zoom);
            Focus = focus; Zoom = zoom;
            // the focus point in LevelMain's own local space (independent of LevelMain's own scale / position)
            Vector2 local = self.InverseTransformPoint(course.CourseToWorld(focus));
            Vector2 a = -local * zoom;
            Vector2 half = self.rect.size * 0.5f, max = half * (zoom - 1f);
            a.x = Mathf.Clamp(a.x, -max.x, max.x);
            a.y = Mathf.Clamp(a.y, -max.y, max.y);
            self.localScale = new Vector3(zoom, zoom, 1f);
            self.anchoredPosition = a;
        }
    }
}
