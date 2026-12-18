using UnityEngine;

namespace W.Presentation
{
    /// <summary>
    /// 程序化合成战场占位音效（步枪点射、重机枪连射、战防炮/迫击炮轰鸣、跳弹、命令点击、占点军号、战地风声环境底噪）。
    /// 所有片段均带 5ms 淡入淡出防爆音，并暴露 MusicVolume / SfxVolume 增益层供暂停设置滑块绑定。
    /// </summary>
    public class BattlefieldAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;

        public float MusicVolume { get; private set; } = 0.65f;
        public float SfxVolume { get; private set; } = 0.8f;

        private AudioSource _ambientSource;
        private AudioSource _uiSource;
        private AudioSource _sfxSource;
        private bool _pausedDuck;

        private AudioClip _ambientWind;
        private AudioClip _rifleCrack;
        private AudioClip _mgBurst;
        private AudioClip _cannonBoom;
        private AudioClip _explosion;
        private AudioClip _ricochet;
        private AudioClip _orderClick;
        private AudioClip _sectorCapture;
        private AudioClip _victoryBugle;
        private AudioClip _defeatHorn;

        private void Awake()
        {
            BuildClips();
            SetupSources();
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            ApplyVolumes();
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            ApplyVolumes();
        }

        public void SetPausedDuck(bool paused)
        {
            _pausedDuck = paused;
            ApplyVolumes();
        }

        public void PlayOrderClick()
        {
            PlayUi(_orderClick, 0.55f, Random.Range(0.95f, 1.06f));
        }

        public void PlayShot(bool isHeavyCannon, bool isMachineGun, Vector3 worldPos)
        {
            AudioClip clip = isHeavyCannon ? _cannonBoom : (isMachineGun ? _mgBurst : _rifleCrack);
            float baseVol = isHeavyCannon ? 0.72f : (isMachineGun ? 0.42f : 0.34f);
            PlayWorldSfx(clip, baseVol, Random.Range(0.92f, 1.08f));
        }

        public void PlayExplosion(Vector3 worldPos)
        {
            PlayWorldSfx(_explosion, 0.85f, Random.Range(0.88f, 1.05f));
        }

        public void PlayRicochet()
        {
            PlayWorldSfx(_ricochet, 0.55f, Random.Range(0.94f, 1.12f));
        }

        public void PlaySectorCaptured()
        {
            PlayUi(_sectorCapture, 0.75f, 1f);
        }

        public void PlayMatchResult(bool victory)
        {
            PlayUi(victory ? _victoryBugle : _defeatHorn, 0.85f, 1f);
        }

        public bool HasValidGeneratedClips()
        {
            return _ambientWind != null && _ambientWind.length > 0.5f &&
                   _rifleCrack != null && _rifleCrack.length > 0.05f &&
                   _explosion != null && _explosion.length > 0.2f;
        }

        public float EffectiveAmbientVolume => _ambientSource != null ? _ambientSource.volume : 0f;

        private void SetupSources()
        {
            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.clip = _ambientWind;
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;
            _ambientSource.playOnAwake = false;

            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.spatialBlend = 0f;
            _uiSource.playOnAwake = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.spatialBlend = 0f;
            _sfxSource.playOnAwake = false;

            ApplyVolumes();
            _ambientSource.Play();
        }

        private void ApplyVolumes()
        {
            float duckMult = _pausedDuck ? 0.5f : 1f;
            if (_ambientSource != null)
            {
                _ambientSource.volume = 0.28f * MusicVolume * duckMult;
            }
            if (_uiSource != null)
            {
                _uiSource.volume = SfxVolume;
            }
            if (_sfxSource != null)
            {
                _sfxSource.volume = SfxVolume;
            }
        }

        private void PlayUi(AudioClip clip, float scale, float pitch)
        {
            if (_uiSource == null || clip == null) return;
            _uiSource.pitch = pitch;
            _uiSource.PlayOneShot(clip, scale * SfxVolume);
        }

        private void PlayWorldSfx(AudioClip clip, float scale, float pitch)
        {
            if (_sfxSource == null || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, scale * SfxVolume);
        }

        private void BuildClips()
        {
            _ambientWind = CreateAmbientWindClip("SFX_AmbientWind", 5.0f);
            _rifleCrack = CreateNoiseBurstClip("SFX_RifleCrack", 0.14f, 1800f, 18f);
            _mgBurst = CreateMgBurstClip("SFX_MgBurst", 0.28f);
            _cannonBoom = CreateBoomClip("SFX_CannonBoom", 0.45f, 115f, 38f);
            _explosion = CreateBoomClip("SFX_Explosion", 0.72f, 82f, 26f);
            _ricochet = CreateRicochetClip("SFX_Ricochet", 0.24f);
            _orderClick = CreateOrderClickClip("SFX_OrderClick", 0.055f);
            _sectorCapture = CreateTriadBugleClip("SFX_SectorCapture", new[] { 392f, 493.88f, 587.33f }, 0.13f);
            _victoryBugle = CreateTriadBugleClip("SFX_VictoryBugle", new[] { 392f, 523.25f, 659.25f, 783.99f }, 0.16f);
            _defeatHorn = CreateTriadBugleClip("SFX_DefeatHorn", new[] { 329.63f, 293.66f, 246.94f }, 0.22f);
        }

