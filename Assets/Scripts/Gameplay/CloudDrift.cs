using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Soft clouds drifting across the sky behind the course (sprites keep their own aspect, so they are never squashed).
    /// Fills the whole canvas, so wide and tall screens are covered; a cloud that leaves on the right re-enters on the left.
    /// </summary>
    public class CloudDrift : MonoBehaviour
    {
        [SerializeField] private Sprite[] sprites;
        [SerializeField] private int count = 5;
        [SerializeField] private Vector2 heightRange = new Vector2(70f, 120f);      // canvas units
        [SerializeField] private Vector2 speedRange = new Vector2(10f, 26f);          // canvas units / second
        [SerializeField, Range(0f, 1f)] private float skyBand = 0.36f;                 // clouds live in the top part of the screen
        [SerializeField] private Color tint = Color.white;

        private class Cloud { public RectTransform rt; public float speed, width; }
        private readonly List<Cloud> clouds = new List<Cloud>();
        private RectTransform self;

        private void Start()
        {
            self = (RectTransform)transform;
            if (sprites == null || sprites.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                Sprite s = sprites[i % sprites.Length];
                var go = new GameObject("Cloud" + (i + 1), typeof(RectTransform));
                go.layer = gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(self, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                var img = go.AddComponent<Image>();
                img.sprite = s;
                img.color = tint;
                img.raycastTarget = false;
                float h = Random.Range(heightRange.x, heightRange.y);
                float w = h * s.rect.width / s.rect.height;          // aspect kept
                rt.sizeDelta = new Vector2(w, h);
                if (i % 2 == 1) rt.localScale = new Vector3(-1f, 1f, 1f);   // mirror every other cloud so one sprite still looks varied
                var c = new Cloud { rt = rt, speed = Random.Range(speedRange.x, speedRange.y), width = w };
                float width = Mathf.Max(1f, self.rect.width);
                float x = (i + Random.value) / count * (width + w) - w * 0.5f;
                float y = -Random.Range(h * 0.6f, Mathf.Max(h, self.rect.height * skyBand));
                rt.anchoredPosition = new Vector2(x, y);
                clouds.Add(c);
            }
        }

        private void Update()
        {
            float width = self.rect.width, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (Cloud c in clouds)
            {
                Vector2 p = c.rt.anchoredPosition;
                p.x += c.speed * dt;
                if (p.x - c.width * 0.5f > width) p.x = -c.width * 0.5f;
                c.rt.anchoredPosition = p;
            }
        }
    }
}
