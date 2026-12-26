using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusAudio : MonoBehaviour
    {
        private const string PrefMaster = "Eternius_MasterVol";
        private const string PrefMusic = "Eternius_MusicVol";
        private const string PrefSfx = "Eternius_SfxVol";
        private const string PrefMuted = "Eternius_Muted";

        public static EterniusAudio Instance { get; private set; }

        public static float MasterVolume { get; private set; } = 1.0f;
        public static float MusicVolume { get; private set; } = 0.55f;
        public static float SfxVolume { get; private set; } = 0.90f;
        public static bool Muted { get; private set; }

        private AudioSource _src;
        private AudioSource _musicSrc;

        private AudioClip _bolt;
        private AudioClip _nova;
        private AudioClip[] _hits;
        private AudioClip[] _swings;
        private AudioClip[] _pickups;
        private AudioClip _chest;
        private AudioClip[] _gates;
        private AudioClip[] _hurts;
        private AudioClip[] _bossRoars;
        private AudioClip _win;
        private AudioClip _lose;

        // UI clips
        private AudioClip _uiHover;
        private AudioClip _uiClick;
        private AudioClip _uiBack;
        private AudioClip _uiSwitchOn;
        private AudioClip _uiSwitchOff;
        private AudioClip _uiBookOpen;
        private AudioClip _uiBookClose;
        private AudioClip _uiPageFlip;
        private AudioClip _uiDisabled;
        private AudioClip _uiConfirm;

        // Music state
        private AudioClip _musicClip;
        private float _musicIntensity = 0.32f;
        private float _musicFade = 0f;
        private float _musicTargetFade = 1f;
        private const float FadeDuration = 1.5f;

        private void Awake()
        {
            Instance = this;
            LoadVolumeSettings();

            _src = GetComponent<AudioSource>();
            if (_src == null) _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;
            _src.volume = 1f;

            var musicGo = transform.Find("MusicSource");
            if (musicGo == null)
            {
                var go = new GameObject("MusicSource");
                go.transform.SetParent(transform, false);
                musicGo = go.transform;
            }
            _musicSrc = musicGo.GetComponent<AudioSource>();
            if (_musicSrc == null) _musicSrc = musicGo.gameObject.AddComponent<AudioSource>();
            _musicSrc.playOnAwake = false;
            _musicSrc.spatialBlend = 0f;
            _musicSrc.loop = true;
            _musicSrc.volume = 0f;

            // Load real CC0 combat SFX with synthesized fallbacks only if a clip is missing
            _bolt = LoadOrFallback("Audio/SFX/Combat/magic1", () => MakeTone("sfx_bolt", 0.10f, 620f, 260f, 0.22f, false));
            _nova = LoadOrFallback("Audio/SFX/Combat/spell", () => MakeTone("sfx_nova", 0.36f, 240f, 70f, 0.30f, true));
            _hits = LoadArray(new[] { "Audio/SFX/Combat/knifeSlice", "Audio/SFX/Combat/chop" },
                () => MakeTone("sfx_hit", 0.07f, 180f, 80f, 0.20f, true));
            _swings = LoadArray(new[] { "Audio/SFX/Combat/swing", "Audio/SFX/Combat/swing2", "Audio/SFX/Combat/swing3" },
                () => MakeTone("sfx_dash", 0.14f, 420f, 900f, 0.16f, true));
            _pickups = LoadArray(new[] { "Audio/SFX/Combat/pickup_coin1", "Audio/SFX/Combat/pickup_coin2" },
                () => MakeChord("sfx_pickup", 0.28f, new[] { 523.25f, 659.25f, 783.99f }, 0.22f));
            _chest = LoadOrFallback("Audio/SFX/Combat/handleCoins",
                () => MakeChord("sfx_chest", 0.42f, new[] { 440f, 554.37f, 659.25f, 880f }, 0.24f));
            _gates = LoadArray(new[] { "Audio/SFX/Combat/gate_open", "Audio/SFX/Combat/doorOpen" },
                () => MakeChord("sfx_gate", 0.68f, new[] { 196f, 293.66f, 392f, 587.33f }, 0.28f));
            _hurts = LoadArray(new[] { "Audio/SFX/Combat/armor_hurt", "Audio/SFX/Combat/cloth_hurt" },
                () => MakeTone("sfx_hurt", 0.18f, 150f, 55f, 0.28f, true));
            _bossRoars = LoadArray(new[] { "Audio/SFX/Combat/boss_roar1", "Audio/SFX/Combat/boss_roar2", "Audio/SFX/Combat/boss_roar3" },
                () => MakeTone("sfx_boss", 0.72f, 110f, 48f, 0.35f, true));
            _win = LoadOrFallback("Audio/SFX/Combat/victory",
                () => MakeChord("sfx_win", 0.90f, new[] { 261.63f, 329.63f, 392f, 523.25f, 659.25f }, 0.28f));
            _lose = LoadOrFallback("Audio/SFX/Combat/defeat",
                () => MakeChord("sfx_lose", 0.85f, new[] { 220f, 207.65f, 174.61f, 130.81f }, 0.26f));

            // Load real CC0 UI SFX
            _uiHover = Resources.Load<AudioClip>("Audio/SFX/UI/tap-a");
            _uiClick = Resources.Load<AudioClip>("Audio/SFX/UI/click-a") ?? Resources.Load<AudioClip>("Audio/SFX/UI/metalClick");
            _uiBack = Resources.Load<AudioClip>("Audio/SFX/UI/click-b");
            _uiSwitchOn = Resources.Load<AudioClip>("Audio/SFX/UI/switch-a");
            _uiSwitchOff = Resources.Load<AudioClip>("Audio/SFX/UI/switch-b");
            _uiBookOpen = Resources.Load<AudioClip>("Audio/SFX/UI/bookOpen");
            _uiBookClose = Resources.Load<AudioClip>("Audio/SFX/UI/bookClose");
            _uiPageFlip = Resources.Load<AudioClip>("Audio/SFX/UI/bookFlip1");
            _uiDisabled = Resources.Load<AudioClip>("Audio/SFX/UI/metalLatch");
            _uiConfirm = Resources.Load<AudioClip>("Audio/SFX/UI/interface1");

            // Load music track
            _musicClip = Resources.Load<AudioClip>("Audio/Music/jrpg_battle_loop");
        }

        private void Start()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            bool calm = sceneName == "StartMenu" || sceneName == "OpenWorld";
            _musicIntensity = calm ? 0.32f : 0.48f;
            StartMusic(_musicIntensity);
        }

        private void Update()
        {
            if (_musicSrc == null || !_musicSrc.isPlaying) return;
            if (!Mathf.Approximately(_musicFade, _musicTargetFade))
                _musicFade = Mathf.MoveTowards(_musicFade, _musicTargetFade, Time.unscaledDeltaTime / FadeDuration);
            _musicSrc.volume = Muted ? 0f : Mathf.Clamp01(MasterVolume * MusicVolume * _musicIntensity * _musicFade);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void LoadVolumeSettings()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMaster, 1.0f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusic, 0.55f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfx, 0.90f));
            Muted = PlayerPrefs.GetInt(PrefMuted, 0) == 1;
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            PlayerPrefs.SetInt(PrefMuted, muted ? 1 : 0);
            PlayerPrefs.Save();
            if (_musicSrc != null)
                _musicSrc.volume = Muted ? 0f : Mathf.Clamp01(MasterVolume * MusicVolume * _musicIntensity * _musicFade);
        }

        public void ApplyVolumeSettings(float master, float music, float sfx)
        {
            MasterVolume = Mathf.Clamp01(master);
            MusicVolume = Mathf.Clamp01(music);
            SfxVolume = Mathf.Clamp01(sfx);
            PlayerPrefs.SetFloat(PrefMaster, MasterVolume);
            PlayerPrefs.SetFloat(PrefMusic, MusicVolume);
            PlayerPrefs.SetFloat(PrefSfx, SfxVolume);
            PlayerPrefs.Save();

            if (_musicSrc != null)
                _musicSrc.volume = Muted ? 0f : Mathf.Clamp01(MasterVolume * MusicVolume * _musicIntensity * _musicFade);
        }

        public void StartMusic(float intensity)
        {
            _musicIntensity = Mathf.Clamp01(intensity);
            if (_musicSrc == null || _musicClip == null) return;
            if (_musicSrc.clip != _musicClip) _musicSrc.clip = _musicClip;
            _musicFade = 0f;
            _musicTargetFade = 1f;
            _musicSrc.volume = 0f;
            if (!_musicSrc.isPlaying) _musicSrc.Play();
        }

        public void SetMusicIntensity(float normalized)
        {
            _musicIntensity = Mathf.Clamp01(normalized);
            if (_musicSrc != null && _musicSrc.isPlaying)
                _musicSrc.volume = Muted ? 0f : Mathf.Clamp01(MasterVolume * MusicVolume * _musicIntensity * _musicFade);
        }

        // Combat SFX (existing public API preserved)
        public void PlayBolt() => Play(_bolt, 0.55f, true);
        public void PlayNova() => Play(_nova, 0.85f, true);
        public void PlayHit() => PlayRandom(_hits, 0.58f, true);
        public void PlayPickup() => PlayRandom(_pickups, 0.72f, true);
        public void PlayChest() => Play(_chest, 0.85f, false);
        public void PlayGateOpen() => PlayRandom(_gates, 0.88f, false);
        public void PlayDash() => PlayRandom(_swings, 0.65f, true);
        public void PlayHurt() => PlayRandom(_hurts, 0.78f, true);
        public void PlayBossRoar() => PlayRandom(_bossRoars, 0.92f, true);
        public void PlayVictory() => Play(_win, 0.92f, false);
        public void PlayDefeat() => Play(_lose, 0.88f, false);

        // UI SFX
        public void PlayUiHover() => Play(_uiHover, 0.35f, false);
        public void PlayUiClick() => Play(_uiClick, 0.60f, false);
        public void PlayUiBack() => Play(_uiBack, 0.58f, false);
        public void PlayUiToggle(bool on) => Play(on ? _uiSwitchOn : _uiSwitchOff, 0.55f, false);
        public void PlayUiModal(bool open) => Play(open ? _uiBookOpen : _uiBookClose, 0.68f, false);
        public void PlayUiPageFlip() => Play(_uiPageFlip, 0.60f, false);
        public void PlayUiDisabled() => Play(_uiDisabled, 0.55f, false);
        public void PlayUiConfirm() => Play(_uiConfirm, 0.78f, false);

        public void PlayExternalClip(AudioClip clip, float vol = 0.6f, bool varyPitch = true) => Play(clip, vol, varyPitch);

        private void PlayRandom(AudioClip[] clips, float vol, bool varyPitch)
        {
            if (clips == null || clips.Length == 0) return;
            var clip = clips[Random.Range(0, clips.Length)];
            Play(clip, vol, varyPitch);
        }

        private void Play(AudioClip clip, float vol, bool varyPitch)
        {
            if (Muted || _src == null || clip == null) return;
            float scaled = Mathf.Clamp01(vol * MasterVolume * SfxVolume);
            if (scaled <= 0.001f) return;
            _src.pitch = varyPitch ? Random.Range(0.93f, 1.07f) : 1f;
            _src.PlayOneShot(clip, scaled);
        }

        private static AudioClip LoadOrFallback(string resourcePath, System.Func<AudioClip> fallback)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            return clip != null ? clip : fallback?.Invoke();
        }

        private static AudioClip[] LoadArray(string[] paths, System.Func<AudioClip> fallback)
        {
            var list = new System.Collections.Generic.List<AudioClip>(paths.Length);
            foreach (var p in paths)
            {
                var c = Resources.Load<AudioClip>(p);
                if (c != null) list.Add(c);
            }
            if (list.Count == 0 && fallback != null)
            {
                var fb = fallback();
                if (fb != null) list.Add(fb);
            }
            return list.ToArray();
        }

        private static AudioClip MakeTone(string name, float dur, float fStart, float fEnd, float amp, bool noisy)
        {
            int sr = 22050;
            int n = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            var data = new float[n];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Pow(1f - t, 1.8f) * Mathf.Clamp01(t * 24f);
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float wave = Mathf.Sin(phase);
                if (noisy) wave = wave * 0.72f + ((float)rng.NextDouble() * 2f - 1f) * 0.28f;
                data[i] = wave * env * amp;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeChord(string name, float dur, float[] freqs, float amp)
        {
            int sr = 22050;
            int n = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float sec = (float)i / sr;
                float env = Mathf.Pow(1f - t, 1.5f) * Mathf.Clamp01(t * 18f);
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float delay = k * 0.055f;
                    if (sec >= delay)
                        sum += Mathf.Sin(2f * Mathf.PI * freqs[k] * (sec - delay));
                }
                data[i] = (sum / Mathf.Max(1, freqs.Length)) * env * amp;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
