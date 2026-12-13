using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Jack's revolver in the town. FIRE turns him towards the camera direction and shoots the best target inside a small aim-assist cone
    /// (touch aiming has no fine control). Every shot makes noise: it ends the non-lethal phase of Mission 01 (outlaws shoot back).
    /// </summary>
    public class JackGun : MonoBehaviour
    {
        [SerializeField] private ExplorationControls controls;
        [SerializeField] private float cooldown = 0.55f, range = 45f, assistAngle = 9f;
        private float nextShot;
        private static AudioClip shotClip;

        public int ShotsFired { get; private set; }
        public MissionNpc LastTarget { get; private set; }

        private void Update()
        {
            if (controls != null && controls.ConsumeFire()) TryFire();
        }

        public bool TryFire()
        {
            if (Time.time < nextShot) return false;
            var cam = Camera.main; if (cam == null) return false;
            nextShot = Time.time + cooldown; ShotsFired++;
            var body = GetComponent<LocomotionAnimator>(); if (body != null) body.Shoot();
            Vector3 aim = cam.transform.forward; Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);

            MissionNpc best = null; float bestAngle = assistAngle;
            foreach (var n in FindObjectsByType<MissionNpc>(FindObjectsSortMode.None))
            {
                if (!n.isOutlaw || n.IsDead || !n.Exposed || !n.gameObject.activeInHierarchy) continue;
                Vector3 chest = n.transform.position + Vector3.up * 1.2f;
                Vector3 to = chest - cam.transform.position;
                if (to.magnitude > range) continue;
                float ang = Vector3.Angle(aim, to);
                bool clear = true;
                if (Physics.Linecast(transform.position + Vector3.up * 1.4f, chest, out var h, ~0, QueryTriggerInteraction.Ignore))
                    clear = h.transform.IsChildOf(n.transform) || h.transform.IsChildOf(transform);
                if (ang < bestAngle && clear) { best = n; bestAngle = ang; }
            }
            Vector3 muzzle = transform.position + Vector3.up * 1.4f + transform.forward * 0.5f;
            Vector3 end = muzzle + aim * range;
            LastTarget = best;
            if (best != null) end = best.transform.position + Vector3.up * 1.2f;
            else if (Physics.Raycast(cam.transform.position, aim, out var rh, range, ~0, QueryTriggerInteraction.Ignore)) end = rh.point;
            Tracer(muzzle, end, new Color(1f, 0.9f, 0.5f)); PlayShot(muzzle, 1f);
            MissionNpc.SetLethal();                                           // noise: the whole street knows
            if (best != null) best.TakeHit(1f);
            var dir = MissionDirector.Instance; if (dir != null) dir.OnJackFired();
            return true;
        }

        // ------------------------------------------------------------------ cheap effects (no assets)
        public static void Tracer(Vector3 a, Vector3 b, Color c)
        {
            var go = new GameObject("Tracer"); var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b); lr.startWidth = 0.05f; lr.endWidth = 0.02f;
            lr.material = new Material(Shader.Find("Sprites/Default")); lr.startColor = lr.endColor = c; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go, 0.08f);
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
