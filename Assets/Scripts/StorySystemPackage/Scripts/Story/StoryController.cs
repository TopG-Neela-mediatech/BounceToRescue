using System;
using System.Collections;
using UnityEngine;


namespace tmkoc.bouncetorescue
{
    public class StoryController : MonoBehaviour
    {
        [Header("Story Data")]
        [SerializeField] private StoryData storyData;
        [Tooltip("Ending story, played after the last rescue (PlayOutro).")]
        [SerializeField] private StoryData outroData;

       /* [Header("Root Canvas Group — assign the CanvasGroup on the story prefab root")]
        [SerializeField] private CanvasGroup rootCanvasGroup;*/

        [Header("Sub-components (auto-found if empty)")]
        [SerializeField] private StoryUI       storyUI;
        [SerializeField] private StoryAnimator storyAnimator;
       
        public Action OnStoryFinished;
        private int  _slideIndex;
        private bool _isSkipped;
        private bool _outro;
        private Action _outroDone;

        public bool HasOutro => outroData != null && outroData.slides != null && outroData.slides.Length > 0;

        /// <summary>Show the ending story, then call onDone (the opening story's OnStoryFinished is not raised).</summary>
        public void PlayOutro(Action onDone)
        {
            _outro = true;
            _outroDone = onDone;
            if (gameObject.activeSelf) gameObject.SetActive(false);
            gameObject.SetActive(true);   // OnEnable starts the slides
        }

        private StoryData Current => _outro ? outroData : storyData;

        private void Awake()
        {
            if (storyUI       == null) storyUI       = GetComponentInChildren<StoryUI>(true);
            if (storyAnimator == null) storyAnimator = GetComponentInChildren<StoryAnimator>(true);
        }
        private void OnEnable()
        {
            _slideIndex = 0;
            _isSkipped  = false;
           // if (rootCanvasGroup != null) rootCanvasGroup.alpha = 1f;
            StartCoroutine(PlayRoutine());
        }
        private void OnDisable()
        {
            StopAllCoroutines();           
        }
        public void SkipStory()
        {
            if (_isSkipped) return;
            _isSkipped = true;
          //  if (rootCanvasGroup != null) rootCanvasGroup.alpha = 0f;
            StopAllCoroutines();
            storyAnimator?.StopImmediate();
            RuntimeAudioLoader.Instance?.StopCommonAudioSource();
            Finish();
        }
        private IEnumerator PlayRoutine()
        {
            StoryData data = Current;
            if (data == null || data.slides == null || data.slides.Length == 0)
            {
                Finish(); yield break;
            }
            while (_slideIndex < data.slides.Length && !_isSkipped)
            {
                var slide = data.slides[_slideIndex];
                storyUI?.ShowSlide(slide);
                storyAnimator?.AnimateSlideIn(slide.transitionIn);
                float dur = _outro ? GameManager.Instance.SoundManager.PlayOutroSlide(_slideIndex)
                                   : GameManager.Instance.SoundManager.PlayIntroSlide(_slideIndex);
                if (dur < 2)
                {
                    dur = Mathf.Max(3f, slide.displayDuration);
                }
                yield return new WaitForSeconds(dur+0.5f);
                if (_isSkipped) break;
                storyAnimator?.AnimateSlideOut(slide.transitionOut);
                yield return new WaitForSeconds(0.5f);
                _slideIndex++;
            }
            Finish();
        }
        private void Finish()
        {
            if (_outro)
            {
                _outro = false;
                Action done = _outroDone;
                _outroDone = null;
                gameObject.SetActive(false);
                done?.Invoke();
                return;
            }
            OnStoryFinished?.Invoke();
        }
    }
}
