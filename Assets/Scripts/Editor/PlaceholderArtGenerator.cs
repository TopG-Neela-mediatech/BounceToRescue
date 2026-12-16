#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace tmkoc.bouncetorescue.EditorTools
{
    /// <summary>
    /// Draws the temporary (placeholder) art with a tiny anti-aliased rasteriser: UI shapes, the eight rescue characters, the
    /// park background and the three storyboard pictures. All files land in Assets/ImportedAssets/0GameAssets/BounceToRescue/Placeholder
    /// and are replaced one by one when the real sprites arrive (see Docs/Bounce To The Rescue - Required Assets.md).
    /// Tools > Bounce To Rescue > Generate Placeholder Art
    /// </summary>
    public static class PlaceholderArtGenerator
    {
        public const string Folder = "Assets/ImportedAssets/0GameAssets/BounceToRescue/Placeholder/";
        public const float CharFace = 56f;     // face radius in the 256px character sprites
        public const int BgMarginX = 480, BgMarginY = 280, BgW = 2240, BgH = 1280;   // 1280x720 course + extended edges

        #region Painter
        private class Painter
        {
            public readonly int W, H;
            public readonly Color[] px;
            public Painter(int w, int h, Color clear) { W = w; H = h; px = new Color[w * h]; for (int i = 0; i < px.Length; i++) px[i] = clear; }

            // y is DOWN (top row = 0), like the GDD canvas code this was ported from.
            private void Blend(int x, int y, Color c, float cov)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || cov <= 0f) return;
                int i = (H - 1 - y) * W + x;
                Color d = px[i];
                float a = c.a * Mathf.Clamp01(cov);
                float oa = a + d.a * (1f - a);
                if (oa <= 0f) return;
                px[i] = new Color((c.r * a + d.r * d.a * (1f - a)) / oa, (c.g * a + d.g * d.a * (1f - a)) / oa, (c.b * a + d.b * d.a * (1f - a)) / oa, oa);
            }

            public void Rect(float x, float y, float w, float h, Color c)
            {
                for (int yy = Mathf.Max(0, (int)y); yy < Mathf.Min(H, (int)(y + h) + 1); yy++)
                    for (int xx = Mathf.Max(0, (int)x); xx < Mathf.Min(W, (int)(x + w) + 1); xx++)
                    {
                        float cx = Mathf.Clamp01(Mathf.Min(xx + 1f, x + w) - Mathf.Max(xx, x));
                        float cy = Mathf.Clamp01(Mathf.Min(yy + 1f, y + h) - Mathf.Max(yy, y));
                        Blend(xx, yy, c, cx * cy);
                    }
            }

            public void Circle(float cx, float cy, float r, Color c) => Ellipse(cx, cy, r, r, 0f, c);

            public void Ellipse(float cx, float cy, float rx, float ry, float rot, Color c)
            {
                float ext = Mathf.Max(rx, ry) + 2f;
                float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
                for (int y = Mathf.Max(0, (int)(cy - ext)); y < Mathf.Min(H, (int)(cy + ext) + 1); y++)
                    for (int x = Mathf.Max(0, (int)(cx - ext)); x < Mathf.Min(W, (int)(cx + ext) + 1); x++)
                    {
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        float lx = dx * cs + dy * sn, ly = -dx * sn + dy * cs;
                        float k = Mathf.Sqrt(lx * lx / (rx * rx) + ly * ly / (ry * ry));
                        float dist = (k - 1f) * Mathf.Min(rx, ry);   // approximate signed distance in pixels
                        Blend(x, y, c, 0.5f - dist);
                    }
            }

            public void RoundRect(float x, float y, float w, float h, float r, Color c)
            {
                r = Mathf.Min(r, Mathf.Min(w, h) / 2f);
                float cx = x + w / 2f, cy = y + h / 2f, hw = w / 2f - r, hh = h / 2f - r;
                for (int yy = Mathf.Max(0, (int)y - 1); yy < Mathf.Min(H, (int)(y + h) + 2); yy++)
                    for (int xx = Mathf.Max(0, (int)x - 1); xx < Mathf.Min(W, (int)(x + w) + 2); xx++)
                    {
                        float dx = Mathf.Abs(xx + 0.5f - cx) - hw, dy = Mathf.Abs(yy + 0.5f - cy) - hh;
                        float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
                        float dist = outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                        Blend(xx, yy, c, 0.5f - dist);
                    }
            }

            public void Polygon(IList<Vector2> pts, Color c)
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (Vector2 p in pts) { minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y); maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y); }
                const int ss = 3;
                for (int y = Mathf.Max(0, (int)minY - 1); y < Mathf.Min(H, (int)maxY + 2); y++)
                    for (int x = Mathf.Max(0, (int)minX - 1); x < Mathf.Min(W, (int)maxX + 2); x++)
                    {
                        int inside = 0;
                        for (int sy = 0; sy < ss; sy++)
                            for (int sx = 0; sx < ss; sx++)
                                if (Inside(pts, x + (sx + 0.5f) / ss, y + (sy + 0.5f) / ss)) inside++;
                        if (inside > 0) Blend(x, y, c, (float)inside / (ss * ss));
                    }
            }

            private static bool Inside(IList<Vector2> pts, float x, float y)
            {
                bool inside = false;
                for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
                    if ((pts[i].y > y) != (pts[j].y > y) && x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside;
                return inside;
            }

            public void Line(Vector2 a, Vector2 b, float width, Color c)
            {
                Vector2 d = b - a; float len = d.magnitude;
                if (len < 0.001f) { Circle(a.x, a.y, width / 2f, c); return; }
                Vector2 n = new Vector2(-d.y, d.x) / len * (width / 2f);
                Polygon(new[] { a + n, b + n, b - n, a - n }, c);
                Circle(a.x, a.y, width / 2f, c); Circle(b.x, b.y, width / 2f, c);
            }

            public Texture2D ToTexture()
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
                t.SetPixels(px); t.Apply();
                return t;
            }
        }
        #endregion

        private static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }
        private static readonly Color Ink = Hex("2b2150"), White = Color.white, Clear = new Color(1, 1, 1, 0);

        [MenuItem("Tools/Bounce To Rescue/Generate Placeholder Art")]
        public static void Generate()
        {
            Directory.CreateDirectory(Folder);
            Save("ui_rounded", Rounded(), new Vector4(40, 40, 40, 40));
            Save("ui_circle", Disc(128), Vector4.zero);
            Save("ui_triangle", Triangle(128), Vector4.zero);
            Save("ui_pause", PauseIcon(), Vector4.zero);
            Save("ui_badge", Badge(), Vector4.zero);
            Save("ui_cloud", Cloud(), Vector4.zero);
            string[] names = { "bear", "puppy", "duck", "kitten", "rabbit", "fox", "hedgehog", "explorer" };
            foreach (string n in names) Save("char_" + n, Character(n), Vector4.zero);
            Save("bg_park", Background(), Vector4.zero, 4096);
            Save("story_1", Story(1), Vector4.zero, 2048);
            Save("story_2", Story(2), Vector4.zero, 2048);
            Save("story_3", Story(3), Vector4.zero, 2048);
            AssetDatabase.SaveAssets();
            Debug.Log("[PlaceholderArtGenerator] Generated placeholder art in " + Folder);
        }

        public static string PathOf(string name) => Folder + name + ".png";

        private static void Save(string name, Texture2D tex, Vector4 border, int maxSize = 1024)
        {
            string path = PathOf(name);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.filterMode = FilterMode.Bilinear;
            imp.maxTextureSize = maxSize;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.spriteBorder = border;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
        }

        #region UI shapes
        private static Texture2D Rounded() { var p = new Painter(96, 96, Clear); p.RoundRect(0, 0, 96, 96, 40, White); return p.ToTexture(); }
        private static Texture2D Disc(int s) { var p = new Painter(s, s, Clear); p.Circle(s / 2f, s / 2f, s / 2f - 1f, White); return p.ToTexture(); }
        private static Texture2D Triangle(int s)
        {
            var p = new Painter(s, s, Clear);
            p.Polygon(new[] { new Vector2(s * 0.12f, s * 0.12f), new Vector2(s * 0.92f, s * 0.5f), new Vector2(s * 0.12f, s * 0.88f) }, White);
            return p.ToTexture();
        }
        private static Texture2D PauseIcon()
        {
            var p = new Painter(128, 128, Clear);
            p.RoundRect(30, 22, 26, 84, 8, White); p.RoundRect(72, 22, 26, 84, 8, White);
            return p.ToTexture();
        }
        private static Texture2D Badge()
        {
            var p = new Painter(256, 256, Clear);
            Vector2[] shield(float inset)
            {
                var pts = new List<Vector2> { new Vector2(30 + inset, 24 + inset), new Vector2(226 - inset, 24 + inset), new Vector2(226 - inset, 130) };
                for (int i = 0; i <= 14; i++) { float t = i / 14f; pts.Add(new Vector2(Mathf.Lerp(226 - inset, 128, t) + 0f, 130 + Mathf.Sin(t * Mathf.PI * 0.5f) * (112 - inset) * 0.95f)); }
                for (int i = 14; i >= 0; i--) { float t = i / 14f; pts.Add(new Vector2(Mathf.Lerp(30 + inset, 128, t), 130 + Mathf.Sin(t * Mathf.PI * 0.5f) * (112 - inset) * 0.95f)); }
                return pts.ToArray();
            }
            p.Polygon(shield(0f), Hex("2f8bff"));
            p.Polygon(shield(14f), Hex("ffd23f"));
            var star = new List<Vector2>();
            for (int i = 0; i < 10; i++) { float a = -Mathf.PI / 2f + i * Mathf.PI / 5f, r = i % 2 == 0 ? 62f : 30f; star.Add(new Vector2(128 + Mathf.Cos(a) * r, 112 + Mathf.Sin(a) * r)); }
            p.Polygon(star, Hex("2f8bff"));
            return p.ToTexture();
        }
        private static Texture2D Cloud()
        {
            var p = new Painter(256, 128, Clear);
            p.Circle(70, 76, 36, White); p.Circle(112, 56, 46, White); p.Circle(168, 76, 38, White); p.RoundRect(34, 76, 170, 38, 19, White);
            return p.ToTexture();
        }
        #endregion

        #region Characters (the GDD's drawChar, ported)
        private static void Eye(Painter p, float x, float y, float r)
        {
            p.Circle(x, y, r, Ink); p.Circle(x - r * 0.3f, y - r * 0.3f, r * 0.3f, White);
        }

        private static Texture2D Character(string kind)
        {
            const int N = 256;
            var p = new Painter(N, N, Clear);
            float s = CharFace, x = N / 2f, y = N / 2f + 6f;
            switch (kind)
            {
                case "puppy":
                    p.Ellipse(x - s * .85f, y + s * .1f, s * .3f, s * .6f, .35f, Hex("a8672f")); p.Ellipse(x + s * .85f, y + s * .1f, s * .3f, s * .6f, -.35f, Hex("a8672f"));
                    p.Circle(x, y, s, Hex("e8b46a")); p.Circle(x, y + s * .35f, s * .5f, Hex("f6d9a8"));
                    Eye(p, x - s * .38f, y - s * .15f, s * .14f); Eye(p, x + s * .38f, y - s * .15f, s * .14f);
                    p.Circle(x, y + s * .2f, s * .16f, Ink); p.RoundRect(x - s * .12f, y + s * .45f, s * .24f, s * .3f, s * .1f, Hex("ff7a9a"));
                    break;
                case "bear":
                    p.Circle(x - s * .8f, y - s * .7f, s * .35f, Hex("8f5530")); p.Circle(x + s * .8f, y - s * .7f, s * .35f, Hex("8f5530"));
                    p.Circle(x, y, s, Hex("b9774a")); p.Circle(x, y + s * .3f, s * .45f, Hex("e3b98e"));
                    Eye(p, x - s * .38f, y - s * .15f, s * .14f); Eye(p, x + s * .38f, y - s * .15f, s * .14f); p.Circle(x, y + s * .2f, s * .16f, Ink);
                    break;
                case "duck":
                    p.Circle(x, y, s, Hex("ffd93d")); p.Ellipse(x, y + s * .35f, s * .42f, s * .22f, 0f, Hex("ff9a1f"));
                    Eye(p, x - s * .38f, y - s * .2f, s * .14f); Eye(p, x + s * .38f, y - s * .2f, s * .14f); p.Circle(x, y - s * 1.0f, s * .2f, Hex("ffd93d"));
                    break;
                case "kitten":
                    p.Polygon(new[] { new Vector2(x - s * .95f, y - s * .2f), new Vector2(x - s * .7f, y - s * 1.2f), new Vector2(x - s * .1f, y - s * .8f) }, Hex("e8751f"));
                    p.Polygon(new[] { new Vector2(x + s * .95f, y - s * .2f), new Vector2(x + s * .7f, y - s * 1.2f), new Vector2(x + s * .1f, y - s * .8f) }, Hex("e8751f"));
                    p.Circle(x, y, s, Hex("ff9a3d")); p.Circle(x, y + s * .35f, s * .42f, Hex("ffd2a0"));
                    Eye(p, x - s * .38f, y - s * .1f, s * .15f); Eye(p, x + s * .38f, y - s * .1f, s * .15f); p.Circle(x, y + s * .22f, s * .12f, Hex("ff6b8a"));
                    break;
                case "rabbit":
                    p.Ellipse(x - s * .4f, y - s * 1.2f, s * .27f, s * .76f, -.12f, Hex("d9d4f0")); p.Ellipse(x + s * .4f, y - s * 1.2f, s * .27f, s * .76f, .12f, Hex("d9d4f0"));
                    p.Ellipse(x - s * .4f, y - s * 1.2f, s * .24f, s * .73f, -.12f, Hex("f4f1ff")); p.Ellipse(x + s * .4f, y - s * 1.2f, s * .24f, s * .73f, .12f, Hex("f4f1ff"));
                    p.Ellipse(x - s * .4f, y - s * 1.2f, s * .12f, s * .55f, -.12f, Hex("ffb3d0")); p.Ellipse(x + s * .4f, y - s * 1.2f, s * .12f, s * .55f, .12f, Hex("ffb3d0"));
                    p.Circle(x, y, s + 2f, Hex("d9d4f0")); p.Circle(x, y, s, Hex("f4f1ff"));
                    Eye(p, x - s * .38f, y - s * .1f, s * .14f); Eye(p, x + s * .38f, y - s * .1f, s * .14f); p.Circle(x, y + s * .25f, s * .15f, Hex("ff7aa8"));
                    break;
                case "fox":
                    p.Polygon(new[] { new Vector2(x - s * .95f, y - s * .1f), new Vector2(x - s * .7f, y - s * 1.25f), new Vector2(x - s * .1f, y - s * .8f) }, Hex("ff7a1f"));
                    p.Polygon(new[] { new Vector2(x + s * .95f, y - s * .1f), new Vector2(x + s * .7f, y - s * 1.25f), new Vector2(x + s * .1f, y - s * .8f) }, Hex("ff7a1f"));
                    p.Circle(x, y, s, Hex("ff8f2e"));
                    p.Polygon(new[] { new Vector2(x - s * .95f, y + s * .1f), new Vector2(x, y + s * .95f), new Vector2(x + s * .95f, y + s * .1f), new Vector2(x, y + s * .3f) }, White);
                    Eye(p, x - s * .38f, y - s * .12f, s * .14f); Eye(p, x + s * .38f, y - s * .12f, s * .14f); p.Circle(x, y + s * .55f, s * .12f, Ink);
                    break;
                case "hedgehog":
                {
                    var dome = new List<Vector2>();
                    for (int i = 0; i <= 40; i++) { float a = Mathf.PI * (0.95f + 1.1f * i / 40f); dome.Add(new Vector2(x + Mathf.Cos(a) * s * 1.15f, y + Mathf.Sin(a) * s * 1.15f)); }
                    p.Polygon(dome, Hex("7a5638"));
                    for (int i = 0; i < 9; i++)
                    {
                        float a = Mathf.PI * 1.0f + i * Mathf.PI / 8.6f;
                        p.Polygon(new[] { new Vector2(x + Mathf.Cos(a - .12f) * s * 1.1f, y + Mathf.Sin(a - .12f) * s * 1.1f), new Vector2(x + Mathf.Cos(a) * s * 1.5f, y + Mathf.Sin(a) * s * 1.5f), new Vector2(x + Mathf.Cos(a + .12f) * s * 1.1f, y + Mathf.Sin(a + .12f) * s * 1.1f) }, Hex("7a5638"));
                    }
                    p.Circle(x, y + s * .1f, s * .85f, Hex("f2c9a0"));
                    Eye(p, x - s * .32f, y, s * .13f); Eye(p, x + s * .32f, y, s * .13f); p.Circle(x, y + s * .35f, s * .14f, Ink);
                    break;
                }
                case "explorer":
                    p.Circle(x, y, s, Hex("ffcf9a"));
                    var dome2 = new List<Vector2>();
                    for (int i = 0; i <= 30; i++) { float a = Mathf.PI + Mathf.PI * i / 30f; dome2.Add(new Vector2(x + Mathf.Cos(a) * s * .8f, y - s * .65f + Mathf.Sin(a) * s * .8f)); }
                    p.Ellipse(x, y - s * .65f, s * 1.35f, s * .3f, 0f, Hex("c9a24a")); p.Polygon(dome2, Hex("c9a24a"));
                    p.RoundRect(x - s * .8f, y - s * .72f, s * 1.6f, s * .14f, 3f, Hex("8a6a2a"));
                    Eye(p, x - s * .38f, y + s * .05f, s * .14f); Eye(p, x + s * .38f, y + s * .05f, s * .14f);
                    for (int i = 0; i <= 12; i++) { float a = .2f + (Mathf.PI - .4f) * i / 12f; p.Circle(x + Mathf.Cos(a) * s * .3f, y + s * .3f + Mathf.Sin(a) * s * .3f, 1.6f, Ink); }
                    break;
            }
            return p.ToTexture();
        }

        private static void DrawFace(Painter p, string kind, float cx, float cy, float s)
        {
            // Draws a character straight onto a larger painter (story pictures): render the sprite, then blit it scaled.
            Texture2D tex = Character(kind);
            float k = s / CharFace;
            int size = Mathf.RoundToInt(256 * k);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Color c = tex.GetPixelBilinear((x + 0.5f) / size, 1f - (y + 0.5f) / size);
                    if (c.a <= 0.01f) continue;
                    p.Rect(Mathf.Round(cx - size / 2f) + x, Mathf.Round(cy - size / 2f - 6f * k) + y, 1, 1, c);
                }
            UnityEngine.Object.DestroyImmediate(tex);
        }
        #endregion

        #region Background + storyboard
        // Course (game) coordinates -> texture coordinates.
        private static Vector2 T(float x, float y) => new Vector2(x + BgMarginX, y + BgMarginY);

        private static void ParkBackdrop(Painter p, bool withClouds)
        {
            Color sky = Hex("8fd8ff"), sky2 = Hex("a9e4ff"), hill = Hex("78d95a"), hill2 = Hex("5cc24a"), grass = Hex("54b948"), grass2 = Hex("46a43b");
            for (int y = 0; y < p.H; y++)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((y - BgMarginY) / 420f));
                p.Rect(0, y, p.W, 1, Color.Lerp(sky2, sky, k));
            }
            if (withClouds)
            {
                void cloud(float x, float y, float s) { Vector2 q = T(x, y); p.Circle(q.x, q.y, 26 * s, White); p.Circle(q.x + 30 * s, q.y - 12 * s, 32 * s, White); p.Circle(q.x + 64 * s, q.y, 26 * s, White); p.RoundRect(q.x - 20 * s, q.y, 110 * s, 26 * s, 13 * s, White); }
                cloud(260, 130, 1f); cloud(620, 100, 1.2f); cloud(930, 150, 0.9f); cloud(-260, 110, 1f); cloud(1480, 120, 1.1f);
            }
            // Rolling hills (smooth waves, so the picture also continues past the course edges).
            float ground = BounceSim.GroundY + 14f;
            for (int x = 0; x < p.W; x++)
            {
                float gx = x - BgMarginX;
                float h1 = 600f - 38f * Mathf.Sin(gx * 0.0075f + 0.8f) - 14f * Mathf.Sin(gx * 0.021f);
                float h2 = 655f - 24f * Mathf.Sin(gx * 0.0105f + 2.2f);
                p.Rect(x, T(0, h1).y, 1, p.H, hill);
                p.Rect(x, T(0, h2).y, 1, p.H, hill2);
            }
            p.Rect(0, T(0, ground).y, p.W, p.H, grass);
            p.Rect(0, T(0, ground).y, p.W, 8, grass2);
        }

        private static Texture2D Background()
        {
            var p = new Painter(BgW, BgH, Clear);
            ParkBackdrop(p, false);   // clouds are a separate drifting layer (CloudDrift)
            return p.ToTexture();
        }

        private static Texture2D Story(int index)
        {
            var p = new Painter(1280, 800, Clear);
            switch (index)
            {
                case 1:
                {
                    // The friends wait on the grass in front of a broken rescue machine.
                    p.RoundRect(40, 560, 1200, 190, 60, Hex("78d95a"));
                    p.RoundRect(470, 120, 340, 330, 36, Hex("9aa3c7"));
                    p.RoundRect(490, 140, 300, 290, 28, Hex("7b84a9"));
                    p.Circle(640, 260, 80, Hex("ff5a52")); p.Circle(640, 260, 56, Hex("ffb3b3"));
                    p.Line(new Vector2(600, 220), new Vector2(680, 300), 18, White); p.Line(new Vector2(680, 220), new Vector2(600, 300), 18, White);
                    string[] who = { "bear", "puppy", "duck", "kitten", "rabbit" };
                    for (int i = 0; i < who.Length; i++) DrawFace(p, who[i], 180 + i * 230, 620, 62);
                    break;
                }
                case 2:
                {
                    // A friend on a lift, and the cable running to the big green button.
                    p.RoundRect(40, 640, 1200, 120, 50, Hex("78d95a"));
                    p.RoundRect(150, 140, 18, 500, 6, Hex("7b84a9")); p.RoundRect(340, 140, 18, 500, 6, Hex("7b84a9")); p.RoundRect(130, 120, 250, 26, 10, Hex("9aa3c7"));
                    p.RoundRect(160, 330, 190, 24, 10, Hex("2f8bff"));
                    DrawFace(p, "bear", 255, 270, 70);
                    p.Line(new Vector2(255, 354), new Vector2(255, 700), 10, Hex("ffd23f")); p.Line(new Vector2(255, 700), new Vector2(1010, 700), 10, Hex("ffd23f")); p.Line(new Vector2(1010, 700), new Vector2(1010, 560), 10, Hex("ffd23f"));
                    p.Circle(1010, 490, 96, Hex("2a8a55")); p.Circle(1010, 484, 96, Hex("e9fff3")); p.Circle(1010, 484, 80, Hex("34d37a")); p.Circle(1010, 484, 28, White);
                    break;
                }
                default:
                {
                    // The launcher, the ball, a dotted bounce on a purple pad and the button.
                    p.RoundRect(40, 690, 1200, 90, 40, Hex("78d95a"));
                    p.RoundRect(110, 330, 130, 380, 12, Hex("a8693a")); p.RoundRect(90, 310, 170, 30, 12, Hex("c68248"));
                    p.Circle(175, 290, 34, Hex("ff5a52")); p.Circle(168, 282, 10, Hex("ffb3b3"));
                    p.RoundRect(540, 600, 260, 40, 20, Hex("9b5cf6")); p.RoundRect(570, 636, 20, 50, 6, Hex("7a3fd6")); p.RoundRect(750, 636, 20, 50, 6, Hex("7a3fd6"));
                    for (int i = 0; i < 14; i++)
                    {
                        float t = i / 14f;
                        p.Circle(Mathf.Lerp(215, 660, t), 290 + 300f * Mathf.Pow(t, 1.35f) - 40f * Mathf.Sin(t * Mathf.PI), 9, Hex("0f5fc4"));
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        float t = i / 9f;
                        p.Circle(Mathf.Lerp(700, 1040, t), 600 - 250f * Mathf.Sin(t * Mathf.PI * 0.8f) - 60f * t, 9, Hex("0f5fc4"));
                    }
                    p.Circle(1060, 480, 96, Hex("2a8a55")); p.Circle(1060, 474, 96, Hex("e9fff3")); p.Circle(1060, 474, 80, Hex("34d37a")); p.Circle(1060, 474, 28, White);
                    break;
                }
            }
            return p.ToTexture();
        }
        #endregion
    }
}
#endif
