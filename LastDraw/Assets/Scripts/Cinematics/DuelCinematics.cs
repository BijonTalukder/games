using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// Cinematic director. It reacts to DuelManager events with camera shots (introduction, face and hand close-ups,
    /// over-the-shoulder, side view, bullet tracking, impact, death and victory) and drives slow motion and camera shake.
    /// The player's input and the duel rules never depend on it.
    /// </summary>
    public class DuelCinematics : MonoBehaviour
    {
        private struct ShotPose
        {
            public Vector3 position;
            public Quaternion rotation;
            public float fov;
        }

        [SerializeField] private Camera cam;
        [SerializeField] private DuelManager manager;
        [SerializeField] private CameraShaker shaker;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private Transform arenaCenter;
        [SerializeField] private bool slowMotion = true;

        public string CurrentShot { get; private set; } = "None";
        public int ShotCount { get; private set; }
        public IReadOnlyList<string> ShotLog => shotLog;
        public Camera Camera => cam;

        private readonly List<string> shotLog = new List<string>();
        private Func<ShotPose> provider;
        private ShotPose blendFrom;
        private ShotPose lastPose;
        private float blendTime;
        private float blendDuration;
        private Coroutine sequence;
        private bool hasPose;
        private Vector3 bulletPos;
        private Vector3 bulletDir = Vector3.forward;
        private Bullet trackedBullet;
        private float shotStart;

        public enum GunfightView { Auto, OverShoulder, Side }

        private GunfightView view = GunfightView.Auto;
        private DuelUI duelUi;

        public GunfightView View => view;

        /// <summary>CAM button: Auto (cuts) -> over-the-shoulder -> side view.</summary>
        public void CycleView()
        {
            view = (GunfightView)(((int)view + 1) % 3);
            if (duelUi != null) duelUi.SetCamLabel(view == GunfightView.Auto ? "AUTO" : view == GunfightView.OverShoulder ? "SHOULDER" : "SIDE");
            if (manager != null && manager.State == DuelState.Draw && CurrentShot.StartsWith("Gunfight"))
            {
                if (sequence != null) StopCoroutine(sequence);
                ApplyGunfightView(0.3f);
            }
        }

        private void ApplyGunfightView(float blend)
        {
            if (view == GunfightView.OverShoulder && manager.PlayerFighter != null && manager.EnemyFighter != null)
                SetShot("GunfightOverShoulder", OverShoulder(manager.PlayerFighter, manager.EnemyFighter), blend);
            else
                SetShot("GunfightSide", SideWide(1f, 0f), blend);
        }

        private Vector3 Center => arenaCenter != null ? arenaCenter.position : Vector3.zero;

        private void Start()
        {
            if (cam == null) cam = GetComponentInChildren<Camera>();
            if (cam == null) cam = Camera.main;
            if (manager == null) manager = FindFirstObjectByType<DuelManager>();
            if (manager == null || cam == null) { enabled = false; return; }

            duelUi = FindFirstObjectByType<DuelUI>();
            if (duelUi != null) duelUi.CamPressed += CycleView;
            manager.StateChanged += OnState;
            manager.ShotFired += OnShotFired;
            manager.ShotResolved += OnShotResolved;
            manager.DuelEnded += OnDuelEnded;
            lastPose = new ShotPose { position = cam.transform.position, rotation = cam.transform.rotation, fov = cam.fieldOfView };
            hasPose = true;
            OnState(manager.State);
        }

        private void OnDestroy()
        {
            if (duelUi != null) duelUi.CamPressed -= CycleView;
            if (manager == null) return;
            manager.StateChanged -= OnState;
            manager.ShotFired -= OnShotFired;
            manager.ShotResolved -= OnShotResolved;
            manager.DuelEnded -= OnDuelEnded;
        }

        private void Update()
        {
            if (trackedBullet != null)
            {
                bulletPos = trackedBullet.transform.position;
                bulletDir = trackedBullet.Direction;
            }
        }

        private void LateUpdate()
        {
            if (provider == null || !hasPose) return;

            ShotPose target = provider();
            ShotPose pose = target;
            if (blendDuration > 0f && blendTime < blendDuration)
            {
                blendTime += Time.unscaledDeltaTime;
                pose = Lerp(blendFrom, target, Smooth(blendTime / blendDuration));
            }

            lastPose = pose;
            Vector3 offset = Vector3.zero;
            Quaternion shake = Quaternion.identity;
            if (shaker != null) shaker.Evaluate(out offset, out shake);
            cam.transform.SetPositionAndRotation(pose.position + offset, pose.rotation * shake);
            cam.fieldOfView = pose.fov;
        }

        // ----------------------------------------------------------------------------------------------
        // Event handlers
        // ----------------------------------------------------------------------------------------------

        private void OnState(DuelState state)
        {
            var p = manager.PlayerFighter;
            var e = manager.EnemyFighter;
            switch (state)
            {
                case DuelState.Preparing:
                    trackedBullet = null;
                    if (shaker != null) shaker.Clear();
                    if (p != null && manager.PrepareDuration >= 1f) Run(IntroSequence(manager.PrepareDuration));
                    else SetShot("SideWide", SideWide(1f, 0f), 0f);
                    break;
                case DuelState.Countdown:
                    if (p != null) Run(CountdownSequence());
                    break;
                case DuelState.Draw:
                    if (p != null) Run(DrawSequence());
                    break;
                case DuelState.FalseStart:
                    if (e != null) Run(FalseStartSequence());
                    break;
                case DuelState.Victory:
                    if (p != null && CurrentShot != "VictoryCam") SetShot("VictoryCam", VictoryCam(p), 0.4f);
                    break;
                case DuelState.Defeat:
                    if (e != null && CurrentShot != "VictoryCam") SetShot("VictoryCam", VictoryCam(e), 0.4f);
                    break;
            }
        }

        private void OnShotFired(Gunfighter shooter, Gunfighter victim, Bullet bullet)
        {
            trackedBullet = bullet;
            bulletPos = bullet.transform.position;
            bulletDir = bullet.Direction;
            if (slowMotion) SlowMotion.Request(0.18f, 0.5f, 0.05f, 0.5f);
            if (audioManager != null) audioManager.PlaySlowMoIn();
            if (shaker != null) shaker.Add(0.5f);
            Run(BulletSequence());
        }

        private void OnShotResolved(Gunfighter shooter, Gunfighter victim, bool hit, Vector3 point)
        {
            trackedBullet = null;
            if (shaker != null) shaker.Add(hit ? 0.9f : 0.35f);
            Run(hit ? ImpactSequence(shooter, victim) : MissSequence());
        }

        private void OnDuelEnded(Gunfighter winner, Gunfighter loser)
        {
            if (audioManager != null) audioManager.PlayHeartbeat();
        }

        // ----------------------------------------------------------------------------------------------
        // Sequences (real-time timing so slow motion never stretches the editing)
        // ----------------------------------------------------------------------------------------------

        private void Run(IEnumerator routine)
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = StartCoroutine(routine);
        }

        private static WaitForSecondsRealtime Real(float s) => new WaitForSecondsRealtime(Mathf.Max(0.01f, s));

        private IEnumerator IntroSequence(float duration)
        {
            var p = manager.PlayerFighter; var e = manager.EnemyFighter;
            SetShot("IntroWide", Dolly(() => LookAt(Center + new Vector3(5.5f, 3.8f, -17f), Center + new Vector3(0f, 1.5f, 0f), 40f),
                                       () => LookAt(Center + new Vector3(6.5f, 2.5f, -11.5f), Center + new Vector3(0f, 1.3f, 0f), 36f), duration * 0.42f), 0f);
            yield return Real(duration * 0.4f);
            SetShot("SheriffCloseUp", Dolly(FaceCam(p, 1.55f, 0.4f, 30f), FaceCam(p, 1.15f, 0.3f, 28f), duration * 0.25f), 0.12f);
            yield return Real(duration * 0.2f);
            SetShot("OutlawCloseUp", Dolly(FaceCam(e, 1.55f, 0.4f, 30f), FaceCam(e, 1.15f, 0.3f, 28f), duration * 0.25f), 0.12f);
            yield return Real(duration * 0.2f);
            SetShot("SideWide", Dolly(SideWide(1f, 0.8f), SideWide(1f, 0f), duration * 0.3f), 0.4f);
        }

        private IEnumerator CountdownSequence()
        {
            var p = manager.PlayerFighter; var e = manager.EnemyFighter;
            if (audioManager != null) audioManager.PlayHeartbeat();
            SetShot("SheriffEyes", Dolly(FaceCam(p, 0.85f, 0.12f, 20f), FaceCam(p, 0.66f, 0.1f, 17f), 1.4f), 0.1f);
            yield return Real(0.85f);
            SetShot("OutlawEyes", Dolly(FaceCam(e, 0.85f, 0.12f, 20f), FaceCam(e, 0.66f, 0.1f, 17f), 1.4f), 0f);
            yield return Real(0.85f);
            SetShot("SheriffHand", HandCam(p), 0f);
            yield return Real(0.7f);
            SetShot("OutlawHand", HandCam(e), 0f);
            yield return Real(0.7f);
            SetShot("SideTension", Dolly(SideWide(-1f, 0.5f), SideWide(-1f, 0f), 3f), 0.3f);
        }

        private IEnumerator DrawSequence()
        {
            var p = manager.PlayerFighter; var e = manager.EnemyFighter;
            if (slowMotion) SlowMotion.Request(0.45f, 0.3f, 0.05f, 0.3f);
            if (shaker != null) shaker.Add(0.3f);
            SetShot("DrawHandPlayer", HandCam(p), 0f);
            yield return Real(0.3f);
            SetShot("DrawHandOutlaw", HandCam(e), 0f);
            yield return Real(0.25f);
            if (view == GunfightView.Side)
            {
                SetShot("GunfightSide", SideWide(1f, 0f), 0.2f);
            }
            else
            {
                SetShot("GunfightOverShoulder", OverShoulder(p, e), 0.12f);
                if (view == GunfightView.Auto)
                {
                    yield return Real(0.7f);
                    SetShot("GunfightSide", SideWide(1f, 0f), 0.35f);
                }
            }
        }

        private IEnumerator BulletSequence()
        {
            SetShot("BulletTracking", BulletCam(), 0.07f);
            yield break;
        }

        private IEnumerator MissSequence()
        {
            yield return Real(0.45f);
            if (manager.State == DuelState.Draw) ApplyGunfightView(0.4f);
        }

        private IEnumerator ImpactSequence(Gunfighter shooter, Gunfighter victim)
        {
            bool fatal = victim.IsDead;
            bool headshot = fatal && shooter == manager.PlayerFighter && manager.LastAimZone == AimZone.Head;
            if (headshot)
            {
                // Headshot kill-cam: deeper slow motion, close tracking of the head, then the usual death and victory shots.
                if (slowMotion) SlowMotion.Request(0.05f, 2.4f, 0.03f, 0.9f);
                if (shaker != null) shaker.Add(1f);
                SetShot("HeadshotCam", HeadshotCam(victim, shooter), 0f);
                yield return Real(1.5f);
                if (audioManager != null) audioManager.PlayThud();
                SetShot("DeathCam", DeathCam(victim), 0.35f);
                yield return Real(1.35f);
                SetShot("VictoryCam", VictoryCam(shooter), 0.5f);
                yield break;
            }
            if (slowMotion) SlowMotion.Request(fatal ? 0.12f : 0.2f, fatal ? 1.5f : 0.7f, 0.04f, 0.6f);
            SetShot("BulletImpact", ImpactCam(victim, shooter), 0f);
            yield return Real(0.75f);
            if (fatal)
            {
                if (audioManager != null) audioManager.PlayThud();
                SetShot("DeathCam", DeathCam(victim), 0.35f);
                yield return Real(1.35f);
                SetShot("VictoryCam", VictoryCam(shooter), 0.5f);
            }
            else
            {
                ApplyGunfightView(0.4f);
            }
        }

        private IEnumerator FalseStartSequence()
        {
            var e = manager.EnemyFighter;
            SetShot("OutlawSmirk", Dolly(FaceCam(e, 1.4f, 0.3f, 28f), FaceCam(e, 1.0f, 0.2f, 26f), 2f), 0.2f);
            yield break;
        }

        // ----------------------------------------------------------------------------------------------
        // Shot library
        // ----------------------------------------------------------------------------------------------

        private void SetShot(string shotName, Func<ShotPose> shot, float blend)
        {
            blendFrom = lastPose;
            blendDuration = blend;
            blendTime = 0f;
            provider = shot;
            CurrentShot = shotName;
            shotStart = Time.unscaledTime;
            ShotCount++;
            shotLog.Add(shotName);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        private Func<ShotPose> FaceCam(Gunfighter f, float distance, float side, float fov)
        {
            return () =>
            {
                Vector3 head = f.HeadPoint.position;
                Vector3 pos = head + Flat(f.transform.forward) * distance + f.transform.right * side;
                return LookAt(pos, head, fov);
            };
        }

        private Func<ShotPose> HandCam(Gunfighter f)
        {
            return () =>
            {
                Vector3 hand = f.PrimaryHand.position;
                Vector3 outward = Flat(hand - f.transform.position);
                if ((hand - f.transform.position).sqrMagnitude < 0.01f) outward = f.transform.right;
                Vector3 pos = hand + Flat(f.transform.forward) * 0.9f + outward * 0.2f + Vector3.up * 0.12f;
                return LookAt(pos, hand + Vector3.down * 0.06f, 28f);
            };
        }

        private Func<ShotPose> OverShoulder(Gunfighter shooter, Gunfighter target)
        {
            return () =>
            {
                Vector3 pos = shooter.HeadPoint.position - Flat(shooter.transform.forward) * 1.5f + shooter.transform.right * 0.5f + Vector3.up * 0.25f;
                return LookAt(pos, target.ChestPoint.position + Vector3.up * 0.1f, 38f);
            };
        }

        private Func<ShotPose> SideWide(float sign, float push)
        {
            return () =>
            {
                float fov = 34f;
                float aspect = cam != null ? cam.aspect : 1.78f;
                float distance = Mathf.Max(6.5f, 5.4f / (Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspect));
                Vector3 pos = Center + new Vector3(sign * distance, 1.55f - 0.3f * (1f - Mathf.Clamp01(push)), -push * 1.2f);
                return LookAt(pos, Center + new Vector3(0f, 1.2f, 0f), fov);
            };
        }

        private Func<ShotPose> BulletCam()
        {
            return () =>
            {
                Vector3 side = Vector3.Cross(Vector3.up, bulletDir).normalized;
                Vector3 pos = bulletPos - bulletDir * 1.9f + Vector3.up * 0.3f + side * 0.45f;
                return LookAt(pos, bulletPos + bulletDir * 3.5f, 46f);
            };
        }

        private Func<ShotPose> ImpactCam(Gunfighter victim, Gunfighter shooter)
        {
            return () =>
            {
                Vector3 chest = victim.ChestPoint.position;
                Vector3 toShooter = Flat(shooter.transform.position - victim.transform.position);
                Vector3 offset = victim.transform.right * 1.35f + toShooter * 0.8f + Vector3.up * 0.05f;
                float age = Time.unscaledTime - shotStart;
                offset = Quaternion.Euler(0f, 14f * age, 0f) * offset;
                return LookAt(chest + offset, chest, 28f);
            };
        }

        private Func<ShotPose> HeadshotCam(Gunfighter victim, Gunfighter shooter)
        {
            return () =>
            {
                Vector3 head = victim.HeadPoint.position;
                Vector3 toShooter = Flat(shooter.transform.position - victim.transform.position);
                float age = Time.unscaledTime - shotStart;
                Vector3 offset = victim.transform.right * 0.9f + toShooter * 0.75f + Vector3.up * 0.05f;
                offset = Quaternion.Euler(0f, 22f * age, 0f) * offset;
                return LookAt(head + offset, head, 22f);
            };
        }

        private Func<ShotPose> DeathCam(Gunfighter victim)
        {
            return () =>
            {
                Vector3 pivot = victim.transform.position - Flat(victim.transform.forward) * 0.9f + Vector3.up * 0.4f;
                float age = Mathf.Clamp01((Time.unscaledTime - shotStart) / 1.5f);
                Vector3 pos = pivot + victim.transform.right * Mathf.Lerp(3.0f, 2.2f, age) + Vector3.up * 0.15f + Flat(victim.transform.forward) * 0.6f;
                return LookAt(pos, pivot, 36f);
            };
        }

        private Func<ShotPose> VictoryCam(Gunfighter winner)
        {
            return () =>
            {
                Vector3 look = winner.ChestPoint.position + Vector3.up * 0.3f;
                Vector3 offset = Flat(winner.transform.forward) * 2.7f + winner.transform.right * 0.9f;
                float age = Time.unscaledTime - shotStart;
                offset = Quaternion.Euler(0f, -9f * age, 0f) * offset;
                return LookAt(winner.transform.position + offset + Vector3.up * 0.45f, look, 30f);
            };
        }

        private static Func<ShotPose> Dolly(Func<ShotPose> from, Func<ShotPose> to, float duration)
        {
            float start = Time.unscaledTime;
            return () => Lerp(from(), to(), Smooth((Time.unscaledTime - start) / Mathf.Max(0.01f, duration)));
        }

        private static ShotPose LookAt(Vector3 position, Vector3 target, float fov)
        {
            Vector3 dir = target - position;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            return new ShotPose { position = position, rotation = Quaternion.LookRotation(dir.normalized, Vector3.up), fov = fov };
        }

        private static ShotPose Lerp(ShotPose a, ShotPose b, float t)
        {
            return new ShotPose
            {
                position = Vector3.Lerp(a.position, b.position, t),
                rotation = Quaternion.Slerp(a.rotation, b.rotation, t),
                fov = Mathf.Lerp(a.fov, b.fov, t)
            };
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
