using System.Collections.Generic;
using UnityEngine;

namespace tmkoc.bouncetorescue
{
    /// <summary>
    /// Every voice key below is a "voiceover_title" row in AudioXL/Bounce To The Rescue - Audio Script.xlsx;
    /// RuntimeAudioLoader looks clips up by that exact string. Play* methods return the clip length
    /// (or -1 when missing) so callers can pace the game. All calls are safe without RuntimeAudioLoader
    /// (e.g. when the gameplay scene is opened directly in the editor) and without any SFX / music assigned.
    /// The SFX list (sfxData) and the music (BGMSource) are intentionally empty for now: the final clips are
    /// listed in AudioXL/Bounce To The Rescue - Audio Script.md and get assigned later.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        [SerializeField] private AudioMapper audioMapper = new AudioMapper();
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private SFXData[] sfxData;

        public enum SfxType
        {
            None, Click, Pull, Launch, PadBounce, BlockThud, PanelClang, TargetClick, Miss, Reload,
            LiftMotor, MechanismMotor, Whistle, Cheer, Confetti, LeverPull
        }

        [System.Serializable]
        public class SFXData
        {
            public SfxType type;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
        }

        // A line that plays on the first event, then only every Nth event and never inside the cooldown.
        private class VoiceThrottle
        {
            private readonly int every;
            private readonly float cooldown;
            private int count;
            private float last = -100f;
            public VoiceThrottle(int every, float cooldown) { this.every = every; this.cooldown = cooldown; }
            public bool Due()
            {
                bool due = count++ % every == 0 && Time.time - last >= cooldown;
                if (due) last = Time.time;
                return due;
            }
            public void Reset() { count = 0; last = -100f; }
        }

        private readonly VoiceThrottle bounceThrottle = new VoiceThrottle(3, 7f);
        private readonly VoiceThrottle missThrottle = new VoiceThrottle(2, 8f);
        private readonly VoiceThrottle idleThrottle = new VoiceThrottle(1, 15f);
        private readonly VoiceThrottle helpThrottle = new VoiceThrottle(1, 12f);
        private readonly List<int> sfxMatches = new List<int>();
        private readonly Dictionary<SfxType, int> lastSfx = new Dictionary<SfxType, int>();
        private readonly Dictionary<SfxType, float> lastSfxTime = new Dictionary<SfxType, float>();
        private readonly Dictionary<string[], int> lastPick = new Dictionary<string[], int>();

        public void ResetThrottles()
        {
            bounceThrottle.Reset(); missThrottle.Reset(); idleThrottle.Reset(); helpThrottle.Reset();
        }

        #region Music + SFX
        public void PlayBGM()
        {
            if (bgmSource == null || bgmSource.clip == null || bgmSource.isPlaying) return;
            bgmSource.Play();
        }
        public void StopBGM() { if (bgmSource != null) bgmSource.Stop(); }

        // A type may have several entries; one is picked at random, never the same twice in a row.
        // The same SFX never stacks inside 60 ms (a ball sliding along two blocks).
        public void PlaySFX(SfxType type)
        {
            if (sfxSource == null || sfxData == null || type == SfxType.None) return;
            if (lastSfxTime.TryGetValue(type, out float t) && Time.unscaledTime - t < 0.06f) return;
            lastSfxTime[type] = Time.unscaledTime;
            sfxMatches.Clear();
            for (int i = 0; i < sfxData.Length; i++)
                if (sfxData[i] != null && sfxData[i].type == type && sfxData[i].clip != null) sfxMatches.Add(i);
            if (sfxMatches.Count == 0) return;
            lastSfx.TryGetValue(type, out int last);
            int pick = sfxMatches[Random.Range(0, sfxMatches.Count)];
            if (sfxMatches.Count > 1 && pick == last)
                pick = sfxMatches[(sfxMatches.IndexOf(pick) + 1) % sfxMatches.Count];
            lastSfx[type] = pick;
            sfxSource.PlayOneShot(sfxData[pick].clip, sfxData[pick].volume);
        }
        #endregion

