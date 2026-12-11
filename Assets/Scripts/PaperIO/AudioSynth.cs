using UnityEngine;

namespace PaperIO
{
    /// <summary>
    /// Procedural Web/Headless-safe audio synthesizer and gain-layer router.
    /// Implements the craft-game-floors audio floor: pickup/capture blip,
    /// milestone triad sting, elimination hit, UI click, and ambient bed,
    /// all with 5 ms fade-in/out envelopes and exposed MusicVol / SFXVol scaling.
    /// </summary>
    public class AudioSynth : MonoBehaviour
    {
        public static float MusicVol = 0.65f;
        public static float SFXVol = 0.85f;
        public static bool IsDucked { get; private set; }

        private AudioSource _sfxSource;
        private AudioSource _ambientSource;

        private AudioClip _captureClip;
        private AudioClip _milestoneClip;
        private AudioClip _killClip;
        private AudioClip _deathClip;
        private AudioClip _uiClickClip;
        private AudioClip _coinClip;
        private AudioClip _ambientClip;

        private const int SampleRate = 44100;

        public void Initialize()
        {
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
                _sfxSource.spatialBlend = 0f;
            }

            if (_ambientSource == null)
            {
                _ambientSource = gameObject.AddComponent<AudioSource>();
                _ambientSource.playOnAwake = false;
                _ambientSource.loop = true;
                _ambientSource.spatialBlend = 0f;
            }

            if (_captureClip == null) _captureClip = BuildCaptureBlip();
            if (_milestoneClip == null) _milestoneClip = BuildMilestoneSting();
            if (_killClip == null) _killClip = BuildKillSting();
            if (_deathClip == null) _deathClip = BuildDeathThud();
            if (_uiClickClip == null) _uiClickClip = BuildUiClick();
            if (_coinClip == null) _coinClip = BuildCoinPickup();
            if (_ambientClip == null) _ambientClip = BuildAmbientBed();

            _ambientSource.clip = _ambientClip;
            ApplyVolumes();
            if (!_ambientSource.isPlaying)
                _ambientSource.Play();
        }

        public void SetMusicVolume(float normalized)
        {
            MusicVol = Mathf.Clamp01(normalized);
            ApplyVolumes();
        }

        public void SetSFXVolume(float normalized)
        {
            SFXVol = Mathf.Clamp01(normalized);
            ApplyVolumes();
        }

        public void SetDucked(bool ducked)
        {
            IsDucked = ducked;
            ApplyVolumes();
        }

        public void ApplyVolumes()
        {
            if (_ambientSource != null)
            {
                float duckFactor = IsDucked ? 0.5f : 1f; // ~ -6 dB when paused
                _ambientSource.volume = MusicVol * 0.28f * duckFactor;
            }
            if (_sfxSource != null)
            {
                _sfxSource.volume = SFXVol;
            }
        }

        public void PlayCapture(float sizeFactor = 0f)
        {
            if (_sfxSource == null || _captureClip == null) return;
            _sfxSource.pitch = Mathf.Clamp(1.0f + sizeFactor * 0.25f + Random.Range(-0.06f, 0.06f), 0.85f, 1.45f);
            _sfxSource.PlayOneShot(_captureClip, 0.65f * SFXVol);
        }

        public void PlayKill()
        {
            if (_sfxSource == null || _killClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.08f);
            _sfxSource.PlayOneShot(_killClip, 0.80f * SFXVol);
        }

