using UnityEngine;

namespace LastDraw
{
    [RequireComponent(typeof(AudioSource))]
    public class AudioManager : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

        private AudioClip countdownClip;
        private AudioClip drawClip;
        private AudioClip shotClip;
        private AudioClip falseStartClip;
        private AudioClip victoryClip;
        private AudioClip defeatClip;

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
        }

        public void PlayCountdownCue() => Play(countdownClip);
        public void PlayDrawCue() => Play(drawClip);
        public void PlayShot() => Play(shotClip);
        public void PlayFalseStart() => Play(falseStartClip);
        public void PlayResult(bool victory) => Play(victory ? victoryClip : defeatClip);

        public void StopAll()
        {
            if (source != null) source.Stop();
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

        private static AudioClip CreateNoise(string name, float duration, float amplitude)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
            var samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float fade = 1f - (i / (float)sampleCount);
                float noise = Random.Range(-1f, 1f);
                float thump = Mathf.Sin(2f * Mathf.PI * 90f * (i / (float)sampleRate));
                samples[i] = (noise * 0.7f + thump * 0.3f) * amplitude * fade * fade;
            }

            var clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
