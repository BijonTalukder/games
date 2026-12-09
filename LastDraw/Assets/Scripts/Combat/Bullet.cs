using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// A physical bullet. It flies in a straight line each frame and the segment it covers is ray-cast;
    /// whatever the ray strikes first decides hit or miss.
    /// </summary>
    public class Bullet : MonoBehaviour
    {
        private static readonly List<RaycastHit> HitBuffer = new List<RaycastHit>(8);

        public event Action<Bullet, bool> Resolved;

        public Gunfighter Shooter { get; private set; }
        public Gunfighter Victim { get; private set; }
        public Vector3 Direction { get; private set; }
        public float Speed { get; private set; }
        public bool IsResolved { get; private set; }
        public bool DidHit { get; private set; }
        public bool AimedAtVictim { get; private set; }
        public Vector3 ImpactPoint { get; private set; }
        public Vector3 ImpactNormal { get; private set; } = Vector3.up;
        public float Damage { get; private set; }

        private float travelled;
        private float maxDistance;

        public void Launch(Gunfighter shooter, Gunfighter victim, Vector3 from, Vector3 aimPoint, float speed, float damage, bool aimedAtVictim)
        {
            Shooter = shooter;
            Victim = victim;
            Speed = Mathf.Max(1f, speed);
            Damage = damage;
            AimedAtVictim = aimedAtVictim;
            Direction = (aimPoint - from).normalized;
            transform.SetPositionAndRotation(from, Quaternion.LookRotation(Direction));
            maxDistance = Vector3.Distance(from, aimPoint) + 25f;
            ImpactPoint = aimPoint;
        }

        private void Update()
        {
            if (IsResolved) return;

            float step = Speed * Time.deltaTime;
            if (step <= 0f) return;
            Vector3 origin = transform.position;

            if (TryHit(origin, step, out RaycastHit hit))
            {
                transform.position = hit.point;
                ImpactPoint = hit.point;
                ImpactNormal = hit.normal;
                var hurtbox = hit.collider.GetComponentInParent<Hurtbox>();
                if (hurtbox != null && hurtbox.Owner != null)
                {
                    hurtbox.Owner.ApplyDamage(Damage * hurtbox.DamageMultiplier, hit.point, Direction);
                    Resolve(true);
                }
                else
                {
                    Resolve(false);
                }
                return;
            }

            transform.position = origin + Direction * step;
            travelled += step;
            if (travelled >= maxDistance)
            {
                ImpactPoint = transform.position;
                ImpactNormal = -Direction;
                Resolve(false);
            }
        }

        private bool TryHit(Vector3 origin, float distance, out RaycastHit best)
        {
            best = default;
            Physics.SyncTransforms();   // crouching fighters move their hurtboxes in LateUpdate
            var hits = Physics.RaycastAll(origin, Direction, distance, ~0, QueryTriggerInteraction.Collide);
            HitBuffer.Clear();
            HitBuffer.AddRange(hits);
            HitBuffer.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in HitBuffer)
            {
                var hurtbox = h.collider.GetComponentInParent<Hurtbox>();
                if (hurtbox != null && hurtbox.Owner == Shooter) continue;
                best = h;
                return true;
            }
            return false;
        }

        private void Resolve(bool hit)
        {
            IsResolved = true;
            DidHit = hit;
            Resolved?.Invoke(this, hit);
            var trail = GetComponentInChildren<TrailRenderer>();
            Destroy(gameObject, trail != null ? trail.time + 0.1f : 0.05f);
        }
    }
}
