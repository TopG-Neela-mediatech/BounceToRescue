using UnityEngine;
using UnityEngine.UI;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Level-won confetti: plays the Particle Image "ConfettiFullscreen" effect (AssetKits, Confetti.png sprite: two cannons at the
    /// top corners raining paper confetti) plus an optional centre "ConfettiBurst". Both prefab instances start inactive and play
    /// when enabled (their PlayMode is OnEnable), so Play() just re-enables them and Clear() switches them off.
    /// </summary>
    public class ConfettiBurst : MonoBehaviour
    {
        [SerializeField] private GameObject[] effects;

        public void Play()
        {
            foreach (GameObject e in effects)
            {
                if (e == null) continue;
                e.SetActive(false);
                e.SetActive(true);
            }
        }

        public void Clear()
        {
            foreach (GameObject e in effects) if (e != null) e.SetActive(false);
        }
    }
}
