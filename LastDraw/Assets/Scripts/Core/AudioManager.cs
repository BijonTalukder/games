using UnityEngine;

namespace LastDraw
{
    [RequireComponent(typeof(AudioSource))]
    public class AudioManager : MonoBehaviour
    {
        private static readonly System.Random NoiseRng = new System.Random(11);
        [SerializeField] private AudioSource source;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private AudioClip countdownClip;
        private AudioClip drawClip;
        private AudioClip shotClip;
        private AudioClip falseStartClip;
        private AudioClip victoryClip;
        private AudioClip defeatClip;
        private AudioClip clickClip;
        private AudioClip impactClip;
        private AudioClip ricochetClip;
        private AudioClip slowInClip;
        private AudioClip slowOutClip;
        private AudioClip thudClip;
        private AudioClip heartbeatClip;
        private AudioSource ambienceSource;
        private AudioSource sfxSource;

        private void Awake()
        {
            if (source == null) source = GetComponent<AudioSource>();

            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = false;

            countdownClip = CreateTone("Countdown Tick", 440f, 0.08f, 0.18f);
            drawClip = CreateTone("Draw Cue", 880f, 0.2f, 0.3f);
            shotClip = CreateNoise("Gunshot", 0.24f, 0.55f);
            falseStartClip = CreateTone("False Start", 130f, 0.35f, 0.3f);
            victoryClip = CreateTone("Victory", 660f, 0.4f, 0.25f);
            defeatClip = CreateTone("Defeat", 110f, 0.5f, 0.3f);
            // Cinematic sound design. All clips are synthesised (System.Random keeps UnityEngine.Random untouched).
            var rnd = new System.Random(7);
            shotClip = CreateGunshot(rnd);
            clickClip = CreateClick(rnd);
            impactClip = CreateImpact(rnd);
            ricochetClip = CreateRicochet(rnd);
            slowInClip = CreateSweep("Slow-mo In", 900f, 90f, 0.7f, 0.35f);
            slowOutClip = CreateSweep("Slow-mo Out", 90f, 900f, 0.5f, 0.3f);
            thudClip = CreateThud(rnd);
            heartbeatClip = CreateHeartbeat();

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            ambienceSource = gameObject.AddComponent<AudioSource>();
            ambienceSource.clip = CreateWind(rnd);
            ambienceSource.loop = true;
            ambienceSource.volume = 0.16f;
            ambienceSource.spatialBlend = 0f;
            ambienceSource.playOnAwake = false;
            ambienceSource.Play();
        }

