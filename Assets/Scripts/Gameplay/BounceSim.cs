using System;
using System.Collections.Generic;
using UnityEngine;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// The ball physics of the GDD prototype ("Bounce to the Rescue.html"), ported 1:1 so the validated levels play the same:
    /// fixed 1/240 s steps, gravity 1000, rounded-box / circle colliders that carry their own velocity (moving pads and
    /// barriers push the ball), automatic movers, and "a target counts only for a ball that has already bounced off a pad".
    /// Pure maths (no scene objects), so the editor solver and the play-mode game run the very same code.
    /// Coordinates are game units: x right, y DOWN, a 1280 x 720 course, ground line at y 676.
    /// </summary>
    /// <summary>
    /// How bouncy each surface is (rebound factor: 1 = the ball keeps all its speed, 0.5 = half). Tune the game feel here;
    /// the editor solver uses the same numbers, so re-run Tools > Bounce To Rescue > Solve Hint Shots after a change.
    /// </summary>
    public static class SurfaceBounce
    {
        /// <summary>Purple star pad ("Bounce pad"): the steady, standard bounce.</summary>
        public const float PurplePad = 0.86f;
        /// <summary>Red trampoline ("Bounce pad 2", the orange / blue pads in the level data, incl. moving and rising pads): extra springy.</summary>
        public const float RedPad = 1.0f;
        /// <summary>The red / green target when the ball touches it.</summary>
        public const float Target = 0.6f;

        public static float ForPad(PadColor color) => color == PadColor.Purple ? PurplePad : RedPad;
    }

    public class BounceSim
    {
        public const float Gravity = 1000f, BallRadius = 18f, GroundY = 676f, OutY = 900f, MaxLaunchSpeed = 1000f, MaxPull = 110f, Step = 1f / 240f, MaxSpeed = 1700f;
        public const float MinPull = 16f;   // a shorter drag is cancelled

        public enum Kind { Pad, Panel, Block, Barrier, Target, Wall }

        // The launcher cliff (the slingshot stands on it) is solid: its face is LaunchWallX units right of the launcher and
        // its top LaunchWallTop units below it (CourseView draws the cliff's top at launcher.y + 85, the same line).
        public const float LaunchWallX = 60f, LaunchWallTop = 88f, WallBounce = 0.5f;

        public struct Collider
        {
            public Kind kind; public int index;
            public float x, y, vx, vy, hw, hh, a, e, rc, r;
        }

        public struct Ball { public float x, y, vx, vy; public bool bounced, panelHit; }

        public struct StepResult
        {
            public bool hitSolid, hitPad, hitOther, hitWall, ground, targetHit, hitTargetBody;
            public int padIndex, targetIndex;
            public float impact;
        }

        private readonly LevelData level;
        private readonly Collider[] cols;
        private readonly int padCount, panelCount, blockCount, barrierCount, targetCount;

        public LevelData Level => level;

        public BounceSim(LevelData level)
        {
            this.level = level;
            padCount = level.pads.Length; panelCount = level.panels.Length; blockCount = level.blocks.Length;
            barrierCount = level.barriers.Length; targetCount = level.targets.Length;
            cols = new Collider[padCount + panelCount + blockCount + barrierCount + targetCount + 1];   // + the launcher wall
        }

        public static float Ease(float t) => t < 0f ? 0f : t > 1f ? 1f : t * t * (3f - 2f * t);

        public static float MovePosition(in MoveSpec mv, float t)
        {
            float d = mv.dwell, tr = mv.travel, cyc = 2f * (d + tr);
            float u = (((t + mv.phase) % cyc) + cyc) % cyc;
            if (u < d) return mv.a;
            u -= d;
            if (u < tr) return mv.a + (mv.b - mv.a) * Ease(u / tr);
            u -= tr;
            if (u < d) return mv.b;
            u -= d;
            return mv.b - (mv.b - mv.a) * Ease(u / tr);
        }

        /// <summary>Position of an element at time t. lift = 0..1 progress of the pad lift stands.</summary>
        public static Vector2 Position(float x, float y, in MoveSpec mv, in LiftSpec lift, float t, float liftProgress)
        {
            if (mv.enabled) { float v = MovePosition(mv, t); if (mv.axis == MoveAxis.X) x = v; else y = v; }
            if (lift.enabled) y = lift.y0 + (lift.y1 - lift.y0) * liftProgress;
            return new Vector2(x, y);
        }

        public static Vector2 PadPosition(in PadSpec p, float t, float lift) => Position(p.x, p.y, p.move, p.lift, t, lift);
        public static Vector2 BlockPosition(in BlockSpec b, float t) => Position(b.x, b.y, b.move, default, t, 0f);
        public static Vector2 TargetPosition(in TargetSpec g, float t) => Position(g.x, g.y, g.move, default, t, 0f);

        private void Fill(ref int n, Kind kind, int i, Vector2 p, Vector2 q, float hw, float hh, float a, float e, float rc, float r)
        {
            const float h = Step;
            cols[n++] = new Collider { kind = kind, index = i, x = p.x, y = p.y, vx = (q.x - p.x) / h, vy = (q.y - p.y) / h, hw = hw, hh = hh, a = a, e = e, rc = rc, r = r };
        }

        private void BuildColliders(float t, float lift)
        {
            int n = 0;
            const float h = Step;
            for (int i = 0; i < padCount; i++)
            {
                var s = level.pads[i];
                // a rising pad still waiting under the ground is not there yet (a falling ball must not bounce off it)
                if (s.lift.enabled && lift <= 0f) { Fill(ref n, Kind.Pad, i, new Vector2(-9999f, -9999f), new Vector2(-9999f, -9999f), 0f, 0f, 0f, 0f, 0f, 0f); continue; }
                Fill(ref n, Kind.Pad, i, PadPosition(s, t, lift), PadPosition(s, t + h, lift), s.w / 2f, s.h / 2f, s.angle, SurfaceBounce.ForPad(s.color), 0f, 0f);
            }
            for (int i = 0; i < panelCount; i++) { var s = level.panels[i]; Fill(ref n, Kind.Panel, i, PadPosition(s, t, lift), PadPosition(s, t + h, lift), s.w / 2f, s.h / 2f, s.angle, s.bounce, 0f, 0f); }
            for (int i = 0; i < blockCount; i++) { var s = level.blocks[i]; Fill(ref n, Kind.Block, i, BlockPosition(s, t), BlockPosition(s, t + h), s.w / 2f, s.h / 2f, 0f, s.bounce, Mathf.Min(s.w, s.h) / 2f * 0.4f, 0f); }
            for (int i = 0; i < barrierCount; i++) { var s = level.barriers[i]; Fill(ref n, Kind.Barrier, i, BlockPosition(s, t), BlockPosition(s, t + h), s.w / 2f, s.h / 2f, 0f, s.bounce, Mathf.Min(s.w, s.h) / 2f * 0.5f, 0f); }
            for (int i = 0; i < targetCount; i++) { var s = level.targets[i]; Fill(ref n, Kind.Target, i, TargetPosition(s, t), TargetPosition(s, t + h), 0f, 0f, 0f, 0f, 0f, s.r); }
            // the launcher cliff: a big static box from far off the left edge to its face, from its top down past the ground
            float wx = level.launcher.x + LaunchWallX, wy = level.launcher.y + LaunchWallTop, left = -2000f, bottom = OutY + 600f;
            Vector2 wc = new Vector2((left + wx) * 0.5f, (wy + bottom) * 0.5f);
            Fill(ref n, Kind.Wall, 0, wc, wc, (wx - left) * 0.5f, (bottom - wy) * 0.5f, 0f, WallBounce, 8f, 0f);
        }

        private static bool Collide(ref Ball b, in Collider c, ref StepResult o)
        {
            float nx, ny, pen;
            if (c.kind == Kind.Target)
            {
                float dx = b.x - c.x, dy = b.y - c.y, d = Mathf.Sqrt(dx * dx + dy * dy), R = c.r + BallRadius;
                if (d >= R) return false;
                nx = d > 0f ? dx / d : 0f; ny = d > 0f ? dy / d : -1f; pen = R - d;
            }
            else
            {
                float ca = Mathf.Cos(c.a), sa = Mathf.Sin(c.a), rx = b.x - c.x, ry = b.y - c.y;
                float lx = rx * ca + ry * sa, ly = -rx * sa + ry * ca, ihw = c.hw - c.rc, ihh = c.hh - c.rc;
                float qx = Mathf.Clamp(lx, -ihw, ihw), qy = Mathf.Clamp(ly, -ihh, ihh);
                float dx = lx - qx, dy = ly - qy, d = Mathf.Sqrt(dx * dx + dy * dy);
                float R = BallRadius + c.rc;
                if (d >= R) return false;
                float lnx, lny;
                if (d > 1e-6f) { lnx = dx / d; lny = dy / d; pen = R - d; }
                else
                {
                    float ox = ihw - Mathf.Abs(lx), oy = ihh - Mathf.Abs(ly);
                    if (ox < oy) { lnx = lx < 0f ? -1f : 1f; lny = 0f; pen = ox + R; }
                    else { lnx = 0f; lny = ly < 0f ? -1f : 1f; pen = oy + R; }
                }
                nx = lnx * ca - lny * sa; ny = lnx * sa + lny * ca;
            }
            b.x += nx * pen; b.y += ny * pen;
            float rvx = b.vx - c.vx, rvy = b.vy - c.vy, vn = rvx * nx + rvy * ny;
            float e = c.kind == Kind.Target ? SurfaceBounce.Target : c.e;
            if (vn < 0f)
            {
                float k = (1f + e) * vn;
                b.vx -= k * nx; b.vy -= k * ny;
                o.impact = Mathf.Max(o.impact, -vn);
            }
            return true;
        }

        /// <summary>
        /// Advances the ball by one fixed step. t = course time at the END of the step, lift = pad-lift progress 0..1,
        /// done = ids of targets already completed (a locked target is a plain bumper until its "needs" target is done).
        /// </summary>
        public StepResult StepBall(ref Ball b, float t, float lift, ICollection<string> done)
        {
            b.vy += Gravity * Step;
            float sp = Mathf.Sqrt(b.vx * b.vx + b.vy * b.vy);
            if (sp > MaxSpeed) { b.vx *= MaxSpeed / sp; b.vy *= MaxSpeed / sp; }
            b.x += b.vx * Step; b.y += b.vy * Step;

            var o = new StepResult { padIndex = -1, targetIndex = -1 };
            BuildColliders(t, lift);
            for (int i = 0; i < cols.Length; i++)
            {
                ref Collider c = ref cols[i];
                if (c.kind == Kind.Target) continue;
                if (!Collide(ref b, c, ref o)) continue;
                o.hitSolid = true;
                if (c.kind == Kind.Pad || c.kind == Kind.Panel)
                {
                    b.bounced = true;
                    if (c.kind == Kind.Pad) { o.hitPad = true; o.padIndex = c.index; }
                    else { o.hitOther = true; b.panelHit = true; }
                }
                else if (c.kind == Kind.Wall) o.hitWall = true;
                else o.hitOther = true;
            }
            for (int i = 0; i < cols.Length; i++)
            {
                ref Collider c = ref cols[i];
                if (c.kind != Kind.Target) continue;
                float dx = b.x - c.x, dy = b.y - c.y;
                if (Mathf.Sqrt(dx * dx + dy * dy) >= c.r + BallRadius) continue;
                TargetSpec tg = level.targets[c.index];
                if (b.bounced && (!level.requirePanelHit || b.panelHit) && !done.Contains(tg.id) && (string.IsNullOrEmpty(tg.needs) || done.Contains(tg.needs)))
                { o.targetHit = true; o.targetIndex = c.index; }
                Collide(ref b, c, ref o);
                o.hitTargetBody = true;
            }
            // No floor: the ball falls past the ground and out of the screen, then the attempt ends (o.ground = "fell out").
            if (b.y > OutY) o.ground = true;
            return o;
        }

        /// <summary>Launch velocity for a pull (ball position relative to the launcher); y is down. Returns false for a cancelled (too short) pull.</summary>
        public static bool LaunchFromPull(Vector2 launcher, Vector2 ball, out Vector2 velocity)
        {
            float d = Vector2.Distance(launcher, ball);
            velocity = default;
            if (d < MinPull) return false;
            float power = Mathf.Min(1f, d / MaxPull);
            float a = Mathf.Atan2(launcher.y - ball.y, launcher.x - ball.x);
            velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (MaxLaunchSpeed * power);
            return true;
        }

        /// <summary>Launch velocity for the solver / hint: angle in degrees above horizontal, power 0..1.</summary>
        public static Vector2 LaunchVelocity(float angleDeg, float power)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * (MaxLaunchSpeed * power);
        }

        /// <summary>Where the ball must be pulled to for a given hint shot.</summary>
        public static Vector2 PullPointFor(Vector2 launcher, float angleDeg, float power)
        {
            Vector2 dir = LaunchVelocity(angleDeg, 1f) / MaxLaunchSpeed;
            return launcher - dir * (power * MaxPull);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Whole-attempt simulation (solver, tests, the demo ghost)

        public struct Attempt
        {
            public string why;              // win, stage, ground, out, rest, time
            public bool hitGoal;
            public float duration;
            public int padHits;
            public List<string> targets;
        }

        /// <summary>Plays one launch from the launcher; stops after the goal target (staged levels stop at every target).</summary>
        public Attempt Simulate(float angleDeg, float power, float startTime, float lift, ICollection<string> doneIn, string goal, float maxSeconds = 14f)
        {
            Vector2 v = LaunchVelocity(angleDeg, power);
            return Simulate(v, startTime, lift, doneIn, goal, maxSeconds);
        }

        public Attempt Simulate(Vector2 velocity, float startTime, float lift, ICollection<string> doneIn, string goal, float maxSeconds = 14f)
        {
            var b = new Ball { x = level.launcher.x, y = level.launcher.y, vx = velocity.x, vy = velocity.y };
            var done = new HashSet<string>(doneIn);
            var result = new Attempt { why = "time", targets = new List<string>() };
            float t = startTime;
            int rest = 0;
            int steps = Mathf.RoundToInt(maxSeconds / Step);
            for (int n = 0; n < steps; n++)
            {
                t += Step;
                StepResult o = StepBall(ref b, t, lift, done);
                if (o.hitPad) result.padHits++;
                if (o.targetHit)
                {
                    string id = level.targets[o.targetIndex].id;
                    done.Add(id); result.targets.Add(id);
                    if (id == goal) { result.hitGoal = true; result.why = "win"; break; }
                    if (level.Staged) { result.why = "stage"; break; }
                }
                if (o.ground) { result.why = "ground"; break; }
                if (b.x < -60f || b.x > 1340f || b.y < -800f) { result.why = "out"; break; }
                if (Mathf.Sqrt(b.vx * b.vx + b.vy * b.vy) < 18f) { rest++; if (rest > 0.7f / Step) { result.why = "rest"; break; } } else rest = 0;
            }
            result.duration = t - startTime;
            return result;
        }

        /// <summary>Where a shot first lands on a bounce pad (pad index, ball centre), or false when it never does.</summary>
        public bool FirstPadContact(float angleDeg, float power, float startTime, float lift, ICollection<string> done, out int pad, out Vector2 at)
        {
            Vector2 v = LaunchVelocity(angleDeg, power);
            var b = new Ball { x = level.launcher.x, y = level.launcher.y, vx = v.x, vy = v.y };
            float t = startTime;
            pad = -1; at = default;
            for (int n = 0; n < 2400; n++)
            {
                t += Step;
                StepResult o = StepBall(ref b, t, lift, done);
                if (o.hitPad) { pad = o.padIndex; at = new Vector2(b.x, b.y); return true; }
                if (o.ground || o.targetHit) return false;
            }
            return false;
        }

        /// <summary>Preview points of the first flight only (stops at the first contact), every 14 steps, as in the GDD.</summary>
        public int PreviewPoints(Vector2 ball, float startTime, float lift, ICollection<string> done, Vector2[] output)
        {
            if (!LaunchFromPull(level.launcher, ball, out Vector2 v)) return 0;
            var b = new Ball { x = level.launcher.x, y = level.launcher.y, vx = v.x, vy = v.y };
            float t = startTime;
            int count = 0;
            for (int n = 0; n < 480 && count < output.Length; n++)
            {
                t += Step;
                StepResult o = StepBall(ref b, t, lift, done);
                if (n % 14 == 0) output[count++] = new Vector2(b.x, b.y);
                if (o.hitSolid || o.hitTargetBody || o.ground || o.targetHit) break;
            }
            return count;
        }
    }
}
