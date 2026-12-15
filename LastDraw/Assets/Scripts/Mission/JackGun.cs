using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Jack's revolver in the town. FIRE turns him towards the camera direction and the bullet flies to the crosshair at the centre of the screen:
    /// no aim assist (owner, 2026-12-13). A hit on the body wounds, a hit on the head kills. Every shot makes noise: it ends the non-lethal phase of Mission 01 (outlaws shoot back).
    /// </summary>
    public class JackGun : MonoBehaviour
    {
        [SerializeField] private ExplorationControls controls;
        [SerializeField] private float cooldown = 0.55f, range = 60f, bodyRadius = 0.27f, headRadius = 0.15f;
        private float nextShot;
        private ThirdPersonCamera tpc; private LocomotionAnimator body; private PlayerMover mover;
        public int Flashes { get; private set; }
        [SerializeField] private GameObject muzzleFx, smokeFx, bodyFx, dirtFx;
        [SerializeField] private AudioClip[] hitBody, hitHead, hitWood;
        [SerializeField] private AudioClip[] hammer;
        [SerializeField] private CrosshairFeedback crosshair;
        private AudioSource voice; private float clickAt = -1f, slowUntil = -1f; private int reloadClicks;
        public int ImpactsShown { get; private set; }
        // six in the cylinder
        [SerializeField] private int capacity = 6; [SerializeField] private float reloadTime = 2.4f;
        private int ammo = -1; private float reloadDone = -1f, autoReloadAt = -1f; private TMPro.TMP_Text ammoLabel;
        public int Ammo => ammo < 0 ? capacity : ammo;
        public int Capacity => capacity;
        public bool Reloading => reloadDone > 0f;
        /// <summary>The knock of something hard landing (a thrown stone).</summary>
        public void Knock(Vector3 at) { Sound(hitWood, at, 0.9f); }
        public float ReloadTime { get => reloadTime; set => reloadTime = Mathf.Max(0.5f, value); }
        public void SetAmmoLabel(TMPro.TMP_Text t) { ammoLabel = t; }
        /// <summary>Opens the cylinder and loads six. Jack cannot fire until it is done.</summary>
        public void StartReload()
        {
            if (Reloading || Ammo >= capacity) return;
            if (body == null) body = GetComponent<LocomotionAnimator>();
            reloadDone = Time.time + reloadTime; autoReloadAt = -1f;
            if (body != null) body.Reload(reloadTime);
        }
        public bool SlowMotion => slowUntil > 0f;

        /// <summary>Which outlaw (if any) the crosshair is on right now, and whether it is on his head.</summary>
        private MissionNpc Probe(Ray ray, out bool head, out Vector3 at)
        {
            MissionNpc best = null; float bestT = range; head = false; at = Vector3.zero;
            foreach (var n in FindObjectsByType<MissionNpc>(FindObjectsSortMode.None))
            {
                if (!n.isOutlaw || n.IsDead || !n.Exposed || !n.gameObject.activeInHierarchy) continue;
                Vector3 hp = n.HeadPoint, feet = n.transform.position + Vector3.up * 0.15f, neck = hp - Vector3.up * 0.2f;
                float tH = Vector3.Dot(hp - ray.origin, ray.direction); float dH = Vector3.Distance(ray.GetPoint(tH), hp);
                float dB = RaySegment(ray, feet, neck, out float tB);
                bool hs = tH > 0f && dH < headRadius, bs = tB > 0f && dB < bodyRadius;
                if (!hs && !bs) continue;
                float t = hs ? tH : tB; if (t > bestT) continue;
                Vector3 p = ray.GetPoint(t);
                if (Physics.Linecast(transform.position + Vector3.up * 1.4f, p, out var h, ~(1 << 2), QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(n.transform) && !h.transform.IsChildOf(transform)) continue;
                best = n; bestT = t; head = hs; at = p;
            }
            return best;
        }
        private void Sound(AudioClip[] set, Vector3 at, float volume)
        {
            if (set == null || set.Length == 0) return; var c = set[Random.Range(0, set.Length)]; if (c != null) AudioSource.PlayClipAtPoint(c, at, volume);
        }
        private static void Fx(GameObject prefab, Vector3 at, Quaternion rot)
        {
            if (prefab == null) return; var g = Instantiate(prefab, at, rot);
            foreach (var c in g.GetComponentsInChildren<Collider>()) DestroyImmediate(c);      // an effect must never stop a bullet or a look
            foreach (var ps in g.GetComponentsInChildren<ParticleSystem>()) ps.Play(); Destroy(g, 2.5f);
        }
        private static AudioClip shotClip;

        public int ShotsFired { get; private set; }
        public MissionNpc LastTarget { get; private set; }
        public bool LastHeadshot { get; private set; }

        /// <summary>Shortest distance between a ray and a segment; t is how far along the ray that happens.</summary>
        private static float RaySegment(Ray ray, Vector3 a, Vector3 b, out float t)
        {
            Vector3 u = ray.direction, v = b - a, w = ray.origin - a;
            float uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            float den = vv - uv * uv; float s = den < 1e-6f ? 0f : Mathf.Clamp01((vw - uv * uw) / den);
            Vector3 p = a + v * s; t = Vector3.Dot(p - ray.origin, u);
            return Vector3.Distance(ray.GetPoint(t), p);
        }

        private void Update()
        {
            // zoomed in = taking aim: the revolver comes up and follows the crosshair, and Jack turns with it when he is standing
            var cam = Camera.main;
            if (cam != null)
            {
                if (tpc == null) tpc = cam.GetComponent<ThirdPersonCamera>();
                if (body == null) body = GetComponent<LocomotionAnimator>();
                if (mover == null) mover = GetComponent<PlayerMover>();
                bool aiming = tpc != null && tpc.Zoom > 0.3f && body != null && !body.Dead;
                if (body != null)
                {
                    body.Aiming = aiming;
                    if (aiming || body.AimWeight > 0.05f) body.AimDirection = cam.transform.forward;
                    // while the gun is up (aiming, or just fired) the body faces the shot, standing or running: no more arm twisted behind his back
                    Vector3 flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                    bool gunUp = aiming || body.AimWeight > 0.3f;
                    if (mover != null && mover.enabled) mover.FaceOverride = gunUp && flat.sqrMagnitude > 0.01f ? flat : (Vector3?)null;
                    else if (gunUp && flat.sqrMagnitude > 0.01f && transform.parent == null) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 10f * Time.deltaTime);
                }
            }
            // the crosshair goes red on a man it would hit; the hammer clicks when the next shot is ready; a head shot hangs in the air for a moment
            if (cam != null && crosshair != null && Time.frameCount % 3 == 0) crosshair.SetOnTarget(Probe(new Ray(cam.transform.position, cam.transform.forward), out _, out _) != null);
            if (clickAt > 0f && Time.time >= clickAt) { clickAt = -1f; if (hammer != null && hammer.Length > 0 && hammer[0] != null) { if (voice == null) { voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f; } voice.pitch = Random.Range(1.25f, 1.4f); voice.PlayOneShot(hammer[Random.Range(0, hammer.Length)], 0.35f); } }
            if (slowUntil > 0f && Time.unscaledTime >= slowUntil) { slowUntil = -1f; Time.timeScale = 1f; }
            if (ammo < 0) ammo = capacity;
            if (Reloading)
            {
                // one click per cartridge
                float left = reloadDone - Time.time; int loaded = Mathf.Clamp(Mathf.FloorToInt((1f - left / reloadTime) * (capacity + 1)), 0, capacity);
                if (loaded > reloadClicks) { reloadClicks = loaded; Sound(hammer, transform.position + Vector3.up * 1.3f, 0.5f); }
                if (Time.time >= reloadDone) { reloadDone = -1f; ammo = capacity; reloadClicks = 0; }
            }
            else if (autoReloadAt > 0f && Time.time >= autoReloadAt) StartReload();
            if (controls != null && controls.ConsumeReload()) StartReload();
            if (ammoLabel != null) ammoLabel.text = Reloading ? "RELOADING" : Ammo + " / " + capacity;
            if (controls != null && controls.ConsumeFire()) TryFire();
        }

        public bool TryFire()
        {
            if (Time.time < nextShot) return false;
            var cam = Camera.main; if (cam == null) return false;
            if (ammo < 0) ammo = capacity;
            if (Reloading) return false;
            if (ammo <= 0) { Sound(hammer, transform.position + Vector3.up * 1.3f, 0.6f); StartReload(); return false; }      // click: empty
            ammo--; if (ammo == 0) autoReloadAt = Time.time + 0.5f;
            nextShot = Time.time + cooldown; ShotsFired++;
            if (body == null) body = GetComponent<LocomotionAnimator>();
            if (mover == null) mover = GetComponent<PlayerMover>();
            Vector3 aim = cam.transform.forward;
            if (body != null) { body.AimDirection = aim; body.Shoot(); }      // the arm comes up at once and points where the bullet goes
            // he turns to the shot quickly but not in a single frame (a snap of the whole body read as the world jumping); on a horse he only twists
            Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
            if (flat.sqrMagnitude > 0.01f && mover != null && mover.enabled) mover.FaceOverride = flat;
            else if (flat.sqrMagnitude > 0.01f && transform.parent == null) transform.rotation = Quaternion.LookRotation(flat);

            // The bullet goes exactly where the crosshair (screen centre) points. It only hurts a man it really passes through:
            // the body costs him one of his three lives, the head kills at once. Anything else is a miss.
            var ray = new Ray(cam.transform.position, aim);
            MissionNpc best = Probe(ray, out bool head, out Vector3 hitPoint);
            Vector3 muzzle = transform.position + Vector3.up * 1.4f + transform.forward * 0.5f;
            if (body != null && body.GunInHand && body.Gun != null) muzzle = body.Gun.position + body.Gun.forward * 0.28f;
            Flash(muzzle); Flashes++;
            Fx(muzzleFx, muzzle, Quaternion.LookRotation(aim)); Fx(smokeFx, muzzle, Quaternion.LookRotation(aim));
            var view = cam.GetComponent<ThirdPersonCamera>(); if (view != null) view.Kick(1.3f);
            if (crosshair != null) crosshair.Shot();
            clickAt = Time.time + cooldown * 0.8f;
            Vector3 end = ray.GetPoint(range);
            LastTarget = best; LastHeadshot = best != null && head;
            if (best != null) end = hitPoint;
            else if (Physics.Raycast(ray, out var rh, range, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                // a miss lands somewhere: dust and splinters where it does
                end = rh.point; Fx(dirtFx, rh.point + rh.normal * 0.05f, Quaternion.LookRotation(rh.normal)); ImpactsShown++;
                Sound(hitWood, rh.point, 0.55f);
            }
            Tracer(muzzle, end, new Color(1f, 0.9f, 0.5f)); PlayShot(muzzle, 1f);
            MissionNpc.SetLethal();                                           // noise: everyone within earshot knows
            if (best != null)
            {
                bool killed = best.TakeHit(head ? 99f : 1f);
                Fx(bodyFx, hitPoint, Quaternion.LookRotation(-aim)); ImpactsShown++;
                Sound(head ? hitHead : hitBody, cam.transform.position + aim * 2f, head ? 1f : 0.8f);       // heard at the ear: the player must know it landed
                if (crosshair != null) crosshair.Hit(head);
                if (head && killed) FaceCam.Flash(1.6f);
                if (head && killed) { Time.timeScale = 0.3f; slowUntil = Time.unscaledTime + 0.4f; }           // the head shot hangs for a moment
                var d0 = MissionDirector.Instance;
                if (d0 != null && d0.Hud != null && head && killed) d0.Hud.Bark("", "Head shot. He was dead before he fell.", 2.5f);
            }
            var dir = MissionDirector.Instance; if (dir != null) dir.OnJackFired();
            return true;
        }

        // ------------------------------------------------------------------ cheap effects (no assets)
        public static void Tracer(Vector3 a, Vector3 b, Color c)
        {
            var go = new GameObject("Tracer"); var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b); lr.startWidth = 0.07f; lr.endWidth = 0.03f;
            lr.material = new Material(Shader.Find("Sprites/Default")); lr.startColor = lr.endColor = c; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go, 0.12f);
        }

        /// <summary>Muzzle flash: a hot point of light and a bright puff for two frames, so it is plain who fired and from where.</summary>
        public static void Flash(Vector3 at)
        {
            var go = new GameObject("MuzzleFlash"); go.transform.position = at;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.75f, 0.35f); l.range = 7f; l.intensity = 9f; l.shadows = LightShadows.None;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(q.GetComponent<Collider>());   // at once: for one frame its collider sat at Jack's shoulder and shoved the camera in q.transform.SetParent(go.transform, false);
            var cam = Camera.main; if (cam != null) q.transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
            q.transform.localScale = Vector3.one * Random.Range(0.3f, 0.42f);
            var r = q.GetComponent<Renderer>(); r.material = new Material(Shader.Find("Sprites/Default")); r.material.color = new Color(1f, 0.85f, 0.45f, 0.9f); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go, 0.07f);
        }

        public static void PlayShot(Vector3 at, float volume)
        {
            if (shotClip == null)
            {
                int rate = 22050, n = (int)(rate * 1.1f); var data = new float[n]; var rnd = new System.Random(7); float lp = 0f, lp2 = 0f, peak = 0.0001f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate, white = (float)(rnd.NextDouble() * 2 - 1);
                    lp = Mathf.Lerp(lp, white, 0.55f); lp2 = Mathf.Lerp(lp2, white, 0.06f);
                    float crack = lp * Mathf.Exp(-t / 0.012f) * 1.2f;                                         // the snap of the powder
                    float boom = (Mathf.Sin(2f * Mathf.PI * (95f - 40f * t) * t) * 0.9f + lp2 * 1.5f) * Mathf.Exp(-t / 0.07f);   // the body of a .36 Navy
                    float tail = lp2 * 0.55f * Mathf.Exp(-t / 0.32f) * (0.6f + 0.4f * Mathf.Sin(t * 46f));       // rolling off the valley walls
                    float slap = t > 0.19f ? lp * 0.16f * Mathf.Exp(-(t - 0.19f) / 0.05f) : 0f;                // one clear echo
                    data[i] = crack + boom + tail + slap; peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                }
                for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i] / peak * 1.15f, -1f, 1f) * 0.95f;      // pushed into the limiter a little: louder, rounder
                shotClip = AudioClip.Create("shot", n, 1, rate, false); shotClip.SetData(data, 0);
            }
            AudioSource.PlayClipAtPoint(shotClip, at, volume);
        }
    }
}
