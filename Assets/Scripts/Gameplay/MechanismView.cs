using System;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// The rescue machine on the right of the course (lift, bridge, canal gate, basket, crossing gate, main gate), drawn from
    /// placeholder shapes + character sprites and driven by one number: u = 0 (waiting) .. 1 (rescued). Ported from the GDD
    /// prototype's drawMech(); the course calls Apply every frame, so the animation is always in step with the simulation clock.
    /// </summary>
    public class MechanismView : MonoBehaviour
    {
        [SerializeField] private CourseView course;

        private Action<float, float> apply;       // (u, time)
        private RectTransform root;
        private Action<SoundManager.SfxType> sfx;
        private bool whistled;

        private static float Seg(float p, float a, float b) => BounceSim.Ease((p - a) / (b - a));
        private const float G = BounceSim.GroundY;

        public void Build(LevelData level, Action<SoundManager.SfxType> sound)
        {
            sfx = sound;
            whistled = false;
            root = course.MechanismLayer;
            apply = null;
            switch (level.mechanism)
            {
                case MechanismKind.Lift: BuildLift(level); break;
                case MechanismKind.Bridge: BuildBridge(level); break;
                case MechanismKind.Canal: BuildCanal(level); break;
                case MechanismKind.Basket: BuildBasket(level); break;
                case MechanismKind.Gate: BuildGate(level); break;
                case MechanismKind.Train: BuildTrain(level); break;
                case MechanismKind.MainGate: BuildMainGate(level); break;
            }
            Apply(0f, 0f);
        }

        public void Apply(float u, float time) => apply?.Invoke(Mathf.Min(1f, u), time);

        private Image Box(string name, float x, float y, float w, float h, float r, Color c) => course.Box(root, name, x, y, w, h, r, c);

        private void BuildLift(LevelData l)
        {
            float x0 = l.cableToX > 0f ? l.cableToX : 1130f;
            Box("Cushion", x0 - 90, G - 30, 170, 40, 18, CourseView.PinkDark);
            Box("CushionTop", x0 - 90, G - 44, 170, 32, 16, CourseView.Pink);
            Box("PoleL", x0 - 70, 170, 14, G - 170, 5, CourseView.Gray2);
            Box("PoleR", x0 + 56, 170, 14, G - 170, 5, CourseView.Gray2);
            Box("Top", x0 - 80, 160, 160, 20, 8, CourseView.Gray);
            Image cl = course.Line(root, "CableL", Vector2.zero, Vector2.one, 4, CourseView.Gray2);
            Image cr = course.Line(root, "CableR", Vector2.zero, Vector2.one, 4, CourseView.Gray2);
            Image plat2 = Box("PlatformShadow", 0, 0, 120, 20, 8, CourseView.Blue2);
            Image plat = Box("Platform", 0, 0, 120, 18, 8, CourseView.Blue);
            Image ch = course.Character(root, "Teddy", CharacterKind.Bear, 0, 0, 26);
            apply = (u, t) =>
            {
                float ty = 230f + Seg(u, 0f, 0.7f) * 330f, step = Seg(u, 0.7f, 1f);
                CourseView.SetLine(cl, new Vector2(x0 - 40, 172), new Vector2(x0 - 40, ty), 4);
                CourseView.SetLine(cr, new Vector2(x0 + 40, 172), new Vector2(x0 + 40, ty), 4);
                CourseView.SetBox(plat2, x0 - 60, ty, 120, 20);
                CourseView.SetBox(plat, x0 - 60, ty - 3, 120, 18);
                CourseView.SetCharacter(ch, x0 - 10 + step * 70f, ty - 36f, 26, t, u >= 1f);
            };
        }

        private void BuildBridge(LevelData l)
        {
            const float x0 = 1060f;
            Box("CliffL", x0 - 40, 520, 110, G - 520 + 10, 6, CourseView.Dirt);
            Box("GrassL", x0 - 40, 514, 110, 14, 6, CourseView.Grass);
            Box("CliffR", 1210, 520, 100, G - 520 + 10, 6, CourseView.Dirt);
            Box("GrassR", 1210, 514, 100, 14, 6, CourseView.Grass);
            Image plank = Box("Bridge", 0, 0, 140, 18, 6, CourseView.Wood);
            plank.rectTransform.pivot = new Vector2(0f, 0.5f);
            Image ch = course.Character(root, "Friend", l.character, 0, 0, 24);
            if (l.character == CharacterKind.Puppy) course.Disc(root, "Ball", 1260, 500, 10, CourseView.Red);
            else
            {
                course.Box(root, "Pole", 1246, 480, 8, 36, 3, CourseView.Wood2);
                course.Tri(root, "Flag", 1268, 492, 26, 0f, CourseView.Green);
            }
            apply = (u, t) =>
            {
                float ang = -1.25f * (1f - Seg(u, 0f, 0.7f));
                plank.rectTransform.anchoredPosition = new Vector2(x0 + 70f, -(520f + 3f));
                plank.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -ang * Mathf.Rad2Deg);
                float run = Seg(u, 0.7f, 1f);
                CourseView.SetCharacter(ch, x0 + 4f + run * 190f, 484f, 24, t, run >= 1f);
            };
        }

        private void BuildCanal(LevelData l)
        {
            const float x0 = 1060f;
            Box("Water", x0 - 20, G - 80, 270, 100, 0, CourseView.Blue);
            Box("Surface", x0 - 20, G - 80, 270, 10, 0, CourseView.Hex("6fb5ff"));
            Box("Post", x0 - 30, G - 120, 24, 150, 6, CourseView.Gray);
            Image door2 = Box("GateShadow", 0, 0, 26, 170, 6, CourseView.Red2);
            Image door = Box("Gate", 0, 0, 26, 168, 6, CourseView.Red);
            Image boat = Box("Boat", 0, 0, 90, 28, 10, CourseView.Red2);
            Image ch = course.Character(root, "Duck", CharacterKind.Duck, 0, 0, 20);
            apply = (u, t) =>
            {
                float open = Seg(u, 0f, 0.6f), run = Seg(u, 0.55f, 1f), bx = x0 + 20f + run * 190f;
                CourseView.SetBox(door2, x0 + 70, G - 200 - open * 140 + 50, 26, 170);
                CourseView.SetBox(door, x0 + 70, G - 200 - open * 140 + 46, 26, 168);
                CourseView.SetBox(boat, bx - 45, G - 84, 90, 28);
                CourseView.SetCharacter(ch, bx, G - 108, 20, t, run >= 1f);
            };
        }

        private void BuildBasket(LevelData l)
        {
            const float x0 = 1150f;
            Box("Top", x0 - 80, 104, 160, 18, 8, CourseView.Gray);
            Box("Cushion", x0 - 130, G - 34, 260, 40, 18, CourseView.PinkDark);
            Box("CushionTop", x0 - 130, G - 48, 260, 30, 15, CourseView.Pink);
            Image ropeL = course.Line(root, "RopeL", Vector2.zero, Vector2.one, 5, CourseView.Gray2);
            Image ropeR = course.Line(root, "RopeR", Vector2.zero, Vector2.one, 5, CourseView.Gray2);
            Image ch = course.Character(root, "Friend", l.character, 0, 0, 24);
            Image b2 = Box("BasketShadow", 0, 0, 104, 48, 12, CourseView.Wood2);
            Image b1 = Box("Basket", 0, 0, 104, 44, 12, CourseView.Wood);
            apply = (u, t) =>
            {
                float by = 230f + Seg(u, 0f, 0.8f) * (G - 30 - 230 - 60), hop = Seg(u, 0.8f, 1f);
                CourseView.SetLine(ropeL, new Vector2(x0 - 34, 120), new Vector2(x0 - 34, by), 5);
                CourseView.SetLine(ropeR, new Vector2(x0 + 34, 120), new Vector2(x0 + 34, by), 5);
                float cx = x0 + hop * 70f;
                float cy = by - 30f - Mathf.Abs(Mathf.Sin(hop * Mathf.PI * 2f)) * 30f * (hop > 0f && hop < 1f ? 1f : 0f) + hop * 30f;
                CourseView.SetCharacter(ch, cx, cy, 24, t, hop >= 1f);
                CourseView.SetBox(b2, x0 - 52, by - 4, 104, 48);
                CourseView.SetBox(b1, x0 - 52, by - 8, 104, 44);
            };
        }

        private void BuildGate(LevelData l)
        {
            const float x0 = 1110f;
            Box("PostL", x0 - 14, 360, 28, G - 360 + 8, 6, CourseView.Gray2);
            Box("PostR", 1250, 360, 24, G - 360 + 8, 6, CourseView.Gray2);
            Image gate2 = Box("GateShadow", 0, 0, 100, G - 380, 6, CourseView.Red2);
            Image gate = Box("Gate", 0, 0, 100, G - 380, 6, CourseView.Red);
            Image[] bars = new Image[4];
            for (int i = 0; i < bars.Length; i++) bars[i] = Box("Bar", 0, 0, 80, 10, 4, CourseView.Hex("ff9a94"));
            Image ch = course.Character(root, "Explorer", CharacterKind.Explorer, 0, 0, 24);
            Image pup = course.Character(root, "Puppy", CharacterKind.Puppy, 0, 0, 14);
            Image duck = course.Character(root, "Duck", CharacterKind.Duck, 0, 0, 12);
            apply = (u, t) =>
            {
                float open = Seg(u, 0f, 0.55f), run = Seg(u, 0.55f, 1f), gw = 100f * (1f - open * 0.9f);
                CourseView.SetBox(gate2, x0 + 20, 380, gw, G - 380);
                CourseView.SetBox(gate, x0 + 20, 376, gw, G - 380);
                for (int i = 0; i < bars.Length; i++) CourseView.SetBox(bars[i], x0 + 30, 400 + i * 60, Mathf.Max(0f, 80f * (1f - open * 0.9f)), 10);
                CourseView.SetCharacter(ch, x0 + 80f + run * 130f, G - 60f, 24, t, run >= 1f);
                pup.gameObject.SetActive(run > 0.5f); duck.gameObject.SetActive(run > 0.5f);
                CourseView.SetCharacter(pup, 1215, G - 30, 14, t + 1f, true);
                CourseView.SetCharacter(duck, 1250, G - 26, 12, t + 2f, true);
            };
        }

        private void BuildTrain(LevelData l)
        {
            const float x0 = 1100f;
            Box("Rail", 1040, G - 8, 240, 10, 3, CourseView.Gray2);
            for (int i = 0; i < 9; i++) Box("Tie", 1050 + i * 28, G - 2, 16, 8, 2, CourseView.Wood2);
            Box("Post", x0 + 60, G - 190, 18, 190, 5, CourseView.Gray2);
            Image arm = Box("Arm", 0, 0, 110, 16, 6, CourseView.Red2);
            arm.rectTransform.pivot = new Vector2(1f, 0.5f);
            Image body2 = Box("TrainShadow", 0, 0, 120, 54, 12, CourseView.Blue2);
            Image body = Box("Train", 0, 0, 120, 50, 12, CourseView.Blue);
            Image cab = Box("Cab", 0, 0, 36, 34, 8, CourseView.Red);
            Image[] wheels = { course.Disc(root, "Wheel", 0, 0, 13, CourseView.Gray2), course.Disc(root, "Wheel", 0, 0, 13, CourseView.Gray2), course.Disc(root, "Wheel", 0, 0, 13, CourseView.Gray2) };
            Image ch = course.Character(root, "Teddy", CharacterKind.Bear, 0, 0, 14);
            apply = (u, t) =>
            {
                float lift = 1f - Seg(u, 0f, 0.5f);   // 1 = gate arm across the track, 0 = raised
                arm.rectTransform.anchoredPosition = new Vector2(x0 + 69f, -(G - 150f));
                arm.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(1f - lift) * 88f);
                float tx = 1020f + Seg(u, 0.45f, 1f) * 260f;
                CourseView.SetBox(body2, tx, G - 70, 120, 54);
                CourseView.SetBox(body, tx, G - 74, 120, 50);
                CourseView.SetBox(cab, tx + 84, G - 100, 36, 34);
                CourseView.SetDisc(wheels[0], tx + 20, G - 14, 13); CourseView.SetDisc(wheels[1], tx + 60, G - 14, 13); CourseView.SetDisc(wheels[2], tx + 98, G - 14, 13);
                CourseView.SetCharacter(ch, tx + 30f, G - 84f, 14, t, u >= 1f);
                if (u > 0.5f && !whistled) { whistled = true; sfx?.Invoke(SoundManager.SfxType.Whistle); }
            };
        }

        private void BuildMainGate(LevelData l)
        {
            const float x0 = 1100f;
            Box("PostL", x0 - 30, 200, 40, G - 200 + 8, 8, CourseView.Gray2);
            Box("PostR", 1250, 200, 40, G - 200 + 8, 8, CourseView.Gray2);
            Box("Top", x0 - 30, 180, 260, 30, 12, CourseView.Gray);
            Image l2 = Box("LeftShadow", 0, 0, 80, G - 215, 6, CourseView.Red2);
            Image l1 = Box("Left", 0, 0, 80, G - 215, 6, CourseView.Red);
            Image r2 = Box("RightShadow", 0, 0, 80, G - 215, 6, CourseView.Red2);
            Image r1 = Box("Right", 0, 0, 80, G - 215, 6, CourseView.Red);
            Image bear = course.Character(root, "Teddy", CharacterKind.Bear, 0, 0, 22);
            Image pup = course.Character(root, "Puppy", CharacterKind.Puppy, 0, 0, 20);
            apply = (u, t) =>
            {
                float open = Seg(u, 0f, 0.6f), hw = 80f * (1f - open * 0.92f), run = Seg(u, 0.55f, 1f);
                CourseView.SetBox(l2, x0 + 10, 215, hw, G - 215); CourseView.SetBox(l1, x0 + 10, 210, hw, G - 215);
                CourseView.SetBox(r2, 1250 - hw, 215, hw, G - 215); CourseView.SetBox(r1, 1250 - hw, 210, hw, G - 215);
                CourseView.SetCharacter(bear, 1150f - run * 70f, G - 40f - (run >= 1f ? Mathf.Abs(Mathf.Sin(t * 7f)) * 14f : 0f), 22, t, run >= 1f);
                CourseView.SetCharacter(pup, 1210f - run * 60f, G - 34f - (run >= 1f ? Mathf.Abs(Mathf.Sin(t * 7f + 1f)) * 14f : 0f), 20, t + 1f, run >= 1f);
            };
        }
    }
}
