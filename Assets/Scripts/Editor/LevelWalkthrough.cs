#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace tmkoc.bouncetorescue.EditorTools
{
    /// <summary>
    /// Play-mode regression: plays all ten levels through the real mission controller (TestShoot, win, reward, win panel,
    /// auto-continue, outro) with shots found live from the simulator, then reports. Tools > Bounce To Rescue > Run Walkthrough.
    /// The result is logged as "[Walkthrough] ..." and written to SessionState "B2R_Walkthrough".
    /// </summary>
    [InitializeOnLoad]
    public static class LevelWalkthrough
    {
        private const string Flag = "B2R_WalkthroughRun";
        private static readonly StringBuilder Log = new StringBuilder();
        private static int levelsWon, lastLevel = -1, misses;
        private static double levelStart, lastShot;
        private static bool running;
        private static int errors;
        private static readonly List<string> failed = new List<string>();

        static LevelWalkthrough()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false)) Begin();
                if (s == PlayModeStateChange.ExitingPlayMode) running = false;
            };
        }

        [MenuItem("Tools/Bounce To Rescue/Run Walkthrough")]
        public static void Run()
        {
            SessionState.SetBool(Flag, true);
            SessionState.SetString("B2R_Walkthrough", "running");
            if (EditorApplication.isPlaying) Begin(); else EditorApplication.isPlaying = true;
        }

        private static void Begin()
        {
            SessionState.SetBool(Flag, false);
            Log.Clear(); levelsWon = 0; lastLevel = -1; misses = 0; errors = 0; failed.Clear();
            levelStart = EditorApplication.timeSinceStartup;
            running = true;
            Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            Time.timeScale = 4f;
            Application.runInBackground = true;   // keep playing while the editor window is not focused
        }

        private static void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errors++;
                Log.AppendLine($"  console {type}: {msg}");
            }
        }

        private static void Finish(string why)
        {
            running = false;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Time.timeScale = 1f;
            string result = $"[Walkthrough] {why}. levels won {levelsWon}/10, console errors {errors}, failed: {(failed.Count == 0 ? "none" : string.Join(",", failed))}\n{Log}";
            SessionState.SetString("B2R_Walkthrough", result);
            Debug.Log(result);
            EditorApplication.isPlaying = false;
        }

        private static void Tick()
        {
            if (!running) return;
            var gm = GameManager.Instance;
            if (gm == null) return;
            var m = FindObjectOfMission();
            if (m == null || m.Data == null) return;
            double now = EditorApplication.timeSinceStartup;

            int idx = int.Parse(m.Data.name.Substring(5)) - 1;
            if (idx != lastLevel)
            {
                if (lastLevel >= 0) { levelsWon++; Log.AppendLine($"  level {lastLevel + 1} ok ({now - levelStart:0.0}s real, {misses} misses)"); }
                lastLevel = idx; levelStart = now; misses = 0; lastShot = 0;
                // The game resumes from the saved level, so keep going through the wrap until every level has been won once.
                if (levelsWon >= 10) { Finish("all 10 levels won (game end reached and wrapped)"); return; }
            }
            if (now - levelStart > 60.0)
            {
                failed.Add((idx + 1).ToString());
                Log.AppendLine($"  level {idx + 1} TIMEOUT state={m.State} done={m.DoneTargets.Count} active={m.LevelActive}");
                Finish("timeout");
                return;
            }
            if (m.IntroPlaying) { m.SkipIntro(); return; }   // the intro is checked by hand; the walkthrough taps through it
            if (m.State != BounceMissionController.BallState.Ready || !m.LevelActive || m.IsPaused || m.IsWinning) return;
            if (now - lastShot < 0.05) return;

            LevelData d = m.Data;
            string goal = d.Staged && m.DoneTargets.Count == 0 ? d.targets[0].id : d.finalTarget;
            // try the stored hint first, then a coarse search, using the live sim time so moving parts line up
            var sim = m.Sim;
            HintShot h = m.CurrentHint;
            float lead = 0.02f;
            if (sim.Simulate(h.angleDeg, h.power, m.SimTime + lead, m.Lift, m.DoneTargets, goal).hitGoal)
            { Shoot(m, h.angleDeg, h.power); return; }
            for (float a = 10f; a <= 85f; a += 3f)
                for (float p = 0.3f; p <= 1f; p += 0.05f)
                    if (sim.Simulate(a, p, m.SimTime + lead, m.Lift, m.DoneTargets, goal).hitGoal) { Shoot(m, a, p); return; }
        }

        private static void Shoot(BounceMissionController m, float a, float p)
        {
            lastShot = EditorApplication.timeSinceStartup;
            m.TestShoot(a, p);
        }

        private static BounceMissionController cached;
        private static BounceMissionController FindObjectOfMission()
        {
            if (cached == null) cached = Object.FindFirstObjectByType<BounceMissionController>();
            return cached;
        }
    }
}
#endif
