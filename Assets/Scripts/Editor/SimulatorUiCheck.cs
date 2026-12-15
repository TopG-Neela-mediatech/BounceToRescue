#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue.EditorTools
{
    /// <summary>
    /// Dev tool (adapted from Sonu's Little Butterfly): drives the Device Simulator and checks the layout per device:
    /// HUD / gameplay overlaps, off-screen elements and notch (safe area) intrusions. Use in play mode.
    ///   Tools > Bounce To Rescue > Simulator UI Check (current device)
    ///   Tools > Bounce To Rescue > Simulator UI Sweep (phones + tablets)  -> report + PNG per device in Temp/SimulatorCaptures
    /// </summary>
    public static class SimulatorUiCheck
    {
        const BindingFlags BF = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // Paths under MainCanvas. HUD items must stay inside the safe area.
        static readonly string[] HudPaths = { "HUD/TopBar/PlayschoolBackButton", "HUD/TopBar/LivesPanel", "HUD/Stages" };
        static readonly string[] PlayPaths =
        {
            "LevelMain/PlayArea",
        };

        static object Main()
        {
            var wt = Type.GetType("UnityEditor.DeviceSimulation.SimulatorWindow, UnityEditor.DeviceSimulatorModule");
            if (wt == null) return null;
            var windows = Resources.FindObjectsOfTypeAll(wt);
            var w = windows.Length > 0 ? (EditorWindow)windows[0] : EditorWindow.GetWindow(wt);
            return wt.GetProperty("main", BF)?.GetValue(w);
        }

        public static string SetDevice(int index)
        {
            var main = Main();
            if (main == null) return "Device Simulator not available";
            main.GetType().GetProperty("deviceIndex", BF).SetValue(main, index);
            return DeviceName(main);
        }

        public static string ListDevices()
        {
            var main = Main();
            if (main == null) return "Device Simulator not available";
            var list = main.GetType().GetProperty("devices", BF)?.GetValue(main) as System.Collections.IEnumerable;
            var sb = new StringBuilder();
            int i = 0;
            if (list != null)
                foreach (var d in list)
                {
                    var info = d.GetType().GetField("deviceInfo", BF)?.GetValue(d);
                    sb.Append(i++).Append(':').Append(info?.GetType().GetField("friendlyName", BF)?.GetValue(info)).Append("  ");
                }
            return sb.ToString();
        }

        static string DeviceName(object main)
        {
            var dev = main.GetType().GetProperty("currentDevice", BF)?.GetValue(main);
            var info = dev?.GetType().GetField("deviceInfo", BF)?.GetValue(dev);
            return info?.GetType().GetField("friendlyName", BF)?.GetValue(info) as string ?? "?";
        }

        public static int[] SweepDevices = { 18, 25, 14, 29, 49, 54, 72, 73, 0, 10 };

        [MenuItem("Tools/Bounce To Rescue/Simulator UI Sweep (phones + tablets)")]
        public static void Sweep()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[SimulatorUiCheck] Enter play mode first."); return; }
            var sb = new StringBuilder("[SimulatorUiCheck] sweep\n");
            int i = 0, wait = 0, frameAtSwitch = 0;
            Application.runInBackground = true; // keep the player loop ticking while the editor is unfocused
            var main = Main();
            int startDevice = main != null ? (int)main.GetType().GetProperty("deviceIndex", BF).GetValue(main) : -1;
            EditorApplication.CallbackFunction step = null;
            step = () =>
            {
                if (!Application.isPlaying) { EditorApplication.update -= step; return; }
                if (wait == 0) { SetDevice(SweepDevices[i]); wait = 1; frameAtSwitch = Time.frameCount; return; }
                // Let a few real frames run so TabSwitcher / SafeAreaFitter react to the new screen.
                if (Time.frameCount - frameAtSwitch < 6) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                sb.Append(Report());
                Capture($"Temp/SimulatorCaptures/{i:00}_{Safe(DeviceName(Main()))}.png");
                wait = 0; i++;
                if (i >= SweepDevices.Length)
                {
                    EditorApplication.update -= step;
                    if (startDevice >= 0) SetDevice(startDevice);
                    Debug.Log(sb.ToString());
                    SessionState.SetString("BounceToRescueSimulatorSweep", sb.ToString());
                }
            };
            EditorApplication.update += step;
        }

        static string Safe(string s) { foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s.Replace(' ', '_'); }

        [MenuItem("Tools/Bounce To Rescue/Simulator UI Check (current device)")]
        static void LogReport() => Debug.Log(Report());

        public static string Report()
        {
            var sb = new StringBuilder();
            var main = Main();
            sb.AppendLine($"{(main != null ? DeviceName(main) : "Game view")}  {Screen.width}x{Screen.height}  safe={Screen.safeArea}  tablet={TabSwitcher.Current}  playScale={TabSwitcher.CurrentScale:0.00}");
            var canvasGo = GameObject.Find("MainCanvas");
            if (canvasGo == null) return sb.Append("MainCanvas not found").ToString();
            Canvas.ForceUpdateCanvases();
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var safe = Screen.safeArea;
            int issues = 0;

            var rects = new List<(string name, Rect r, bool hud)>();
            foreach (var path in HudPaths) Add(canvasGo, path, true, rects);
            foreach (var path in PlayPaths) Add(canvasGo, path, false, rects);
            foreach (var (name, r, hud) in rects)
            {
                if (!Contains(screen, r)) { sb.AppendLine($"  OFFSCREEN {name} {r}"); issues++; }
                else if (hud && !Contains(safe, r)) { sb.AppendLine($"  OUTSIDE SAFE AREA {name} {r}"); issues++; }
            }
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                {
                    if (!rects[i].hud || !rects[j].hud) continue;
                    var o = Intersect(rects[i].r, rects[j].r);
                    if (o.width > 2 && o.height > 2) { sb.AppendLine($"  OVERLAP {rects[i].name} x {rects[j].name} ({o.width:0}x{o.height:0}px)"); issues++; }
                }
            sb.AppendLine(issues == 0 ? "  OK - no issues" : $"  {issues} issue(s)");
            return sb.ToString();
        }

        static void Add(GameObject root, string path, bool hud, List<(string, Rect, bool)> list)
        {
            var t = root.transform.Find(path) as RectTransform;
            if (t == null || !t.gameObject.activeInHierarchy) return;
            // Faded-out elements (e.g. the repair panel during the rescue) are not on screen.
            foreach (var g in t.GetComponentsInParent<CanvasGroup>()) if (g.alpha < 0.05f) return;
            list.Add((t.name, ScreenRect(t), hud));
        }

        /// <summary>Renders the overlay canvases at the simulated screen size; the area outside Screen.safeArea is shaded.</summary>
        public static string Capture(string path, int maxHeight = 900)
        {
            int w = Screen.width, h = Screen.height;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var camGo = new GameObject("SimCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.targetTexture = rt; cam.transform.position = new Vector3(10000, 0, -100);
            var changed = new List<Canvas>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay || !c.gameObject.activeInHierarchy) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 50 - c.sortingOrder * 0.01f;
                changed.Add(c);
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            Rect safe = Screen.safeArea;
            var px = tex.GetPixels32();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (!safe.Contains(new Vector2(x, y))) { var p = px[y * w + x]; px[y * w + x] = new Color32((byte)(p.r / 3 + 80), (byte)(p.g / 3), (byte)(p.b / 3), 255); }
            tex.SetPixels32(px); tex.Apply();
            RenderTexture.active = null;
            foreach (var c in changed) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
            UnityEngine.Object.DestroyImmediate(camGo);
            RenderTexture.ReleaseTemporary(rt);

            float k = Mathf.Min(1f, (float)maxHeight / h);
            if (k < 1f) TextureScale(ref tex, Mathf.RoundToInt(w * k), Mathf.RoundToInt(h * k));
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return path;
        }

        static void TextureScale(ref Texture2D tex, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h);
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var small = new Texture2D(w, h, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, w, h), 0, 0); small.Apply();
            RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            tex = small;
        }

        static Rect ScreenRect(RectTransform t)
        {
            var c = new Vector3[4]; t.GetWorldCorners(c);
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var w in c) { var p = RectTransformUtility.WorldToScreenPoint(null, w); min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 1 && inner.yMin >= outer.yMin - 1 && inner.xMax <= outer.xMax + 1 && inner.yMax <= outer.yMax + 1;
        static Rect Intersect(Rect a, Rect b) { float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin), x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax); return x1 > x0 && y1 > y0 ? Rect.MinMaxRect(x0, y0, x1, y1) : Rect.zero; }
    }
}
#endif
