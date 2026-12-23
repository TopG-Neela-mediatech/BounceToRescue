using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// The rescue on the right of the course, all from the BounceGameAssets art. Two ways the baby animal is stuck
    /// (LevelData.escape):
    ///  - Cage: a steel-beam cage on top of a tower (dirt pillar + grass cap); the cage lifts away.
    ///  - Basket: the animal sits in a basket hanging from the blue crane (Pole) by a rope (the user's reference Reff.png);
    ///    the lever at the crane's foot turns, the basket is lowered to the grass and the animal hops out.
    /// Driven by one number, u = 0 (stuck: the animal wriggles) .. 1 (rescued: it hops for joy). The mission controller
    /// calls Apply every frame, so the animation is always in step with the simulation clock.
    /// </summary>
    public class MechanismView : MonoBehaviour
    {
        [SerializeField] private CourseView course;
        [Header("Cage (the user's art): barred dome lid + tray base, standing on the X-braced scaffolding tower")]
        [SerializeField] private Sprite cageTop;
        [SerializeField] private Sprite cageBottom;
        [SerializeField] private Sprite scaffold;
        [SerializeField] private float cageTrayWidth = 236f;
        [Tooltip("Scaffolding tower centre in course units (x right, y down; the scene object shows it as x, -y), same on every cage level.")]
        [SerializeField] private Vector2 towerCenter = new Vector2(1225f, 650f);
        [SerializeField] private Vector2 towerSize = new Vector2(250f, 450f);
        [Header("Win: the freed animal jumps and grows where it stands (in front of everything)")]
        [SerializeField] private float popSeconds = 0.8f;
        [Tooltip("How much bigger the freed animal gets.")]
        [SerializeField] private float popScale = 1.7f;
        [Tooltip("Small happy hops after the big jump, game units.")]
        [SerializeField] private float hopHeight = 22f;

        private readonly List<Image> freed = new List<Image>();
        private readonly Dictionary<Image, Vector2> restCentre = new Dictionary<Image, Vector2>();   // where each freed animal stands (game units, centre)
        private bool popped;

        private Action<float, float> apply;       // (u, time)
        private RectTransform root;

        private static float Seg(float p, float a, float b) => BounceSim.Ease((p - a) / (b - a));
        private const float G = BounceSim.GroundY;

        private const float ArtScale = 1.15f;

        private Action<SoundManager.SfxType> sound;

        /// <summary>Course point (game units) of the stuck animal, for the level intro's zoom.</summary>
        public Vector2 AnimalFocus { get; private set; }

        public void Build(LevelData level, Action<SoundManager.SfxType> sound)
        {
            root = course.MechanismLayer;
            this.sound = sound;
            freed.Clear();
            restCentre.Clear();
            popped = false;
            // Always exactly ONE animal stuck per level (design rule): only the first listed animal is used.
            AnimalKind[] who = { level.animals != null && level.animals.Length > 0 ? level.animals[0] : AnimalKind.Bear };
            if (level.escape == EscapeKind.Basket) BuildBasket(level.cableToX > 0f ? level.cableToX : DefaultLeverX, who);
            else BuildCage(level.cableToX > 0f ? level.cableToX : 1185f, who);
            Apply(0f, 0f);
        }

        public void Apply(float u, float time) => apply?.Invoke(Mathf.Min(1f, u), time);

        private static float Aspect(Sprite sp, float fallback) => sp != null ? sp.rect.width / sp.rect.height : fallback;

        /// <summary>The full-body animal (the user's art), as big as fits in maxW x maxH keeping its shape. Returns its size.</summary>
        private Image Animal(Transform parent, AnimalKind kind, float cx, float cy, float maxW, float maxH, out Vector2 size)
        {
            Sprite sp = course.AnimalSprite(kind);
            float a = Aspect(sp, 1f), h = Mathf.Min(maxH, maxW / a);
            size = new Vector2(h * a, h);
            return course.Art(parent, "Animal_" + kind, sp, cx, cy, size.x, size.y, CourseView.Orange);
        }

        private void BuildCage(float x0, AnimalKind[] who)
        {
            int n = who.Length;
            // The scaffolding tower at the user's set place and size (every cage level); the cage sits centred on its top plank.
            x0 = towerCenter.x;
            float plankY = towerCenter.y - towerSize.y * 0.5f;
            course.GroundShadow(root, towerCenter.x, towerSize.x * 1.3f);   // soft shadow where the tower's legs meet the grass
            course.Art(root, "CageTower", scaffold, towerCenter.x, towerCenter.y, towerSize.x, towerSize.y, CourseView.Orange);

            // The cage: the blue tray sits on the plank (it stays), the barred dome stands in it (the lid that lifts away).
            float trayW = cageTrayWidth, trayH = trayW / Aspect(cageBottom, 3.5f);
            float trayBottom = plankY + 5f, topW = trayW * 0.9f, topH = topW / Aspect(cageTop, 0.88f);
            float topBottom = trayBottom - trayH * 0.55f;                  // the bars end inside the tray
            course.Art(root, "CageBase", cageBottom, x0, trayBottom - trayH * 0.5f, trayW, trayH, CourseView.Gray);

            // The whole animal, a little dimmed while it is stuck, standing in the tray inside the bars (under the dome's rim).
            float feetY = trayBottom - trayH * 0.64f, faceY = 0f;   // feet on the tray's inner floor, behind its front rim and the bars
            var animals = new Image[n];
            var baseX = new float[n];
            for (int i = 0; i < n; i++)
            {
                baseX[i] = x0 + (i - (n - 1) * 0.5f) * (topW / n);
                animals[i] = Animal(root, who[i], baseX[i], 0f, topW * 0.7f / n, topH * 0.6f, out Vector2 sz);
                faceY = feetY - sz.y * 0.5f;                               // centre of the body, feet on the tray
                freed.Add(animals[i]);
            }
            AnimalFocus = new Vector2(x0, faceY);

            RectTransform lid = course.NewRect(root, "CageLid");
            lid.anchorMin = Vector2.zero; lid.anchorMax = Vector2.one; lid.offsetMin = lid.offsetMax = Vector2.zero;
            var lidAlpha = lid.gameObject.AddComponent<CanvasGroup>();
            lidAlpha.blocksRaycasts = false; lidAlpha.interactable = false;
            course.Art(lid, "CageTop", cageTop, x0, topBottom - topH * 0.5f, topW, topH, CourseView.Gray);

            apply = (u, t) =>
            {
                float open = Seg(u, 0f, 1f);
                lid.anchoredPosition = new Vector2(0f, open * 260f);
                lidAlpha.alpha = 1f - Seg(u, 0.45f, 1f);   // gone exactly as the win pop starts
                for (int i = 0; i < n && !popped; i++)
                {
                    float ph = t + i * 0.9f, y = faceY, rot = 0f, scale = 1f, shade;
                    if (u <= 0f)
                    {
                        // stuck: every couple of seconds a worried wriggle against the bars, otherwise a small sad sway
                        float k = Mathf.Repeat(ph, 2.4f);
                        rot = k < 0.7f ? Mathf.Sin(k * 40f) * 8f * (1f - k / 0.7f) : Mathf.Sin(ph * 1.6f) * 2f;
                        y += Mathf.Sin(ph * 2.2f) * 2f;
                        shade = 0.8f;
                    }
                    else
                    {
                        // the lid lifts away; the animal stays put (brightening) until the win pop grows it right there
                        restCentre[animals[i]] = new Vector2(baseX[i], faceY);
                        shade = Mathf.Lerp(0.8f, 1f, open);
                    }
                    RectTransform rt = animals[i].rectTransform;
                    rt.anchoredPosition = new Vector2(baseX[i], -y);
                    rt.localRotation = Quaternion.Euler(0f, 0f, rot);
                    rt.localScale = new Vector3(scale, scale, 1f);
                    animals[i].color = new Color(shade, shade, shade, 1f);
                }
            };
        }

        #region Basket crane
        /// <summary>Default course x of the crane's lever (the target cables end at its foot).</summary>
        public const float DefaultLeverX = 1218f;
        // Crane size, and points measured on Pole.png (751 x 1133), as fractions of its width / height.
        private const float PoleH = 400f * ArtScale;
        private static readonly Vector2 LeftPulley = new Vector2(82f / 751f, 112f / 1133f), RightPulley = new Vector2(0.75f, 125f / 1133f),
            LeverFoot = new Vector2(0.786f, 0.893f);
        private const float RopeW = 8f, BasketW = 140f * ArtScale, LeverH = 58f * ArtScale, LeverTilt = -58f;

        /// <summary>A rope (the tiled Rope sprite) from a to b, game units.</summary>
        private void SetRope(Image img, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            RectTransform rt = img.rectTransform;
            rt.anchoredPosition = new Vector2((a.x + b.x) * 0.5f, -(a.y + b.y) * 0.5f);
            rt.sizeDelta = new Vector2(RopeW, d.magnitude);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg - 90f);
        }

        private Image NewRope(string name)
        {
            Image img = course.Art(root, name, course.Rope, 0f, 0f, RopeW, 10f, CourseView.Hex("e8c27a"));
            if (course.Rope != null) { img.type = Image.Type.Tiled; img.pixelsPerUnitMultiplier = course.Rope.rect.width / RopeW; }
            return img;
        }

        private void BuildBasket(float leverX, AnimalKind[] who)
        {
            int n = who.Length;
            float poleW = PoleH / CourseView.Aspect(course.Pole), top = G + 12f - PoleH, left = leverX - LeverFoot.x * poleW;
            Vector2 At(Vector2 f) => new Vector2(left + f.x * poleW, top + f.y * PoleH);
            Vector2 pulleyL = At(LeftPulley), pulleyR = At(RightPulley), foot = At(LeverFoot);
            course.GroundShadow(root, foot.x - poleW * 0.03f, poleW * 0.62f);   // soft shadow under the crane's base

            // ropes first (the crane's pulleys cover their ends): over the arm, down to the basket, down to the lever
            Image ropeTop = NewRope("RopeOverArm"), ropeBasket = NewRope("RopeToBasket"), ropeLever = NewRope("RopeToLever");
            SetRope(ropeTop, pulleyL + new Vector2(0f, -PoleH * 0.04f), pulleyR + new Vector2(0f, -PoleH * 0.045f));
            course.Art(root, "Crane", course.Pole, left + poleW * 0.5f, top + PoleH * 0.5f, poleW, PoleH, CourseView.Blue);

            // lever: turns about its bottom knob, which sits in the yellow socket at the crane's foot
            Image leverImg = course.Art(root, "Lever", course.Lever, foot.x, foot.y, LeverH / CourseView.Aspect(course.Lever), LeverH, CourseView.Red);
            RectTransform leverRt = leverImg.rectTransform;
            leverRt.pivot = new Vector2(0.5f, 0.12f);
            leverRt.anchoredPosition = new Vector2(foot.x, -foot.y);

            // basket rig: a point at the rope's knot; the basket and the animal hang from it (so they sway together)
            float basketH = BasketW * CourseView.Aspect(course.Basket), hangY = pulleyL.y + PoleH * 0.11f, downY = G - 4f - basketH;
            RectTransform rig = course.NewRect(root, "BasketRig");
            rig.anchorMin = rig.anchorMax = new Vector2(0f, 1f);
            rig.pivot = new Vector2(0.5f, 0.5f);
            rig.sizeDelta = Vector2.zero;
            var animals = new Image[n];
            var baseX = new float[n];
            var halfH = new float[n];
            // the whole animal stands in the basket: its legs are hidden by the wicker, head and shoulders peek over the rim
            float feetY = basketH * 0.72f, faceY = 0f;
            for (int i = 0; i < n; i++)
            {
                animals[i] = Animal(rig, who[i], 0f, 0f, BasketW * 0.8f / n, basketH * 0.78f, out Vector2 sz);
                baseX[i] = (i - (n - 1) * 0.5f) * sz.x * 0.7f;
                halfH[i] = sz.y * 0.5f;
                faceY = feetY - halfH[i];
                freed.Add(animals[i]);
            }
            AnimalFocus = new Vector2(pulleyL.x, hangY + basketH * 0.5f);
            course.Art(rig, "Basket", course.Basket, 0f, basketH * 0.5f, BasketW, basketH, CourseView.Wood);

            bool leverSounded = false;
            apply = (u, t) =>
            {
                float pull = Seg(u, 0f, 0.18f), lower = Seg(u, 0.14f, 1f);
                if (u > 0f && !leverSounded) { leverSounded = true; sound?.Invoke(SoundManager.SfxType.LeverPull); }
                if (u <= 0f) leverSounded = false;

                // lever: a little nervous jiggle while waiting, then it is thrown over
                leverRt.localRotation = Quaternion.Euler(0f, 0f, u <= 0f ? Mathf.Sin(t * 3f) * 3f : LeverTilt * pull);
                Vector2 leverTop = foot + (Vector2)(Quaternion.Euler(0f, 0f, -leverRt.localEulerAngles.z) * new Vector2(0f, -LeverH * 0.70f));
                SetRope(ropeLever, pulleyR, leverTop);

                // basket: sways while stuck, is lowered (with a small swing that settles), lands on the grass
                float knotY = Mathf.Lerp(hangY, downY, lower);
                float sway = u <= 0f ? Mathf.Sin(t * 1.7f) * 4f : Mathf.Sin(lower * Mathf.PI * 3f) * 6f * (1f - lower);
                rig.anchoredPosition = new Vector2(pulleyL.x, -knotY);
                rig.localRotation = Quaternion.Euler(0f, 0f, sway);
                SetRope(ropeBasket, pulleyL, new Vector2(pulleyL.x, knotY + 2f));

                for (int i = 0; i < n && !popped; i++)
                {
                    float ph = t + i * 0.9f, rot = 0f, scale = 1f, shade;
                    RectTransform rt = animals[i].rectTransform;
                    if (u < 1f)
                    {
                        // stuck in the basket: every couple of seconds a worried wriggle, otherwise peeking over the rim
                        float k = Mathf.Repeat(ph, 2.4f), y = faceY + Mathf.Sin(ph * 2.2f) * 2f;
                        rot = k < 0.7f ? Mathf.Sin(k * 40f) * 8f * (1f - k / 0.7f) : Mathf.Sin(ph * 1.6f) * 2f;
                        shade = Mathf.Lerp(0.85f, 1f, lower);
                        if (rt.parent != rig) rt.SetParent(rig, false);
                        rt.SetSiblingIndex(i);
                        rt.anchoredPosition = new Vector2(baseX[i], -y);
                    }
                    else
                    {
                        // landed: the win pop grows the animal from here, stepping it onto the grass in front of the basket
                        restCentre[animals[i]] = new Vector2(pulleyL.x + baseX[i], G - 2f - halfH[i]);
                        shade = 1f;
                    }
                    rt.localRotation = Quaternion.Euler(0f, 0f, rot);
                    rt.localScale = new Vector3(scale, scale, 1f);
                    animals[i].color = new Color(shade, shade, shade, 1f);
                }
            };
        }
        #endregion

        #region Win pop
        /// <summary>
        /// The win: the freed animal, standing where it landed (on the cage tray / on the grass), jumps and grows (OutBack),
        /// then keeps hopping happily until the win panel. It is drawn in front of everything; targets and obstacles it
        /// would cover fade away. Kept inside the visible screen. Returns the pop time.
        /// </summary>
        public float PopWinner()
        {
            if (popped || freed.Count == 0) return 0f;
            popped = true;
            RectTransform layer = course.NewRect(course.Course, "WinPop");     // last child of the course: drawn over everything
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one; layer.offsetMin = layer.offsetMax = Vector2.zero;
            Rect view = course.VisibleCourseRect();
            var covered = new List<Rect>();

            foreach (Image img in freed)
            {
                RectTransform rt = img.rectTransform;
                rt.DOKill();
                Rect now = CourseRect(rt);                                  // where it is this moment (game units)
                rt.SetParent(layer, true);
                rt.localRotation = Quaternion.identity;
                rt.localScale = Vector3.one;
                img.color = Color.white;
                Vector2 size = rt.sizeDelta;
                Vector2 c = restCentre.TryGetValue(img, out Vector2 rc) ? rc : new Vector2(rt.anchoredPosition.x, -rt.anchoredPosition.y);
                float feet = c.y + size.y * 0.5f;

                // grow about the feet; never past the top or the sides of the screen
                float s = Mathf.Min(popScale, (feet - view.yMin - 12f) / size.y);
                s = Mathf.Max(1f, s);
                float halfW = size.x * s * 0.5f;
                float x = Mathf.Clamp(c.x, view.xMin + halfW + 12f, Mathf.Max(view.xMin + halfW + 12f, view.xMax - halfW - 12f));
                covered.Add(Rect.MinMaxRect(x - halfW, feet - size.y * s, x + halfW, feet));

                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(now.center.x, -now.yMax);
                Vector2 to = new Vector2(x, -feet);
                // no jump first: it grows straight away (and steps to its spot), then celebrates with happy hops
                DOTween.Sequence().SetLink(rt.gameObject)
                    .Append(rt.DOScale(s, popSeconds).SetEase(Ease.OutBack))
                    .Join(rt.DOAnchorPos(to, popSeconds * 0.5f).SetEase(Ease.OutQuad))
                    .Append(rt.DOJumpAnchorPos(to, hopHeight, 1, 0.45f).SetLoops(-1));
            }

            // targets and obstacles the big animal would cover fade away (so it is never half hidden or cluttered)
            foreach (RectTransform group in new[] { course.TargetLayer, course.ObstacleLayer })
                foreach (RectTransform child in group)
                {
                    Rect r = CourseRect(child);
                    bool hit = false;
                    foreach (Rect a in covered) if (a.Overlaps(r)) { hit = true; break; }
                    if (!hit) continue;
                    var cg = child.GetComponent<CanvasGroup>();
                    if (cg == null) cg = child.gameObject.AddComponent<CanvasGroup>();
                    cg.DOFade(0f, 0.3f).SetLink(child.gameObject);
                }
            return popSeconds;
        }

        /// <summary>A RectTransform's box in game units (x right, y down from the course's top-left).</summary>
        private Rect CourseRect(RectTransform rt)
        {
            var w = new Vector3[4];
            rt.GetWorldCorners(w);
            RectTransform c = course.Course;
            Vector2 a = c.InverseTransformPoint(w[0]), b = c.InverseTransformPoint(w[2]);
            Rect cr = c.rect;
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x) - cr.xMin, cr.yMax - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x) - cr.xMin, cr.yMax - Mathf.Min(a.y, b.y));
        }
        #endregion
    }
}
