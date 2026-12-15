using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Level-won confetti: two cannons in the bottom corners shoot coloured paper up across the screen, and it flutters
    /// down. Pooled UI images on a full-screen layer (no particle system), so it looks the same on every device.
    /// </summary>
    public class ConfettiBurst : MonoBehaviour
    {
        [SerializeField] private RectTransform layer;
        [Tooltip("Shapes to use (any white sprite; an empty entry draws a plain rectangle).")]
        [SerializeField] private Sprite[] shapes;
        [SerializeField] private int count = 90;
        [SerializeField] private float life = 3f;
        [SerializeField] private float gravity = 1500f;
        [SerializeField] private Color[] colours =
        {
            new Color32(0xFF, 0x5A, 0x5F, 255), new Color32(0xFF, 0xC1, 0x07, 255), new Color32(0x4C, 0xD9, 0x64, 255),
            new Color32(0x00, 0x84, 0xF0, 255), new Color32(0xB2, 0x6B, 0xFF, 255), new Color32(0xFF, 0x8A, 0x1F, 255),
        };

        private class Piece
        {
            public Image image;
            public RectTransform rt;
            public Vector2 velocity;
            public float spin, flutter, phase, age, life;
            public bool alive;
        }

        private Piece[] pieces;
        private int alive;

        private void Awake()
        {
            pieces = new Piece[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Confetti", typeof(RectTransform));
                go.layer = layer.gameObject.layer;
                var rt = (RectTransform)go.transform;
                rt.SetParent(layer, false);
                var img = go.AddComponent<Image>();
                img.raycastTarget = false;
                go.SetActive(false);
                pieces[i] = new Piece { image = img, rt = rt };
            }
        }

        public void Play()
        {
            Rect r = layer.rect;
            for (int i = 0; i < pieces.Length; i++)
            {
                Piece p = pieces[i];
                bool left = i % 2 == 0;
                // Cannons sit just off the bottom corners and aim up and inward.
                Vector2 origin = new Vector2(left ? r.xMin - 20f : r.xMax + 20f, r.yMin + r.height * 0.12f);
                float angle = Random.Range(18f, 42f) * Mathf.Deg2Rad;            // from vertical, toward the centre
                float power = r.height * Random.Range(0.95f, 1.45f);
                p.velocity = new Vector2(Mathf.Sin(angle) * (left ? 1f : -1f), Mathf.Cos(angle)) * power;
                p.rt.anchoredPosition = origin + Random.insideUnitCircle * 30f;
                Sprite s = shapes != null && shapes.Length > 0 ? shapes[Random.Range(0, shapes.Length)] : null;
                p.image.sprite = s;
                float w = Random.Range(22f, 34f);
                p.rt.sizeDelta = s == null ? new Vector2(w, w * Random.Range(0.45f, 0.65f)) : new Vector2(w, w);
                p.rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                p.rt.localScale = Vector3.one;
                p.image.color = colours[Random.Range(0, colours.Length)];
                p.spin = Random.Range(-540f, 540f);
                p.flutter = Random.Range(40f, 110f);
                p.phase = Random.Range(0f, 10f);
                p.age = 0f;
                p.life = life * Random.Range(0.8f, 1.1f);
                p.alive = true;
                p.rt.SetAsLastSibling();
                p.image.gameObject.SetActive(true);
            }
            alive = pieces.Length;
        }

        public void Clear()
        {
            if (pieces == null) return;
            foreach (Piece p in pieces) { p.alive = false; p.image.gameObject.SetActive(false); }
            alive = 0;
        }

        private void OnDisable() => Clear();

        private void Update()
        {
            if (alive == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = 0; i < pieces.Length; i++)
            {
                Piece p = pieces[i];
                if (!p.alive) continue;
                p.age += dt;
                if (p.age >= p.life)
                {
                    p.alive = false;
                    p.image.gameObject.SetActive(false);
                    alive--;
                    continue;
                }
                // Heavy drag once falling, so the paper drifts down instead of dropping like a stone.
                p.velocity.y -= gravity * dt;
                float drag = p.velocity.y < 0f ? 3.2f : 1.1f;
                p.velocity *= 1f / (1f + drag * dt);
                float sway = Mathf.Sin((p.age + p.phase) * 6f) * p.flutter;
                p.rt.anchoredPosition += (p.velocity + new Vector2(sway, 0f)) * dt;
                p.rt.Rotate(0f, 0f, p.spin * dt);
                // Paper flipping: squash the width back and forth.
                Vector3 sc = p.rt.localScale;
                sc.x = Mathf.Cos((p.age + p.phase) * 9f);
                p.rt.localScale = sc;
                float fade = Mathf.Clamp01((p.life - p.age) / 0.5f);
                Color c = p.image.color; c.a = fade; p.image.color = c;
            }
        }
    }
}
