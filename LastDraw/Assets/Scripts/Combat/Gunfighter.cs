using System;
using System.Collections;
using UnityEngine;

namespace LastDraw
{
    public enum AimZone { Head, Chest, Legs }

    public enum FighterPose { FaceOff, Stance, NearHolster, Draw, Aim, Shoot, Hit, Death, Victory }

    [Serializable]
    public class RevolverSlot
    {
        public Transform gun;
        public Transform holsterSocket;
        public Transform handSocket;
        public Transform muzzle;
    }

    /// <summary>A duelist: health, damage, animation poses, revolvers and bullets.</summary>
    public class Gunfighter : MonoBehaviour
    {
        private static readonly int DrawSpeedParam = Animator.StringToHash("DrawSpeed");

        [SerializeField] private string displayName = "Gunfighter";
        [SerializeField] private Animator animator;
        [SerializeField] private RevolverSlot[] revolvers = new RevolverSlot[0];
        [SerializeField] private Transform chestPoint;
        [SerializeField] private Transform headPoint;
        [SerializeField] private Bullet bulletPrefab;
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0.1f)] private float drawClipLength = 0.533f;
        [SerializeField, Range(0f, 1f)] private float gunToHandFraction = 0.3f;
        [SerializeField, Range(30f, 85f)] private float crouchAngle = 70f;
        [SerializeField, Min(0.05f)] private float crouchBlendSeconds = 0.2f;

        public string DisplayName => displayName;
        public Animator Animator => animator;
        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public bool IsDead { get; private set; }
        public bool GunsDrawn { get; private set; }
        public int RevolverCount => revolvers != null ? revolvers.Length : 0;
        public int ShotsFired { get; private set; }
        public FighterPose Pose { get; private set; } = FighterPose.FaceOff;
        public Transform ChestPoint => chestPoint != null ? chestPoint : transform;
        public Transform HeadPoint => headPoint != null ? headPoint : transform;
        public Transform LastMuzzle { get; private set; }
        public Transform PrimaryHand => revolvers != null && revolvers.Length > 0 ? revolvers[0].handSocket : transform;

        public event Action<Gunfighter, float, Vector3> Damaged;
        public event Action<Gunfighter> Died;
        public event Action<Gunfighter, Bullet> Fired;

        public bool IsCrouched => crouchTarget > 0.5f;
        public float CrouchAmount => crouchAmount;

        private float crouchAmount;
        private float crouchTarget;
        private Coroutine duckRoutine;
        private int nextGun;
        private Coroutine drawRoutine;

        private void Awake()
        {
            Health = maxHealth;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            FaceController.Ensure(gameObject);
            PlaceGuns(false);
        }

        /// <summary>Crouches for <paramref name="holdSeconds"/> (real time) then stands up again.</summary>
        public void Duck(float holdSeconds)
        {
            if (IsDead) return;
            if (duckRoutine != null) StopCoroutine(duckRoutine);
            duckRoutine = StartCoroutine(DuckRoutine(holdSeconds));
        }

        private IEnumerator DuckRoutine(float holdSeconds)
        {
            crouchTarget = 1f;
            float t = 0f;
            while (t < holdSeconds) { t += Time.unscaledDeltaTime; yield return null; }
            crouchTarget = 0f;
            duckRoutine = null;
        }

        // Applied after the Animator so the squat sits on top of whatever clip is playing. Uses unscaled time so it stays quick in slow motion.
        private void LateUpdate()
        {
            if (IsDead) { crouchTarget = 0f; crouchAmount = 0f; return; }
            crouchAmount = Mathf.MoveTowards(crouchAmount, crouchTarget, Time.unscaledDeltaTime / crouchBlendSeconds);
            if (crouchAmount <= 0.001f || animator == null || !animator.isHuman) return;

            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform thighL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), thighR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform calfL = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), calfR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot), footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || thighL == null || thighR == null || calfL == null || calfR == null || footL == null || footR == null) return;

            float angle = crouchAngle * crouchAmount;
            Vector3 right = transform.right;
            float legLength = Vector3.Distance(thighL.position, calfL.position) + Vector3.Distance(calfL.position, footL.position);
            Quaternion keepFootL = footL.rotation, keepFootR = footR.rotation;

            hips.position -= Vector3.up * legLength * (1f - Mathf.Cos(angle * Mathf.Deg2Rad));
            thighL.rotation = Quaternion.AngleAxis(-angle, right) * thighL.rotation;
            thighR.rotation = Quaternion.AngleAxis(-angle, right) * thighR.rotation;
            calfL.rotation = Quaternion.AngleAxis(2f * angle, right) * calfL.rotation;
            calfR.rotation = Quaternion.AngleAxis(2f * angle, right) * calfR.rotation;
            footL.rotation = keepFootL;
            footR.rotation = keepFootR;
        }

        public void ResetForDuel()
        {
            if (duckRoutine != null) StopCoroutine(duckRoutine);
            duckRoutine = null;
            crouchAmount = crouchTarget = 0f;
            if (drawRoutine != null) StopCoroutine(drawRoutine);
            drawRoutine = null;
            Health = maxHealth;
            IsDead = false;
            ShotsFired = 0;
            nextGun = 0;
            PlaceGuns(false);
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }
            Pose = FighterPose.FaceOff;
            SetPose(FighterPose.FaceOff);
        }

        /// <summary>World point of an aim zone on this fighter.</summary>
        public Vector3 ZonePoint(AimZone zone)
        {
            switch (zone)
            {
                case AimZone.Head: return HeadPoint.position;
                case AimZone.Legs:
                {
                    // aim at a real leg: on a wide stance the point between the feet is empty air
                    Transform knee = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) : null;
                    return knee != null ? knee.position : transform.position + Vector3.up * 0.5f;
                }
                default: return ChestPoint.position;
            }
        }

        public Vector3 MuzzlePosition(int index = -1)
        {
            if (revolvers == null || revolvers.Length == 0) return transform.position + Vector3.up * 1.4f + transform.forward * 0.5f;
            var slot = revolvers[index < 0 ? Mathf.Clamp(nextGun, 0, revolvers.Length - 1) : index];
            return slot.muzzle != null ? slot.muzzle.position : transform.position + Vector3.up * 1.4f + transform.forward * 0.5f;
        }

        public void SetPose(FighterPose pose)
        {
            if (IsDead && pose != FighterPose.Death && pose != FighterPose.FaceOff) return;
            Pose = pose;
            if (pose == FighterPose.Victory || pose == FighterPose.Shoot || pose == FighterPose.Aim) EnsureDrawn();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            ClearTriggers();
            switch (pose)
            {
                case FighterPose.FaceOff: animator.SetTrigger("FaceOff"); break;
                case FighterPose.Stance: animator.SetTrigger("Stance"); break;
                case FighterPose.NearHolster: animator.SetTrigger("NearHolster"); break;
                case FighterPose.Draw: animator.SetTrigger("Draw"); break;
                case FighterPose.Aim: animator.SetTrigger("Aim"); break;
                case FighterPose.Shoot: animator.SetTrigger("Shoot"); break;
                case FighterPose.Hit: animator.SetTrigger("Hit"); break;
                case FighterPose.Death: animator.SetTrigger("Die"); break;
                case FighterPose.Victory: animator.SetTrigger("Victory"); break;
            }
        }

        /// <summary>Starts the draw animation so the revolver is aimed after roughly <paramref name="timeToAim"/> seconds.</summary>
        public void BeginDraw(float timeToAim)
        {
            if (IsDead) return;
            if (animator != null) animator.SetFloat(DrawSpeedParam, Mathf.Clamp(drawClipLength / Mathf.Max(0.05f, timeToAim), 0.8f, 4f));
            SetPose(FighterPose.Draw);
            if (drawRoutine != null) StopCoroutine(drawRoutine);
            drawRoutine = StartCoroutine(GunsToHandsAfter(Mathf.Max(0.02f, timeToAim * gunToHandFraction)));
        }

        public void EnsureDrawn()
        {
            if (GunsDrawn) return;
            PlaceGuns(true);
        }

        private IEnumerator GunsToHandsAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            PlaceGuns(true);
            drawRoutine = null;
        }

        private void PlaceGuns(bool inHands)
        {
            GunsDrawn = inHands;
            if (revolvers == null) return;
            foreach (var slot in revolvers)
            {
                if (slot == null || slot.gun == null) continue;
                var socket = inHands ? slot.handSocket : slot.holsterSocket;
                if (socket == null) continue;
                slot.gun.SetParent(socket, false);
                slot.gun.localPosition = Vector3.zero;
                slot.gun.localRotation = Quaternion.identity;
            }
        }

        /// <summary>Fires one revolver. The bullet decides hit or miss when it reaches something solid.</summary>
        public Bullet Fire(Gunfighter victim, bool aimAtVictim, float speed, float damage, float missOffset, System.Random rng, AimZone zone = AimZone.Chest)
        {
            EnsureDrawn();
            ShotsFired++;
            RevolverSlot slot = revolvers != null && revolvers.Length > 0 ? revolvers[nextGun % revolvers.Length] : null;
            nextGun = revolvers != null && revolvers.Length > 0 ? (nextGun + 1) % revolvers.Length : 0;
            LastMuzzle = slot != null && slot.muzzle != null ? slot.muzzle : transform;
            SetPose(FighterPose.Shoot);

            Vector3 from = LastMuzzle.position;
            Vector3 chest = victim.ZonePoint(zone);
            Vector3 aim;
            if (aimAtVictim)
            {
                aim = chest + new Vector3(Jitter(rng), Jitter(rng), 0f);
            }
            else
            {
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                aim = chest + victim.transform.right * side * missOffset + Vector3.up * (0.15f + (float)rng.NextDouble() * 0.2f);
            }

            Bullet bullet;
            if (bulletPrefab != null)
            {
                bullet = Instantiate(bulletPrefab, from, Quaternion.identity);
            }
            else
            {
                bullet = new GameObject("Bullet").AddComponent<Bullet>();
            }
            bullet.Launch(this, victim, from, aim, speed, damage, aimAtVictim);
            if (DuelVfx.Instance != null) DuelVfx.Instance.MuzzleFlash(LastMuzzle);
            Fired?.Invoke(this, bullet);
            return bullet;
        }

        private static float Jitter(System.Random rng) => ((float)rng.NextDouble() - 0.5f) * 0.1f;

        public void ApplyDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (IsDead) return;
            Health = Mathf.Max(0f, Health - Mathf.Max(0f, amount));
            Damaged?.Invoke(this, amount, point);
            if (DuelVfx.Instance != null) DuelVfx.Instance.BodyImpact(point, -direction);
            if (Health <= 0f)
            {
                IsDead = true;
                SetPoseUnchecked(FighterPose.Death);
                Died?.Invoke(this);
            }
            else
            {
                SetPose(FighterPose.Hit);
            }
        }

        private void SetPoseUnchecked(FighterPose pose)
        {
            bool wasDead = IsDead;
            IsDead = false;
            SetPose(pose);
            IsDead = wasDead;
        }

        private void ClearTriggers()
        {
            foreach (var name in new[] { "FaceOff", "Stance", "NearHolster", "Draw", "Aim", "Shoot", "Hit", "Die", "Victory" })
            {
                animator.ResetTrigger(name);
            }
        }
    }
}
