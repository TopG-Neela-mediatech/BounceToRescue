using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Runs one level: builds the course, takes the single control (drag the ball back, let go), steps the ball physics on a
    /// fixed 1/240 s clock, handles misses (the ball reloads by itself, completed targets stay done), the two-stage lift of levels
    /// 5 and 10, and when the final target is hit plays the rescue + the sticker / badge before reporting the win to LevelManager.
    /// </summary>
    public class BounceMissionController : MonoBehaviour
    {
        public enum BallState { Hidden, Ready, Aim, Fly, Miss, Wait, Won }

        [SerializeField] private CourseView course;
        [SerializeField] private MechanismView mechanism;
        [SerializeField] private HUDController hud;
        [SerializeField] private ConfettiBurst confetti;
        [SerializeField] private TutorialController tutorial;
        [Header("Timing")]
        [SerializeField] private float missReloadDelay = 0.9f;
        [SerializeField] private float liftSeconds = 1.6f;
        [SerializeField] private float rescueSeconds = 3.2f;
        [SerializeField] private float pickupRadius = 72f;
        [SerializeField] private int missesBeforeHelp = 2;
        [SerializeField] private int livesEarly = 3;
        [SerializeField] private int livesLate = 5;
        [SerializeField] private int firstLateLevel = 5;   // level 5 onwards
        [SerializeField] private float loseDelay = 1.1f;

        private BounceSim sim;
        private LevelData data;
        private BounceSim.Ball ball;
        private BallState state = BallState.Hidden;
        private readonly HashSet<string> done = new HashSet<string>();
        private readonly Vector2[] previewBuffer = new Vector2[40];
        private Vector2 pullPos;
        private int aimPointer = -1;
        private bool levelActive, paused, winning, aimShown, bounceSaid, vanished, dropping;
        private Rect visible = new Rect(-60f, -800f, 1400f, 1700f);
        private float simTime, accumulator, lift, flightTime, restTime, reloadTimer, winU, lastTouch;
        private bool liftAnim;
        private int missStreak;
        private Coroutine flow;

        public BallState State => state;
        public int Lives { get; private set; }
        private bool HasLift { get { foreach (var p in data.pads) if (p.lift.enabled) return true; return false; } }
        public bool LevelActive => levelActive;
        public bool IsPaused => paused;
        public bool IsWinning => winning;
        public float SimTime => simTime;
        public float Lift => lift;
        public float LastTouchTime => lastTouch;
        public BounceSim Sim => sim;
        public LevelData Data => data;
        public Vector2 Launcher => data != null ? data.launcher : Vector2.zero;
        public ICollection<string> DoneTargets => done;
        public int DoneCount => done.Count;
        public int Misses { get; private set; }

        /// <summary>The shot that solves the stage the child is on (for the demo hand).</summary>
        public HintShot CurrentHint
        {
            get
            {
                if (data == null) return default;
                bool stage2 = data.Staged && (liftAnim || lift > 0f || done.Count > 0);
                HintShot h = stage2 ? data.hintStage2 : data.hintStage1;
                if (!h.valid) h = new HintShot { valid = true, angleDeg = 55f, power = 0.75f };
                return h;
            }
        }

        private SoundManager Sound => GameManager.Instance.SoundManager;

        private void Start()
        {
            GameManager.Instance.OnLevelReset += ResetLevel;
            SetupLevel();
        }

        private void ResetLevel()
        {
            GameManager.Instance.OnLevelStart -= BeginGameplay;
            StopRoutines();
            SetupLevel();
        }

        private void StopRoutines()
        {
            if (flow != null) { StopCoroutine(flow); flow = null; }
        }

        private void SetupLevel()
        {
            LevelManager levelManager = GameManager.Instance.LevelManager;
            data = levelManager.CurrentLevelData;
            sim = new BounceSim(data);
            levelActive = false; paused = false; winning = false; aimShown = false; bounceSaid = false;
            done.Clear();
            simTime = 0f; accumulator = 0f; lift = 0f; liftAnim = false; winU = 0f;
            missStreak = 0; Misses = 0; aimPointer = -1; state = BallState.Hidden;
            lastTouch = Time.time;
            Sound.ResetThrottles();
            if (confetti != null) confetti.Clear();
            course.Build(data);
            course.SetBallVisible(false);
            mechanism.Build(data, type => Sound.PlaySFX(type));
            // Level 1: mark the spot on the pad where the shot that wins bounces; it stays until the level is won.
            if (levelManager.currentLevelIndex == 0 && data.hintStage1.valid
                && sim.FirstPadContact(data.hintStage1.angleDeg, data.hintStage1.power, data.hintStage1.phase, 0f, done, out int markPad, out Vector2 markAt))
                course.ShowBounceMark(markPad, markAt.x - BounceSim.PadPosition(data.pads[markPad], data.hintStage1.phase, 0f).x);
            Lives = levelManager.currentLevelIndex + 1 >= firstLateLevel ? livesLate : livesEarly;
            hud.SetLives(Lives, false);
            hud.SetStages(data.Staged ? data.targets.Length : 0, 0);
            tutorial.ResetLevel();
            course.SetSling(data.launcher, false);
            RefreshView(0f);

            // Wait for the level to start (it is delayed while the story plays); handles either Start order.
            if (levelManager.HasLevelStarted) BeginGameplay();
            else
            {
                GameManager.Instance.OnLevelStart -= BeginGameplay;
                GameManager.Instance.OnLevelStart += BeginGameplay;
            }
        }

        private void BeginGameplay()
        {
            GameManager.Instance.OnLevelStart -= BeginGameplay;
            levelActive = true;
            lastTouch = Time.time;
            LevelManager lm = GameManager.Instance.LevelManager;
            Sound.PlayLevelIntro(lm.currentLevelIndex);
            LoadBall(false);
            // Level 1 starts with the short demonstration (pull, release, bounce, hit); every level shows it again after ~10 s idle.
            tutorial.Begin(lm.currentLevelIndex == 0);
        }

        #region Ball
        private void LoadBall(bool sound = true)
        {
            ball = new BounceSim.Ball { x = data.launcher.x, y = data.launcher.y };
            state = BallState.Ready;
            vanished = false;
            flightTime = 0f; restTime = 0f;
            course.BallAppear(data.launcher);
            course.ClearTrail();
            course.SetSling(data.launcher, true);
            if (sound) Sound.PlaySFX(SoundManager.SfxType.Reload);
        }

        private void MoveAim(Vector2 g)
        {
            Vector2 s = data.launcher;
            Vector2 d = g - s;
            float len = d.magnitude;
            if (len > BounceSim.MaxPull) d *= BounceSim.MaxPull / len;
            pullPos = s + d;
            course.SetBall(pullPos);
            course.SetSling(pullPos, true);
        }

        private void CancelAim()
        {
            aimPointer = -1;
            if (state == BallState.Aim)
            {
                state = BallState.Ready;
                course.SetBall(data.launcher);
                course.SetSling(data.launcher, true);
            }
            ClearAimDots();
        }

        private void ClearAimDots()
        {
            if (!aimShown) return;
            aimShown = false;
            course.SetAim(previewBuffer, 0);
        }

        private void Release()
        {
            aimPointer = -1;
            ClearAimDots();
            if (!BounceSim.LaunchFromPull(data.launcher, pullPos, out Vector2 v))
            {
                state = BallState.Ready;
                course.SetBall(data.launcher);
                course.SetSling(data.launcher, true);
                return;
            }
            Fire(v);
        }

        private void Fire(Vector2 velocity)
        {
            ball = new BounceSim.Ball { x = data.launcher.x, y = data.launcher.y, vx = velocity.x, vy = velocity.y };
            dropping = false;
            visible = course.VisibleCourseRect();
            state = BallState.Fly;
            flightTime = 0f; restTime = 0f;
            course.SetBall(data.launcher);
            course.SetSling(data.launcher, false);
            course.ClearTrail();
            Sound.PlaySFX(SoundManager.SfxType.Launch);
        }

        /// <summary>Editor tests: pull back to the given launch angle / power and let go (only while the ball is ready).</summary>
        public bool TestShoot(float angleDeg, float power)
        {
            if (!levelActive || paused || winning || state != BallState.Ready) return false;
            lastTouch = Time.time;
            tutorial.NotifyTouch();
            pullPos = BounceSim.PullPointFor(data.launcher, angleDeg, power);
            state = BallState.Aim;
            Release();
            return state == BallState.Fly;
        }
        #endregion

        #region Input
        public void OnPointerDown(Vector2 screen, Camera cam, int pointerId)
        {
            if (!levelActive || paused || winning) return;
            lastTouch = Time.time;
            tutorial.NotifyTouch();
            if (state != BallState.Ready || aimPointer != -1) return;
            if (!course.ScreenToCourse(screen, cam, out Vector2 g)) return;
            Vector2 ballPos = new Vector2(ball.x, ball.y);
            if (Vector2.Distance(g, ballPos) > pickupRadius && Vector2.Distance(g, data.launcher) > pickupRadius) return;
            aimPointer = pointerId;
            state = BallState.Aim;
            MoveAim(g);
            Sound.PlaySFX(SoundManager.SfxType.Pull);
        }

        public void OnPointerDrag(Vector2 screen, Camera cam, int pointerId)
        {
            if (pointerId != aimPointer || state != BallState.Aim || paused) return;
            lastTouch = Time.time;
            if (course.ScreenToCourse(screen, cam, out Vector2 g)) MoveAim(g);
        }

        public void OnPointerUp(int pointerId)
        {
            if (pointerId != aimPointer) return;
            aimPointer = -1;
            if (state == BallState.Aim && !paused && levelActive) Release();
            else if (state == BallState.Aim) CancelAim();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && state == BallState.Aim) CancelAim();   // the release never arrives when the app loses focus
        }
        #endregion

        #region Pause
        public void SetPaused(bool value)
        {
            if (winning || !levelActive) return;
            paused = value;
            if (paused) CancelAim();
        }

        /// <summary>Manual Restart (HUD / pause panel): resets the whole level.</summary>
        public void Restart()
        {
            if (winning) return;
            paused = false;
            GameManager.Instance.LevelManager.RetryLevel();
        }
        #endregion

        #region Frame
        private void Update()
        {
            if (data == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!levelActive || paused)
            {
                if (levelActive) mechanism.Apply(winU, Time.time);
                return;
            }

            accumulator += dt;
            int guard = 0;
            while (accumulator >= BounceSim.Step && guard++ < 16)
            {
                accumulator -= BounceSim.Step;
                simTime += BounceSim.Step;
                if (state == BallState.Fly) StepFlight();
            }

            if (liftAnim)
            {
                lift = Mathf.Min(1f, lift + dt / liftSeconds);
                if (lift >= 1f) { liftAnim = false; state = BallState.Miss; reloadTimer = 0.6f; vanished = true; }
            }
            if (state == BallState.Miss)
            {
                reloadTimer -= dt;
                if (!vanished && reloadTimer < missReloadDelay - 0.5f) { vanished = true; course.BallVanish(0.3f, null); }
                if (reloadTimer <= 0f) LoadBall();
            }
            if (state == BallState.Fly)
            {
                course.SetBall(new Vector2(ball.x, ball.y));
                course.PushTrail(new Vector2(ball.x, ball.y));
            }
            if (state == BallState.Aim)
            {
                int n = sim.PreviewPoints(pullPos, simTime, lift, done, previewBuffer);
                course.SetAim(previewBuffer, n);
                aimShown = true;
            }
            RefreshView(dt);
        }

        private void RefreshView(float dt)
        {
            course.Refresh(simTime, lift, dt, done);
            mechanism.Apply(winU, Time.time);
        }

        private void StepFlight()
        {
            if (dropping)
            {
                // The ball stopped somewhere (resting on a block, wedged): it falls straight through everything and off the screen.
                ball.vy += BounceSim.Gravity * BounceSim.Step;
                ball.x += ball.vx * BounceSim.Step; ball.y += ball.vy * BounceSim.Step;
                if (OffScreen()) EndAttempt();
                return;
            }
            BounceSim.StepResult o = sim.StepBall(ref ball, simTime, lift, done);
            flightTime += BounceSim.Step;
            if (o.hitPad)
            {
                course.PadSquash(o.padIndex);
                if (o.impact > 70f)
                {
                    Sound.PlaySFX(SoundManager.SfxType.PadBounce);
                    course.BallPop();
                    if (o.impact > 120f) SayBounce();
                }
            }
            else if (o.hitSolid && o.impact > 90f) Sound.PlaySFX(data.panels.Length > 0 && o.hitOther ? SoundManager.SfxType.PanelClang : SoundManager.SfxType.BlockThud);

            if (o.targetHit)
            {
                OnTargetHit(o.targetIndex);
                if (state != BallState.Fly) return;
            }
            // A miss always leaves the screen: left, right or bottom edge of what this device actually shows.
            if (OffScreen()) { EndAttempt(); return; }
            if (Mathf.Sqrt(ball.vx * ball.vx + ball.vy * ball.vy) < 18f) { restTime += BounceSim.Step; if (restTime > 0.5f) StartDrop(); } else restTime = 0f;
            if (flightTime > 10f) StartDrop();
        }

        private void StartDrop()
        {
            dropping = true;
            ball.vx = Mathf.Clamp(ball.vx, -120f, 120f);
            ball.vy = Mathf.Max(ball.vy, 0f);
        }

        private bool OffScreen()
        {
            const float m = BounceSim.BallRadius * 2f;
            return ball.x < visible.xMin - m || ball.x > visible.xMax + m || ball.y > visible.yMax + m;
        }

        private void SayBounce()
        {
            if (!bounceSaid && GameManager.Instance.LevelManager.currentLevelIndex == 0) { bounceSaid = true; Sound.PlayFirstBounce(); }
            else Sound.PlayBounce();
        }

        // A missed ball lands softly, then a fresh one loads. Completed targets stay done.
        private void EndAttempt()
        {
            state = BallState.Miss;
            reloadTimer = missReloadDelay;
            vanished = false;
            course.SetBall(new Vector2(ball.x, ball.y));
            course.ClearTrail();
            Misses++;
            missStreak++;
            Sound.PlaySFX(SoundManager.SfxType.Miss);
            Lives = Mathf.Max(0, Lives - 1);
            hud.SetLives(Lives, true);
            if (Lives <= 0)
            {
                // Out of lives: the retry pop-up restarts the level (targets, lifts and lives all reset).
                state = BallState.Wait;
                levelActive = false;
                tutorial.StopAll();
                flow = StartCoroutine(LoseRoutine());
                return;
            }
            if (missStreak >= missesBeforeHelp)
            {
                missStreak = 0;
                tutorial.ShowHelp();
            }
            else Sound.PlayMiss();
        }

        private void OnTargetHit(int index)
        {
            TargetSpec tg = data.targets[index];
            done.Add(tg.id);
            missStreak = 0;
            course.TargetHit(index);
            course.Burst(course.TargetCenter(index, simTime), 16);
            Sound.PlaySFX(SoundManager.SfxType.TargetClick);
            hud.SetStageDone(done.Count);
            course.SetBall(new Vector2(ball.x, ball.y));
            if (tg.id == data.finalTarget)
            {
                state = BallState.Won;
                tutorial.StopAll();
                course.BallVanish(0.25f, null);
                flow = StartCoroutine(WinRoutine());
            }
            else
            {
                // Staged level: the pad lift runs and locks before the next ball loads.
                state = BallState.Wait;
                liftAnim = true;
                course.BallVanish(0.25f, null);
                if (HasLift) Sound.PlaySFX(SoundManager.SfxType.LiftMotor);
                Sound.PlayStageDone();
            }
        }
        #endregion

        #region Lose
        private IEnumerator LoseRoutine()
        {
            Sound.PlayLevelLose();
            yield return new WaitForSeconds(loseDelay);
            flow = null;
            GameManager.Instance.InvokeLevelLose();
        }
        #endregion

        #region Win
        [Tooltip("How long the glowing rays stay behind the popped animal before the win panel (Animal Claw: 3 s).")]
        [SerializeField] private float celebrateSeconds = 3f;

        private IEnumerator WinRoutine()
        {
            winning = true;
            paused = false;
            course.HideBounceMark();
            Sound.PlayLevelWin();
            Sound.PlaySFX(SoundManager.SfxType.MechanismMotor);
            // 1) the cage opens / the basket is lowered and the animal hops free
            float t = 0f;
            while (t < rescueSeconds)
            {
                t += Mathf.Min(Time.deltaTime, 0.05f);
                winU = Mathf.Min(1f, t / rescueSeconds);
                yield return null;
            }
            winU = 1f;
            mechanism.Apply(1f, Time.time);
            // 2) Animal Claw's reveal: the animal pops up to the middle and spins, with the confetti, then the rays
            float pop = mechanism.PopWinner();
            Sound.PlaySFX(SoundManager.SfxType.Cheer);
            Sound.PlaySFX(SoundManager.SfxType.Confetti);
            if (confetti != null) confetti.Play();
            t = 0f;
            while (t < pop + celebrateSeconds)   // hold the scene so the reveal and the confetti are seen before the win panel
            {
                t += Mathf.Min(Time.deltaTime, 0.05f);
                yield return null;
            }
            flow = null;
            levelActive = false;
            GameManager.Instance.InvokeLevelWin();
        }
        #endregion

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnLevelStart -= BeginGameplay;
                GameManager.Instance.OnLevelReset -= ResetLevel;
            }
        }
    }
}
