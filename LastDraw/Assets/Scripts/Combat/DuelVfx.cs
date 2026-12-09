using UnityEngine;

namespace LastDraw
{
    /// <summary>Spawns the one-shot particle effects (muzzle flash, smoke, impacts). Every reference is optional.</summary>
    public class DuelVfx : MonoBehaviour
    {
        public static DuelVfx Instance { get; private set; }

        [SerializeField] private GameObject muzzleFlashPrefab;
        [SerializeField] private GameObject gunSmokePrefab;
        [SerializeField] private GameObject bodyImpactPrefab;
        [SerializeField] private GameObject dirtImpactPrefab;
        [SerializeField, Min(0.5f)] private float cleanupSeconds = 3f;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void MuzzleFlash(Transform muzzle)
        {
            if (muzzle == null) return;
            Spawn(muzzleFlashPrefab, muzzle.position, muzzle.rotation, null);
            Spawn(gunSmokePrefab, muzzle.position, muzzle.rotation, muzzle);
        }

        public void BodyImpact(Vector3 point, Vector3 normal) =>
            Spawn(bodyImpactPrefab, point, normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(normal) : Quaternion.identity, null);

        public void DirtImpact(Vector3 point, Vector3 normal) =>
            Spawn(dirtImpactPrefab, point, normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(normal) : Quaternion.identity, null);

        private void Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, position, rotation, parent);
            go.SetActive(true);
            Destroy(go, cleanupSeconds);
        }
    }
}
