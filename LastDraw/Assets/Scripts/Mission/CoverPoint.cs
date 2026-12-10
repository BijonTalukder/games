using UnityEngine;

namespace LastDraw
{
    /// <summary>A marked cover spot (a crate, barrel or wagon with a collider). Outlaws stand behind it, away from Jack, and only show themselves to shoot.</summary>
    public class CoverPoint : MonoBehaviour
    {
        public MissionNpc Taken { get; set; }
        public Vector3 Position => transform.position;

        /// <summary>Where to stand so this object is between the shooter and Jack.</summary>
        public Vector3 StandingSpot(Vector3 jack)
        {
            Vector3 away = transform.position - jack; away.y = 0f;
            return transform.position + away.normalized * 1.15f;
        }
    }
}
