using UnityEngine;

namespace LastDraw
{
    /// <summary>Walking for people who are not Jack: straight at the goal, sliding around a tree, crate or wall that is in the way.</summary>
    public class NpcSteer
    {
        private float until; private Vector3 dir;

        public void Move(CharacterController cc, Transform self, Vector3 to, float speed, float goalDistance = 99f)
        {
            to.y = 0f; if (to.sqrMagnitude < 1e-4f || cc == null || !cc.enabled) return; to.Normalize();
            if (Time.time < until) to = dir;
            else if (goalDistance > 2.5f && Physics.SphereCast(self.position + Vector3.up * 0.9f, 0.3f, to, out var hit, 1.4f, ~0, QueryTriggerInteraction.Ignore)
                     && !hit.transform.IsChildOf(self) && hit.collider.GetComponentInParent<CharacterController>() == null)
            {
                Vector3 n = hit.normal; n.y = 0f; Vector3 t = Vector3.Cross(Vector3.up, n).normalized;
                if (Vector3.Dot(t, to) < 0f) t = -t;
                dir = (t + to * 0.3f).normalized; until = Time.time + 0.45f; to = dir;
            }
            cc.SimpleMove(to * speed);
            self.rotation = Quaternion.Slerp(self.rotation, Quaternion.LookRotation(to), 8f * Time.deltaTime);
        }
    }
}
