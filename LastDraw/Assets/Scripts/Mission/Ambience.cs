using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// The sound of the valley, made in code (no audio files): a steady dry wind everywhere, bird calls under the trees,
    /// and the crackle of the camp fire when Jack is near it.
    /// </summary>
    public class Ambience : MonoBehaviour
    {
        [SerializeField] private Transform listener, fire;
        [SerializeField] private float windVolume = 0.16f;
        private AudioSource wind, crackle; private AudioClip chirp; private float nextBird;

        private static AudioClip Noise(string name, float seconds, float lowpass, float gustHz, int seed)
        {
            int rate = 22050, n = (int)(rate * seconds); var d = new float[n]; var rnd = new System.Random(seed); float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), lowpass); lp2 = Mathf.Lerp(lp2, lp, lowpass);
                float t = i / (float)n, gust = 0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2f * gustHz) * Mathf.Sin(t * Mathf.PI * 2f);
                d[i] = lp2 * gust * 3f;
            }
            float peak = 0.0001f; for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            for (int i = 0; i < n; i++) d[i] *= 0.7f / peak;                 // the filtered noise is very quiet on its own
            int fade = rate / 4; for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[n - fade + i] * (1f - k); }   // loop without a click
            var c = AudioClip.Create(name, n - fade, 1, rate, false); var cut = new float[n - fade]; System.Array.Copy(d, cut, n - fade); c.SetData(cut, 0); return c;
        }
        private static AudioClip Crackle()
        {
            int rate = 22050, n = rate * 3; var d = new float[n]; var rnd = new System.Random(5); float env = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                if (rnd.NextDouble() < 0.0012) env = 0.5f + (float)rnd.NextDouble() * 0.5f;
                env *= 0.996f; lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), 0.08f);
                d[i] = (float)(rnd.NextDouble() * 2 - 1) * env * env * 0.7f + lp * 0.25f;
            }
            var c = AudioClip.Create("fire", n, 1, rate, false); c.SetData(d, 0); return c;
        }
        private static AudioClip Chirp()
        {
            int rate = 22050, n = (int)(rate * 0.5f); var d = new float[n]; float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate; int note = (int)(t / 0.16f); float lt = t - note * 0.16f;
                float f = (note == 1 ? 3400f : 2900f) + 900f * Mathf.Sin(lt * 40f);
                ph += f / rate; float env = lt < 0.11f ? Mathf.Sin(lt / 0.11f * Mathf.PI) : 0f;
                d[i] = Mathf.Sin(ph * Mathf.PI * 2f) * env * 0.35f;
            }
            var c = AudioClip.Create("bird", n, 1, rate, false); c.SetData(d, 0); return c;
        }

        private static AudioClip whistle;
        /// <summary>The two-note whistle from the back of the family photograph: played, far off and thin, at the things Jack remembers.</summary>
        public static void Whistle(float volume = 0.5f)
        {
            if (whistle == null)
            {
                int rate = 22050, n = (int)(rate * 1.7f); var d = new float[n]; float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate; bool second = t > 0.75f; float lt = second ? t - 0.75f : t; float len = second ? 0.9f : 0.6f;
                    float f = (second ? 880f : 1175f) * (1f + 0.006f * Mathf.Sin(t * 34f));
                    ph += f / rate; float env = lt < len ? Mathf.Pow(Mathf.Sin(lt / len * Mathf.PI), 0.6f) : 0f;
                    d[i] = (Mathf.Sin(ph * Mathf.PI * 2f) * 0.8f + Mathf.Sin(ph * Mathf.PI * 4f) * 0.12f) * env * 0.4f;
                }
                whistle = AudioClip.Create("whistle", n, 1, rate, false); whistle.SetData(d, 0);
            }
            var cam = Camera.main; if (cam != null) AudioSource.PlayClipAtPoint(whistle, cam.transform.position + cam.transform.forward * 2f, volume);
            WhistleCount++;
        }
        public static int WhistleCount { get; private set; }

        private void Start()
        {
            wind = gameObject.AddComponent<AudioSource>(); wind.clip = Noise("wind", 6f, 0.035f, 3f, 11); wind.loop = true; wind.volume = windVolume; wind.spatialBlend = 0f; wind.Play();
            chirp = Chirp();
            if (fire != null)
            {
                crackle = fire.gameObject.AddComponent<AudioSource>(); crackle.clip = Crackle(); crackle.loop = true; crackle.volume = 0.7f;
                crackle.spatialBlend = 1f; crackle.rolloffMode = AudioRolloffMode.Linear; crackle.minDistance = 2f; crackle.maxDistance = 22f; crackle.Play();
            }
            nextBird = Time.time + 3f;
        }

        /// <summary>A slow tune picked on one guitar (plucked-string synthesis, written for this game): it comes from the saloon porch and is gone by the edge of town.</summary>
        private static AudioClip Tune()
        {
            int rate = 22050; float beat = 0.62f; int n = (int)(rate * beat * 32); var d = new float[n]; var rnd = new System.Random(77);
            float[] hz = { 82.41f, 98.00f, 110.00f, 123.47f, 146.83f, 164.81f, 196.00f, 220.00f, 246.94f, 293.66f };       // E minor pentatonic
            int[] melody = { 5, -1, 7, 6, 5, -1, 4, -1, 2, -1, 4, 5, 4, -1, 2, -1, 5, -1, 7, 8, 9, -1, 8, 7, 5, -1, 4, 2, 0, -1, -1, -1 };
            int[] bass = { 0, -1, -1, -1, 0, -1, -1, -1, 2, -1, -1, -1, 2, -1, -1, -1, 0, -1, -1, -1, 4, -1, -1, -1, 0, -1, 2, -1, 0, -1, -1, -1 };
            void Pluck(int note, float start, float gain, float sustain)
            {
                int period = Mathf.Max(2, (int)(rate / hz[note])); var buf = new float[period];
                for (int i = 0; i < period; i++) buf[i] = (float)(rnd.NextDouble() * 2 - 1);
                int s0 = (int)(start * rate), len = (int)(rate * sustain); float prev = 0f;
                for (int i = 0; i < len && s0 + i < n; i++)
                {
                    int k = i % period; float v = buf[k]; float avg = (v + prev) * 0.5f * 0.9965f; prev = v; buf[k] = avg;
                    d[s0 + i] += v * gain * Mathf.Min(1f, (len - i) / (rate * 0.2f));
                }
            }
            for (int i = 0; i < 32; i++)
            {
                float jitter = (float)rnd.NextDouble() * 0.03f;
                if (melody[i] >= 0) Pluck(melody[i], i * beat + jitter, 0.5f, 2.2f);
                if (bass[i] >= 0) Pluck(bass[i], i * beat, 0.42f, 3.0f);
            }
            float peak = 0.0001f; for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i])); for (int i = 0; i < n; i++) d[i] *= 0.8f / peak;
            var c = AudioClip.Create("saloon_tune", n, 1, rate, false); c.SetData(d, 0); return c;
        }
        private static AudioClip Crickets()
        {
            int rate = 22050, n = rate * 4; var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate; float chirp = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 2.5f)); chirp = chirp * chirp * chirp;
                float trill = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 34f);
                d[i] = (Mathf.Sin(t * Mathf.PI * 2f * 4200f) * 0.6f + Mathf.Sin(t * Mathf.PI * 2f * 4630f) * 0.4f) * chirp * trill * 0.25f;
            }
            var c = AudioClip.Create("crickets", n, 1, rate, false); c.SetData(d, 0); return c;
        }
        private AudioSource music, crickets, storm;
        public bool MusicPlaying => music != null && music.isPlaying && music.volume > 0.02f;

        private void Update()
        {
            if (listener == null) return;
            if (music == null)
            {
                var mg = new GameObject("SaloonMusic"); mg.transform.SetParent(transform, false); mg.transform.position = new Vector3(-12.3f, 2f, -9.5f);
                music = mg.AddComponent<AudioSource>(); music.clip = Tune(); music.loop = true; music.spatialBlend = 1f; music.rolloffMode = AudioRolloffMode.Linear; music.minDistance = 4f; music.maxDistance = 55f; music.volume = 0.5f; music.Play();
                crickets = gameObject.AddComponent<AudioSource>(); crickets.clip = Crickets(); crickets.loop = true; crickets.spatialBlend = 0f; crickets.volume = 0f; crickets.Play();
                storm = gameObject.AddComponent<AudioSource>(); storm.clip = Noise("storm", 5f, 0.09f, 5f, 23); storm.loop = true; storm.spatialBlend = 0f; storm.volume = 0f; storm.Play();
            }
            // the guitar stops when guns come out; crickets after dark; the wind rises with the dust
            music.volume = Mathf.MoveTowards(music.volume, MissionNpc.Lethal || MissionNpc.AreaAlert ? 0f : 0.5f, Time.deltaTime * 0.4f);
            crickets.volume = Mathf.MoveTowards(crickets.volume, DayCycle.Night * (listener.position.x < 150f ? 0.22f : 0f), Time.deltaTime * 0.1f);
            storm.volume = Mathf.MoveTowards(storm.volume, DayCycle.Storm * 0.5f, Time.deltaTime * 0.2f);
            bool forest = WorldLayout.InForest(listener.position);
            wind.volume = Mathf.MoveTowards(wind.volume, forest ? windVolume * 0.55f : windVolume, Time.deltaTime * 0.1f);
            if (Time.time > nextBird)
            {
                nextBird = Time.time + (forest ? Random.Range(2.5f, 6f) : Random.Range(9f, 20f));
                if (!MissionNpc.Lethal && listener.position.x < 150f)
                {
                    Vector3 at = listener.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * new Vector3(0f, 5f, forest ? 9f : 25f);
                    AudioSource.PlayClipAtPoint(chirp, at, forest ? 0.6f : 0.35f);
                }
            }
        }
    }
}
