using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Top bar, same as the other Playschool games: back button (left), lives pill (right: heart + lives left, 3 per level,
    /// only go down; 3 per level, 5 from level 5). On the two-button levels a small pip bar under the top row shows button 1 / 2 and the finish flag.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Lives")]
        [SerializeField] private RectTransform livesPanel;   // not moved at runtime
        [SerializeField] private RectTransform heart;
        [SerializeField] private TextMeshProUGUI livesText;
        [Header("Stages (levels 5 and 10)")]
        [SerializeField] private GameObject stagesRoot;
        [SerializeField] private Image[] pipFill;
        [SerializeField] private Image flag;
        [SerializeField] private Color pipOn = new Color32(0xFF, 0xD2, 0x3F, 255);
        [SerializeField] private Color pipOff = new Color32(0x9F, 0xC8, 0xF5, 255);

        private int stageCount;
        private int shown = -1;

        /// <summary>Losing a life flashes the heart red; the HUD never moves or resizes at runtime (positions are set by hand in the scene).</summary>
        public void SetLives(int lives, bool animate)
        {
            if (livesText != null) livesText.text = lives.ToString();
            if (heart != null && animate && shown >= 0 && lives < shown)
            {
                Image img = heart.GetComponent<Image>();
                if (img != null)
                {
                    img.DOKill();
                    img.color = new Color(1f, 0.25f, 0.25f, 1f);
                    img.DOColor(Color.white, 0.5f);
                }
            }
            shown = lives;
        }

        #region Stages
        public void SetStages(int count, int done)
        {
            stageCount = count;
            if (stagesRoot != null) stagesRoot.SetActive(count > 1);
            if (count <= 1) return;
            for (int i = 0; i < pipFill.Length; i++)
            {
                pipFill[i].transform.parent.gameObject.SetActive(i < count);
                pipFill[i].color = i < done ? pipOn : pipOff;
            }
            if (flag != null) flag.color = pipOff;
        }

        public void SetStageDone(int done)
        {
            if (stageCount <= 1) return;
            for (int i = 0; i < pipFill.Length && i < stageCount; i++)
            {
                bool on = i < done;
                if (on && pipFill[i].color != pipOn)
                {
                    pipFill[i].color = pipOn;
                    pipFill[i].transform.parent.DOKill(true);
                    pipFill[i].transform.parent.DOPunchScale(Vector3.one * 0.3f, 0.45f, 6, 0.6f);
                }
            }
            if (flag != null && done >= stageCount)
            {
                flag.color = new Color32(0x34, 0xD3, 0x7A, 255);
                flag.transform.DOKill(true);
                flag.transform.DOPunchScale(Vector3.one * 0.3f, 0.45f, 6, 0.6f);
            }
        }
        #endregion
    }
}
