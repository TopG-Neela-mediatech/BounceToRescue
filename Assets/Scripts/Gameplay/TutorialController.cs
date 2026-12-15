using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Level 1 tutorial and the idle tutorial (also shown after several misses in a row). A hand presses the ball in the
    /// launcher and drags ONE faint silhouette (ghost copy) of it back out from behind the real ball, the dotted preview follows,
    /// the hand lets go and the ghost flies the course (it never triggers anything), then it fades and the loop repeats.
    /// It hides on the first touch and shows again after idleSeconds without a touch.
    /// </summary>
    public class TutorialController : MonoBehaviour
    {
        [SerializeField] private BounceMissionController mission;
        [SerializeField] private CourseView course;
        [SerializeField] private RectTransform playArea;
        [SerializeField] private RectTransform hand;
        [SerializeField] private float idleSeconds = 10f;
        [SerializeField] private float dragSeconds = 1.4f;

        private CanvasGroup handGroup;
        private Coroutine loop;
        private bool watching, showing;
        private float watchStart, shownAt, lastTouch;
        private readonly Vector2[] dots = new Vector2[40];
        private readonly HashSet<string> everything = new HashSet<string>();

        public bool Showing => showing;

        private void Awake()
        {
            if (hand != null)
            {
                handGroup = hand.GetComponent<CanvasGroup>();
                if (handGroup == null) handGroup = hand.gameObject.AddComponent<CanvasGroup>();
                handGroup.blocksRaycasts = false;
                handGroup.interactable = false;
                hand.gameObject.SetActive(false);
            }
        }

        public void ResetLevel()
        {
            watching = false;
            Hide();
        }

        /// <summary>The level started: watch for idleness; on level 1 show the demonstration straight away.</summary>
        public void Begin(bool showNow)
        {
            watching = true;
            watchStart = Time.time;
            lastTouch = Time.time;
            if (showNow) Show(false);
        }

        public void StopAll()
        {
            watching = false;
            Hide();
        }

        public void NotifyTouch()
        {
            lastTouch = Time.time;
            if (showing) { Hide(); watchStart = Time.time; }
        }

        /// <summary>After several misses: the same demonstration, with a spoken "watch me".</summary>
        public void ShowHelp()
        {
            if (!watching || showing) return;
            Show(true);
        }

        private void Update()
        {
            if (!watching) return;
            if (showing)
            {
                if (mission.State != BounceMissionController.BallState.Ready || mission.IsPaused) { Hide(); watchStart = Time.time; }
                return;
            }
            if (mission.IsPaused || mission.State != BounceMissionController.BallState.Ready) { return; }
            if (Time.time - Mathf.Max(lastTouch, watchStart) >= idleSeconds) Show(false);
        }

        private void Show(bool help)
        {
            if (showing || hand == null || mission.Data == null) return;
            showing = true;
            shownAt = Time.time;
            hand.gameObject.SetActive(true);
            handGroup.alpha = 0f;
            if (loop != null) StopCoroutine(loop);
            loop = StartCoroutine(Loop());
            // Spoken hint (idle / after misses); level 1's intro line already explains the gesture at the start.
            if (Time.time - watchStart > 1f)
            {
                if (help) GameManager.Instance.SoundManager.PlayHelpShot();
                else GameManager.Instance.SoundManager.PlayIdle();
            }
        }

        private void Hide()
        {
            showing = false;
            if (loop != null) { StopCoroutine(loop); loop = null; }
            if (hand != null)
            {
                hand.DOKill();
                if (handGroup != null) handGroup.DOKill();
                hand.localScale = Vector3.one;
                hand.gameObject.SetActive(false);
            }
            if (course != null)
            {
                course.ShowGhost(false);
                course.SetAim(dots, 0);
            }
        }

        // Game units (y down, 1280 x 720) -> the hand's anchored position inside the play area (centre-anchored).
        private void PlaceHand(Vector2 g)
        {
            Rect r = playArea.rect;
            hand.anchoredPosition = new Vector2(r.xMin + g.x - (r.xMin + r.width * 0.5f), r.yMax - g.y - (r.yMin + r.height * 0.5f));
        }

        private IEnumerator Loop()
        {
            while (showing && mission.Data != null)
            {
                HintShot hint = mission.CurrentHint;
                Vector2 s = mission.Launcher;
                Vector2 pull = BounceSim.PullPointFor(s, hint.angleDeg, hint.power);

                // The hand appears on the ball and presses it.
                PlaceHand(s + new Vector2(2f, 4f));
                course.SetGhost(s, 0f);
                course.ShowGhost(true);
                handGroup.DOKill();
                handGroup.DOFade(1f, 0.25f);
                hand.localScale = Vector3.one;
                yield return new WaitForSeconds(0.3f);
                hand.DOScale(0.88f, 0.15f).SetEase(Ease.OutQuad);
                yield return new WaitForSeconds(0.2f);

                // Drag ONE silhouette back out from behind the real ball; the dotted aim line follows it.
                float t = 0f;
                while (t < dragSeconds)
                {
                    t += Time.deltaTime;
                    Vector2 g = Vector2.Lerp(s, pull, BounceSim.Ease(t / dragSeconds));
                    course.SetGhost(g, 0.45f);
                    PlaceHand(g + new Vector2(2f, 4f));
                    int n = mission.Sim.PreviewPoints(g, mission.SimTime, mission.Lift, mission.DoneTargets, dots);
                    course.SetAim(dots, n);
                    yield return null;
                }
                course.SetAim(dots, 0);
                yield return new WaitForSeconds(0.35f);

                // Let go: the silhouette flies the shot (nothing it touches counts), the hand lifts away.
                hand.DOScale(1f, 0.15f);
                handGroup.DOFade(0f, 0.3f);
                if (BounceSim.LaunchFromPull(s, pull, out Vector2 v))
                {
                    var b = new BounceSim.Ball { x = s.x, y = s.y, vx = v.x, vy = v.y };
                    everything.Clear();
                    foreach (TargetSpec tg in mission.Data.targets) everything.Add(tg.id);
                    float clock = mission.SimTime, acc = 0f, life = 0f;
                    bool over = false;
                    while (!over && life < 4f)
                    {
                        float dt = Mathf.Min(Time.deltaTime, 0.05f);
                        acc += dt; life += dt;
                        int guard = 0;
                        while (acc >= BounceSim.Step && guard++ < 16)
                        {
                            acc -= BounceSim.Step;
                            clock += BounceSim.Step;
                            BounceSim.StepResult o = mission.Sim.StepBall(ref b, clock, mission.Lift, everything);
                            if (o.ground || b.x > 1300f || b.x < -40f || b.y < -300f) { over = true; break; }
                        }
                        course.SetGhost(new Vector2(b.x, b.y), Mathf.Clamp01((4f - life) * 2f) * 0.45f);
                        yield return null;
                    }
                }
                course.ShowGhost(false);
                yield return new WaitForSeconds(1.0f);
            }
        }
    }
}
