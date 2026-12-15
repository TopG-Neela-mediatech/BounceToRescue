#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace tmkoc.bouncetorescue.EditorTools
{
    /// <summary>
    /// Brute-force solver over the C# physics port: proves every level is winnable and finds a robust demo shot per stage
    /// (the hand/ghost tutorial). Tools > Bounce To Rescue > Solve Hint Shots rewrites the HINTS block in the scene builder.
    /// </summary>
    public static class BounceSolver
    {
        private const string BuilderPath = "Assets/Scripts/Editor/BounceToRescueSceneBuilder.cs";

        struct Cand { public float angle, power, phase; public int score; }

        [MenuItem("Tools/Bounce To Rescue/Solve Hint Shots")]
        public static void SolveAll()
        {
            var sb = new StringBuilder();
            var report = new StringBuilder("[BounceSolver]\n");
            for (int n = 1; n <= 10; n++)
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/ScriptableObjects/BounceToRescue/Level{n}.asset");
                if (level == null) { report.AppendLine($"Level {n}: asset missing"); continue; }
                var sim = new BounceSim(level);
                bool moving = IsTimeDependent(level);
                Cand s1, s2 = default; bool ok2 = true;
                bool ok1;
                if (level.Staged)
                {
                    ok1 = Solve(sim, level, 0f, new HashSet<string>(), level.targets[0].id, moving, out s1);
                    ok2 = Solve(sim, level, 1f, new HashSet<string> { level.targets[0].id }, level.finalTarget, moving, out s2);
                }
                else ok1 = Solve(sim, level, 0f, new HashSet<string>(), level.finalTarget, moving, out s1);

                report.AppendLine($"Level {n} {level.title}: stage1 {(ok1 ? $"OK a={s1.angle} p={s1.power:0.00} t={s1.phase:0.0} robust={s1.score}" : "NO SOLUTION")}" +
                    (level.Staged ? $" | stage2 {(ok2 ? $"OK a={s2.angle} p={s2.power:0.00} t={s2.phase:0.0} robust={s2.score}" : "NO SOLUTION")}" : ""));
                string h1 = ok1 ? Hint(s1) : "default";
                string h2 = level.Staged && ok2 ? Hint(s2) : "default";
                sb.AppendLine($"            {{ {n}, ({h1}, {h2}) }},");
            }
            Debug.Log(report.ToString());

            string src = File.ReadAllText(BuilderPath);
            string patched = Regex.Replace(src, @"// HINTS-BEGIN.*?// HINTS-END", "// HINTS-BEGIN\n" + sb.ToString().TrimEnd() + "\n            // HINTS-END", RegexOptions.Singleline);
            if (patched != src) { File.WriteAllText(BuilderPath, patched); AssetDatabase.Refresh(); }
        }

        private static string Hint(Cand c) =>
            $"new HintShot {{ valid = true, angleDeg = {c.angle:0.0}f, power = {c.power:0.00}f, phase = {c.phase:0.00}f }}";
        private static string Default => "default";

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

        private static bool Solve(BounceSim sim, LevelData level, float lift, HashSet<string> done, string goal, bool moving, out Cand best)
        {
            best = default; best.score = -1;
            float tMax = moving ? 12f : 0f, tStep = 0.2f;
            for (float t = 0f; t <= tMax + 0.001f; t += tStep)
                for (float a = 10f; a <= 85f; a += 1.5f)
                    for (float p = 0.3f; p <= 1.0001f; p += 0.04f)
                    {
                        if (!Wins(sim, a, p, t, lift, done, goal)) continue;
                        // robustness: neighbours in angle, power and release time
                        int score = 0;
                        for (int da = -1; da <= 1; da++)
                            for (int dp = -1; dp <= 1; dp++)
                                for (int dt = moving ? -1 : 0; dt <= (moving ? 1 : 0); dt++)
                                    if (Wins(sim, a + da * 0.75f, Mathf.Clamp(p + dp * 0.02f, 0.2f, 1f), t + dt * 0.1f, lift, done, goal)) score++;
                        if (score > best.score) best = new Cand { angle = a, power = p, phase = t, score = score };
                    }
            return best.score >= 0;
        }
    }
}
#endif
