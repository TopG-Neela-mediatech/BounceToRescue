using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Draws one course (launcher, pads, panels, blocks, barriers, targets, cables, ball, aim dots) from a LevelData with
    /// UI images, using placeholder sprites (rounded box / circle / triangle + tint) until the final art arrives.
    /// Everything is placed in GAME UNITS (1280 x 720, y down) under a rect that stretches over the PlayArea; children are
    /// anchored to its top-left corner, so an element at game (x, y) sits at anchoredPosition (x, -y).
    /// The simulation (BounceSim) never touches the images: the mission controller calls Refresh every frame.
    /// </summary>
    public class CourseView : MonoBehaviour
    {
        [SerializeField] private RectTransform playArea;
        [SerializeField] private RectTransform course;
        [Header("UI shapes (rails, cables, aim dots, sparks)")]
        [SerializeField] private Sprite rounded;
        [SerializeField] private float roundedBorder = 40f;
        [SerializeField] private Sprite circle;
        [SerializeField] private Sprite triangle;
        [Header("Game art (BounceGameAssets, trimmed to the visible pixels by the scene builder)")]
        [SerializeField] private Sprite ballSprite;
        [SerializeField] private Sprite slingshot, towerBody, towerTop;
        [SerializeField] private Sprite padPurple, padTrampoline;
        [Tooltip("Sliced: its border keeps the bolted ends; the sprite height is drawn as the beam's thickness.")]
        [SerializeField] private Sprite steelBeam;
        [Tooltip("Sliced: its border keeps the frame planks.")]
        [SerializeField] private Sprite woodBox;
        [SerializeField] private Sprite targetRed, targetGreen;
        [Tooltip("Basket escape: the crane (Pole), its rope (tiled), the hanging basket and the lever that lowers it.")]
        [SerializeField] private Sprite pole, basket, lever, rope;
        [Header("Textured ground (Docs/Tools/make_ground_art.py, colours from the Tower art)")]
        [SerializeField] private Sprite cliffDirt;
        [SerializeField] private Sprite grassCap, grassCapEnd, springCoil;
        [Tooltip("Field decorations scattered on the grass (tufts, flowers, pebbles).")]
        [SerializeField] private Sprite[] decorations;
        [Tooltip("Indexed by AnimalKind (Bear, Deer, Otter, Goat, Fox).")]
        [SerializeField] private Sprite[] animals;

        public static readonly Color Purple = Hex("9b5cf6"), Purple2 = Hex("7a3fd6"), Orange = Hex("ff8a2a"), Orange2 = Hex("d96a10"),
            Blue = Hex("2f8bff"), Blue2 = Hex("1f64c9"), Green = Hex("34d37a"), Green2 = Hex("1fa75c"), Yellow = Hex("ffd23f"), Yellow2 = Hex("e0a91a"),
            Red = Hex("ff5a52"), Red2 = Hex("d23a33"), Ink = Hex("2b2150"), Wood = Hex("a8693a"), Wood2 = Hex("7f4b27"), WoodLight = Hex("c68248"),
            Gray = Hex("9aa3c7"), Gray2 = Hex("7b84a9"), Pink = Hex("ff9cc6"), PinkDark = Hex("ff7fb0"), Dirt = Hex("b9835a"), Grass = Hex("5cc24a"),
            Rail = new Color(60f / 255f, 70f / 255f, 120f / 255f, 0.35f), RailArrow = new Color(60f / 255f, 70f / 255f, 120f / 255f, 0.65f), Cable = Hex("4a4f86"), CableDot = Hex("6a70b8");

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        private class PadView
        {
            public RectTransform root, body; public float squash; public Image pole, poleBase;
            public RectTransform[] springs; public Image[] plates; public float springTop, springRest;
        }
        private class BlockView { public RectTransform root; }
        private class TargetView
        {
            public RectTransform root; public Image face, flash;
            public Image[] cable = new Image[3]; public Image pulse; public float flashT = 1f, pulseT = 1f; public int stateKey = -1;
        }

        private LevelData data;
        private readonly List<PadView> pads = new List<PadView>();
        private readonly List<PadView> panels = new List<PadView>();
        private readonly List<BlockView> barriers = new List<BlockView>();
        private readonly List<TargetView> targets = new List<TargetView>();
        private readonly List<Image> aimDots = new List<Image>();
        private readonly List<Image> trail = new List<Image>();
        private readonly Vector2[] trailPoints = new Vector2[10];
        private int trailCount;
        private Image slingL, slingR;
        private RectTransform ballRoot, mechLayer, cableLayer, obstacleLayer, targetLayer, aimLayer, ballLayer, fxLayer, ghostLayer;
        private RectTransform ghostBall;
        private Image[] ghostImages;

        public RectTransform Course => course;
        public RectTransform MechanismLayer => mechLayer;
        public RectTransform Ghost => ghostBall;
        public Sprite Rounded => rounded;
        public Sprite Circle => circle;
        public Sprite Triangle => triangle;
        public float RoundedBorder => roundedBorder;
        public Sprite TowerBody => towerBody;
        public Sprite TowerTop => towerTop;
        public Sprite Pole => pole;
        public Sprite Basket => basket;
        public Sprite Lever => lever;
        public Sprite Rope => rope;
        public Sprite AnimalSprite(AnimalKind kind)
        {
            int i = (int)kind;
            return animals != null && i >= 0 && i < animals.Length ? animals[i] : null;
        }
        /// <summary>Height / width of a sprite's visible art (1 when missing).</summary>
        public static float Aspect(Sprite s) => s != null && s.rect.width > 0f ? s.rect.height / s.rect.width : 1f;

        #region Primitives (game units, y down)
        public RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private RectTransform Layer(string name, RectTransform parent)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Rounded box with its top-left corner at (x, y).</summary>
        public Image Box(Transform parent, string name, float x, float y, float w, float h, float radius, Color color)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            var img = rt.gameObject.AddComponent<Image>();
            Style(img, radius, color);
            SetBox(img, x, y, w, h);
            return img;
        }

        /// <summary>Rounded box centred on (cx, cy) (so it rotates about its centre).</summary>
        public Image CenterBox(Transform parent, string name, float cx, float cy, float w, float h, float radius, Color color)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            rt.sizeDelta = new Vector2(w, h);
            var img = rt.gameObject.AddComponent<Image>();
            Style(img, radius, color);
            return img;
        }

        private void Style(Image img, float radius, Color color)
        {
            img.raycastTarget = false;
            img.color = color;
            if (radius <= 0.5f || rounded == null) { img.sprite = null; img.type = Image.Type.Simple; return; }
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = Mathf.Max(0.05f, roundedBorder / radius);
        }

        public static void SetBox(Image img, float x, float y, float w, float h)
        {
            var rt = img.rectTransform;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
        }

        public Image Disc(Transform parent, string name, float cx, float cy, float r, Color color)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            rt.sizeDelta = new Vector2(r * 2f, r * 2f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = circle; img.color = color; img.raycastTarget = false;
            return img;
        }

        public static void SetDisc(Image img, float cx, float cy, float r)
        {
            img.rectTransform.anchoredPosition = new Vector2(cx, -cy);
            img.rectTransform.sizeDelta = new Vector2(r * 2f, r * 2f);
        }

        public Image Tri(Transform parent, string name, float cx, float cy, float size, float rotationDeg, Color color)
        {
            Image img = Disc(parent, name, cx, cy, size * 0.5f, color);
            img.sprite = triangle;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotationDeg);
            return img;
        }

        /// <summary>A thick line from a to b (game units).</summary>
        public Image Line(Transform parent, string name, Vector2 a, Vector2 b, float thickness, Color color)
        {
            Image img = CenterBox(parent, name, 0, 0, 1, thickness, thickness * 0.5f, color);
            SetLine(img, a, b, thickness);
            return img;
        }

        public static void SetLine(Image img, Vector2 a, Vector2 b, float thickness)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            var rt = img.rectTransform;
            rt.anchoredPosition = new Vector2((a.x + b.x) * 0.5f, -(a.y + b.y) * 0.5f);
            rt.sizeDelta = new Vector2(len + thickness * 0.5f, thickness);
            rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        /// <summary>A sprite centred on (cx, cy), w x h game units (falls back to a plain box when the sprite is missing).</summary>
        public Image Art(Transform parent, string name, Sprite sprite, float cx, float cy, float w, float h, Color? fallback = null)
        {
            Image img = CenterBox(parent, name, cx, cy, w, h, sprite == null ? Mathf.Min(w, h) * 0.2f : 0f, sprite == null ? fallback ?? Gray : Color.white);
            if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Simple; }
            return img;
        }

        /// <summary>Sliced sprite whose border (in sprite pixels) is drawn borderUnits big.</summary>
        private static void Slice(Image img, float borderPx, float borderUnits)
        {
            if (img.sprite == null) return;
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = Mathf.Max(0.01f, borderPx / Mathf.Max(0.5f, borderUnits));
        }

        /// <summary>Steel beam centred on (cx, cy): length along its axis, the sprite's height drawn as thickness; bolted ends kept.</summary>
        public Image Beam(Transform parent, string name, float cx, float cy, float length, float thickness, bool vertical)
        {
            Image img = Art(parent, name, steelBeam, cx, cy, length, thickness, Gray);
            if (steelBeam != null) Slice(img, steelBeam.rect.height, thickness);
            if (vertical) img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            return img;
        }

        /// <summary>Wooden crate centred on (cx, cy), stretched to w x h with its frame planks kept.</summary>
        public Image Crate(Transform parent, string name, float cx, float cy, float w, float h)
        {
            Image img = Art(parent, name, woodBox, cx, cy, w, h, Wood);
            if (woodBox != null) Slice(img, Mathf.Max(1f, woodBox.border.y), Mathf.Min(w, h) * 0.17f);
            return img;
        }

        /// <summary>A steel beam for long, thin rects (either way round), a crate for chunky ones.</summary>
        private void Obstacle(Transform parent, string name, float cx, float cy, float w, float h)
        {
            float lo = Mathf.Min(w, h), hi = Mathf.Max(w, h);
            if (hi / lo >= 2.2f) Beam(parent, name, cx, cy, hi, lo, h > w);
            else Crate(parent, name, cx, cy, w, h);
        }
        #endregion

        #region Build
        public void Build(LevelData level)
        {
            data = level;
            for (int i = course.childCount - 1; i >= 0; i--) Destroy(course.GetChild(i).gameObject);
            pads.Clear(); panels.Clear(); barriers.Clear(); targets.Clear(); aimDots.Clear(); trail.Clear();
            trailCount = 0;
            bounceMark = null;
            cageCliffX = 0f;
            RectTransform groundLayer = Layer("Ground", course);
            BuildGround(groundLayer, level);

            // Draw order as in the GDD: mechanism, cable, launcher, panels / blocks / pads / barriers, targets, sling, aim, ball, fx.
            mechLayer = Layer("Mechanism", course);
            cableLayer = Layer("Cables", course);
            RectTransform launcherLayer = Layer("Launcher", course);
            obstacleLayer = Layer("Obstacles", course);
            targetLayer = Layer("Targets", course);
            aimLayer = Layer("Aim", course);
            ballLayer = Layer("Ball", course);
            ghostLayer = Layer("Ghost", course);
            fxLayer = Layer("Fx", course);

            BuildLauncher(launcherLayer, level.launcher);
            foreach (PadSpec p in level.panels) panels.Add(BuildPad(p, true));
            foreach (BlockSpec b in level.blocks) BuildBlock(b);
            foreach (PadSpec p in level.pads) pads.Add(BuildPad(p, false));
            foreach (BlockSpec b in level.barriers) barriers.Add(BuildBarrier(b));
            for (int i = 0; i < level.targets.Length; i++) targets.Add(BuildTarget(level.targets[i], i));
            BuildBall(level.launcher);
            for (int i = 0; i < 40; i++)
            {
                Image d = Disc(aimLayer, "Dot", 0, 0, 5f, Hex("0f5fc4"));
                d.gameObject.SetActive(false);
                aimDots.Add(d);
            }
            // Ghost silhouette used by the tutorial hand (created hidden).
            BuildGhost();
        }

        private void BuildLauncher(Transform parent, Vector2 s)
        {
            // A dirt cliff from the left edge of the screen down past the ground, grass on top; the slingshot stands on it.
            Cliff(parent, "LaunchCliff", s.x + 72f, s.y + 40f, false);
            float h = SlingH, w = h / Aspect(slingshot);
            Art(parent, "Slingshot", slingshot, s.x, SlingTop(s) + h * 0.5f, w, h, Wood);
            slingL = Line(parent, "BandL", BandAnchor(s, -1), s, 7, Red2);
            slingR = Line(parent, "BandR", BandAnchor(s, 1), s, 7, Red2);
        }

        // Slingshot sprite: SlingH units tall, its top half of that above the ball; the red tapes sit 18% down, 36.5% of its width off centre.
        private const float SlingH = 130f;
        private static float SlingTop(Vector2 s) => s.y - SlingH * 0.5f;
        private Vector2 BandAnchor(Vector2 s, int side) => new Vector2(s.x + side * 0.365f * SlingH / Aspect(slingshot), SlingTop(s) + SlingH * 0.18f);

        private PadView BuildPad(PadSpec p, bool panel)
        {
            var v = new PadView();
            v.root = NewRect(obstacleLayer, panel ? "Panel" : "Pad");
            v.root.anchorMin = v.root.anchorMax = new Vector2(0f, 1f);
            v.root.pivot = new Vector2(0.5f, 0.5f);
            v.root.sizeDelta = new Vector2(p.w, p.h);
            v.root.localRotation = Quaternion.Euler(0f, 0f, -p.angle * Mathf.Rad2Deg);
            v.body = NewRect(v.root, "Body");
            v.body.anchorMin = v.body.anchorMax = v.body.pivot = new Vector2(0.5f, 0.5f);
            v.body.anchoredPosition = Vector2.zero; v.body.sizeDelta = new Vector2(p.w, p.h);
            if (panel)
            {
                // Slanted panel = a steel beam a little thicker than its collision box.
                Image beam = Beam(v.body, "Beam", 0f, 0f, p.w, p.h * 1.4f, false);
                Center(beam.rectTransform, Vector2.zero);
            }
            else
            {
                // Bounce pad sprite (purple pad / red-blue trampoline): the collision top lies 30% down the sprite, on its face.
                Sprite sp = p.color == PadColor.Purple ? padPurple : padTrampoline;
                float w = p.w * 1.06f, h = w * Aspect(sp);
                Image art = Art(v.body, "Pad", sp, 0f, 0f, w, h, p.color == PadColor.Purple ? Purple : Blue);
                Center(art.rectTransform, new Vector2(0f, p.h * 0.5f - h * 0.2f));
                // springs from the pad's underside down to the ground (not under the rising pads, they have a pole)
                if (!p.lift.enabled && springCoil != null) BuildSprings(v, p, h);
            }
            if (p.move.enabled) BuildRail(p.move, p.x, p.y, p.w, p.h);
            if (p.lift.enabled)
            {
                // lift pole: a dirt pillar standing on a grass cap (same art as the towers)
                v.pole = Box(obstacleLayer, "LiftPole", p.x - 10, p.y + 14, 20, 100, 0, Wood);
                if (towerBody != null) { v.pole.sprite = towerBody; v.pole.color = Color.white; }
                v.poleBase = Box(obstacleLayer, "LiftBase", p.x - 34, BounceSim.GroundY - 4, 68, 68 * Aspect(towerTop), 0, Grass);
                if (towerTop != null) { v.poleBase.sprite = towerTop; v.poleBase.color = Color.white; }
                v.pole.transform.SetAsFirstSibling(); v.poleBase.transform.SetAsFirstSibling();
            }
            return v;
        }

        /// <summary>Re-anchors a child to its parent's centre at the given offset (y up).</summary>
        private static void Center(RectTransform rt, Vector2 offset)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
        }

        private void BuildBlock(BlockSpec b) => Obstacle(obstacleLayer, "Block", b.x, b.y, b.w, b.h);

        private BlockView BuildBarrier(BlockSpec b)
        {
            var v = new BlockView();
            v.root = NewRect(obstacleLayer, "Barrier");
            v.root.anchorMin = v.root.anchorMax = new Vector2(0f, 1f);
            v.root.pivot = new Vector2(0.5f, 0.5f);
            v.root.sizeDelta = new Vector2(b.w, b.h);
            Obstacle(v.root, "Beam", 0f, 0f, b.w, b.h);
            Center((RectTransform)v.root.GetChild(0), Vector2.zero);
            if (b.move.enabled) BuildRail(b.move, b.x, b.y, b.w, b.h);
            return v;
        }

        // Passive guide rail with arrows (movers also tell their direction through the arrows).
        private void BuildRail(MoveSpec mv, float px, float py, float w, float h)
        {
            if (mv.axis == MoveAxis.X)
            {
                float y = py + h / 2f + 16f;
                Box(obstacleLayer, "Rail", mv.a - w / 2f, y, mv.b - mv.a + w, 8, 4, Rail).transform.SetAsFirstSibling();
                Tri(obstacleLayer, "ArrowL", mv.a - w / 2f - 16f, y + 4, 22, 180f, RailArrow).transform.SetAsFirstSibling();
                Tri(obstacleLayer, "ArrowR", mv.b + w / 2f + 16f, y + 4, 22, 0f, RailArrow).transform.SetAsFirstSibling();
            }
            else
            {
                float x = px + w / 2f + 22f;
                Box(obstacleLayer, "Rail", x, mv.a - h / 2f, 8, mv.b - mv.a + h, 4, Rail).transform.SetAsFirstSibling();
                Tri(obstacleLayer, "ArrowUp", x + 4, mv.a - h / 2f - 16f, 22, 90f, RailArrow).transform.SetAsFirstSibling();
                Tri(obstacleLayer, "ArrowDown", x + 4, mv.b + h / 2f + 16f, 22, -90f, RailArrow).transform.SetAsFirstSibling();
            }
        }

        private static readonly Color TgtIdleFace = Hex("ff5a36");

        private TargetView BuildTarget(TargetSpec t, int index)
        {
            var v = new TargetView();
            if (t.move.enabled)
            {
                if (t.move.axis == MoveAxis.Y)
                {
                    float x = t.x + t.r + 16f;
                    Box(obstacleLayer, "Rail", x, t.move.a - t.r, 8, t.move.b - t.move.a + t.r * 2f, 4, Rail).transform.SetAsFirstSibling();
                    Tri(obstacleLayer, "ArrowUp", x + 4, t.move.a - t.r - 16f, 22, 90f, RailArrow).transform.SetAsFirstSibling();
                    Tri(obstacleLayer, "ArrowDown", x + 4, t.move.b + t.r + 16f, 22, -90f, RailArrow).transform.SetAsFirstSibling();
                }
            }
            for (int i = 0; i < 3; i++) v.cable[i] = Line(cableLayer, "Cable" + i, Vector2.zero, Vector2.one, 6, Cable);
            v.pulse = Disc(cableLayer, "Pulse", 0, 0, 9, Green);
            v.pulse.gameObject.SetActive(false);
            v.root = NewRect(targetLayer, "Target" + (index + 1));
            v.root.anchorMin = v.root.anchorMax = new Vector2(0f, 1f);
            v.root.pivot = new Vector2(0.5f, 0.5f);
            v.root.sizeDelta = new Vector2(t.r * 2f + 12f, t.r * 2f + 12f);
            // Red target until it is hit, then the green one (the art is round; its thickness shows at the bottom).
            v.face = ChildDisc(v.root, "Face", t.r + 6f, Vector2.zero, targetRed != null ? Color.white : TgtIdleFace);
            if (targetRed != null) { v.face.sprite = targetRed; v.face.preserveAspect = true; }
            if (t.number > 0)
            {
                Image bubble = ChildDisc(v.root, "NumberBubble", 14f, new Vector2(-t.r + 4f, t.r - 4f), Color.white);
                var tmp = NewRect(bubble.transform, "Number");
                tmp.anchorMin = Vector2.zero; tmp.anchorMax = Vector2.one; tmp.offsetMin = tmp.offsetMax = Vector2.zero;
                var text = tmp.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
                text.text = t.number.ToString(); text.fontSize = 20; text.fontStyle = TMPro.FontStyles.Bold; text.alignment = TMPro.TextAlignmentOptions.Center;
                text.color = Ink; text.raycastTarget = false;
                if (fontAsset != null) text.font = fontAsset;
            }
            v.flash = ChildRing(v.root, "Flash", t.r + 10f);
            v.flash.gameObject.SetActive(false);
            return v;
        }

        [SerializeField] private TMPro.TMP_FontAsset fontAsset;

        private Image ChildDisc(RectTransform parent, string name, float r, Vector2 offset, Color c)
        {
            RectTransform rt = NewRect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset; rt.sizeDelta = new Vector2(r * 2f, r * 2f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = circle; img.color = c; img.raycastTarget = false;
            return img;
        }

        private Image ChildRing(RectTransform parent, string name, float r)
        {
            Image img = ChildDisc(parent, name, r, Vector2.zero, new Color(1, 1, 1, 0.9f));
            return img;
        }

        private void BuildBall(Vector2 s)
        {
            ballRoot = NewRect(ballLayer, "Ball");
            ballRoot.anchorMin = ballRoot.anchorMax = new Vector2(0f, 1f);
            ballRoot.pivot = new Vector2(0.5f, 0.5f);
            ballRoot.sizeDelta = new Vector2(BounceSim.BallRadius * 2f, BounceSim.BallRadius * 2f);
            ballRoot.anchoredPosition = new Vector2(s.x, -s.y);
            Image body = ChildDisc(ballRoot, "Body", BounceSim.BallRadius, Vector2.zero, ballSprite != null ? Color.white : Red);
            if (ballSprite != null) body.sprite = ballSprite;
            for (int i = 0; i < trailPoints.Length; i++)
            {
                Image t = Disc(ballLayer, "Trail", 0, 0, BounceSim.BallRadius * 0.6f, Red);
                if (ballSprite != null) t.sprite = ballSprite;
                t.transform.SetAsFirstSibling();
                t.gameObject.SetActive(false);
                trail.Add(t);
            }
        }

        private void BuildGhost()
        {
            ghostBall = NewRect(ghostLayer, "GhostBall");
            ghostBall.anchorMin = ghostBall.anchorMax = new Vector2(0f, 1f);
            ghostBall.pivot = new Vector2(0.5f, 0.5f);
            ghostBall.sizeDelta = new Vector2(BounceSim.BallRadius * 2f, BounceSim.BallRadius * 2f);
            var img = ghostBall.gameObject.AddComponent<Image>();
            // faint copy of the ball for the tutorial hand
            img.sprite = ballSprite != null ? ballSprite : circle; img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0.4f);
            ghostBall.gameObject.SetActive(false);
        }
        #endregion

        #region Ground, cliffs, springs, bounce mark
        private float cageCliffX;   // the cage cliff's face (the target cables plug into it); 0 = none
        private const float CliffBottom = 1400f, CapH = 34f, SpringW = 28f, SpringSink = 12f;

        /// <summary>
        /// A dirt cliff that runs from its open edge (edgeX) off the screen sideways and down past the ground, with the grass
        /// lip on top (capTop = the lip's top). extendsRight = the cliff runs to the right screen edge (the cage side).
        /// </summary>
        public void Cliff(Transform parent, string name, float edgeX, float capTop, bool extendsRight)
        {
            const float Far = 1400f;   // off-screen on every aspect
            float open = extendsRight ? -1f : 1f, endW = grassCapEnd != null ? CapH * grassCapEnd.rect.width / grassCapEnd.rect.height : 40f;
            float tileW = grassCap != null ? CapH * grassCap.rect.width / grassCap.rect.height : 120f, period = tileW / 4f;
            float dirtTop = capTop + CapH * 0.45f, dirtEdge = edgeX - open * endW * 0.35f;
            RectTransform root = NewRect(parent, name);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            if (extendsRight) cageCliffX = dirtEdge;

            float dx0 = extendsRight ? dirtEdge : -Far, dx1 = extendsRight ? 1280f + Far : dirtEdge;
            Image dirt = Box(root, "Dirt", dx0, dirtTop, dx1 - dx0, CliffBottom - dirtTop, 0f, Wood);
            if (cliffDirt != null) Tile(dirt, cliffDirt, 150f);
            // a soft shaded rim on the open side
            Image rim = Box(root, "Rim", extendsRight ? dirtEdge : dirtEdge - 9f, dirtTop, 9f, CliffBottom - dirtTop, 0f, new Color(0.35f, 0.17f, 0.08f, 0.35f));

            // grass lip: tiled body (its tiling starts at the joint, so the scallops meet the rounded end) + the end piece
            float joint = edgeX - open * endW;
            float bx0, bx1;
            if (extendsRight) { bx0 = joint; bx1 = 1280f + Far; }
            else { bx1 = joint; bx0 = joint - Mathf.Ceil((joint + Far) / period) * period; }
            Image cap = Box(root, "GrassLip", bx0, capTop, bx1 - bx0, CapH, 0f, Grass);
            if (grassCap != null) Tile(cap, grassCap, CapH, true);
            Image end = Box(root, "GrassLipEnd", extendsRight ? edgeX : joint, capTop, endW, CapH, 0f, Grass);
            if (grassCapEnd != null) { end.sprite = grassCapEnd; end.color = Color.white; }
            if (extendsRight)
            {
                end.rectTransform.pivot = new Vector2(0f, 1f);
                end.rectTransform.localScale = new Vector3(-1f, 1f, 1f);   // mirrored: the rounded end faces left
                end.rectTransform.anchoredPosition = new Vector2(joint, -capTop);
            }
        }

        /// <summary>Tiles a sprite over an image; one tile is tileUnits tall (height = true) or wide.</summary>
        private static void Tile(Image img, Sprite s, float tileUnits, bool byHeight = false)
        {
            img.sprite = s; img.color = Color.white; img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = (byHeight ? s.rect.height : s.rect.width) / tileUnits;
        }

        // Tufts, flowers and pebbles scattered on the field (fixed per level, never on a cliff).
        private void BuildGround(Transform parent, LevelData level)
        {
            if (decorations == null || decorations.Length == 0) return;
            var rnd = new System.Random(1234 + Mathf.RoundToInt(level.launcher.y) + level.pads.Length * 31 + level.targets.Length * 7 + (int)level.escape * 13 + Mathf.RoundToInt(level.cableToX));
            float left = level.launcher.x + 110f, right = level.escape == EscapeKind.Cage ? level.cableToX - 110f : 1340f;
            for (int i = 0; i < 16; i++)
            {
                Sprite sp = decorations[rnd.Next(decorations.Length)];
                if (sp == null) continue;
                float x = Mathf.Lerp(left, right, (i + (float)rnd.NextDouble() * 0.8f) / 16f);
                float y = 618f + (float)rnd.NextDouble() * 96f;          // bottom of the sprite (farther = higher and smaller)
                float h = Mathf.Lerp(28f, 46f, (y - 618f) / 96f) * (sp.name.Contains("pebble") ? 0.6f : 1f);
                float w = h * sp.rect.width / sp.rect.height;
                Image img = Box(parent, "Deco", x - w * 0.5f, y - h, w, h, 0f, Color.white);
                img.sprite = sp;
                if (rnd.Next(2) == 0) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            }
        }

        // Two coil springs hold each pad up from the ground; they squash with the pad when the ball lands.
        private void BuildSprings(PadView v, PadSpec p, float artH)
        {
            float under = p.y - (p.h * 0.5f - artH * 0.2f) + artH * 0.32f;   // y (down) of the pad art's underside, at rest
            v.springTop = under - p.y;
            v.springRest = Mathf.Max(10f, BounceSim.GroundY + 4f - under);
            v.springs = new RectTransform[2];
            v.plates = new Image[2];
            int at = v.root.GetSiblingIndex();
            for (int i = 0; i < 2; i++)
            {
                Image coil = Box(obstacleLayer, "Spring", 0f, 0f, SpringW, v.springRest, 0f, Gray);
                Tile(coil, springCoil, SpringW);
                coil.rectTransform.pivot = new Vector2(0.5f, 0f);     // squashes towards the ground
                coil.transform.SetSiblingIndex(at);
                v.springs[i] = coil.rectTransform;
                v.plates[i] = Box(obstacleLayer, "SpringBase", 0f, 0f, SpringW + 16f, 9f, 4f, Gray2);
                v.plates[i].transform.SetSiblingIndex(at + 1);
            }
        }

        private void UpdateSprings(PadView v, PadSpec s, Vector2 p, float sink)
        {
            float top = p.y + v.springTop + sink, ground = BounceSim.GroundY + 4f, len = Mathf.Max(4f, ground - top);
            for (int i = 0; i < 2; i++)
            {
                float x = p.x + (i == 0 ? -1f : 1f) * s.w * 0.27f;
                RectTransform rt = v.springs[i];
                rt.anchoredPosition = new Vector2(x, -ground);
                rt.sizeDelta = new Vector2(SpringW, v.springRest);
                rt.localScale = new Vector3(1f, len / v.springRest, 1f);   // the coils bunch up as it compresses
                SetBox(v.plates[i], x - (SpringW + 16f) * 0.5f, ground - 6f, SpringW + 16f, 9f);
            }
        }

        private RectTransform bounceMark;

        /// <summary>Level 1: marks the spot on a pad where the winning shot bounces (stays until the level is won).</summary>
        public void ShowBounceMark(int padIndex, float offsetX)
        {
            HideBounceMark();
            if (padIndex < 0 || padIndex >= pads.Count) return;
            PadView v = pads[padIndex];
            PadSpec s = data.pads[padIndex];
            bounceMark = NewRect(v.body, "BounceMark");
            bounceMark.anchorMin = bounceMark.anchorMax = new Vector2(0.5f, 0.5f);
            bounceMark.pivot = new Vector2(0.5f, 0.5f);
            bounceMark.anchoredPosition = new Vector2(offsetX, s.h * 0.5f + 2f);
            bounceMark.sizeDelta = Vector2.zero;
            // glowing ring lying on the pad's face
            Image glow = ChildDisc(bounceMark, "Glow", 1f, Vector2.zero, new Color(1f, 0.95f, 0.4f, 0.55f));
            glow.rectTransform.sizeDelta = new Vector2(80f, 26f);
            Image ring = ChildDisc(bounceMark, "Spot", 1f, Vector2.zero, new Color(1f, 1f, 1f, 0.95f));
            ring.rectTransform.sizeDelta = new Vector2(34f, 11f);
            glow.rectTransform.DOScale(new Vector3(1.35f, 1.35f, 1f), 0.6f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
            // a bobbing arrow above it pointing down at the spot
            Image arrow = ChildDisc(bounceMark, "Arrow", 20f, new Vector2(0f, 52f), Orange);
            arrow.sprite = triangle;
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            arrow.rectTransform.DOAnchorPosY(34f, 0.45f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
        }

        public void HideBounceMark()
        {
            if (bounceMark == null) return;
            foreach (Transform t in bounceMark.GetComponentsInChildren<Transform>(true)) t.DOKill();
            Destroy(bounceMark.gameObject);
            bounceMark = null;
        }
        #endregion

        #region Frame update
        /// <summary>Positions every moving element for course time t. lift = pad-lift progress 0..1.</summary>
        public void Refresh(float t, float lift, float dt, ICollection<string> done)
        {
            if (data == null) return;
            for (int i = 0; i < pads.Count; i++) UpdatePad(pads[i], data.pads[i], t, lift, dt);
            for (int i = 0; i < panels.Count; i++) UpdatePad(panels[i], data.panels[i], t, 0f, dt);
            for (int i = 0; i < barriers.Count; i++)
            {
                Vector2 p = BounceSim.BlockPosition(data.barriers[i], t);
                barriers[i].root.anchoredPosition = new Vector2(p.x, -p.y);
            }
            for (int i = 0; i < targets.Count; i++) UpdateTarget(targets[i], data.targets[i], t, done, dt);
        }

        private void UpdatePad(PadView v, PadSpec s, float t, float lift, float dt)
        {
            Vector2 p = BounceSim.PadPosition(s, t, lift);
            v.root.anchoredPosition = new Vector2(p.x, -p.y);
            if (v.squash > 0f) v.squash = Mathf.Max(0f, v.squash - dt * 4f);
            float sink = v.squash * SpringSink;
            v.body.localScale = new Vector3(1f + v.squash * 0.06f, 1f - v.squash * 0.12f, 1f);
            v.body.anchoredPosition = new Vector2(0f, -sink);
            if (v.springs != null) UpdateSprings(v, s, p, sink);
            if (v.pole != null)
            {
                SetBox(v.pole, p.x - 8, p.y + 14, 16, Mathf.Max(0f, BounceSim.GroundY + 8f - p.y - 14f));
            }
        }

        private void UpdateTarget(TargetView v, TargetSpec s, float t, ICollection<string> done, float dt)
        {
            Vector2 p = BounceSim.TargetPosition(s, t);
            v.root.anchoredPosition = new Vector2(p.x, -p.y);
            bool isDone = done.Contains(s.id);
            bool locked = !string.IsNullOrEmpty(s.needs) && !done.Contains(s.needs);
            int key = (isDone ? 1 : 0) | (locked ? 2 : 0);
            if (key != v.stateKey)
            {
                v.stateKey = key;
                // not hit yet = red target (faded while still locked), hit = green target
                if (targetRed != null && targetGreen != null)
                {
                    v.face.sprite = isDone ? targetGreen : targetRed;
                    v.face.color = new Color(1f, 1f, 1f, locked ? 0.5f : 1f);
                }
                else v.face.color = isDone ? Green : (locked ? Hex("f2a98a") : TgtIdleFace);
            }
            // cable: target -> down -> along the ground -> up to the mechanism
            float endX = data.cableToX, gy = BounceSim.GroundY + 22f;
            Vector2 a = new Vector2(p.x, p.y + s.r + 6f), b = new Vector2(p.x, gy), c = new Vector2(endX, gy), d = new Vector2(endX, BounceSim.GroundY - 4f);
            if (cageCliffX > 0f) { c = new Vector2(cageCliffX - 14f, gy); d = new Vector2(cageCliffX + 4f, gy); }   // into the cliff face
            Color cc = isDone ? Green2 : Cable;
            SetLine(v.cable[0], a, b, 6); SetLine(v.cable[1], b, c, 6); SetLine(v.cable[2], c, d, 6);
            foreach (Image im in v.cable) im.color = cc;
            if (v.flashT < 1f)
            {
                v.flashT = Mathf.Min(1f, v.flashT + dt * 1.6f);
                float k = 1f - v.flashT;
                v.flash.gameObject.SetActive(k > 0f);
                v.flash.rectTransform.sizeDelta = Vector2.one * (2f * (s.r + 10f + (1f - k) * 40f));
                v.flash.color = new Color(1, 1, 1, k);
            }
            else v.flash.gameObject.SetActive(false);
            if (v.pulseT < 1f)
            {
                v.pulseT = Mathf.Min(1f, v.pulseT + dt);
                float la = (a - b).magnitude, lb = (b - c).magnitude, lc = (c - d).magnitude, tot = la + lb + lc, dist = v.pulseT * tot;
                Vector2 q = dist <= la ? Vector2.Lerp(a, b, dist / la) : dist <= la + lb ? Vector2.Lerp(b, c, (dist - la) / lb) : Vector2.Lerp(c, d, (dist - la - lb) / lc);
                v.pulse.gameObject.SetActive(v.pulseT < 1f);
                v.pulse.rectTransform.anchoredPosition = new Vector2(q.x, -q.y);
            }
            else v.pulse.gameObject.SetActive(false);
        }
        #endregion

        #region Events
        public void PadSquash(int index) { if (index >= 0 && index < pads.Count) pads[index].squash = 1f; }

        public void TargetHit(int index)
        {
            if (index < 0 || index >= targets.Count) return;
            targets[index].flashT = 0f; targets[index].pulseT = 0f;
            targets[index].root.DOKill(true);
            targets[index].root.DOPunchScale(Vector3.one * 0.18f, 0.4f, 6, 0.6f);
        }

        public Vector2 TargetCenter(int index, float t) => BounceSim.TargetPosition(data.targets[index], t);

        public void BallPop()
        {
            ballRoot.DOKill(true);
            ballRoot.DOPunchScale(Vector3.one * 0.35f, 0.25f, 5, 0.7f);
        }

        public void Burst(Vector2 at, int count)
        {
            Color[] cols = { Yellow, Green, PinkDark, Blue, Color.white, Orange };
            for (int i = 0; i < count; i++)
            {
                Image s = Disc(fxLayer, "Spark", at.x, at.y, Random.Range(4f, 8f), cols[i % cols.Length]);
                float a = Random.value * Mathf.PI * 2f, dist = Random.Range(40f, 120f);
                Vector2 to = new Vector2(at.x + Mathf.Cos(a) * dist, -(at.y + Mathf.Sin(a) * dist - 40f));
                RectTransform rt = s.rectTransform;
                rt.DOAnchorPos(to, 0.8f).SetEase(Ease.OutCubic);
                s.DOFade(0f, 0.4f).SetDelay(0.4f).OnComplete(() => { if (s != null) Destroy(s.gameObject); });
            }
        }

        // Ball.
        public void SetBall(Vector2 p)
        {
            if (ballRoot != null) ballRoot.anchoredPosition = new Vector2(p.x, -p.y);
        }
        public void SetBallVisible(bool visible)
        {
            if (ballRoot == null) return;
            if (visible) { ballRoot.DOKill(); ballRoot.localScale = Vector3.one; }
            ballRoot.gameObject.SetActive(visible);
            if (!visible) ClearTrail();
        }
        /// <summary>Quick shrink-out used after a missed shot and when the target is hit.</summary>
        public void BallVanish(float duration, System.Action done)
        {
            ClearTrail();
            ballRoot.DOKill();
            ballRoot.DOScale(0f, duration).SetEase(Ease.InBack).OnComplete(() => { ballRoot.gameObject.SetActive(false); ballRoot.localScale = Vector3.one; done?.Invoke(); });
        }
        public void BallAppear(Vector2 at)
        {
            ballRoot.DOKill();
            ballRoot.gameObject.SetActive(true);
            ballRoot.anchoredPosition = new Vector2(at.x, -at.y);
            ballRoot.localScale = Vector3.zero;
            ballRoot.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
        }

        public void SetSling(Vector2 ballPos, bool pulled)
        {
            if (slingL == null) return;
            Vector2 s = data.launcher;
            Vector2 la = BandAnchor(s, -1), ra = BandAnchor(s, 1);
            if (pulled) { SetLine(slingL, la, ballPos + new Vector2(-6, 2), 7); SetLine(slingR, ra, ballPos + new Vector2(6, 2), 7); }
            else { Vector2 m = new Vector2(s.x, s.y - 4); SetLine(slingL, la, m, 7); SetLine(slingR, ra, m, 7); }
        }

        public void PushTrail(Vector2 p)
        {
            for (int i = Mathf.Min(trailCount, trailPoints.Length - 1); i > 0; i--) trailPoints[i] = trailPoints[i - 1];
            trailPoints[0] = p;
            trailCount = Mathf.Min(trailCount + 1, trailPoints.Length);
            for (int i = 0; i < trail.Count; i++)
            {
                bool on = i < trailCount - 1;
                trail[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector2 q = trailPoints[i + 1];
                trail[i].rectTransform.anchoredPosition = new Vector2(q.x, -q.y);
                float k = 1f - (float)i / trail.Count;
                trail[i].color = ballSprite != null ? new Color(1f, 1f, 1f, k * 0.35f) : new Color(Red.r, Red.g, Red.b, k * 0.35f);
            }
        }
        public void ClearTrail()
        {
            trailCount = 0;
            foreach (Image t in trail) t.gameObject.SetActive(false);
        }

        // Aim preview / demo dots.
        public void SetAim(Vector2[] points, int count)
        {
            for (int i = 0; i < aimDots.Count; i++)
            {
                bool on = i < count;
                aimDots[i].gameObject.SetActive(on);
                if (!on) continue;
                aimDots[i].rectTransform.anchoredPosition = new Vector2(points[i].x, -points[i].y);
                Color c = aimDots[i].color; c.a = Mathf.Max(0.25f, 1f - i * 0.06f); aimDots[i].color = c;
            }
        }

        public void ShowGhost(bool show) { if (ghostBall != null) ghostBall.gameObject.SetActive(show); }
        public void SetGhost(Vector2 p, float alpha)
        {
            if (ghostBall == null) return;
            ghostBall.anchoredPosition = new Vector2(p.x, -p.y);
            var img = ghostBall.GetComponent<Image>();
            Color c = img.color; c.a = alpha; img.color = c;
        }
        #endregion

        /// <summary>Screen point -> game units (1280 x 720, y down) of the play area.</summary>
        /// <summary>The part of the course (game units, y down) that is actually visible on this screen, incl. the side/bottom margins.</summary>
        public Rect VisibleCourseRect()
        {
            Canvas canvas = playArea.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            ScreenToCourse(Vector2.zero, cam, out Vector2 bl);
            ScreenToCourse(new Vector2(Screen.width, Screen.height), cam, out Vector2 tr);
            return Rect.MinMaxRect(Mathf.Min(bl.x, tr.x), Mathf.Min(bl.y, tr.y), Mathf.Max(bl.x, tr.x), Mathf.Max(bl.y, tr.y));
        }

        public bool ScreenToCourse(Vector2 screen, Camera cam, out Vector2 game)
        {
            game = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(playArea, screen, cam, out Vector2 local)) return false;
            Rect r = playArea.rect;
            game = new Vector2(local.x - r.xMin, r.yMax - local.y);
            return true;
        }

        public Vector3 CourseToWorld(Vector2 game)
        {
            Rect r = playArea.rect;
            return playArea.TransformPoint(new Vector3(r.xMin + game.x, r.yMax - game.y, 0f));
        }
    }
}
