using UnityEngine;

namespace LastDraw
{
    /// <summary>Collider proxy that lets bullets find the Gunfighter they struck.</summary>
    public class Hurtbox : MonoBehaviour
    {
        [SerializeField] private Gunfighter owner;
        [SerializeField, Min(0f)] private float damageMultiplier = 1f;

        public Gunfighter Owner => owner != null ? owner : (owner = GetComponentInParent<Gunfighter>());
        public float DamageMultiplier => damageMultiplier;
    }
}
