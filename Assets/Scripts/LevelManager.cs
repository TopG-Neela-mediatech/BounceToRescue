using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    public class LevelManager : MonoBehaviour
    {
        [SerializeField] private Button playSchoolBackButton;
        [SerializeField] private LevelData[] levels;
        [SerializeField] private StoryController storyController;

        [Header("Win panel (shared Playschool WinLosePanelScript)")]
        [Tooltip("Spawned only when the scene runs without PlayschoolCommon (gameplay scene opened directly in the editor).")]
        [SerializeField] private GameObject winLosePanelFallbackPrefab;
        [Tooltip("Outside the Playschool app: seconds after the popup appears before the next level loads by itself.")]
        [SerializeField] private float autoContinueDelay = 3f;

        private LevelData currentLevelData;
        public int currentLevelIndex { get; private set; }
        public int TotalLevels => levels.Length;
        public bool IsLastLevel => currentLevelIndex == levels.Length - 1;
        public LevelData CurrentLevelData => currentLevelData;
        public bool HasLevelStarted { get; private set; }

        private void StartLevel()
        {
            HasLevelStarted = true;
            GameManager.Instance.InvokeLevelStart();
        }

        private void Awake()
        {
            SetDataSaver();
            SpawnWinLosePanel();
            playSchoolBackButton.onClick.AddListener(() => SceneManager.LoadScene(TMKOCPlaySchoolConstants.TMKOCPlayMainMenu));
        }
        private void Start()
        {
            GameManager.Instance.OnLevelStart += OnLevelStart;
            GameManager.Instance.OnLevelWin += OnLevelWin;
            GameManager.Instance.OnLevelLose += OnLevelLose;

            // No saved progress means a first launch, so play the opening story first.
            if (currentLevelIndex == 0 && storyController != null)
            {
                storyController.OnStoryFinished += OnStoryFinished;
                storyController.gameObject.SetActive(true);
            }
            else
            {
                if (storyController != null) storyController.gameObject.SetActive(false);
                StartLevel();
            }
        }
        private void OnStoryFinished()
        {
            storyController.OnStoryFinished -= OnStoryFinished;
            storyController.gameObject.SetActive(false);
            StartLevel();
        }
        private void OnLevelStart()
        {
            GameManager.Instance.SoundManager.PlayBGM();
        }
        // Out of lives: the shared retry pop-up restarts this level.
        private void OnLevelLose() => ShowWinLosePanel(false, RetryLevel);
        // The rescue has already played; save, then show the Playschool pop-up.
        private void OnLevelWin()
        {
            SaveLevel();
            if (IsLastLevel)
            {
                // All friends rescued: the ending story, then the game-end panel.
                if (storyController != null && storyController.HasOutro) storyController.PlayOutro(FinishGame);
                else FinishGame();
                return;
            }
            ShowWinPanel(LoadNextLevel);
        }
        // All ten rescues done: inside the Playschool app the shared game-end panel pops up;
        // standalone shows the win panel, which wraps back to the first level.
        private void FinishGame()
        {
#if PLAYSCHOOL_MAIN
            EffectParticleControll.Instance.SpawnGameEndPanel();
            GameManager.Instance.SoundManager.StopBGM();
            GameOverEndPanel.Instance.AddTheListnerRetryGame();
#else
            ShowWinPanel(LoadNextLevel);
#endif
        }

        #region Win panel (shared WinLosePanelScript)
        private void SpawnWinLosePanel()
        {
            if (WinLosePanelScript.Instance != null) return;
            if (PlayschoolCommon.Instance != null) PlayschoolCommon.Instance.SpawnplayschoolWinLosePanel();
            else if (winLosePanelFallbackPrefab != null) Instantiate(winLosePanelFallbackPrefab);
        }

        // Inside the Playschool app the panel's Next button runs the logic. Outside it the same call is made and the
        // next level also loads by itself after autoContinueDelay seconds. Either way the logic runs only once.
        private void ShowWinPanel(Action next) => ShowWinLosePanel(true, next);
        private void ShowWinLosePanel(bool win, Action next)
        {
            bool done = false;
            Action once = () => { if (done) return; done = true; next?.Invoke(); };
            var panel = WinLosePanelScript.Instance;
            if (panel == null)
            {
                Debug.LogWarning("WinLosePanelScript missing; continuing without the popup.");
                once();
                return;
            }
            if (win) panel.ShowNextLevelPopUp(once);
            else panel.ShowRetryPopUp(once);
#if !PLAYSCHOOL_MAIN
            StartCoroutine(AutoContinue(panel, () => done, once));
#endif
        }

#if !PLAYSCHOOL_MAIN
        // Presses the panel's Next button after the delay (runs the logic and closes the panel), unless the player already did.
        private IEnumerator AutoContinue(WinLosePanelScript panel, Func<bool> alreadyDone, Action fallback)
        {
            yield return new WaitForSeconds(autoContinueDelay);
            if (alreadyDone()) yield break;
            var field = typeof(WinLosePanelScript).GetField("nextOrRestartButton",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var button = panel != null && field != null ? field.GetValue(panel) as Button : null;
            if (button != null) button.onClick.Invoke();
            if (!alreadyDone()) fallback(); // button had no listener: still continue
        }
#endif
        #endregion

        #region Save (HelperGameCategoryDataSaver only)
        private void SetDataSaver()
        {
            HelperGameCategoryDataSaver.Init(levels.Length);
            currentLevelIndex = Mathf.Clamp(HelperGameCategoryDataSaver.GetStartLevel(), 0, levels.Length - 1);
            currentLevelData = levels[currentLevelIndex];
        }
        // LevelCompleted(n) on every win; the final win saves LevelCompleted(totalLevels).
        private void SaveLevel()
        {
            HelperGameCategoryDataSaver.LevelCompleted(currentLevelIndex + 1);
        }
        #endregion

        public void LoadNextLevel()
        {
            currentLevelIndex++;
            // Only reached standalone after the last level (the app shows its game-end panel instead): start over.
            if (currentLevelIndex >= levels.Length) currentLevelIndex = 0;
            RestartLevel();
        }
        /// <summary>Manual Restart: resets the whole level (targets, lifts, movement phases).</summary>
        public void RetryLevel()
        {
            RestartLevel();
        }
        // Restarts the current level index in place without reloading the scene.
        private void RestartLevel()
        {
            currentLevelData = levels[currentLevelIndex];
            HasLevelStarted = false;
            GameManager.Instance.SoundManager.StopVoice();
            GameManager.Instance.InvokeLevelReset();
            StartLevel();
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnLevelStart -= OnLevelStart;
                GameManager.Instance.OnLevelWin -= OnLevelWin;
                GameManager.Instance.OnLevelLose -= OnLevelLose;
            }
            if (storyController != null) storyController.OnStoryFinished -= OnStoryFinished;
        }
    }
}
