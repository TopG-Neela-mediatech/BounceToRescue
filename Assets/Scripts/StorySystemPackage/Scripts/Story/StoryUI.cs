using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace tmkoc.bouncetorescue
{
    /// <summary>Updates Canvas elements per slide. Background, foreground, caption.</summary>
    public class StoryUI : MonoBehaviour
    {
        [Header("Slide UI")]
        [SerializeField] private Image            backgroundImage;
        [SerializeField] private Image            foregroundImage;
        [SerializeField] private TextMeshProUGUI  captionText;
        [SerializeField] private CanvasGroup      slideCanvasGroup;
        [SerializeField] private Image            captionBackground;

        public void ShowSlide(StorySlide slide)
        {
            if (backgroundImage != null)
            {
                backgroundImage.sprite = slide.backgroundSprite;
                backgroundImage.enabled = slide.backgroundSprite != null;
                FitToSprite(backgroundImage);
            }
            if (foregroundImage != null) { foregroundImage.sprite = slide.foregroundSprite; foregroundImage.enabled = slide.foregroundSprite != null; }
            if (captionText     != null) { captionText.text = slide.captionText; captionText.enabled = !string.IsNullOrEmpty(slide.captionText); }
            if (captionBackground != null) captionBackground.enabled = !string.IsNullOrEmpty(slide.captionText);
            if (slideCanvasGroup != null) slideCanvasGroup.alpha = 1f;
        }

        // The background fills the screen without squashing: its AspectRatioFitter (EnvelopeParent) takes the
        // shape of whichever sprite this slide shows, so it is scaled up evenly and the overflow is cropped.
        private static void FitToSprite(Image img)
        {
            if (img.sprite == null) return;
            var fitter = img.GetComponent<AspectRatioFitter>();
            if (fitter == null)
            {
                fitter = img.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            Rect r = img.sprite.rect;
            fitter.aspectRatio = r.width / r.height;
            img.preserveAspect = false;
        }

        public void HideSlide()  { if (slideCanvasGroup != null) slideCanvasGroup.alpha = 0f; }
        public void SetAlpha(float a) { if (slideCanvasGroup != null) slideCanvasGroup.alpha = a; }
    }
}