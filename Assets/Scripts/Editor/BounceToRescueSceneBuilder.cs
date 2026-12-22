#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue.EditorTools
{
    /// <summary>
    /// Builds the Bounce to the Rescue gameplay scene (landscape, UI only) and its ten LevelData assets (the GDD course
    /// numbers) with placeholder art (Assets/ImportedAssets/0GameAssets/BounceToRescue/Placeholder, drawn by PlaceholderArtGenerator).
    /// Tools > Bounce To Rescue > Build Scene. Safe to re-run: it rebuilds MainCanvas and Scripts and overwrites the generated
    /// assets; the Playschool back button, Others and the story canvas are kept. Same hierarchy as Melt The Ice / Robot Rescue:
    /// BGPanel / LevelMain/PlayArea / HUD + panels, Scripts (GameManager, LevelManager, mission, SoundManager).
    /// </summary>
    public static class BounceToRescueSceneBuilder
    {
        private const string Placeholder = PlaceholderArtGenerator.Folder;
        private const string NewUI = "Assets/ImportedAssets/NewUI/";
        private const string DataFolder = "Assets/ScriptableObjects/BounceToRescue";
        private const string FontPath = "Assets/APIs/PlayschoolFonts/Poppins/Poppins-SemiBold SDF.asset";
        private const string ConfettiPrefab = "Assets/AssetKits/ParticleImage/Demo/Prefabs/ConfettiFullscreen.prefab";
        private const string ShinePath = "Assets/ImportedAssets/0GameAssets/EndPanelAssets/Shine.png";
        private const string WinLosePrefab = "Assets/Prefabs/WinLosePanelCanvas.prefab";
        private const string PillWide = NewUI + "Frame 1171276660.png";   // 1000x230 white pill
        private const string PanelFrame = NewUI + "Frame 1171276659.png"; // 475x285 white rounded panel
        private const string ResumeButton = "Assets/ImportedAssets/EndPanelAsstes/NextButton.png";

        private static readonly Color Ink = new Color32(0x00, 0x84, 0xF0, 255);   // #0084F0, the Playschool text blue
        private static readonly Color Orange = new Color32(0xFF, 0x80, 0x00, 255); // the back-button orange
        private static TMP_FontAsset font;

        private static readonly Dictionary<string, Vector4> SliceBorders = new Dictionary<string, Vector4>
        {
            { PillWide, new Vector4(115, 115, 115, 115) },
            { PanelFrame, new Vector4(70, 70, 70, 70) },
        };

        // The one game background for every level (and the story). A rebuild never overwrites a picture the user put on
        // PlayArea/ArenaBackground by hand; only the old first-round BG.png is replaced by the default.
        private const string DefaultBg = "Assets/ImportedAssets/BounceGameAssets/BG 1.png", OldBg = "Assets/ImportedAssets/BounceGameAssets/BG.png";
        private static Sprite gameBg;

        private static Sprite KeptBackground()
        {
            GameObject root = FindRoot("MainCanvas");
            Transform t = root != null ? FindDeep(root.transform, "ArenaBackground") : null;
            Sprite s = t != null && t.TryGetComponent(out Image img) ? img.sprite : null;
            if (s == null || AssetDatabase.GetAssetPath(s) == OldBg) s = SpriteAt(DefaultBg);
            return s;
        }

        [MenuItem("Tools/Bounce To Rescue/Build Scene")]
        public static void Build()
        {
            ConfigurePlayer();
            if (AssetDatabase.LoadAssetAtPath<Sprite>(Placeholder + "ui_rounded.png") == null) PlaceholderArtGenerator.Generate();
            foreach (var kv in SliceBorders) SetBorder(kv.Key, kv.Value);
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            gameBg = KeptBackground();
            LevelData[] levels = BuildLevels();
            StoryData story = BuildStory();
            StoryData outro = BuildOutro();

            GameObject mainCanvas = FindRoot("MainCanvas");
            Transform backButton = FindDeep(mainCanvas.transform, "PlayschoolBackButton");
            var savedHud = CaptureHud(mainCanvas.transform);
            backButton.SetParent(null, false);
            for (int i = mainCanvas.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(mainCanvas.transform.GetChild(i).gameObject);

            GameObject oldScripts = FindRoot("Scripts");
            if (oldScripts != null) Object.DestroyImmediate(oldScripts);

            Canvas canvas = mainCanvas.GetComponent<Canvas>();
            canvas.sortingOrder = 0;
            ConfigureScaler(mainCanvas.GetComponent<CanvasScaler>());

            var refs = new Refs();
            BuildCanvas(mainCanvas.transform, backButton, refs);
            RestoreHud(mainCanvas.transform, savedHud);
            BuildScripts(refs);
            SetupStory(story, outro, refs);
            WireAll(refs, levels, mainCanvas);

            ArrangeRoots();
            EditorSceneManager.MarkSceneDirty(mainCanvas.scene);
            EditorSceneManager.SaveScene(mainCanvas.scene);
            Debug.Log("[BounceToRescueSceneBuilder] Scene built.\n" + AuditAspects());
        }

        // The user positions and sizes the HUD icons by hand in the scene; a rebuild keeps those values (never reset to defaults).
        private static readonly string[] HudKeepPaths =
        {
            "HUD/TopBar", "HUD/TopBar/PlayschoolBackButton", "HUD/TopBar/LivesPanel", "HUD/TopBar/LivesPanel/Heart", "HUD/TopBar/LivesPanel/Count", "HUD/Stages",
        };
        private struct SavedRect { public Vector2 aMin, aMax, pivot, pos, size; public float font; }

        private static Dictionary<string, SavedRect> CaptureHud(Transform canvas)
        {
            var d = new Dictionary<string, SavedRect>();
            foreach (string path in HudKeepPaths)
            {
                var rt = canvas.Find(path) as RectTransform;
                if (rt == null) continue;
                var tmp = rt.GetComponent<TextMeshProUGUI>();
                d[path] = new SavedRect { aMin = rt.anchorMin, aMax = rt.anchorMax, pivot = rt.pivot, pos = rt.anchoredPosition, size = rt.sizeDelta, font = tmp != null ? tmp.fontSize : 0f };
            }
            return d;
        }

        private static void RestoreHud(Transform canvas, Dictionary<string, SavedRect> saved)
        {
            foreach (var kv in saved)
            {
                var rt = canvas.Find(kv.Key) as RectTransform;
                if (rt == null) continue;
                SavedRect v = kv.Value;
                rt.anchorMin = v.aMin; rt.anchorMax = v.aMax; rt.pivot = v.pivot; rt.anchoredPosition = v.pos; rt.sizeDelta = v.size;
                var tmp = rt.GetComponent<TextMeshProUGUI>();
                if (tmp != null && v.font > 0f) tmp.fontSize = v.font;
            }
        }

        private static void ConfigureScaler(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;   // height: every landscape phone is 1080 units tall, TabSwitcher fits narrower tablets
        }

        #region Assets
        private static void ConfigurePlayer()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }

        private static void SetBorder(string path, Vector4 border)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { Debug.LogError("Missing texture " + path); return; }
            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
            if (importer.spriteBorder != border) { importer.spriteBorder = border; dirty = true; }
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect) { settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings); dirty = true; }
            if (dirty) importer.SaveAndReimport();
        }

        /// <summary>Loads a dropped-in PNG as a sprite, switching its importer to Sprite first if needed.</summary>
        private static Sprite SpriteAt(string path)
        {
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return S(path);
        }

        // The user's game art (BounceGameAssets). The builder writes a copy of each PNG cropped to its visible pixels
        // (alpha > 40) into ArtOut, so a sprite's rect is exactly its art (sizes, slicing and pad/slingshot anchors rely on it).
        // A newer source PNG is re-cropped on the next build.
        private const string ArtSrc = "Assets/ImportedAssets/BounceGameAssets/";
        private const string ArtOut = "Assets/ImportedAssets/0GameAssets/BounceToRescue/Trimmed/";


        /// <summary>The user's Soil Texture (BounceGameAssets), set up to tile: the bottom of every tower / cliff.</summary>
        private static Sprite SoilArt()
        {
            // Its outermost pixel ring is half transparent (alpha 163-198): when it repeats, the field behind shows through
            // as thin green lines. Soil is solid, so the importer ignores the PNG's alpha (the file itself is untouched).
            string path = ArtSrc + "Soil Texture.png";
            Sprite s = TileArt(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null && importer.alphaSource != TextureImporterAlphaSource.None)
            {
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
                s = S(path);
            }
            return s;
        }

        /// <summary>A generated ground sprite (full-rect mesh, repeat wrap, so UI images can tile it).</summary>

        private static Sprite TileArt(string path)
        {
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError("Missing ground art " + path + " (run Docs/Tools/make_ground_art.py)"); return null; }
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (importer.textureType != TextureImporterType.Sprite || importer.wrapMode != TextureWrapMode.Repeat || importer.mipmapEnabled
                || settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            return S(path);
        }

        /// <summary>The rope sprite, set to repeat so the UI Image can tile it along any length.</summary>
        private static Sprite RopeArt()
        {
            Sprite s = GameArt("Rope");
            var importer = (TextureImporter)AssetImporter.GetAtPath(ArtOut + "Rope.png");
            if (importer != null && importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; importer.SaveAndReimport(); s = S(ArtOut + "Rope.png"); }
            return s;
        }

        private static Sprite GameArt(string file, Vector4 border = default)
        {
            string src = ArtSrc + file + ".png", dst = ArtOut + file + ".png";
            if (!System.IO.File.Exists(src)) { Debug.LogError("Missing game art " + src); return null; }
            if (!System.IO.File.Exists(dst) || System.IO.File.GetLastWriteTimeUtc(src) > System.IO.File.GetLastWriteTimeUtc(dst))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(System.IO.File.ReadAllBytes(src));
                Color32[] px = tex.GetPixels32();
                int w = tex.width, h = tex.height, x0 = w, y0 = h, x1 = -1, y1 = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (px[y * w + x].a > 40) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                if (x1 < 0) { x0 = y0 = 0; x1 = w - 1; y1 = h - 1; }
                var crop = new Texture2D(x1 - x0 + 1, y1 - y0 + 1, TextureFormat.RGBA32, false);
                crop.SetPixels(tex.GetPixels(x0, y0, crop.width, crop.height));
                crop.Apply();
                System.IO.Directory.CreateDirectory(ArtOut);
                System.IO.File.WriteAllBytes(dst, crop.EncodeToPNG());
                Object.DestroyImmediate(tex); Object.DestroyImmediate(crop);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(dst);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool dirty = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
                || !importer.alphaIsTransparency || importer.mipmapEnabled || importer.spriteBorder != border
                || settings.spriteMeshType != SpriteMeshType.FullRect || importer.maxTextureSize != 1024;
            if (dirty)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 1024;
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteBorder = border;
                importer.SetTextureSettings(settings);
                importer.spriteBorder = border;
                importer.SaveAndReimport();
            }
            return S(dst);
        }

        private static Sprite S(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Sprite sp) { sprite = sp; break; }
            if (sprite == null) Debug.LogError("Missing sprite " + path);
            return sprite;
        }
        private static Sprite P(string name) => S(Placeholder + name + ".png");

        private static Vector2 Fit(Sprite sprite, Vector2 box)
        {
            if (sprite == null) return box;
            float aspect = sprite.rect.width / sprite.rect.height;
            return box.x / box.y > aspect ? new Vector2(box.y * aspect, box.y) : new Vector2(box.x, box.x / aspect);
        }

        private static T CreateOrReplace<T>(string path) where T : ScriptableObject
        {
            if (!AssetDatabase.IsValidFolder("Assets/ScriptableObjects")) AssetDatabase.CreateFolder("Assets", "ScriptableObjects");
            if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/ScriptableObjects", "BounceToRescue");
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
        #endregion

        #region Levels (numbers from the GDD prototype "Bounce to the Rescue.html", game units, y down)
        private static PadSpec Pad(float x, float y, float w, float h, float e, PadColor color, MoveSpec move = default, LiftSpec lift = default, float angle = 0f)
            // pads take their bounciness from SurfaceBounce (purple / red trampoline); a slanted panel keeps its own e
            // bounce pads are drawn (and collide) PadScale wider than the GDD numbers; slanted panels keep their size
            => new PadSpec { x = x, y = y, w = angle == 0f ? w * PadScale : w, h = h, bounce = angle == 0f ? SurfaceBounce.ForPad(color) : e, color = color, move = move, lift = lift, angle = angle };
        // "assets a bit bigger": pads and targets grow from the GDD sizes (the hint shots are re-solved for them)
        private const float PadScale = 1.1f, TargetScale = 1.2f;
        private static BlockSpec Blk(float x, float y, float w, float h, float e, MoveSpec move = default)
            => new BlockSpec { x = x, y = y, w = w, h = h, bounce = e, move = move };
        private static TargetSpec Tgt(string id, float x, float y, float r, int number = 0, string needs = null, MoveSpec move = default)
            => new TargetSpec { id = id, x = x, y = y, r = r * TargetScale, number = number, needs = needs, move = move };
        private static MoveSpec Mv(MoveAxis axis, float a, float b, float travel, float dwell) => MoveSpec.Move(axis, a, b, travel, dwell);
        private static LiftSpec Lift(float y0, float y1) => new LiftSpec { enabled = true, y0 = y0, y1 = y1 };

        // Shots found by the editor solver (Tools > Bounce To Rescue > Solve Hint Shots): angle (deg), power, release phase.
        // Stage 1 / stage 2 per level. Filled in after solving; an empty entry falls back to a generic shot in the demo.
        private static readonly Dictionary<int, (HintShot s1, HintShot s2)> Hints = new Dictionary<int, (HintShot, HintShot)>
        {
            // HINTS-BEGIN
            { 1, (new HintShot { valid = true, angleDeg = 10.0f, power = 0.46f, phase = 0.00f }, default) },
            { 2, (new HintShot { valid = true, angleDeg = 10.0f, power = 0.62f, phase = 0.00f }, default) },
            { 3, (new HintShot { valid = true, angleDeg = 77.5f, power = 0.82f, phase = 0.00f }, default) },
            { 4, (new HintShot { valid = true, angleDeg = 46.0f, power = 0.54f, phase = 0.00f }, default) },
            { 5, (new HintShot { valid = true, angleDeg = 10.0f, power = 0.34f, phase = 0.00f }, new HintShot { valid = true, angleDeg = 32.5f, power = 0.38f, phase = 6.40f }) },
            { 6, (new HintShot { valid = true, angleDeg = 10.0f, power = 0.38f, phase = 0.00f }, default) },
            { 7, (new HintShot { valid = true, angleDeg = 19.0f, power = 0.42f, phase = 1.20f }, default) },
            { 8, (new HintShot { valid = true, angleDeg = 68.5f, power = 0.70f, phase = 0.00f }, default) },
            { 9, (new HintShot { valid = true, angleDeg = 49.0f, power = 0.58f, phase = 4.40f }, default) },
            { 10, (new HintShot { valid = true, angleDeg = 10.0f, power = 0.30f, phase = 0.00f }, new HintShot { valid = true, angleDeg = 17.5f, power = 0.34f, phase = 6.00f }) },
            // HINTS-END
        };

        private static LevelData[] BuildLevels()
        {
            var levels = new LevelData[10];
            LevelData L(int n, string title, string objective, string tip, string rewardTitle, RewardKind kind, AnimalKind[] who, float launcherY, EscapeKind escape, float cageX = 1185f)
            {
                var d = CreateOrReplace<LevelData>($"{DataFolder}/Level{n}.asset");
                d.title = title; d.objective = objective; d.tip = tip; d.rewardTitle = rewardTitle; d.reward = kind;
                d.animals = who;
                d.escape = escape;
                if (escape == EscapeKind.Basket) cageX = MechanismView.DefaultLeverX;   // the cables end at the crane's lever
                d.launcher = new Vector2(100f, launcherY); d.cableToX = cageX;   // cage tower x: the target cables end at it   // launcher further left: more room for the course
                d.pads = new PadSpec[0]; d.blocks = new BlockSpec[0]; d.panels = new PadSpec[0]; d.barriers = new BlockSpec[0]; d.targets = new TargetSpec[0];
                d.finalTarget = "t"; d.requirePanelHit = false;
                if (Hints.TryGetValue(n, out var h)) { d.hintStage1 = h.s1; d.hintStage2 = h.s2; }
                else { d.hintStage1 = default; d.hintStage2 = default; }
                levels[n - 1] = d;
                return d;
            }

            // Design pass 2 (user feedback): one pad where the GDD had two or three, obstacles added, level 8 needs the top panel first.
            var l = L(1, "Free the Baby Bear", "Hit the red target to lower the baby bear's basket.", "Pull the ball back and let go. The target only works on a bounced ball, so use the purple pad!",
                "First Bounce", RewardKind.Sticker, new[] { AnimalKind.Bear }, 250f, EscapeKind.Basket);
            l.pads = new[] { Pad(540, 520, 210, 20, .86f, PadColor.Purple) };
            l.targets = new[] { Tgt("t", 850, 400, 44) };   // clear of the basket's way down

            l = L(2, "Free the Baby Deer", "Reach the target that opens the deer's cage.", "Only one pad, and it is high up. Try a different pull strength and direction.",
                "Double Bounce", RewardKind.Sticker, new[] { AnimalKind.Deer }, 250f, EscapeKind.Cage);
            l.pads = new[] { Pad(560, 410, 190, 20, .86f, PadColor.Purple) };
            l.targets = new[] { Tgt("t", 1000, 410, 44) };

            l = L(3, "Free the Baby Otter", "Send the ball through the gap between the crates and the beam.", "Bounce on the pad, then thread the ball through the small gap.",
                "Bounce Explorer", RewardKind.Sticker, new[] { AnimalKind.Otter }, 230f, EscapeKind.Basket);
            l.pads = new[] { Pad(470, 520, 190, 20, .9f, PadColor.Orange) };
            l.blocks = new[] { Blk(690, 625, 80, 110, .5f), Blk(690, 315, 80, 290, .5f) };
            l.targets = new[] { Tgt("t", 830, 505, 46) };   // left of the basket's way down, above where the freed otter lands

            l = L(4, "Free the Baby Goat", "Bounce past the moving beam and hit the goat's target.", "One pad. Watch the moving beam, then let go when the way is clear.",
                "Perfect Timing", RewardKind.Sticker, new[] { AnimalKind.Goat }, 250f, EscapeKind.Cage);
            l.pads = new[] { Pad(520, 520, 170, 20, .86f, PadColor.Purple) };
            l.barriers = new[] { Blk(860, 430, 34, 230, .55f, Mv(MoveAxis.Y, 330, 520, 2.6f, .7f)) };
            l.targets = new[] { Tgt("t", 1025, 470, 44) };   // clear of the cage cliff

            l = L(5, "Free the Baby Fox", "Hit target 1 to raise the pad, then target 2 to open the cage.", "Hit target 1 first. The second pad will rise, then a new ball loads.",
                "Bounce Rescue Hero", RewardKind.Badge, new[] { AnimalKind.Fox }, 250f, EscapeKind.Cage);
            l.pads = new[] { Pad(420, 520, 190, 20, .86f, PadColor.Purple), Pad(730, 560, 180, 20, .86f, PadColor.Orange, default, Lift(820, 560)) };
            l.barriers = new[] { Blk(880, 430, 34, 200, .55f, Mv(MoveAxis.Y, 350, 510, 2.6f, .7f)) };
            l.targets = new[] { Tgt("t1", 640, 380, 40, 1), Tgt("t2", 1010, 480, 42, 2, "t1") };
            l.finalTarget = "t2";

            l = L(6, "Over and Under", "Clear the beam and the roof to reach the otter's target.", "One pad, two obstacles. Lob the ball over the beam and under the roof.",
                "Triple Bounce", RewardKind.Sticker, new[] { AnimalKind.Otter }, 250f, EscapeKind.Basket);
            l.pads = new[] { Pad(440, 540, 150, 20, .86f, PadColor.Purple) };
            l.blocks = new[] { Blk(720, 550, 60, 250, .5f), Blk(880, 240, 160, 40, .5f) };
            l.targets = new[] { Tgt("t", 838, 480, 48) };   // clear of the crane's basket and the freed otter

            l = L(7, "Catch the Moving Pad", "Intercept the moving pad and clear the tall beam.", "Only the moving pad bounces. Pick your moment, then clear the beam.",
                "Moving Pad Pilot", RewardKind.Sticker, new[] { AnimalKind.Fox }, 250f, EscapeKind.Cage);
            l.pads = new[] { Pad(420, 500, 160, 20, .86f, PadColor.Blue, Mv(MoveAxis.X, 320, 540, 3.2f, 1.0f)) };
            l.blocks = new[] { Blk(640, 620, 70, 90, .5f), Blk(800, 440, 36, 260, .5f) };
            l.targets = new[] { Tgt("t", 1010, 430, 44) };

            l = L(8, "Bounce Back to the Target", "Hit the steel beam up high first, then the target.", "The target only works after the ball has hit the slanted beam at the top.",
                "Bank Shot", RewardKind.Sticker, new[] { AnimalKind.Goat }, 250f, EscapeKind.Basket);
            l.pads = new[] { Pad(470, 520, 190, 20, .86f, PadColor.Purple) };
            l.panels = new[] { Pad(780, 180, 400, 22, .8f, PadColor.Blue, default, default, .25f) };
            l.targets = new[] { Tgt("t", 700, 500, 60) };
            l.requirePanelHit = true;

            l = L(9, "Hit the Moving Target", "Intercept the deer's moving target.", "One pad. Two things move, so pick a moment for the ball to meet the target.",
                "Perfect Intercept", RewardKind.Sticker, new[] { AnimalKind.Deer }, 250f, EscapeKind.Cage);
            l.pads = new[] { Pad(640, 540, 150, 20, .86f, PadColor.Purple) };
            l.barriers = new[] { Blk(830, 440, 36, 200, .55f, Mv(MoveAxis.X, 790, 880, 2.6f, .5f)) };
            l.targets = new[] { Tgt("t", 1000, 440, 44, 0, null, Mv(MoveAxis.Y, 340, 520, 2.8f, .8f)) };

            l = L(10, "The Big Rescue", "Hit target 1, then target 2, to free the baby bear.", "Target 1 first. Then catch the moving pad and pass the beam for target 2.",
                "Master Bounce Rescuer", RewardKind.Badge, new[] { AnimalKind.Bear }, 250f, EscapeKind.Cage);   // always one animal per level
            l.pads = new[] { Pad(370, 520, 170, 20, .86f, PadColor.Purple), Pad(800, 530, 130, 20, .86f, PadColor.Blue, Mv(MoveAxis.X, 740, 880, 2.6f, 1.0f)) };
            l.barriers = new[] { Blk(960, 450, 34, 190, .55f, Mv(MoveAxis.Y, 350, 520, 2.6f, .7f)) };
            l.targets = new[] { Tgt("t1", 560, 370, 38, 1), Tgt("t2", 1035, 470, 40, 2, "t1") };   // right of the moving beam's path
            l.finalTarget = "t2";

            foreach (LevelData d in levels) EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();
            return levels;
        }

        // Opening story: the user's storyboard panels 01-03 (BounceGameAssets), drawn over the story BG.
        // The ending picture (outro_1) is still made from the game art by Docs/Tools/make_story_art.py.
        private const string StoryArt = "Assets/ImportedAssets/0GameAssets/BounceToRescue/Story/";

        // Captions match the voice lines slide1-3 / outro1 in AudioXL (Docs/Tools/make_audio_script.py).
        private static StoryData BuildStory() => BuildStoryData("BounceToRescueStory", new (string, string)[]
        {
            (ArtSrc + "01.png", "Oh no! Our baby animal friends are stuck in cages and baskets!"),
            (ArtSrc + "02.png", "Hit the red target to set a friend free. It turns green when you hit it!"),
            // for a 4-year-old: the dots are the "trajectory" (aiming means moving the ball until the dots point at the pad)
            (ArtSrc + "03.png", "Pull the ball back and look at the little dots. They show where it will fly! Move it until the dots point at the pad, then let go!"),
        });

        // Ending story: after the last rescue, before the game-end panel.
        private static StoryData BuildOutro() => BuildStoryData("BounceToRescueOutro", new (string, string)[]
        {
            (StoryArt + "outro_1.png", "Hooray! All the baby animals are free! You are a Bounce Rescue Hero!"),
        });

        private static readonly Color StoryInk = new Color32(0x4A, 0x22, 0x00, 255);
        private const string StoryBg = "Assets/ImportedAssets/StoryMode/UI_BGs_0005.png";

        private static StoryData BuildStoryData(string assetName, (string fg, string caption)[] slides)
        {
            var story = CreateOrReplace<StoryData>(DataFolder + "/" + assetName + ".asset");
            story.slides = new StorySlide[slides.Length];
            for (int i = 0; i < slides.Length; i++)
            {
                story.slides[i] = new StorySlide
                {
                    backgroundSprite = SpriteAt(StoryBg),   // the story prefab's own orange BG (not the game BG)
                    foregroundSprite = SpriteAt(slides[i].fg),
                    captionText = slides[i].caption,
                    displayDuration = slides[i].caption.Length > 90 ? 7f : 4.5f,   // long lines stay up until they have been said
                    transitionIn = SlideTransitionType.FadeIn,
                    transitionOut = SlideTransitionType.FadeOut
                };
            }
            story.isSkippable = true;
            EditorUtility.SetDirty(story);
            return story;
        }
        #endregion

        #region Hierarchy
        private class Refs
        {
            public RectTransform playArea, hud, topBar, course, hand;
            public CourseView courseView; public MechanismView mechanism; public CourseCamera introCamera; public LaunchDragHandle dragHandle; public Image dragArea;
            public Button backButton;
            public GameObject stagesRoot;
            public TextMeshProUGUI livesText;
            public RectTransform livesPanel, livesHeart;
            public Image[] pipFill; public Image flag;
                        public RectTransform confettiLayer; public ConfettiBurst confetti;
            public GameManager gameManager; public LevelManager levelManager; public SoundManager soundManager;
            public BounceMissionController mission; public TutorialController tutorial; public HUDController hudController;
            public StoryController story;
        }

        private const float IconSize = 115f, TopBarH = 124f;

        private static void BuildCanvas(Transform canvas, Transform backButton, Refs r)
        {
            // BGPanel: a plain fill behind everything (grass-coloured, so nothing ever shows black on odd screens).
            RectTransform bgPanel = Stretch(Node("BGPanel", canvas));
            Image fill = Img("Background", bgPanel, null, Vector2.zero, Vector2.zero);
            Stretch(fill.rectTransform);
            fill.color = new Color32(0x8F, 0xD8, 0xFF, 255);

            // The park picture lives inside the PlayArea so the ground always lines up with the course (also when tablets
            // scale it); its extended edges cover the rest of any screen.
            RectTransform levelMain = Stretch(Node("LevelMain", canvas));
            r.introCamera = levelMain.gameObject.AddComponent<CourseCamera>();   // the level intro zooms / pans LevelMain (not the HUD)
            r.playArea = Node("PlayArea", levelMain, Vector2.zero, new Vector2(1280, 720));
            // The user's BG (16:9) scaled to cover the extended picture area; the field below the fence holds the course ground.
            Sprite bg = gameBg;
            // BackgroundCover sizes it at play time to just cover the screen (its own aspect, bottom on the screen's bottom).
            Image arenaBg = Img("ArenaBackground", r.playArea, bg, Vector2.zero, new Vector2(1280f, 720f));
            arenaBg.gameObject.AddComponent<BackgroundCover>();
            // Drifting clouds: the user's two soft white clouds (Clouds/cloud_a + cloud_b; aspect kept, some mirrored)
            // between the picture and the course; the layer is as wide as the picture.
            RectTransform clouds = Node("Clouds", r.playArea, Vector2.zero, new Vector2(PlaceholderArtGenerator.BgW, 720));
            var drift = clouds.gameObject.AddComponent<CloudDrift>();
            const string CloudDir = "Assets/ImportedAssets/0GameAssets/BounceToRescue/Clouds/";
            BindArray(drift, "sprites", SpriteAt(CloudDir + "cloud_a.png"), SpriteAt(CloudDir + "cloud_b.png"));
            var dso = new SerializedObject(drift);
            dso.FindProperty("heightRange").vector2Value = new Vector2(38f, 64f);   // small clouds
            dso.ApplyModifiedPropertiesWithoutUndo();
            r.course = Stretch(Node("Course", r.playArea));
            r.courseView = r.course.gameObject.AddComponent<CourseView>();
            r.mechanism = r.course.gameObject.AddComponent<MechanismView>();

            Image drag = r.dragArea = Img("DragArea", r.playArea, null, Vector2.zero, Vector2.zero, raycast: true);
            Stretch(drag.rectTransform);
            drag.color = new Color(1f, 1f, 1f, 0f);
            r.dragHandle = drag.gameObject.AddComponent<LaunchDragHandle>();

            Image hand = Img("TutorialHand", r.playArea, S(NewUI + "TutorialHand.png"), Vector2.zero, new Vector2(120, 120));
            hand.rectTransform.pivot = new Vector2(0.38f, 0.97f);
            r.hand = hand.rectTransform;

            BuildHud(canvas, backButton, r);
            r.confettiLayer = Stretch(Node("ConfettiLayer", canvas));
            r.confetti = r.confettiLayer.gameObject.AddComponent<ConfettiBurst>();
            // Particle Image confetti (AssetKits, Confetti.png): fullscreen paper rain from both top corners, started on the win.
            var fx = AssetDatabase.LoadAssetAtPath<GameObject>(ConfettiPrefab);
            GameObject fxInstance = fx != null ? (GameObject)PrefabUtility.InstantiatePrefab(fx, r.confettiLayer) : null;
            if (fxInstance != null)
            {
                foreach (Graphic g in fxInstance.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                fxInstance.SetActive(false);
            }
            else Debug.LogError("Missing confetti prefab " + ConfettiPrefab);
            BindArray(r.confetti, "effects", fxInstance);
        }

        private static void BuildHud(Transform canvas, Transform backButton, Refs r)
        {
            r.hud = Stretch(Node("HUD", canvas));
            // No SafeAreaFitter: the HUD is placed by hand and must never move or resize at runtime.

            // One row: back (left), lives (right), at the top of the safe area.
            r.topBar = Node("TopBar", r.hud, Vector2.zero, new Vector2(0, TopBarH));
            r.topBar.anchorMin = new Vector2(0f, 1f); r.topBar.anchorMax = new Vector2(1f, 1f); r.topBar.pivot = new Vector2(0.5f, 1f);
            r.topBar.anchoredPosition = Vector2.zero;
            r.topBar.sizeDelta = new Vector2(0f, TopBarH);

            backButton.SetParent(r.topBar, false);
            backButton.name = "PlayschoolBackButton";
            var backImg = backButton.GetComponent<Image>();
            backImg.sprite = S(NewUI + "BackButton.png");
            backImg.preserveAspect = true;
            var backRt = (RectTransform)backButton;
            backRt.anchorMin = backRt.anchorMax = new Vector2(0f, 0.5f); backRt.pivot = new Vector2(0f, 0.5f);
            backRt.anchoredPosition = new Vector2(60f, -50f);   // user-tuned in the scene
            backRt.sizeDelta = Fit(backImg.sprite, new Vector2(IconSize, IconSize));
            r.backButton = backButton.GetComponent<Button>();

            // Lives (top-right, as in Melt The Ice): a heart and the lives left (3 per level, only go down).
            Image lives = Sliced("LivesPanel", r.topBar, S(PillWide), Vector2.zero, new Vector2(250, 115), 230f / 115f);   // user-tuned size
            lives.rectTransform.anchorMin = lives.rectTransform.anchorMax = lives.rectTransform.pivot = new Vector2(1f, 0.5f);
            lives.rectTransform.anchoredPosition = new Vector2(-75f, -50f);   // user-tuned
            r.livesPanel = lives.rectTransform;
            r.livesHeart = Img("Heart", lives.rectTransform, S(NewUI + "lifebutton.png"), new Vector2(-50, 0), new Vector2(84, 84)).rectTransform;
            r.livesText = Txt("Count", lives.rectTransform, "3", new Vector2(50, 0), new Vector2(100, 100), 65, Ink);

            BuildStages(r);
        }

        // Levels 5 and 10: two numbered target pips and the finish flag (shown only on those levels).
        private static void BuildStages(Refs r)
        {
            Image bar = Sliced("Stages", r.hud, S(PillWide), Vector2.zero, new Vector2(360, 84), 230f / 84f);
            bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = bar.rectTransform.pivot = new Vector2(0.5f, 1f);
            bar.rectTransform.anchoredPosition = new Vector2(0f, -(TopBarH + 6f));
            r.stagesRoot = bar.gameObject;
            r.pipFill = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                Image pipBg = Img("Pip" + (i + 1), bar.rectTransform, P("ui_circle"), new Vector2(-105 + i * 105, 0), new Vector2(56, 56));
                pipBg.color = new Color32(0x1C, 0x33, 0x66, 255);
                Image fill = Img("Fill", pipBg.rectTransform, P("ui_circle"), Vector2.zero, new Vector2(44, 44));
                r.pipFill[i] = fill;
                Txt("Number", fill.rectTransform, (i + 1).ToString(), Vector2.zero, new Vector2(44, 44), 30, new Color32(0x2B, 0x21, 0x50, 255));
                Img("Arrow", bar.rectTransform, P("ui_triangle"), new Vector2(-52 + i * 105, 0), new Vector2(22, 22)).color = new Color32(0x6B, 0x8F, 0xC9, 255);
            }
            Image flagBg = Img("FlagBg", bar.rectTransform, P("ui_circle"), new Vector2(105, 0), new Vector2(56, 56));
            flagBg.color = new Color32(0x1C, 0x33, 0x66, 255);
            Image pole = Img("Pole", flagBg.rectTransform, null, new Vector2(-8, 0), new Vector2(4, 30));
            pole.color = Color.white;
            r.flag = Img("Flag", flagBg.rectTransform, P("ui_triangle"), new Vector2(4, 6), new Vector2(22, 22));
            r.flag.color = new Color32(0x9F, 0xC8, 0xF5, 255);
        }

        #endregion

        #region Scripts + wiring
        private static void BuildScripts(Refs r)
        {
            Transform scripts = new GameObject("Scripts").transform;
            T Add<T>(string name) where T : Component
            {
                var go = new GameObject(name);
                go.transform.SetParent(scripts, false);
                return go.AddComponent<T>();
            }
            r.gameManager = Add<GameManager>("GameManager");
            r.levelManager = Add<LevelManager>("LevelManager");
            r.mission = Add<BounceMissionController>("BounceMissionController");
            r.tutorial = Add<TutorialController>("TutorialController");
            r.soundManager = Add<SoundManager>("SoundManager");

            // Music + SFX: clips reused from the earlier Playschool games (mostly Melt The Ice), in ImportedAssets/00Sounds.
            AudioSource bgm = new GameObject("BGMSource").AddComponent<AudioSource>();
            bgm.transform.SetParent(r.soundManager.transform, false);
            bgm.loop = true; bgm.playOnAwake = false; bgm.volume = 0.45f;
            AudioSource sfx = new GameObject("SFXSource").AddComponent<AudioSource>();
            sfx.transform.SetParent(r.soundManager.transform, false);
            sfx.playOnAwake = false;
            Bind(r.soundManager, ("bgmSource", bgm), ("sfxSource", sfx));
            bgm.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + "bgm_arcade.mp3");   // Melt The Ice's music
            var so = new SerializedObject(r.soundManager);
            SerializedProperty list = so.FindProperty("sfxData");
            list.arraySize = SfxClips.Length;
            for (int i = 0; i < SfxClips.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("type").enumValueIndex = (int)SfxClips[i].type;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxClips[i].path);
                if (clip == null) Debug.LogError("Missing SFX clip " + SfxClips[i].path);
                e.FindPropertyRelative("clip").objectReferenceValue = clip;
                e.FindPropertyRelative("volume").floatValue = SfxClips[i].volume;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const string SoundDir = "Assets/ImportedAssets/00Sounds/";
        // Each SFX and where its clip came from (listed in the Audio Script .md, section 5).
        private static readonly (SoundManager.SfxType type, string path, float volume)[] SfxClips =
        {
            (SoundManager.SfxType.Click, SoundDir + "sfx_button_click.mp3", 0.8f),           // Melt The Ice
            (SoundManager.SfxType.Pull, SoundDir + "sfx_pull_stretch.mp3", 0.6f),            // Robot Rescue: Magnet Grab 01
            (SoundManager.SfxType.Launch, SoundDir + "sfx_sling_launch.mp3", 0.8f),          // Tug Of War: Shoot
            (SoundManager.SfxType.PadBounce, SoundDir + "sfx_paddle_bounce.mp3", 0.9f),      // Melt The Ice
            (SoundManager.SfxType.BlockThud, SoundDir + "sfx_bumper_knock.wav", 0.8f),       // Melt The Ice
            (SoundManager.SfxType.PanelClang, SoundDir + "sfx_beam_clang_1.mp3", 0.7f),      // Robot Rescue: Empty hit 01
            (SoundManager.SfxType.PanelClang, SoundDir + "sfx_beam_clang_2.mp3", 0.7f),      // Robot Rescue: Empty hit 02
            (SoundManager.SfxType.TargetClick, "Assets/Epic Toon FX/Sound/etfx_target_hit.wav", 0.8f),
            (SoundManager.SfxType.Miss, SoundDir + "sfx_miss.mp3", 0.7f),                    // Melt The Ice
            (SoundManager.SfxType.Reload, SoundDir + "sfx_sparkle.wav", 0.5f),               // Melt The Ice
            (SoundManager.SfxType.LiftMotor, SoundDir + "sfx_gate_sparkle.wav", 0.7f),       // Melt The Ice
            (SoundManager.SfxType.MechanismMotor, SoundDir + "sfx_latch.mp3", 0.9f),         // Melt The Ice: the cage unlocks
            (SoundManager.SfxType.LeverPull, SoundDir + "sfx_lever_pull.mp3", 0.9f),         // Coin Hunt: Pin Pulled
            (SoundManager.SfxType.Cheer, SoundDir + "sfx_kids_cheer.mp3", 0.8f),             // Melt The Ice
            (SoundManager.SfxType.Confetti, SoundDir + "sfx_confetti.wav", 0.8f),            // Melt The Ice
            (SoundManager.SfxType.StageDone, SoundDir + "sfx_switch_chime.mp3", 0.8f),       // Melt The Ice: target one done
        };

        private static void SetupStory(StoryData story, StoryData outro, Refs r)
        {
            GameObject root = FindRoot("StoryCanvas_Root");
            if (root == null) return;
            r.story = root.GetComponent<StoryController>();
            Bind(r.story, ("storyData", story), ("outroData", outro));
            root.GetComponent<Canvas>().sortingOrder = 10;
            ConfigureScaler(root.GetComponent<CanvasScaler>());
            foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true)) t.font = font;

            // Landscape layout, all on top of the park background: the storyboard picture (aspect kept) in the middle,
            // the caption straight on the BG under it (no card), dots under that.
            Transform fg = FindDeep(root.transform, "Image_Foreground");
            if (fg != null)
            {
                var rt = (RectTransform)fg;
                // as large as fits, centred, in the space above the caption (fractions of the screen: right on every aspect)
                rt.anchorMin = new Vector2(0.06f, 0.24f); rt.anchorMax = new Vector2(0.94f, 0.92f);   // equal gaps above and below
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var img = fg.GetComponent<Image>();
                img.preserveAspect = true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(rt);
                PrefabUtility.RecordPrefabInstancePropertyModifications(img);
            }
            Transform cap = FindDeep(root.transform, "Caption_BG");
            if (cap != null)
            {
                var rt = (RectTransform)cap;
                rt.anchorMin = new Vector2(0.1f, 0.02f); rt.anchorMax = new Vector2(0.9f, 0.2f);   // the bottom strip under the panel
                rt.pivot = new Vector2(0.5f, 0f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var card = cap.GetComponent<Image>();
                if (card != null)
                {
                    card.color = new Color(1f, 1f, 1f, 0f);   // invisible: the text is drawn on the game BG
                    PrefabUtility.RecordPrefabInstancePropertyModifications(card);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(rt);
            }
            Transform capText = FindDeep(root.transform, "Text_Caption");
            if (capText != null)
            {
                var t = capText.GetComponent<TextMeshProUGUI>();
                t.font = font;
                t.color = StoryInk;   // dark brown: readable on the orange story BG
                t.enableAutoSizing = true; t.fontSizeMin = 30; t.fontSizeMax = 54;
                t.alignment = TextAlignmentOptions.Center;
                t.textWrappingMode = TextWrappingModes.Normal;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
            Transform dots = FindDeep(root.transform, "Panel_SlideDots");
            if (dots != null)
            {
                var rt = (RectTransform)dots;
                rt.anchorMin = new Vector2(0.35f, 0.02f); rt.anchorMax = new Vector2(0.65f, 0.06f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }

            Transform skip = FindDeep(root.transform, "Button_Skip");
            if (skip != null)
            {
                var skipImg = skip.GetComponent<Image>();
                skipImg.sprite = S(NewUI + "skip1.png");
                skipImg.type = Image.Type.Simple;
                skipImg.color = Color.white;
                skipImg.preserveAspect = true;
                // its position / size are the user's (set by hand in the scene): never touched here
                PrefabUtility.RecordPrefabInstancePropertyModifications(skipImg);
                foreach (TextMeshProUGUI t in skip.GetComponentsInChildren<TextMeshProUGUI>(true)) t.gameObject.SetActive(false);
                var oldFitter = skip.GetComponent<SafeAreaFitter>();
                if (oldFitter != null) Object.DestroyImmediate(oldFitter);
            }
            foreach (Image img in root.GetComponentsInChildren<Image>(true))
            {
                if (img.type != Image.Type.Simple || img.transform == skip) continue;
                var rt = img.rectTransform;
                bool fullScreen = rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one;
                if (img.name.Contains("Background") && fullScreen) Envelope(img);
                else if (img.sprite != null || img.name == "Image_Foreground") img.preserveAspect = true;
            }
            root.SetActive(false); // LevelManager turns it on for a first launch
        }

        private static void WireAll(Refs r, LevelData[] levels, GameObject mainCanvas)
        {
            Bind(r.gameManager, ("levelManager", r.levelManager), ("soundManager", r.soundManager), ("missionController", r.mission));
            Bind(r.levelManager, ("playSchoolBackButton", r.backButton), ("storyController", r.story),
                ("winLosePanelFallbackPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(WinLosePrefab)));
            BindArray(r.levelManager, "levels", levels);

            Bind(r.mission, ("course", r.courseView), ("mechanism", r.mechanism), ("hud", r.hudController),
                ("confetti", r.confetti), ("tutorial", r.tutorial), ("introCamera", r.introCamera));
            Bind(r.introCamera, ("course", r.courseView));
            Bind(r.courseView, ("playArea", r.playArea), ("course", r.course),
                ("rounded", P("ui_rounded")), ("circle", P("ui_circle")), ("triangle", P("ui_triangle")), ("fontAsset", font));
            // The user's game art only (BounceGameAssets): ball, slingshot, towers, pads, beam, crate, targets, full-body animals.
            Bind(r.courseView, ("ballSprite", GameArt("Ball")), ("slingshot", GameArt("Slingshot")),
                ("towerBody", SoilArt()), ("towerTop", GameArt("Tower top")),
                ("padPurple", GameArt("Bounce pad")), ("padTrampoline", GameArt("Bounce pad 2")),
                ("steelBeam", GameArt("Steel Beam", new Vector4(64, 0, 64, 0))), ("woodBox", GameArt("Wooden box", new Vector4(70, 72, 70, 72))),
                ("targetRed", GameArt("Target red")), ("targetGreen", GameArt("Target green")),
                ("pole", GameArt("Pole")), ("basket", GameArt("Basket")), ("lever", GameArt("Lever")), ("rope", RopeArt()));
            // Ground: only the user's art (Soil Texture dirt, Tower top on the cliffs, spring under every pad); nothing generated.
            // the user's Soil Texture is the dirt of every tower / cliff / lift pole (tiled)
            Bind(r.courseView, ("cliffDirt", SoilArt()), ("springCoil", GameArt("spring")),
                ("shadowTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Epic Toon FX/Textures/circle_soft.png")));   // soft ground shadows   // cliff top = the user's Tower top
            BindArray(r.courseView, "animals", GameArt("bear baby 1"), GameArt("Deer fole"), GameArt("otter baby 1"), GameArt("Goat lamb"), GameArt("Fox pup"));   // full-body animals
            Bind(r.mechanism, ("cageTop", GameArt("cage top")), ("cageBottom", GameArt("cage bottom")),
                ("scaffold", GameArt("Wooden X-Braced Scaffolding Tower")));   // the user's cage + tower
            Bind(r.mechanism, ("course", r.courseView), ("shine", SpriteAt("Assets/AssetKits/ParticleImage/Demo/Sprites/GlowRays.png")));   // same rays as Animal Claw
            Bind(r.dragHandle, ("mission", r.mission));
            Bind(r.tutorial, ("mission", r.mission), ("course", r.courseView), ("playArea", r.playArea), ("hand", r.hand));


            // HUD / reward components sit on their panels.
            r.hudController = r.hud.gameObject.AddComponent<HUDController>();
            Bind(r.hudController, ("livesPanel", r.livesPanel), ("heart", r.livesHeart), ("livesText", r.livesText), ("stagesRoot", r.stagesRoot), ("flag", r.flag));
            BindArray(r.hudController, "pipFill", r.pipFill[0], r.pipFill[1]);
            Bind(r.mission, ("hud", r.hudController));


            TabSwitcher tab = mainCanvas.GetComponent<TabSwitcher>() ?? mainCanvas.AddComponent<TabSwitcher>();
            Bind(tab, ("canvasRect", (RectTransform)mainCanvas.transform));
            BindArray(tab, "scaleTargets", r.playArea);
            var tso = new SerializedObject(tab);
            tso.FindProperty("designSize").vector2Value = new Vector2(1920f, 1080f);
            tso.ApplyModifiedPropertiesWithoutUndo();

            foreach (TextMeshProUGUI t in mainCanvas.GetComponentsInChildren<TextMeshProUGUI>(true)) t.font = font;

            // Start states
            r.hand.gameObject.SetActive(false);
            r.stagesRoot.SetActive(false);
        }

        private static void ArrangeRoots()
        {
            string[] order = { "Others", "MainCanvas", "StoryCanvas_Root", "Scripts" };
            for (int i = 0; i < order.Length; i++)
            {
                GameObject go = FindRoot(order[i]);
                if (go != null) go.transform.SetSiblingIndex(i);
            }
        }

        private static GameObject FindRoot(string name)
        {
            foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == name) return go;
            return null;
        }
        #endregion

        #region Aspect audit
        [MenuItem("Tools/Bounce To Rescue/Audit Image Aspects")]
        public static void AuditMenu() => Debug.Log(AuditAspects());

        public static string AuditAspects()
        {
            var sb = new StringBuilder("[Aspect audit] ");
            int bad = 0, checkedCount = 0;
            foreach (string rootName in new[] { "MainCanvas", "StoryCanvas_Root" })
            {
                GameObject root = FindRoot(rootName);
                if (root == null) continue;
                foreach (Image img in root.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite == null || img.type == Image.Type.Sliced || img.type == Image.Type.Tiled) continue;
                    if (img.GetComponent<AspectRatioFitter>() != null) continue;
                    checkedCount++;
                    Vector2 size = img.rectTransform.rect.size;
                    if (size.x <= 0 || size.y <= 0) continue;
                    float spriteAspect = img.sprite.rect.width / img.sprite.rect.height;
                    float rectAspect = size.x / size.y;
                    if (Mathf.Abs(rectAspect - spriteAspect) / spriteAspect > 0.02f && !img.preserveAspect)
                    {
                        sb.Append($"\n  {Path(img.transform)} rect {rectAspect:0.00} vs sprite {spriteAspect:0.00} STRETCHED");
                        bad++;
                    }
                }
            }
            sb.Insert(0, bad == 0 ? $"OK - {checkedCount} images, none stretched." : $"{bad} stretched image(s).");
            return sb.ToString();
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
        #endregion

        #region Helpers
        private static RectTransform Node(string name, Transform parent, Vector2? pos = null, Vector2? size = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos ?? Vector2.zero;
            rt.sizeDelta = size ?? new Vector2(100, 100);
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static void Corner(RectTransform rt, Vector2 anchor, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
        }

        private static Image Img(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 box, bool raycast = false)
        {
            RectTransform rt = Node(name, parent, pos, sprite != null ? Fit(sprite, box) : box);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = sprite != null;
            img.raycastTarget = raycast;
            return img;
        }

        private static Image Sliced(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, float pixelsPerUnitMultiplier)
        {
            RectTransform rt = Node(name, parent, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            img.raycastTarget = false;
            return img;
        }

        private static void Envelope(Image img)
        {
            img.preserveAspect = false;
            var fitter = img.GetComponent<AspectRatioFitter>() ?? img.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = img.sprite != null ? img.sprite.rect.width / img.sprite.rect.height : 16f / 9f;
        }

        private static TextMeshProUGUI Txt(string name, Transform parent, string text, Vector2 pos, Vector2 size, float fontSize, Color colour)
        {
            RectTransform rt = Node(name, parent, pos, size);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.color = colour;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static void Bind(Object target, params (string name, Object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var p = so.FindProperty(name);
                if (p == null) { Debug.LogError($"{target.GetType().Name}: no field '{name}'"); continue; }
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindArray(Object target, string name, params Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogError($"{target.GetType().Name}: no array '{name}'"); return; }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        #endregion
    }
}
#endif
