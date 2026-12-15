using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// The valley's clock and weather. The sun crosses the sky (afternoon, dusk, a short blue night, dawn), windows and lamps come on
    /// after dark, and now and then a dust storm rolls down the valley. Night and dust both shorten how far Kane's men can see,
    /// which is when a careful man can get close. Everything is driven from here: light, sky, fog, wind.
    /// </summary>
    public class DayCycle : MonoBehaviour
    {
        public static DayCycle Instance { get; private set; }
        /// <summary>0 = full day, 1 = full night.</summary>
        public static float Night => Instance != null ? Instance.night : 0f;
        /// <summary>0 = clear, 1 = the middle of a dust storm.</summary>
        public static float Storm => Instance != null ? Instance.storm : 0f;
        /// <summary>How far people can see compared with a clear day (1 down to about 0.4).</summary>
        public static float Sight => Mathf.Lerp(1f, 0.6f, Night) * Mathf.Lerp(1f, 0.45f, Storm);

        [SerializeField] private Light sun;
        [SerializeField] private Light[] lamps;
        [SerializeField] private ParticleSystem dust;
        [SerializeField, Range(0f, 1f)] private float time = 0.60f;         // 0.25 sunrise, 0.5 noon, 0.75 sunset
        [SerializeField] private float dayMinutes = 11f, nightMinutes = 3.5f;
        [SerializeField] private float stormEvery = 260f, stormLasts = 70f;
        private float night, storm, nextStorm, stormEnd = -1f; private Material sky, windows; private Color fogDay; private float fogDensityDay, sunIntensityDay; private Color sunDay;
        private bool announcedNight, announcedStorm;

        public float TimeOfDay { get => time; set => time = Mathf.Repeat(value, 1f); }
        public bool StormActive => stormEnd > 0f;
        public void StartStorm(float seconds = -1f) { stormEnd = Time.time + (seconds > 0f ? seconds : stormLasts); announcedStorm = false; }
        public void EndStorm() { stormEnd = -1f; nextStorm = Time.time + stormEvery; }

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; if (sky != null) Destroy(sky); if (windows != null) Destroy(windows); }

        private void Start()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (RenderSettings.skybox != null) { sky = new Material(RenderSettings.skybox); RenderSettings.skybox = sky; }       // our own copy: the asset on disk is not touched
            fogDay = RenderSettings.fogColor; fogDensityDay = RenderSettings.fogDensity;
            if (sun != null) { sunIntensityDay = sun.intensity; sunDay = sun.color; }
            // every dark window pane in town shares one material; at night that one material glows
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Window_Dark"))
                {
                    if (windows == null) { windows = new Material(r.sharedMaterial); windows.EnableKeyword("_EMISSION"); }
                    r.sharedMaterial = windows;
                }
            nextStorm = Time.time + stormEvery * 0.6f;
            Apply(0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool dark = time > 0.75f || time < 0.25f;
            time = Mathf.Repeat(time + dt / ((dark ? nightMinutes : dayMinutes) * 60f) * 0.5f, 1f);
            if (stormEnd < 0f && Time.time > nextStorm && !MissionNpc.Lethal) StartStorm();
            if (stormEnd > 0f && Time.time > stormEnd) EndStorm();
            storm = Mathf.MoveTowards(storm, stormEnd > 0f ? 1f : 0f, dt / 9f);
            Apply(dt);
            var d = MissionDirector.Instance; if (d == null || d.Hud == null || d.InInterior) return;
            if (night > 0.6f && !announcedNight) { announcedNight = true; d.Hud.Bark("", "Night comes down on the valley. Lamps in the windows. Men see less in the dark.", 5f); }
            if (night < 0.2f) announcedNight = false;
            if (storm > 0.25f && !announcedStorm) { announcedStorm = true; d.Hud.Bark("", "Dust is coming down the valley. Nobody will see far in this.", 5f); }
        }

        private void Apply(float dt)
        {
            // sun height: +1 at noon, -1 at midnight
            float h = Mathf.Sin((time - 0.25f) * Mathf.PI * 2f);
            night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, -0.18f, h));
            float low = Mathf.Clamp01(1f - Mathf.Abs(h) / 0.35f);                                  // 1 near the horizon: the gold and red of dusk and dawn
            if (sun != null)
            {
                float elev = Mathf.Lerp(8f, 58f, Mathf.Clamp01(h)); if (h < 0f) elev = Mathf.Lerp(8f, 38f, Mathf.Clamp01(-h));   // by night the same light is the moon
                float az = 250f + (time - 0.6f) * 300f;
                sun.transform.rotation = Quaternion.Euler(elev, az, 0f);
                Color dayCol = Color.Lerp(sunDay, new Color(1f, 0.55f, 0.30f), low * (1f - night));
                sun.color = Color.Lerp(dayCol, new Color(0.55f, 0.65f, 0.95f), night);
                sun.intensity = Mathf.Lerp(sunIntensityDay * Mathf.Lerp(1f, 0.7f, low), 0.42f, night) * Mathf.Lerp(1f, 0.55f, storm);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(new Color(0.66f, 0.72f, 0.84f), new Color(0.80f, 0.60f, 0.50f), low * (1f - night)), new Color(0.14f, 0.18f, 0.32f), night);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.62f, 0.59f, 0.55f), new Color(0.12f, 0.14f, 0.22f), night);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.40f, 0.34f, 0.28f), new Color(0.07f, 0.07f, 0.10f), night);
            Color fog = Color.Lerp(Color.Lerp(fogDay, new Color(0.86f, 0.62f, 0.48f), low * (1f - night)), new Color(0.07f, 0.09f, 0.16f), night);
            RenderSettings.fogColor = Color.Lerp(fog, Color.Lerp(new Color(0.80f, 0.66f, 0.46f), new Color(0.20f, 0.17f, 0.13f), night), storm);
            RenderSettings.fogDensity = Mathf.Lerp(Mathf.Lerp(fogDensityDay, fogDensityDay * 1.5f, night), 0.038f, storm);
            if (sky != null)
            {
                sky.SetFloat("_Exposure", Mathf.Lerp(Mathf.Lerp(1f, 0.85f, low), 0.10f, night) * Mathf.Lerp(1f, 0.6f, storm));
                sky.SetColor("_Tint", Color.Lerp(Color.Lerp(Color.white, new Color(1f, 0.72f, 0.55f), low * (1f - night)), new Color(0.45f, 0.55f, 1f), night));
            }
            if (windows != null)
            {
                Color glow = new Color(1f, 0.72f, 0.36f);
                windows.SetColor("_BaseColor", Color.Lerp(new Color(0.06f, 0.05f, 0.05f), glow, night)); windows.SetColor("_EmissionColor", glow * (night * 1.6f));
            }
            if (lamps != null) foreach (var l in lamps) if (l != null) { bool on = night > 0.35f; if (l.enabled != on) l.enabled = on; }
            if (dust != null)
            {
                var em = dust.emission; em.rateOverTime = 260f * storm;
                if (storm > 0.02f && !dust.isPlaying) dust.Play(); else if (storm <= 0.02f && dust.isPlaying) dust.Stop();
                var cam = Camera.main; if (cam != null) dust.transform.position = cam.transform.position + new Vector3(-14f, 1.5f, 0f);
            }
        }
    }
}