        private void Update()
        {
            // Everything slows down and drops in pitch with the slow motion.
            float pitch = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(Time.timeScale));
            if (source != null) source.pitch = pitch;
            if (sfxSource != null) sfxSource.pitch = pitch;
            if (ambienceSource != null) ambienceSource.pitch = Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(Time.timeScale));
        }

        public void PlayDrawClick() => PlaySfx(clickClip, 0.8f);
        public void PlayImpact() => PlaySfx(impactClip, 1f);
        public void PlayRicochet() => PlaySfx(ricochetClip, 0.8f);
        public void PlaySlowMoIn() => PlaySfx(slowInClip, 0.6f);
        public void PlaySlowMoOut() => PlaySfx(slowOutClip, 0.5f);
        public void PlayThud() => PlaySfx(thudClip, 0.9f);
        public void PlayHeartbeat() => PlaySfx(heartbeatClip, 0.7f);

        private void PlaySfx(AudioClip clip, float gain)
        {
            if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, volume * gain * 1.4f);
        }

        public void PlayCountdownCue() => Play(countdownClip);
        public void PlayDrawCue() => Play(drawClip);
        public void PlayShot() => Play(shotClip);
        public void PlayFalseStart() => Play(falseStartClip);
        public void PlayResult(bool victory) => Play(victory ? victoryClip : defeatClip);

        public void StopAll()
        {
            if (source != null) source.Stop();
            if (sfxSource != null) sfxSource.Stop();
        }

        private void Play(AudioClip clip)
        {
            if (source != null && clip != null)
            {
                source.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip CreateTone(string name, float frequency, float duration, float amplitude)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
            var samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float time = i / (float)sampleRate;
                float fade = 1f - (i / (float)sampleCount);
                samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * time) * amplitude * fade * fade;
            }

            var clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip FromSamples(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, 44100, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateGunshot(System.Random r)
        {
            const int sr = 44100; int n = (int)(sr * 0.9f); var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float crack = ((float)r.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 55f);
                lp += (((float)r.NextDouble() * 2f - 1f) - lp) * 0.08f;
                float boom = lp * 3.2f * Mathf.Exp(-t * 7f);
                float thump = Mathf.Sin(2f * Mathf.PI * (70f - 40f * t) * t) * Mathf.Exp(-t * 14f);
                d[i] = Mathf.Clamp(crack * 0.9f + boom * 0.55f + thump * 0.8f, -1f, 1f) * 0.9f;
            }
            return FromSamples("Gunshot", d);
        }

        private static AudioClip CreateClick(System.Random r)
        {
            const int sr = 44100; int n = (int)(sr * 0.18f); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float a = (t < 0.01f ? 1f : 0f) + (t > 0.07f && t < 0.08f ? 0.8f : 0f);
                d[i] = ((float)r.NextDouble() * 2f - 1f) * a * Mathf.Exp(-t * 20f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 2600f * t) * a * 0.2f;
            }
            return FromSamples("Revolver Click", d);
        }

        private static AudioClip CreateImpact(System.Random r)
        {
            const int sr = 44100; int n = (int)(sr * 0.35f); var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                lp += (((float)r.NextDouble() * 2f - 1f) - lp) * 0.25f;
                d[i] = (lp * 1.6f * Mathf.Exp(-t * 22f) + Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-t * 16f)) * 0.8f;
            }
            return FromSamples("Bullet Impact", d);
        }

        private static AudioClip CreateRicochet(System.Random r)
        {
            const int sr = 44100; int n = (int)(sr * 0.5f); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr; float f = 3200f - 2200f * t;
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 7f) * 0.3f + ((float)r.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 60f) * 0.25f;
            }
            return FromSamples("Ricochet", d);
        }

        private static AudioClip CreateSweep(string name, float from, float to, float duration, float amp)
        {
            const int sr = 44100; int n = (int)(sr * duration); var d = new float[n]; float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n; float f = Mathf.Lerp(from, to, t * t);
                phase += 2f * Mathf.PI * f / sr;
                d[i] = Mathf.Sin(phase) * amp * Mathf.Sin(Mathf.PI * t) * 0.6f;
            }
            return FromSamples(name, d);
        }

        private static AudioClip CreateThud(System.Random r)
        {
            const int sr = 44100; int n = (int)(sr * 0.6f); var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr; lp += (((float)r.NextDouble() * 2f - 1f) - lp) * 0.06f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 48f * t) * Mathf.Exp(-t * 9f) + lp * 2f * Mathf.Exp(-t * 14f)) * 0.9f;
            }
            return FromSamples("Body Fall", d);
        }

        private static AudioClip CreateHeartbeat()
        {
            const int sr = 44100; int n = (int)(sr * 0.9f); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float beat = Mathf.Exp(-Mathf.Pow((t - 0.05f) * 28f, 2f)) + 0.7f * Mathf.Exp(-Mathf.Pow((t - 0.32f) * 28f, 2f));
                d[i] = Mathf.Sin(2f * Mathf.PI * 55f * t) * beat * 0.8f;
            }
            return FromSamples("Heartbeat", d);
        }

        private static AudioClip CreateWind(System.Random r)
        {
            const int sr = 22050; int n = sr * 6; var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                lp += (((float)r.NextDouble() * 2f - 1f) - lp) * 0.02f;
                float gust = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / 6f * 2f);
                d[i] = lp * 4f * gust;
            }
            // cross-fade the loop point
            int f = sr / 4;
            for (int i = 0; i < f; i++) { float a = i / (float)f; d[i] = d[i] * a + d[n - f + i] * (1f - a); }
            var clip = AudioClip.Create("Wind", n, 1, sr, false);
            clip.SetData(d, 0);
            return clip;
        }

        private static AudioClip CreateNoise(string name, float duration, float amplitude)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
            var samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float fade = 1f - (i / (float)sampleCount);
                float noise = (float)NoiseRng.NextDouble() * 2f - 1f;
                float thump = Mathf.Sin(2f * Mathf.PI * 90f * (i / (float)sampleRate));
                samples[i] = (noise * 0.7f + thump * 0.3f) * amplitude * fade * fade;
            }

            var clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