        public void PlayMilestone()
        {
            if (_sfxSource == null || _milestoneClip == null) return;
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_milestoneClip, 0.75f * SFXVol);
        }

        public void PlayDeath()
        {
            if (_sfxSource == null || _deathClip == null) return;
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_deathClip, 0.85f * SFXVol);
        }

        public void PlayUiClick()
        {
            if (_sfxSource == null || _uiClickClip == null) return;
            _sfxSource.pitch = Random.Range(0.95f, 1.05f);
            _sfxSource.PlayOneShot(_uiClickClip, 0.55f * SFXVol);
        }

        public void PlayCoinPickup()
        {
            if (_sfxSource == null || _coinClip == null) return;
            _sfxSource.pitch = Random.Range(0.98f, 1.04f);
            _sfxSource.PlayOneShot(_coinClip, 0.80f * SFXVol);
        }

        private static AudioClip BuildCoinPickup()
        {
            const float dur = 0.22f;
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            int split = Mathf.RoundToInt(SampleRate * 0.065f);

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float freq = i < split ? 1318.51f : 1975.53f; // E6 -> B6 crisp coin chime
                float env = FadeEnvelope(i, n) * Mathf.Pow(1f - t, 0.9f);
                float sample = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)SampleRate)) * 0.72f
                             + Mathf.Sin(4f * Mathf.PI * freq * (i / (float)SampleRate)) * 0.18f;
                data[i] = sample * env * 0.5f;
            }

            return MakeClip("CoinPickup", data);
        }

        private static AudioClip BuildCaptureBlip()
        {
            const float dur = 0.11f;
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float freq = Mathf.Lerp(660f, 1180f, Ease.OutQuad(t));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = FadeEnvelope(i, n) * Mathf.Pow(1f - t, 1.2f);
                data[i] = Mathf.Sin(phase) * env * 0.5f;
            }

            return MakeClip("CaptureBlip", data);
        }

        private static AudioClip BuildMilestoneSting()
        {
            const float dur = 0.42f;
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5 E5 G5 C6
            float noteDur = 0.13f;
            float stride = 0.085f;

            for (int k = 0; k < notes.Length; k++)
            {
                int start = Mathf.RoundToInt(k * stride * SampleRate);
                int len = Mathf.RoundToInt(noteDur * SampleRate);
                float freq = notes[k];
                for (int j = 0; j < len && start + j < n; j++)
                {
                    float lt = j / (float)len;
                    float env = FadeEnvelope(j, len) * Mathf.Pow(1f - lt, 0.9f);
                    float s = Mathf.Sin(2f * Mathf.PI * freq * (j / (float)SampleRate)) * 0.7f
                            + Mathf.Sin(4f * Mathf.PI * freq * (j / (float)SampleRate)) * 0.2f;
                    data[start + j] += s * env * 0.35f;
                }
            }

            return MakeClip("MilestoneSting", data);
        }

        private static AudioClip BuildKillSting()
        {
            const float dur = 0.18f;
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float freq = t < 0.4f
                    ? Mathf.Lerp(420f, 880f, t / 0.4f)
                    : Mathf.Lerp(880f, 620f, (t - 0.4f) / 0.6f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = FadeEnvelope(i, n) * (1f - t * 0.7f);
                data[i] = Mathf.Clamp(Mathf.Sin(phase) * 1.4f, -0.8f, 0.8f) * env * 0.45f;
            }

            return MakeClip("KillSting", data);
        }

        private static AudioClip BuildDeathThud()
        {
            const float dur = 0.32f;
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float freq = Mathf.Lerp(260f, 65f, Ease.OutQuad(t));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = FadeEnvelope(i, n) * Mathf.Pow(1f - t, 1.4f);
                data[i] = Mathf.Sin(phase) * env * 0.6f;
            }

            return MakeClip("DeathThud", data);
        }

        private static AudioClip BuildUiClick()
        {
            const float dur = 0.025f;
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            uint seed = 2463534242u;
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                float noise = ((seed & 0xFFFF) / 32768f) - 1f;
                lp = Mathf.Lerp(lp, noise, 0.35f);
                float env = FadeEnvelope(i, n) * (1f - i / (float)n);
                data[i] = lp * env * 0.55f;
            }

            return MakeClip("UiClick", data);
        }

        private static AudioClip BuildAmbientBed()
        {
            const float dur = 6.0f;
            int n = Mathf.RoundToInt(SampleRate * dur);
            float[] data = new float[n];
            uint seed = 13379001u;
            float brown = 0f;

            // Seamless 6s loop of warm low-passed brown noise + gentle root fifth drone
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                float white = ((seed & 0xFFFF) / 32768f) - 1f;
                brown = Mathf.Clamp(brown * 0.992f + white * 0.04f, -0.5f, 0.5f);

                float pad = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.12f
                          + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.07f;
                float swell = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * (t / dur));
                data[i] = (brown * 0.25f + pad) * swell * 0.35f;
            }

            // Crossfade seam over first/last 50ms for clickless loop
            int seam = Mathf.RoundToInt(0.05f * SampleRate);
            for (int i = 0; i < seam; i++)
            {
                float w = i / (float)seam;
                data[i] = Mathf.Lerp(data[n - seam + i], data[i], w);
            }

            return MakeClip("AmbientBed", data);
        }

        private static float FadeEnvelope(int i, int total)
        {
            int fadeSamples = Mathf.Min(Mathf.RoundToInt(0.005f * SampleRate), total / 4);
            if (fadeSamples <= 0) return 1f;
            if (i < fadeSamples) return i / (float)fadeSamples;
            if (i > total - fadeSamples) return (total - i) / (float)fadeSamples;
            return 1f;
        }

        private static AudioClip MakeClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
