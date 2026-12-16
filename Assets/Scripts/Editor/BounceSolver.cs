#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace tmkoc.bouncetorescue.EditorTools
{
    /// <summary>
    /// Brute-force solver over the C# physics port: proves every level is winnable and finds a robust demo shot per stage
    /// (the hand/ghost tutorial). Tools > Bounce To Rescue > Solve Hint Shots rewrites the HINTS block in the scene builder.
    /// It runs in small time slices (about 15 ms per editor frame) with a background progress bar, so the editor stays
    /// responsive; Tools > Bounce To Rescue > Cancel Solver stops it.
    /// </summary>
    public static class BounceSolver
    {
        private const string BuilderPath = "Assets/Scripts/Editor/BounceToRescueSceneBuilder.cs";
        private const double SliceMs = 15.0;

        struct Cand { public float angle, power, phase, rate; public int score; }

        private static IEnumerator job;
        private static int progressId = -1;
        private static float progress;

        [MenuItem("Tools/Bounce To Rescue/Solve Hint Shots")]
        public static void SolveAll()
        {
            if (job != null) { Debug.LogWarning("[BounceSolver] already running"); return; }
            job = SolveAllJob();
            progressId = Progress.Start("Bounce To Rescue: solving levels");
            EditorApplication.update += Pump;
        }

        [MenuItem("Tools/Bounce To Rescue/Cancel Solver")]
        public static void Cancel()
        {
            if (job == null) return;
            Stop();
            Debug.Log("[BounceSolver] cancelled");
        }

        public static bool IsRunning => job != null;

        private static void Stop()
        {
            EditorApplication.update -= Pump;
            job = null;
            if (progressId >= 0 && Progress.Exists(progressId)) Progress.Remove(progressId);
            progressId = -1;
        }

        private static void Pump()
        {
            var sw = Stopwatch.StartNew();
            while (job != null && sw.Elapsed.TotalMilliseconds < SliceMs)
            {
                if (!job.MoveNext()) { Stop(); return; }
            }
            if (progressId >= 0 && Progress.Exists(progressId)) Progress.Report(progressId, progress);
        }

        private static IEnumerator SolveAllJob()
        {
            var sb = new StringBuilder();
            var report = new StringBuilder("[BounceSolver]\n");
            for (int n = 1; n <= 10; n++)
            {
                progress = (n - 1) / 10f;
                var level = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/ScriptableObjects/BounceToRescue/Level{n}.asset");
                if (level == null) { report.AppendLine($"Level {n}: asset missing"); continue; }
                var sim = new BounceSim(level);
                bool moving = IsTimeDependent(level);
                var r1 = new Result(); var r2 = new Result();
                if (level.Staged)
                {
                    IEnumerator a = Solve(sim, 0f, new HashSet<string>(), level.targets[0].id, moving, r1);
                    while (a.MoveNext()) yield return null;
                    IEnumerator b = Solve(sim, 1f, new HashSet<string> { level.targets[0].id }, level.finalTarget, moving, r2);
                    while (b.MoveNext()) yield return null;
                }
                else
                {
                    IEnumerator a = Solve(sim, 0f, new HashSet<string>(), level.finalTarget, moving, r1);
                    while (a.MoveNext()) yield return null;
                }
                report.AppendLine($"Level {n} {level.title}: stage1 {Describe(r1)}" + (level.Staged ? $" | stage2 {Describe(r2)}" : ""));
                string h1 = r1.ok ? Hint(r1.best) : "default";
                string h2 = level.Staged && r2.ok ? Hint(r2.best) : "default";
                sb.AppendLine($"            {{ {n}, ({h1}, {h2}) }},");
            }
            Debug.Log(report.ToString());

            string src = File.ReadAllText(BuilderPath);
            string patched = Regex.Replace(src, @"// HINTS-BEGIN.*?// HINTS-END", "// HINTS-BEGIN\n" + sb.ToString().TrimEnd() + "\n            // HINTS-END", RegexOptions.Singleline);
            if (patched != src)
            {
                File.WriteAllText(BuilderPath, patched);
                EditorApplication.delayCall += () => AssetDatabase.Refresh();   // recompile after the job, never from inside it
            }
        }

        private class Result { public bool ok; public Cand best; }

        private static string Describe(Result r) => r.ok
            ? $"OK a={r.best.angle} p={r.best.power:0.00} t={r.best.phase:0.0} robust={r.best.score} rate={r.best.rate * 100f:0.0}%"
            : "NO SOLUTION";

        /// <summary>Solves one level synchronously (no file patch); fine for a single static level while tuning a layout.</summary>
        public static string SolveLevel(LevelData level)
        {
            var r = new Result();
            IEnumerator e = Solve(new BounceSim(level), 0f, new HashSet<string>(), level.Staged ? level.targets[0].id : level.finalTarget, IsTimeDependent(level), r);
            while (e.MoveNext()) { }
            return level.title + ": " + Describe(r);
        }

        private static string Hint(Cand c) =>
            $"new HintShot {{ valid = true, angleDeg = {c.angle:0.0}f, power = {c.power:0.00}f, phase = {c.phase:0.00}f }}";

        private static bool IsTimeDependent(LevelData l)
        {
            foreach (var p in l.pads) if (p.move.enabled) return true;
            foreach (var b in l.barriers) if (b.move.enabled) return true;
            foreach (var b in l.blocks) if (b.move.enabled) return true;
            foreach (var g in l.targets) if (g.move.enabled) return true;
            return false;
        }

        private static bool Wins(BounceSim sim, float a, float p, float t, float lift, HashSet<string> done, string goal)
            => sim.Simulate(a, p, t, lift, done, goal).hitGoal;

        // Yields after every grid cell so the caller can spread the work over editor frames.
        private static IEnumerator Solve(BounceSim sim, float lift, HashSet<string> done, string goal, bool moving, Result result)
        {
            Cand best = default; best.score = -1;
            float tMax = moving ? 12f : 0f, tStep = 0.4f;
            int wins = 0, total = 0;
            for (float t = 0f; t <= tMax + 0.001f; t += tStep)
                for (float a = 10f; a <= 85f; a += 1.5f)
                    for (float p = 0.3f; p <= 1.0001f; p += 0.04f)
                    {
                        total++;
                        if (Wins(sim, a, p, t, lift, done, goal))
                        {
                            wins++;
                            // robustness: neighbours in angle, power and release time
                            int score = 0;
                            for (int da = -1; da <= 1; da++)
                                for (int dp = -1; dp <= 1; dp++)
                                    for (int dt = moving ? -1 : 0; dt <= (moving ? 1 : 0); dt++)
                                        if (Wins(sim, a + da * 0.75f, Mathf.Clamp(p + dp * 0.02f, 0.2f, 1f), t + dt * 0.1f, lift, done, goal)) score++;
                            if (score > best.score) best = new Cand { angle = a, power = p, phase = t, score = score };
                        }
                        yield return null;
                    }
            best.rate = total > 0 ? (float)wins / total : 0f;   // share of all pulls (angle x power x release moment) that win: lower = harder
            result.ok = best.score >= 0;
            result.best = best;
        }
    }
}
#endif
