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
                    Vector3 flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                    if (aiming && flat.sqrMagnitude > 0.01f && (mover == null || mover.PlanarSpeed < 0.4f))
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 10f * Time.deltaTime);
                }
            }
            if (controls != null && controls.ConsumeFire()) TryFire();
        }

        public bool TryFire()
        {
            if (Time.time < nextShot) return false;
            var cam = Camera.main; if (cam == null) return false;
            nextShot = Time.time + cooldown; ShotsFired++;
            if (body == null) body = GetComponent<LocomotionAnimator>();
            Vector3 aim = cam.transform.forward;
            if (body != null) { body.AimDirection = aim; body.Shoot(); }      // the arm comes up at once and points where the bullet goes
            Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);

            // The bullet goes exactly where the crosshair (screen centre) points. It only hurts a man it really passes through:
            // the body costs him one of his three lives, the head kills at once. Anything else is a miss.
            var ray = new Ray(cam.transform.position, aim);
            MissionNpc best = null; float bestT = range; bool head = false; Vector3 hitPoint = Vector3.zero;
            foreach (var n in FindObjectsByType<MissionNpc>(FindObjectsSortMode.None))
            {
                if (!n.isOutlaw || n.IsDead || !n.Exposed || !n.gameObject.activeInHierarchy) continue;
                Vector3 hp = n.HeadPoint, feet = n.transform.position + Vector3.up * 0.15f, neck = hp - Vector3.up * 0.2f;
                float tH = Vector3.Dot(hp - ray.origin, ray.direction); float dH = Vector3.Distance(ray.GetPoint(tH), hp);
                float dB = RaySegment(ray, feet, neck, out float tB);
                bool hs = tH > 0f && dH < headRadius, bs = tB > 0f && dB < bodyRadius;
                if (!hs && !bs) continue;
                float t = hs ? tH : tB; if (t > bestT) continue;
                Vector3 at = ray.GetPoint(t);
                if (Physics.Linecast(transform.position + Vector3.up * 1.4f, at, out var h, ~0, QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(n.transform) && !h.transform.IsChildOf(transform)) continue;
                best = n; bestT = t; head = hs; hitPoint = at;
            }
            Vector3 muzzle = transform.position + Vector3.up * 1.4f + transform.forward * 0.5f;
            if (body != null && body.GunInHand && body.Gun != null) muzzle = body.Gun.position + body.Gun.forward * 0.28f;
            Flash(muzzle); Flashes++;
            Vector3 end = ray.GetPoint(range);
            LastTarget = best; LastHeadshot = best != null && head;
            if (best != null) end = hitPoint;
            else if (Physics.Raycast(ray, out var rh, range, ~0, QueryTriggerInteraction.Ignore)) end = rh.point;
            Tracer(muzzle, end, new Color(1f, 0.9f, 0.5f)); PlayShot(muzzle, 1f);
            MissionNpc.SetLethal();                                           // noise: everyone within earshot knows
            if (best != null)
            {
                bool killed = best.TakeHit(head ? 99f : 1f);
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
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(go.transform, false);
            var cam = Camera.main; if (cam != null) q.transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
            q.transform.localScale = Vector3.one * Random.Range(0.3f, 0.42f);
            var r = q.GetComponent<Renderer>(); r.material = new Material(Shader.Find("Sprites/Default")); r.material.color = new Color(1f, 0.85f, 0.45f, 0.9f); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go, 0.07f);
        }

        public static void PlayShot(Vector3 at, float volume)
        {
            if (shotClip == null)
            {
                int rate = 22050, n = rate / 4; var data = new float[n]; var rnd = new System.Random(7); float lp = 0f;
                for (int i = 0; i < n; i++) { float env = Mathf.Exp(-i / (rate * 0.045f)); lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), 0.5f); data[i] = lp * env * 0.9f; }
                shotClip = AudioClip.Create("shot", n, 1, rate, false); shotClip.SetData(data, 0);
            }
            AudioSource.PlayClipAtPoint(shotClip, at, volume);
        }
    }
}
