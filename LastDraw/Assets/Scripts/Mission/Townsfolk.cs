using System.Collections.Generic;
using UnityEngine;

namespace LastDraw
{
    /// <summary>
    /// A citizen of Dust Creek: has a place or a small round to walk, something to say, and no wish to die.
    /// When guns go off nearby they run for a door, and afterwards they will not talk about it.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Townsfolk : MonoBehaviour
    {
        public string id = "citizen";
        public string displayName = "Citizen";
        [TextArea] public string greeting = "Yes?";
        public string[] options = new string[0];
        [TextArea] public string[] replies = new string[0];
        /// <summary>Story flags set by each answer (several separated by ';').</summary>
        public string[] flags = new string[0];
        [TextArea] public string scaredLine = "I saw nothing. I heard nothing. Leave me be.";
        /// <summary>Said once, without being asked, when Jack first comes near.</summary>
        public string firstBark = "";
        public Vector3[] route = new Vector3[0];
        public float pause = 4f, walkSpeed = 1.35f;
        public bool sits, follows;
        public Vector3 door; public bool hasDoor;

        public static readonly List<Townsfolk> All = new List<Townsfolk>();
        public bool Scared { get; private set; }
        public bool Indoors { get; private set; }
        public bool Fleeing { get; private set; }
        public float FlatDistance { get; private set; } = 999f;
        public bool Talkable => !Indoors && !Fleeing && isActiveAndEnabled;
        /// <summary>Walks faster until this time (somebody frightened her).</summary>
        public float HurryUntil { get; set; }
        /// <summary>Walks with Jack (a frightened man being seen home): keeps a few steps behind him, hurries to keep up.</summary>
        public bool Escort { get; set; }
        /// <summary>From now on this is where he stays.</summary>
        public void MoveHome(Vector3 p) { home = p; route = new Vector3[0]; }

        private CharacterController cc; private LocomotionAnimator body; private readonly NpcSteer steer = new NpcSteer();
        private Vector3 home; private Quaternion homeRot; private int leg; private float wait, calmFor; private bool barked;
        private Renderer[] renderers; private Transform head; private float headBlend;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }
        private void Awake()
        {
            cc = GetComponent<CharacterController>(); body = GetComponent<LocomotionAnimator>(); home = transform.position; homeRot = transform.rotation;
            renderers = GetComponentsInChildren<Renderer>(true);
            FaceController.Ensure(gameObject);
        }

        public void Calm() { Scared = false; Fleeing = false; SetIndoors(false); }
        private void SetIndoors(bool inside)
        {
            if (Indoors == inside) return; Indoors = inside;
            foreach (var r in renderers) if (r != null) r.enabled = !inside;
            cc.enabled = !inside;
            if (!inside) { transform.SetPositionAndRotation(home, homeRot); leg = 0; }
        }

        private void Update()
        {
            var dir = MissionDirector.Instance; if (dir == null || dir.Player == null) return;
            Vector3 to = dir.Player.position - transform.position; to.y = 0f; FlatDistance = to.magnitude;
            bool danger = MissionNpc.Lethal && (transform.position - MissionNpc.AlertPos).sqrMagnitude < 60f * 60f;
            if (danger && !Scared) { Scared = true; Fleeing = true; if (FlatDistance < 25f && dir.Hud != null) dir.Hud.Bark(displayName, "Guns! Get inside!", 2f); }
            if (body != null) body.Sitting = sits && !Fleeing && !Indoors && Flat(home - transform.position) < 0.5f;

            if (Indoors)
            {
                calmFor = MissionNpc.Lethal || MissionNpc.AreaAlert ? 0f : calmFor + Time.deltaTime;
                if (calmFor > 20f) SetIndoors(false);
                return;
            }
            if (Fleeing)
            {
                Vector3 goal = hasDoor ? door : transform.position - to.normalized * 30f; Vector3 d = goal - transform.position; d.y = 0f;
                if (hasDoor && d.magnitude < 0.9f) { Fleeing = false; calmFor = 0f; SetIndoors(true); return; }
                if (!hasDoor && FlatDistance > 45f) { Fleeing = false; return; }
                steer.Move(cc, transform, d, 4.4f, d.magnitude);
                return;
            }
            if (dir.Busy || (dir.Hud != null && dir.Hud.DialogueOpen)) { if (FlatDistance < 5f) Face(to); return; }
            if (!barked && firstBark.Length > 0 && FlatDistance < 7f && dir.Hud != null && Time.time > MissionNpc.QuietUntil) { barked = true; dir.Hud.Bark(displayName, firstBark, 3.2f); }

            if (Escort)
            {
                if (FlatDistance > 3.2f) steer.Move(cc, transform, to, FlatDistance > 9f ? 4.2f : 2.4f, FlatDistance); else Face(to);
                return;
            }
            if (follows && MissionState.Has("met_" + id) && !dir.InInterior && dir.Player.position.z < 66f && MissionState.Stage == MissionStage.FindHouse)
            {
                // the "friendly" stranger keeps Jack in sight from a distance, and finds something else to look at when Jack turns round
                if (FlatDistance > 15f) steer.Move(cc, transform, to, FlatDistance > 26f ? 3.6f : 1.5f, FlatDistance);
                else if (FlatDistance < 7f) Face(Quaternion.Euler(0f, 100f, 0f) * to);
                return;
            }
            if (route != null && route.Length > 1)
            {
                if (FlatDistance < 2.6f) { Face(to); return; }                 // stops for Jack
                Vector3 d = route[leg] - transform.position; d.y = 0f;
                if (d.magnitude < 0.6f) { wait += Time.deltaTime; if (wait >= pause) { wait = 0f; leg = (leg + 1) % route.Length; } return; }
                steer.Move(cc, transform, d, Time.time < HurryUntil ? walkSpeed * 2.2f : walkSpeed, d.magnitude);
                return;
            }
            Vector3 h = home - transform.position; h.y = 0f;
            if (h.magnitude > 0.6f) { steer.Move(cc, transform, h, walkSpeed, h.magnitude); return; }
            if (FlatDistance < 3.2f && !sits) Face(to);
            else transform.rotation = Quaternion.Slerp(transform.rotation, homeRot, 3f * Time.deltaTime);
        }

        private void LateUpdate()
        {
            var dir = MissionDirector.Instance; if (dir == null || dir.Player == null || Indoors) return;
            if (head == null) { var a = GetComponentInChildren<Animator>(); if (a != null && a.isHuman) head = a.GetBoneTransform(HumanBodyBones.Head); if (head == null) return; }
            headBlend = Mathf.MoveTowards(headBlend, FlatDistance < 7f && !Fleeing ? 1f : 0f, Time.deltaTime / 0.5f);
            if (headBlend < 0.01f) return;
            Vector3 d = dir.Player.position + Vector3.up * 1.55f - head.position;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(transform.forward, Vector3.ProjectOnPlane(d, Vector3.up), Vector3.up), -65f, 65f);
            head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(yaw, Vector3.up), 0.7f * headBlend) * head.rotation;
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
        private void Face(Vector3 to)
        {
            to.y = 0f; if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 6f * Time.deltaTime);
        }
    }
}