        #region Voice
        private static RuntimeAudioLoader Loader => RuntimeAudioLoader.Instance;

        public bool IsVoicePlaying => Loader != null && Loader._commonAudioSource != null && Loader._commonAudioSource.isPlaying;

        public void StopVoice()
        {
            if (Loader != null) Loader.StopCommonAudioSource();
        }

        private float Play(string key)
        {
            if (Loader == null || string.IsNullOrEmpty(key)) return -1f;
            return Loader.PlayRuntimeAudio(key);
        }

        private float PlayRandom(string[] keys)
        {
            if (keys == null || keys.Length == 0) return -1f;
            lastPick.TryGetValue(keys, out int last);
            int pick = Random.Range(0, keys.Length);
            if (keys.Length > 1 && pick == last) pick = (pick + 1) % keys.Length;
            lastPick[keys] = pick;
            return Play(keys[pick]);
        }

        private static string At(string[] keys, int i) => keys != null && i >= 0 && i < keys.Length ? keys[i] : null;

        // Low-priority lines never cut a line that is already playing.
        private float PlayIfQuiet(string[] keys) => IsVoicePlaying ? -1f : PlayRandom(keys);
        private float PlayIfQuiet(string key) => IsVoicePlaying ? -1f : Play(key);

        public float PlayIntroSlide(int slideIndex) => Play(At(audioMapper.introSlides, slideIndex));

        // Ending story, after the last rescue.
        public float PlayOutroSlide(int slideIndex) => Play(At(audioMapper.outroSlides, slideIndex));

        // One merged line per level: the story beat + the objective. Never says a level number.
        public float PlayLevelIntro(int levelIndex) => Play(At(audioMapper.levelIntros, levelIndex));

        // First pad bounce of level 1 only.
        public float PlayFirstBounce() => Play(audioMapper.firstBounce);
        public float PlayBounce() => bounceThrottle.Due() ? PlayIfQuiet(audioMapper.bounce) : -1f;
        public float PlayMiss() => missThrottle.Due() ? PlayIfQuiet(audioMapper.miss) : -1f;
        // Target 1 of a two-stage level done: the pad starts to rise.
        public float PlayStageDone() { StopVoice(); return PlayRandom(audioMapper.stageDone); }
        // Final target hit, as the rescue starts: "Yay! You rescued our friend!" (one of several).
        public float PlayLevelWin() { StopVoice(); return PlayRandom(audioMapper.levelWin); }
        // Sticker / badge panel: "You earned the First Bounce sticker!"
        public float PlayLevelLose() { StopVoice(); return PlayRandom(audioMapper.levelLose); }
        // No touch for ~10 s (shown with the hand hint): "Pull the ball back, then let go!"
        public float PlayIdle() => idleThrottle.Due() ? PlayIfQuiet(audioMapper.idle) : -1f;
        // Several misses in a row: the hand shows a working shot.
        public float PlayHelpShot() => helpThrottle.Due() ? PlayIfQuiet(audioMapper.helpShot) : -1f;
        #endregion
    }

    [System.Serializable]
    public class AudioMapper
    {
        public string[] introSlides = { "slide1", "slide2", "slide3" };
        public string[] outroSlides = { "outro1" };
        public string[] levelIntros = { "levelintro1", "levelintro2", "levelintro3", "levelintro4", "levelintro5",
                                        "levelintro6", "levelintro7", "levelintro8", "levelintro9", "levelintro10" };
        public string firstBounce = "firstbounce";
        public string[] bounce = { "bounce1", "bounce2", "bounce3" };
        public string[] miss = { "miss1", "miss2", "miss3", "miss4" };
        public string[] stageDone = { "stagedone1", "stagedone2" };
        public string[] levelWin = { "levelwin1", "levelwin2", "levelwin3", "levelwin4" };
        public string[] levelLose = { "levellose1", "levellose2", "levellose3" };
        public string[] idle = { "idle1", "idle2" };
        public string[] helpShot = { "helpshot1", "helpshot2" };
    }
}