        private static AudioClip CreateClipFromSamples(string name, float[] samples)
        {
            ApplyEdgeFade(samples, (int)(SampleRate * 0.005f));
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void ApplyEdgeFade(float[] samples, int fadeSamples)
        {
            int count = Mathf.Min(fadeSamples, samples.Length / 2);
            for (int i = 0; i < count; i++)
            {
                float gain = i / (float)Mathf.Max(1, count);
                samples[i] *= gain;
                samples[samples.Length - 1 - i] *= gain;
            }
        }

        private static AudioClip CreateAmbientWindClip(string name, float duration)
        {
            int len = (int)(SampleRate * duration);
            var data = new float[len];
            var rng = new System.Random(1938);
            float brown = 0f;
            for (int i = 0; i < len; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.96f + white * 0.04f, -1f, 1f);
                float t = i / (float)SampleRate;
                float swell = 0.65f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f / duration);
                data[i] = brown * 0.45f * swell + Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.05f * swell;
            }
            return CreateClipFromSamples(name, data);
        }

        private static AudioClip CreateNoiseBurstClip(string name, float duration, float toneHz, float decayRate)
        {
            int len = (int)(SampleRate * duration);
            var data = new float[len];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * decayRate);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.55f + white * 0.45f;
                float punch = Mathf.Sin(2f * Mathf.PI * toneHz * t * Mathf.Exp(-t * 9f));
                data[i] = Mathf.Clamp((lp * 0.72f + punch * 0.28f) * env, -1f, 1f);
            }
            return CreateClipFromSamples(name, data);
        }

        private static AudioClip CreateMgBurstClip(string name, float duration)
        {
            int len = (int)(SampleRate * duration);
            var data = new float[len];
            var rng = new System.Random(2424);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 24f)), 2f);
                float env = (1f - t / duration) * (0.25f + 0.75f * pulse);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = noise * env * 0.75f;
            }
            return CreateClipFromSamples(name, data);
        }

        private static AudioClip CreateBoomClip(string name, float duration, float startHz, float endHz)
        {
            int len = (int)(SampleRate * duration);
            var data = new float[len];
            var rng = new System.Random(name.GetHashCode() + 7);
            float brown = 0f;
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(startHz, endHz, Mathf.Sqrt(u));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.88f + white * 0.12f, -1f, 1f);
                float env = Mathf.Exp(-t * 5.2f);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.65f + brown * 0.75f) * env, -1f, 1f);
            }
            return CreateClipFromSamples(name, data);
        }

        private static AudioClip CreateRicochetClip(string name, float duration)
        {
            int len = (int)(SampleRate * duration);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float freq = Mathf.Lerp(2600f, 920f, t / duration);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Exp(-t * 14f);
                data[i] = Mathf.Sin(phase) * env * 0.65f;
            }
            return CreateClipFromSamples(name, data);
        }

        private static AudioClip CreateOrderClickClip(string name, float duration)
        {
            int len = (int)(SampleRate * duration);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float freq = Mathf.Lerp(740f, 1120f, t / duration);
                float env = Mathf.Exp(-t * 42f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.6f;
            }
            return CreateClipFromSamples(name, data);
        }

        private static AudioClip CreateTriadBugleClip(string name, float[] notesHz, float noteDuration)
        {
            int noteSamples = (int)(SampleRate * noteDuration);
            int totalSamples = noteSamples * notesHz.Length + (int)(SampleRate * 0.14f);
            var data = new float[totalSamples];

            for (int n = 0; n < notesHz.Length; n++)
            {
                int start = n * noteSamples;
                int length = (int)(noteSamples * 1.15f);
                float hz = notesHz[n];
                for (int i = 0; i < length && start + i < totalSamples; i++)
                {
                    float t = i / (float)SampleRate;
                    float env = Mathf.Sin(Mathf.Clamp01(i / (float)length) * Mathf.PI);
                    // 温暖铜管泛音组合（基音 + 2/3次谐波）
                    float tone = Mathf.Sin(2f * Mathf.PI * hz * t) * 0.65f
                               + Mathf.Sin(2f * Mathf.PI * hz * 2f * t) * 0.22f
                               + Mathf.Sin(2f * Mathf.PI * hz * 3f * t) * 0.08f;
                    data[start + i] = Mathf.Clamp(data[start + i] + tone * env * 0.5f, -1f, 1f);
                }
            }

            return CreateClipFromSamples(name, data);
        }
    }
}
