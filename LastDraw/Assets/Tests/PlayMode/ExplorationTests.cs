using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDraw.Tests
{
    /// <summary>Step 2: third-person exploration (movement, camera, jump, duck, touch controls, scene transitions). The duel tests are untouched.</summary>
    public class ExplorationTests
    {
        private PlayerMover mover;
        private ThirdPersonCamera tpc;
        private ExplorationControls controls;
        private ProceduralLocomotion loco;

        // planted foot may move at most this fraction of the body speed (measured after the stride fix: walk 0.33, run 0.20, sprint 0.36; before: roughly 1)
        private const float SlideLimitWalk = 0.5f;
        private const float SlideLimitRun = 0.4f;
        private const float SlideLimitSprint = 0.55f;

        private IEnumerator Load()
        {
            Time.captureFramerate = 0; Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f;     // nothing from an earlier test (a duel kill-cam) may slow this one down
            MissionState.Reset(); MissionNpc.ClearAlert(); MissionNpc.QuietUntil = 0f; InputGate.Clear(); Haptics.Enabled = true;      // and no mission state from another test: each starts from a fresh game
            SceneManager.LoadScene("ExplorationScene");
            yield return null;
            yield return null;
            mover = Object.FindFirstObjectByType<PlayerMover>();
            tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            controls = Object.FindFirstObjectByType<ExplorationControls>();
            loco = Object.FindFirstObjectByType<ProceduralLocomotion>();
            Assert.IsNotNull(mover); Assert.IsNotNull(tpc); Assert.IsNotNull(controls); Assert.IsNotNull(loco);
            InputGate.Clear();   // tests drive input directly; the transition gate has its own tests
            controls.OverrideMove = Vector2.zero;
            float end = Time.realtimeSinceStartup + 3f;
            while (!mover.IsGrounded && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(mover.IsGrounded, "Jack stands on the ground");
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        // ------------------------------------------------------------------ scene and movement
        [UnityTest]
        public IEnumerator SceneIsWiredAndJackIsOnTheGround()
        {
            yield return Load();
            Assert.Less(mover.transform.position.y, 0.3f);
            Assert.AreEqual(Gait.Idle, mover.CurrentGait);
            Assert.IsNotNull(Camera.main);
            Assert.AreSame(Camera.main.transform, tpc.transform);
        }

        [UnityTest]
        public IEnumerator StandingStillStaysGroundedAndKeepsTheIdlePose()
        {
            yield return Load();
            for (int i = 0; i < 90; i++)
            {
                yield return null;
                Assert.IsTrue(mover.IsGrounded, "Standing still must stay grounded (frame " + i + ")");
            }
            Assert.Less(loco.AirBlend, 0.01f, "No jump tuck while standing");
            Assert.AreEqual(Gait.Idle, mover.CurrentGait);
        }

        [UnityTest]
        public IEnumerator JoystickForwardWalksAwayFromTheCamera()
        {
            yield return Load();
            tpc.SetHeading(0f, 14f);
            Vector3 start = mover.transform.position;
            controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(1.0f);
            Vector3 d = mover.transform.position - start;
            Assert.Greater(d.z, 1.5f, "Pushing forward moves along the camera heading (+Z)");
            Assert.Less(Mathf.Abs(d.x), 0.5f);
        }

        [UnityTest]
        public IEnumerator MovementFollowsTheCameraHeading()
        {
            yield return Load();
            tpc.SetHeading(90f, 14f);
            yield return null; yield return null;
            Vector3 start = mover.transform.position;
            controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(0.9f);
            Vector3 d = mover.transform.position - start;
            Assert.Greater(d.x, 1.2f, "With the camera turned 90 degrees, forward is +X");
            Assert.Less(Mathf.Abs(d.z), 0.6f);
        }

        [UnityTest]
        public IEnumerator BodyTurnsTowardTheMovementDirection()
        {
            yield return Load();
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(1f, 0f);
            yield return Wait(1.0f);
            Assert.Greater(Vector3.Dot(mover.transform.forward, Vector3.right), 0.9f, "Jack faces +X when strafing right of the camera");
        }

        [UnityTest]
        public IEnumerator WalkRunSprintAreDifferentSpeeds()
        {
            yield return Load();
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 0.4f);
            yield return Wait(0.8f);
            float walk = mover.PlanarSpeed;
            Assert.AreEqual(Gait.Walk, mover.CurrentGait);
            controls.OverrideMove = new Vector2(0f, 0.9f);
            yield return Wait(0.9f);
            float run = mover.PlanarSpeed;
            controls.SetSprint(true);
            yield return Wait(0.9f);
            float sprint = mover.PlanarSpeed;
            controls.SetSprint(false);
            Assert.Greater(run, walk + 0.8f, "Run is faster than walk");
            Assert.Greater(sprint, run + 0.8f, "Sprint is faster than run");
        }

        [UnityTest]
        public IEnumerator JumpLeavesTheGroundAndLandsAgain()
        {
            yield return Load();
            float y0 = mover.transform.position.y;
            controls.QueueJump();
            float peak = y0;
            float end = Time.realtimeSinceStartup + 1.5f;
            bool wasAir = false;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                peak = Mathf.Max(peak, mover.transform.position.y);
                wasAir |= !mover.IsGrounded;
            }
            Assert.IsTrue(wasAir, "Jack was airborne");
            Assert.Greater(peak - y0, 0.6f, "Jump height is visible");
            Assert.Less(peak - y0, 1.5f);
            Assert.IsTrue(mover.IsGrounded, "Jack lands");
            Assert.AreEqual(1, mover.JumpCount);
        }

        [UnityTest]
        public IEnumerator CannotJumpTwiceInTheAir()
        {
            yield return Load();
            controls.QueueJump();
            yield return Wait(0.25f);
            Assert.IsFalse(mover.IsGrounded);
            controls.QueueJump();
            yield return Wait(0.2f);
            Assert.AreEqual(1, mover.JumpCount, "No double jump");
        }

        [UnityTest]
        public IEnumerator DuckLowersTheBodyAndSlowsDown()
        {
            yield return Load();
            var cc = mover.GetComponent<CharacterController>();
            float standing = cc.height;
            controls.SetDuck(true);
            yield return Wait(0.6f);
            Assert.IsTrue(mover.IsCrouched);
            Assert.Less(cc.height, standing - 0.4f, "Capsule shrinks while ducking");
            Assert.AreEqual(Gait.Crouch, mover.CurrentGait);
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(0.8f);
            Assert.Less(mover.PlanarSpeed, 1.6f, "Ducking limits speed");
            controls.OverrideMove = Vector2.zero;
            controls.SetDuck(false);
            yield return Wait(0.7f);
            Assert.IsFalse(mover.IsCrouched);
            Assert.Greater(cc.height, standing - 0.05f, "Stands back up");
        }

        [UnityTest]
        public IEnumerator CannotJumpWhileDucking()
        {
            yield return Load();
            controls.SetDuck(true);
            yield return Wait(0.4f);
            controls.QueueJump();
            yield return Wait(0.3f);
            Assert.AreEqual(0, mover.JumpCount);
            controls.SetDuck(false);
        }

        // ------------------------------------------------------------------ camera
        [UnityTest]
        public IEnumerator SwipeRotatesTheCameraAndClampsThePitch()
        {
            yield return Load();
            tpc.SetHeading(0f, 14f);
            // (2026-12-17: one frame never turns the view by more than 150 px worth, so a 250 px swipe arrives over two frames)
            controls.OverrideLook = new Vector2(125f, 0f); yield return null; controls.OverrideLook = new Vector2(125f, 0f);
            yield return null; yield return null;
            Assert.Greater(tpc.Yaw, 20f, "Swiping right turns the camera right");
            controls.OverrideLook = new Vector2(0f, -4000f);
            yield return null; yield return null;
            Assert.LessOrEqual(tpc.Pitch, 62.01f, "Pitch is clamped at the top");
            controls.OverrideLook = new Vector2(0f, 9000f);
            yield return null; yield return null;
            Assert.GreaterOrEqual(tpc.Pitch, -18.01f, "Pitch is clamped at the bottom");
        }

        [UnityTest]
        public IEnumerator CameraFollowsJack()
        {
            yield return Load();
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(1.2f);
            float dist = Vector3.Distance(Camera.main.transform.position, mover.transform.position + Vector3.up * 1.5f);
            Assert.Less(dist, 4.6f, "Camera stays near Jack while he moves");
            Assert.Greater(dist, 1.5f);
        }

        [UnityTest]
        public IEnumerator CameraPullsInFrontOfAWallInsteadOfClippingThroughIt()
        {
            yield return Load();
            tpc.SetHeading(0f, 10f);
            yield return Wait(0.5f);
            float open = tpc.CurrentDistance;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = mover.transform.position + new Vector3(0f, 1.5f, -1.4f);
            wall.transform.localScale = new Vector3(8f, 5f, 0.3f);
            yield return Wait(0.4f);
            Assert.Less(tpc.CurrentDistance, open - 1.0f, "Camera moves closer when a wall is behind Jack");
            Assert.Greater(Camera.main.transform.position.z, wall.transform.position.z - 0.01f, "Camera is in front of the wall");
            Object.Destroy(wall);
            yield return Wait(1.5f);
            Assert.Greater(tpc.CurrentDistance, open - 0.6f, "Camera eases back out after the wall is gone");
        }

        [UnityTest]
        public IEnumerator InvisibleBoundariesStopJackAtTheEdgeOfTheValley()
        {
            // was InvisibleBoundariesKeepTheMapSmall (z < 33). Owner asked on 2026-12-13 for a much bigger Mission 1 map with road and forest,
            // so the wall moved from the end of the street to the edge of the valley, and the road north out of town is open.
            yield return Load();
            var cc = mover.GetComponent<CharacterController>();
            cc.enabled = false; mover.transform.position = new Vector3(9f, 0.02f, 29f); cc.enabled = true;
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 1f);
            controls.SetSprint(true);
            yield return Wait(3f);
            Assert.Greater(mover.transform.position.z, 38f, "the road leaves town to the north");
            controls.OverrideMove = Vector2.zero; yield return null; yield return null;       // let go of the stick: the next push takes the new camera direction
            cc.enabled = false; mover.transform.position = new Vector3(WorldLayout.Min.x + 5f, 0.02f, 40f); cc.enabled = true;
            tpc.SetHeading(-90f, 14f); yield return null; yield return null;
            controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(4f);
            controls.SetSprint(false);
            Assert.Less(mover.transform.position.x, WorldLayout.Min.x + 2.5f, "he reached the edge");
            Assert.Greater(mover.transform.position.x, WorldLayout.Min.x - 0.5f, "Jack cannot leave the valley");
            // found on the phone (2026-12-13): at the edge the camera was pushed into Jack's hat by the invisible wall, and the cliff picture reached inside it
            tpc.SetHeading(90f, 14f); yield return Wait(0.8f);          // look back into the valley: the camera is now out past the wall
            Assert.Greater(tpc.CurrentDistance, tpc.DesiredDistance - 0.5f, "the invisible wall does not squeeze the camera");
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name == "Rock" && r.bounds.size.y > 12f && r.transform.parent != null && r.transform.parent.name == "Wilderness")
                    Assert.IsTrue(r.bounds.max.x < WorldLayout.Min.x + 1f || r.bounds.min.x > WorldLayout.Max.x - 1f || r.bounds.min.z > WorldLayout.Max.y - 1f || r.bounds.max.z < WorldLayout.Min.y + 1f,
                        "a cliff reaches inside the walkable valley at " + r.bounds.center);
        }

        // ------------------------------------------------------------------ animation
        [UnityTest]
        public IEnumerator IdleHasNoStrideAndRunningDoes()
        {
            yield return Load();
            yield return Wait(0.4f);
            Assert.Less(loco.LastThighSwing, 1.0f, "Standing still: no stride");
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(1.2f);
            Assert.Greater(loco.LastThighSwing, 20f, "Running swings the legs");
            Assert.Greater(loco.MoveBlend, 0.9f);
        }

        [UnityTest]
        public IEnumerator RunSwingsMoreThanWalk()
        {
            yield return Load();
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 0.4f);
            yield return Wait(1.0f);
            float walkSwing = loco.LastThighSwing;
            controls.OverrideMove = new Vector2(0f, 1f);
            controls.SetSprint(true);
            yield return Wait(1.2f);
            controls.SetSprint(false);
            Assert.Greater(loco.RunBlend, 0.8f);
            Assert.Greater(loco.LastThighSwing, walkSwing + 8f);
        }

        [UnityTest]
        public IEnumerator JumpAndDuckBlendTheBodyPose()
        {
            yield return Load();
            controls.QueueJump();
            yield return Wait(0.3f);
            Assert.Greater(loco.AirBlend, 0.7f, "Tucked pose in the air");
            yield return Wait(1.2f);
            Assert.Less(loco.AirBlend, 0.1f);
            controls.SetDuck(true);
            yield return Wait(0.6f);
            Assert.Greater(loco.CrouchBlend, 0.9f, "Squat pose while ducking");
            controls.SetDuck(false);
        }

        private static float ClipWeight(Animator anim, string clip)
        {
            float w = 0f;
            foreach (var c in anim.GetCurrentAnimatorClipInfo(0)) if (c.clip != null && c.clip.name == clip) w += c.weight;
            return w;
        }

        [UnityTest]
        public IEnumerator WalkAndRunComeFromAnimationClipsThatFollowTheGroundSpeed()
        {
            yield return Load();
            var clips = mover.GetComponent<LocomotionAnimator>();
            Assert.IsNotNull(clips, "Jack has a LocomotionAnimator"); Assert.IsTrue(clips.Active, "The controller has the Speed parameter");
            Assert.IsTrue(loco.ClipDriven, "The stride comes from clips, not from code");
            var anim = mover.GetComponentInChildren<Animator>();
            yield return Wait(0.6f);
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"));
            Assert.Less(clips.Speed, 0.05f, "Idle: no speed");
            Assert.Greater(ClipWeight(anim, "M_Idle"), 0.95f, "Idle clip only");
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 0.4f);
            yield return Wait(1.0f);
            Assert.AreEqual(mover.PlanarSpeed, clips.Speed, 0.3f, "Animator speed follows the real ground speed");
            Assert.Greater(ClipWeight(anim, "M_Walk"), 0.6f, "Walking plays the walk clip");
            Assert.Less(ClipWeight(anim, "M_Run"), 0.2f);
            controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(true);
            yield return Wait(1.2f);
            Assert.Greater(ClipWeight(anim, "M_Run"), 0.9f, "Sprinting plays the run clip");
            Assert.GreaterOrEqual(clips.Rate, 1f, "Faster than the clip: it is sped up, never slowed into a slide");
            Assert.Less(clips.Rate, 1.36f);
            controls.SetSprint(false); controls.OverrideMove = Vector2.zero;
            yield return Wait(1.0f);
            Assert.Less(clips.Speed, 0.1f, "Stops");
            Assert.Greater(ClipWeight(anim, "M_Idle"), 0.9f, "Back to the idle clip");
        }

        [UnityTest]
        public IEnumerator JumpCrouchAndCrouchWalkUseTheirOwnClips()
        {
            yield return Load();
            var clips = mover.GetComponent<LocomotionAnimator>(); var anim = mover.GetComponentInChildren<Animator>();
            Assert.IsTrue(clips.HasPoseClips, "Controller has falling / crouch / dying states");
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            yield return Wait(0.5f);
            float standHead = head.position.y - mover.transform.position.y;
            controls.QueueJump();
            yield return Wait(0.35f);
            Assert.IsFalse(mover.IsGrounded);
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Air") || anim.GetNextAnimatorStateInfo(0).IsName("Air"), "Falling clip in the air");
            yield return Wait(1.2f);
            Assert.IsTrue(mover.IsGrounded);
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), "Back to locomotion after landing");
            Assert.AreEqual(standHead, head.position.y - mover.transform.position.y, 0.08f, "Stands at full height again after landing");
            controls.SetDuck(true);
            yield return Wait(0.8f);
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Crouch"), "Crouch state");
            Assert.Greater(ClipWeight(anim, "M_CrouchIdle"), 0.9f, "Crouch idle clip while still");
            Assert.Less(head.position.y - mover.transform.position.y, standHead - 0.3f, "Head is clearly lower while ducking");
            tpc.SetHeading(0f, 14f); controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(1.0f);
            Assert.Greater(ClipWeight(anim, "M_CrouchWalk"), 0.8f, "Crouch-walk clip while moving");
            controls.OverrideMove = Vector2.zero; controls.SetDuck(false);
            yield return Wait(0.8f);
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"));
            Assert.AreEqual(standHead, head.position.y - mover.transform.position.y, 0.08f, "Stands back up");
        }

        [UnityTest]
        public IEnumerator BlendBetweenIdleWalkAndRunHasNoPoseSnap()
        {
            yield return Load();
            Time.captureFramerate = 60;
            var anim = mover.GetComponentInChildren<Animator>();
            Transform hand = anim.GetBoneTransform(HumanBodyBones.RightHand), foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            tpc.SetHeading(0f, 14f);
            float worst = 0f; Vector3 lastHand = Vector3.zero, lastFoot = Vector3.zero; bool has = false;
            // idle -> walk -> sprint -> stop -> walk -> stop: no limb may jump more than 25 cm in one 60 fps frame relative to the body
            var plan = new (Vector2 move, bool sprint, int frames)[] { (Vector2.zero, false, 30), (new Vector2(0f, 0.4f), false, 60), (new Vector2(0f, 1f), true, 70), (Vector2.zero, false, 50), (new Vector2(0f, 0.4f), false, 40), (Vector2.zero, false, 40) };
            foreach (var step in plan)
            {
                controls.OverrideMove = step.move; controls.SetSprint(step.sprint);
                for (int i = 0; i < step.frames; i++)
                {
                    yield return null;
                    Vector3 h = mover.transform.InverseTransformPoint(hand.position), f = mover.transform.InverseTransformPoint(foot.position);
                    if (has) worst = Mathf.Max(worst, Mathf.Max((h - lastHand).magnitude, (f - lastFoot).magnitude));
                    lastHand = h; lastFoot = f; has = true;
                }
            }
            Time.captureFramerate = 0; controls.SetSprint(false);
            Debug.Log("[SNAP] worst per-frame limb jump = " + worst.ToString("F3") + " m");
            Assert.Less(worst, 0.25f, "No snapping between animations");
        }

        [UnityTest]
        public IEnumerator BodyAndStrideFaceTheWayJackTravels()
        {
            yield return Load();
            Time.captureFramerate = 60;
            var anim = mover.GetComponentInChildren<Animator>();
            Transform foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot), toes = anim.GetBoneTransform(HumanBodyBones.LeftToes), hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            Transform shL = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), shR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Assert.IsNotNull(toes, "toe bone mapped");
            tpc.SetHeading(0f, 14f);
            foreach (var move in new[] { 0f, 0.4f, 1f })
            {
                controls.OverrideMove = new Vector2(0f, move);
                yield return Frames(50);
                float toe = 0f, chest = 0f, low = float.MaxValue, stanceVel = 0f; int n = 0, stance = 0; Vector3 last = Vector3.zero; float lastY = 0f;
                var ys = new System.Collections.Generic.List<float>(); var vs = new System.Collections.Generic.List<float>(); var ts = new System.Collections.Generic.List<float>();
                for (int i = 0; i < 90; i++)
                {
                    yield return null;
                    Vector3 f = mover.transform.forward;
                    float toeNow = Vector3.Dot(Vector3.ProjectOnPlane(toes.position - foot.position, Vector3.up).normalized, f);
                    chest += Vector3.Dot(Vector3.Cross(shR.position - shL.position, Vector3.up).normalized, f);   // cross(left-to-right shoulder line, up) is the way the chest faces
                    Vector3 local = foot.position - hips.position;
                    if (i > 0) { ys.Add(foot.position.y); vs.Add(Vector3.Dot(local - last, f) * 60f); ts.Add(toeNow); }
                    last = local; n++;
                }
                foreach (var y in ys) low = Mathf.Min(low, y);
                for (int i = 0; i < ys.Count; i++) if (ys[i] < low + 0.025f) { stanceVel += vs[i]; toe += ts[i]; stance++; }   // only while the foot is on the ground: a runner's swinging foot folds right back
                stanceVel = stance > 0 ? stanceVel / stance : 0f; toe = stance > 0 ? toe / stance : 0f;
                Debug.Log("[FACING] move=" + move + " toesAhead=" + toe.ToString("F2") + " chestAhead=" + (chest / n).ToString("F2") + " stanceFootVelRelBody=" + stanceVel.ToString("F2") + " speed=" + mover.PlanarSpeed.ToString("F2"));
                Assert.Greater(toe, 0.5f, "Planted toes point the way Jack faces (move " + move + ")");
                Assert.Greater(chest / n, 0.5f, "Chest faces the way Jack faces (move " + move + ")");
                if (move > 0f) Assert.Less(stanceVel, -0.5f * mover.PlanarSpeed, "The planted foot travels backwards under the body (move " + move + ")");
            }
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator FeetStayOnTheGroundWithoutFloatingOrSinking()
        {
            yield return Load();
            var anim = mover.GetComponentInChildren<Animator>();
            Transform fl = anim.GetBoneTransform(HumanBodyBones.LeftToes) ?? anim.GetBoneTransform(HumanBodyBones.LeftFoot), fr = anim.GetBoneTransform(HumanBodyBones.RightToes) ?? anim.GetBoneTransform(HumanBodyBones.RightFoot);
            float ground = mover.transform.position.y;
            tpc.SetHeading(0f, 14f);
            foreach (var move in new[] { Vector2.zero, new Vector2(0f, 0.4f), new Vector2(0f, 1f) })
            {
                controls.OverrideMove = move;
                yield return Wait(0.5f);
                float low = float.MaxValue, end = Time.realtimeSinceStartup + 1.0f;
                while (Time.realtimeSinceStartup < end) { low = Mathf.Min(low, Mathf.Min(fl.position.y, fr.position.y) - mover.transform.position.y); yield return null; }
                Debug.Log("[GROUND] move=" + move.y + " lowest toe joint above the ground = " + low.ToString("F3"));
                Assert.Greater(low, -0.06f, "Feet do not sink into the ground (move " + move.y + ")");
                Assert.Less(low, 0.12f, "Feet do not float (move " + move.y + ")");
            }
            Assert.Less(Mathf.Abs(mover.transform.position.y - ground), 0.05f);
        }

        /// <summary>Slide ratio = world distance the planted foot moves / distance the body moves (per planted foot). 0 = perfectly planted.
        /// Runs on a fixed 60 fps clock (Time.captureFramerate) so the result does not depend on how fast the test machine renders.</summary>
        private IEnumerator MeasureSlide(int frames, System.Action<float> result)
        {
            var anim = mover.GetComponentInChildren<Animator>();
            Transform fl = anim.GetBoneTransform(HumanBodyBones.LeftFoot), fr = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            yield return null;
            var posL = new System.Collections.Generic.List<Vector3>(); var posR = new System.Collections.Generic.List<Vector3>(); var posB = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i <= frames; i++)
            {
                yield return null;
                posL.Add(fl.position); posR.Add(fr.position); posB.Add(mover.transform.position);
            }
            // a foot counts as planted when it is within 2.5 cm of the lowest height it reaches in the window
            float floor = float.MaxValue;
            foreach (var v in posL) floor = Mathf.Min(floor, v.y);
            foreach (var v in posR) floor = Mathf.Min(floor, v.y);
            float foot = 0f, body = 0f; int planted = 0;
            for (int i = 1; i < posB.Count; i++)
            {
                Vector3 bd = posB[i] - posB[i - 1]; bd.y = 0f; body += bd.magnitude;
                foreach (var list in new[] { posL, posR })
                {
                    if (list[i].y < floor + 0.025f && list[i - 1].y < floor + 0.025f)
                    {
                        Vector3 d = list[i] - list[i - 1]; d.y = 0f; foot += d.magnitude; planted++;
                    }
                }
            }
            Debug.Log("[SLIDE] plantedFrames=" + planted + " foot=" + foot.ToString("F2") + " body=" + body.ToString("F2") + " speed=" + mover.PlanarSpeed.ToString("F2"));
            float perFootBody = body * (planted / (float)Mathf.Max(1, frames));
            result(perFootBody > 0.01f ? foot / perFootBody : 99f);
        }

        [UnityTest]
        public IEnumerator FootSlidingStaysLimitedWhileWalkingAndRunning()
        {
            yield return Load();
            Time.captureFramerate = 60;
            float walk = 0f, run = 0f, sprint = 0f;
            tpc.SetHeading(0f, 14f);
            controls.OverrideMove = new Vector2(0f, 0.4f);
            yield return Frames(40);
            yield return MeasureSlide(90, v => walk = v);
            controls.OverrideMove = new Vector2(0f, 0.9f);
            yield return Frames(40);
            yield return MeasureSlide(90, v => run = v);
            controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(true);
            yield return Frames(40);
            yield return MeasureSlide(90, v => sprint = v);
            Time.captureFramerate = 0;
            Debug.Log("[SLIDE] walk=" + walk.ToString("F2") + " run=" + run.ToString("F2") + " sprint=" + sprint.ToString("F2"));
            Assert.Less(walk, SlideLimitWalk, "Walk slide ratio");
            Assert.Less(run, SlideLimitRun, "Run slide ratio");
            Assert.Less(sprint, SlideLimitSprint, "Sprint slide ratio");
        }

        // ------------------------------------------------------------------ touch controls
        private static PointerEventData Pointer(int id, Vector2 pos, Vector2 delta = default) =>
            new PointerEventData(EventSystem.current) { pointerId = id, position = pos, delta = delta };

        [UnityTest]
        public IEnumerator JoystickAndLookSwipeWorkWithTwoFingersAtOnce()
        {
            yield return Load();
            controls.OverrideMove = null;
            var joy = Object.FindFirstObjectByType<VirtualJoystick>();
            var look = Object.FindFirstObjectByType<LookArea>();
            Assert.IsNotNull(joy); Assert.IsNotNull(look);

            var left = Pointer(0, new Vector2(300, 300));
            ExecuteEvents.Execute(joy.gameObject, left, ExecuteEvents.pointerDownHandler);
            left.position = new Vector2(300, 300 + 400f);               // drag far up: stick fully forward
            ExecuteEvents.Execute(joy.gameObject, left, ExecuteEvents.dragHandler);
            var right = Pointer(1, new Vector2(1500, 500), new Vector2(60, 0));
            ExecuteEvents.Execute(look.gameObject, right, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(look.gameObject, right, ExecuteEvents.dragHandler);

            Assert.Greater(controls.Move.y, 0.9f, "Joystick reports forward");
            Assert.IsTrue(controls.Sprint, "Pushing the stick to its edge sprints");
            Vector2 d = controls.ConsumeLook();
            Assert.Greater(d.x, 50f, "Right finger swipes the camera at the same time");

            // a stray pointer cannot steal the stick
            var other = Pointer(5, new Vector2(300, 100));
            ExecuteEvents.Execute(joy.gameObject, other, ExecuteEvents.pointerUpHandler);
            Assert.Greater(controls.Move.y, 0.9f, "Other fingers do not release the stick");

            ExecuteEvents.Execute(joy.gameObject, left, ExecuteEvents.pointerUpHandler);
            Assert.AreEqual(0f, controls.Move.magnitude, 0.01f, "Releasing the stick stops Jack");
            ExecuteEvents.Execute(look.gameObject, right, ExecuteEvents.pointerUpHandler);
        }

        [UnityTest]
        public IEnumerator SprintLatchEndsWhenTheStickIsReleased()
        {
            yield return Load();
            controls.OverrideMove = new Vector2(0f, 0.7f);
            controls.ToggleSprint();
            yield return Wait(0.3f);
            Assert.IsTrue(controls.Sprint, "Latched while moving");
            controls.OverrideMove = Vector2.zero;
            yield return Wait(0.5f);
            Assert.IsFalse(controls.Sprint, "Latch ends once Jack stops, so the next walk starts slow");
            Assert.IsFalse(controls.SprintLatched);
        }

        [UnityTest]
        public IEnumerator StickEdgeAndSprintButtonGiveTheSameSprint()
        {
            yield return Load();
            var joy = Object.FindFirstObjectByType<VirtualJoystick>();
            controls.OverrideMove = null;
            tpc.SetHeading(0f, 14f);
            // 1) stick to the edge, no button
            joy.ApplyOffset(new Vector2(0f, 1f));
            yield return Wait(1.0f);
            Assert.IsTrue(controls.Sprint); Assert.IsTrue(mover.IsSprinting);
            float edge = mover.PlanarSpeed;
            // 2) stick at 70 percent: run, not sprint
            joy.ApplyOffset(new Vector2(0f, 0.7f));
            yield return Wait(1.0f);
            Assert.IsFalse(controls.Sprint); Assert.IsFalse(mover.IsSprinting);
            float run = mover.PlanarSpeed;
            // 3) same 70 percent stick plus the button: the same sprint speed as the edge
            controls.ToggleSprint();
            yield return Wait(1.0f);
            Assert.IsTrue(mover.IsSprinting);
            Assert.AreEqual(edge, mover.PlanarSpeed, 0.35f, "Button sprint equals edge sprint");
            Assert.Greater(edge, run + 0.8f);
            // 4) release the stick: everything stops and the latch clears
            joy.ApplyOffset(Vector2.zero);
            yield return Wait(0.8f);
            Assert.IsFalse(controls.Sprint); Assert.IsFalse(mover.IsSprinting);
            Assert.Less(mover.PlanarSpeed, 0.2f);
        }

        [UnityTest]
        public IEnumerator OnScreenButtonsDriveJumpDuckAndSprint()
        {
            yield return Load();
            var buttons = Object.FindObjectsByType<ExplorationButton>(FindObjectsSortMode.None);
            Assert.AreEqual(8, buttons.Length, "SPRINT, JUMP, DUCK, (Mission 01) FIRE, AUTO RUN, AIM, RELOAD and STONE (the last four asked for by the owner, 2026-12-13 and 15)");
            ExplorationButton Get(ExplorationButton.Kind k) { foreach (var b in buttons) if (b.ButtonKind == k) return b; return null; }

            var p = Pointer(0, Vector2.zero);
            ExecuteEvents.Execute(Get(ExplorationButton.Kind.Sprint).gameObject, p, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(Get(ExplorationButton.Kind.Sprint).gameObject, p, ExecuteEvents.pointerUpHandler);
            Assert.IsTrue(controls.Sprint, "SPRINT button latches sprint on, so the thumb can go back to the camera");
            ExecuteEvents.Execute(Get(ExplorationButton.Kind.Sprint).gameObject, p, ExecuteEvents.pointerDownHandler);
            Assert.IsFalse(controls.Sprint, "Tapping SPRINT again turns it off");

            ExecuteEvents.Execute(Get(ExplorationButton.Kind.Duck).gameObject, p, ExecuteEvents.pointerDownHandler);
            Assert.IsTrue(controls.DuckHeld, "DUCK toggles on");
            yield return Wait(0.5f);
            Assert.IsTrue(mover.IsCrouched);
            ExecuteEvents.Execute(Get(ExplorationButton.Kind.Duck).gameObject, p, ExecuteEvents.pointerDownHandler);
            Assert.IsFalse(controls.DuckHeld, "DUCK toggles off");
            yield return Wait(0.6f);

            ExecuteEvents.Execute(Get(ExplorationButton.Kind.Jump).gameObject, p, ExecuteEvents.pointerDownHandler);
            yield return Wait(0.3f);
            Assert.AreEqual(1, mover.JumpCount, "JUMP button jumps");
        }

        // ------------------------------------------------------------------ scene transitions
        [UnityTest]
        public IEnumerator QuickDrawDemoButtonLoadsTheDuelScene()
        {
            yield return Load();
            var btn = GameObject.Find("DuelDemoButton");
            Assert.IsNotNull(btn);
            btn.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null; yield return null; yield return null;
            Assert.AreEqual("DuelScene", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(Object.FindFirstObjectByType<DuelManager>());
        }

        [UnityTest]
        public IEnumerator DuelSceneHasAReturnButtonToExploration()
        {
            SceneManager.LoadScene("DuelScene");
            yield return null; yield return null;
            var back = GameObject.Find("ExploreButton");
            Assert.IsNotNull(back, "Quick Draw demo has a way back");
            Assert.AreEqual("ExplorationScene", back.GetComponent<SceneButton>().TargetScene);
            Assert.IsTrue(back.GetComponent<UnityEngine.UI.Button>().interactable);
        }

        [UnityTest]
        public IEnumerator RoundTripBetweenScenesLeavesNoStuckInputOrTimeScale()
        {
            yield return Load();
            // leave a finger on the joystick, sprint latched, duck on and slow motion active, then go to the duel and back
            var joy = Object.FindFirstObjectByType<VirtualJoystick>();
            var down = Pointer(0, new Vector2(300, 300));
            ExecuteEvents.Execute(joy.gameObject, down, ExecuteEvents.pointerDownHandler);
            controls.OverrideMove = null;
            controls.ToggleSprint(); controls.SetDuck(true);
            Time.timeScale = 0.2f;
            GameObject.Find("DuelDemoButton").GetComponent<SceneButton>().Go();
            yield return null; yield return null; yield return null;
            Assert.AreEqual("DuelScene", SceneManager.GetActiveScene().name);
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "Time scale is reset on transition");
            Assert.IsNull(Object.FindFirstObjectByType<ExplorationControls>(), "Exploration input does not exist in the duel scene");

            var back = GameObject.Find("ExploreButton");
            Assert.IsNotNull(back);
            yield return new WaitForSecondsRealtime(0.5f);
            back.GetComponent<SceneButton>().Go();
            yield return null; yield return null; yield return null;
            Assert.AreEqual("ExplorationScene", SceneManager.GetActiveScene().name);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            controls = Object.FindFirstObjectByType<ExplorationControls>();
            mover = Object.FindFirstObjectByType<PlayerMover>();
            Assert.IsNotNull(controls); Assert.IsNotNull(mover);
            Assert.AreEqual(1, Object.FindObjectsByType<PlayerMover>(FindObjectsSortMode.None).Length, "No duplicate player");
            Assert.AreEqual(1, Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, "One EventSystem");
            yield return new WaitForSecondsRealtime(0.5f);   // let the transition gate close
            Assert.IsFalse(controls.SprintLatched, "Sprint latch is not carried over");
            Assert.IsFalse(controls.DuckHeld, "Duck toggle is not carried over");
            Assert.AreEqual(0f, controls.Move.magnitude, 0.001f, "No stuck joystick");
            Assert.AreEqual(Vector2.zero, controls.ConsumeLook(), "No leftover look delta");
        }

        [UnityTest]
        public IEnumerator InputIsQuietForAMomentAfterATransition()
        {
            yield return Load();
            InputGate.Block(0.4f);
            controls.OverrideMove = new Vector2(0f, 1f);
            controls.OverrideLook = new Vector2(500f, 0f);
            controls.QueueJump();
            Assert.AreEqual(0f, controls.Move.magnitude, "Move is ignored while the gate is closed");
            Assert.AreEqual(Vector2.zero, controls.ConsumeLook());
            Assert.IsFalse(controls.ConsumeJump());
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(InputGate.IsBlocked);
            Assert.Greater(controls.Move.magnitude, 0.9f, "Input works again after the gate opens");
        }

        [UnityTest]
        public IEnumerator DuelSceneIsUnaffectedByExploration()
        {
            SceneManager.LoadScene("DuelScene");
            yield return null; yield return null;
            Assert.IsNull(Object.FindFirstObjectByType<PlayerMover>());
            Assert.IsNotNull(Object.FindFirstObjectByType<DuelManager>());
        }

        [UnityTest]
        public IEnumerator WalkingWhileTurningTheViewBendsJacksPathSmoothlyTowardsWhereTheScreenLooks()
        {
            // owner (2026-12-17): one thumb walks, the other turns the view, and the direction was impossible to read. Was (12-15): his path stayed fixed.
            yield return Load();
            tpc.SetHeading(0f, 14f); yield return null; yield return null; Vector3 startPos = mover.transform.position;
            controls.OverrideMove = new Vector2(0f, 0.9f); yield return Wait(0.9f);
            Assert.Greater(mover.transform.position.z - startPos.z, 2f, "going north, where the screen looks"); Assert.Less(Mathf.Abs(mover.transform.position.x - startPos.x), 1f);
            tpc.SetHeading(90f, 14f);                         // one big swipe: the screen now looks east
            Vector3 last = mover.transform.position; Vector3 lastStep = Vector3.zero; float worstRate = 0f; float t0 = Time.realtimeSinceStartup; float eastAt = -1f;
            while (Time.realtimeSinceStartup - t0 < 1.4f)
            {
                yield return null; Vector3 step = mover.transform.position - last; step.y = 0f; last = mover.transform.position;
                if (step.magnitude < 0.01f) continue;
                if (lastStep != Vector3.zero) worstRate = Mathf.Max(worstRate, Vector3.Angle(lastStep, step) / Mathf.Max(Time.deltaTime, 0.001f));
                lastStep = step;
                if (eastAt < 0f && Vector3.Angle(step, Vector3.right) < 15f) eastAt = Time.realtimeSinceStartup - t0;
            }
            Assert.Greater(eastAt, 0f, "his path ends up where the screen looks"); Assert.Less(eastAt, 1.1f);
            Assert.Greater(eastAt, 0.25f, "but it takes a moment: 90 degrees at no more than about 220 degrees a second");
            Assert.Less(worstRate, 330f, "he never swings faster than that, whatever the swipe did (worst " + worstRate.ToString("F0") + " deg/s)");
            controls.OverrideMove = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator ABrushOfTheThumbOnTheLookAreaDoesNotTurnTheView()
        {
            yield return Load();
            var look = Object.FindFirstObjectByType<LookArea>(); var es = UnityEngine.EventSystems.EventSystem.current;
            UnityEngine.EventSystems.PointerEventData P(Vector2 pos, Vector2 delta) => new UnityEngine.EventSystems.PointerEventData(es) { pointerId = 7, position = pos, delta = delta };
            look.OnPointerDown(P(new Vector2(1500, 400), Vector2.zero));
            look.OnDrag(P(new Vector2(1506, 403), new Vector2(6, 3)));              // a thumb resting down: 6 px
            Assert.AreEqual(Vector2.zero, look.Consume(), "under the touch slop nothing turns");
            look.OnDrag(P(new Vector2(1540, 420), new Vector2(34, 17)));
            Assert.Greater(look.Consume().x, 20f, "a real swipe does");
            look.OnPointerUp(P(Vector2.zero, Vector2.zero));
            // and no single frame can ask for more than about 16 degrees
            controls.OverrideLook = new Vector2(2000f, 0f); float before = tpc.Yaw; yield return null; yield return null;
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(before, tpc.Yaw)), 20f, "a spike of 2000 px is capped to one frame's worth");
        }

        [UnityTest]
        public IEnumerator AJumpDipsThenRisesAndTheViewDoesNotSnapUpWithHim()
        {
            // owner (2026-12-17): "he leaps up with a thud, it is not smooth"
            yield return Load();
            var cam = Camera.main; yield return Wait(0.6f);
            float camY0 = cam.transform.position.y, jackY0 = mover.transform.position.y;
            controls.QueueJump(); yield return null; yield return null; yield return null;
            Assert.IsTrue(mover.Windup, "the legs load first"); Assert.Less(mover.transform.position.y - jackY0, 0.03f, "he has not left the ground yet");
            float peakJack = 0f, worstCamStep = 0f, lastCam = cam.transform.position.y, camRise = 0f; bool sawLanding = false; float end = Time.realtimeSinceStartup + 1.6f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null; float cy = cam.transform.position.y;
                worstCamStep = Mathf.Max(worstCamStep, Mathf.Abs(cy - lastCam)); lastCam = cy;
                peakJack = Mathf.Max(peakJack, mover.transform.position.y - jackY0); camRise = Mathf.Max(camRise, cy - camY0);
                if (mover.Landing) sawLanding = true;
            }
            Assert.Greater(peakJack, 0.8f, "and then he does jump");
            Assert.IsTrue(sawLanding, "and bends his knees on landing");
            Assert.Less(camRise, peakJack * 0.7f, "the view follows his jump only part of the way (rose " + camRise.ToString("F2") + " m for a " + peakJack.ToString("F2") + " m jump)");
            Assert.Less(worstCamStep, 0.075f, "and never in a hurry: no frame moves it more than 7 cm (worst " + worstCamStep.ToString("F3") + ")");
        }

        [UnityTest]
        public IEnumerator PinchZoomBringsTheCameraInAndNarrowsTheLens()
        {
            yield return Load();
            var cam = Camera.main; yield return Wait(0.5f);
            float fov0 = cam.fieldOfView, dist0 = tpc.CurrentDistance;
            Assert.AreEqual(0f, tpc.Zoom);
            controls.OverrideZoom = 500f;                 // fingers apart
            yield return Wait(1.2f);
            Assert.Greater(tpc.Zoom, 0.95f);
            Assert.Less(cam.fieldOfView, fov0 * 0.6f, "details get bigger");
            Assert.Less(tpc.CurrentDistance, dist0 - 1f, "and the camera is closer");
            controls.OverrideZoom = -500f;                // pinch back
            yield return Wait(1.5f);
            Assert.AreEqual(0f, tpc.Zoom);
            Assert.AreEqual(fov0, cam.fieldOfView, 0.5f);
            Assert.Greater(tpc.CurrentDistance, dist0 - 0.4f);
        }

        [UnityTest]
        public IEnumerator WalkingMakesFootstepsAndStandingStillDoesNot()
        {
            yield return Load();
            var steps = mover.GetComponent<Footsteps>(); Assert.IsNotNull(steps);
            yield return Wait(0.6f);
            int still = steps.Steps;
            yield return Wait(0.8f);
            Assert.AreEqual(still, steps.Steps, "no steps while standing");
            controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(2.0f);
            controls.OverrideMove = Vector2.zero;
            Assert.GreaterOrEqual(steps.Steps - still, 4, "a step per stride while running");
            Assert.IsNotNull(steps.LastClip, "a recorded footstep was played");
            StringAssert.Contains("footstep_snow", steps.LastClip.name, "dry sand in the street");
            Assert.AreEqual(Footsteps.Surface.Sand, steps.LastSurface);
            var cc2 = mover.GetComponent<CharacterController>();
            cc2.enabled = false; mover.transform.position = new Vector3(-12.3f, 0.3f, -3f); cc2.enabled = true; yield return Wait(0.3f);
            Assert.AreEqual(Footsteps.Surface.Wood, steps.Under(), "boards on the porch");
            cc2.enabled = false; mover.transform.position = new Vector3(5f, 0.05f, 128f); cc2.enabled = true; yield return Wait(0.3f);
            Assert.AreEqual(Footsteps.Surface.Grass, steps.Under(), "forest floor under the pines");
            Assert.LessOrEqual(steps.Steps - still, 16);
        }

        [UnityTest]
        public IEnumerator AutoRunKeepsJackRunningUntilItIsTappedAgainOrTheStickIsPulledBack()
        {
            yield return Load();
            tpc.SetHeading(0f, 14f); yield return null; yield return null;
            Vector3 a = mover.transform.position;
            controls.ToggleAutoRun();
            yield return Wait(1.5f);
            Assert.IsTrue(controls.AutoRun);
            Assert.Greater(mover.transform.position.z - a.z, 3f, "runs on his own, the way the camera looked");
            Assert.Greater(mover.PlanarSpeed, 3f, "at a run");
            controls.ToggleAutoRun();
            yield return Wait(0.8f);
            Assert.Less(mover.PlanarSpeed, 0.3f, "tap again: he stops");
            controls.ToggleAutoRun(); yield return Wait(0.5f);
            controls.OverrideMove = new Vector2(0f, -1f); yield return null; yield return null;
            Assert.IsFalse(controls.AutoRun, "pulling the stick back cancels it");
            controls.OverrideMove = Vector2.zero;
            ExplorationButton auto = null; foreach (var b in Object.FindObjectsByType<ExplorationButton>(FindObjectsSortMode.None)) if (b.ButtonKind == ExplorationButton.Kind.AutoRun) auto = b;
            Assert.IsNotNull(auto, "there is an AUTO RUN button");
        }

        [UnityTest]
        public IEnumerator JumpingShootingAndZoomingNeverJerkTheView()
        {
            // owner, on the phone (2026-12-15): "when I jump the world suddenly swings round, and the same when I shoot"
            yield return Load();
            var cam = Camera.main; var gun = mover.GetComponent<JackGun>();
            typeof(JackGun).GetField("cooldown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(gun, 0.2f);
            tpc.SetHeading(30f, 12f); yield return Wait(0.8f);
            float worstTurn = 0f, worstMove = 0f, worstFov = 0f; string where = "";
            Quaternion lastRot = cam.transform.rotation; Vector3 lastOff = cam.transform.position - mover.transform.position; float lastFov = cam.fieldOfView;
            System.Action<string> sample = label =>
            {
                float turn = Quaternion.Angle(lastRot, cam.transform.rotation); Vector3 off = cam.transform.position - mover.transform.position;
                float move = (off - lastOff).magnitude, fov = Mathf.Abs(cam.fieldOfView - lastFov);
                if (move > 0.4f)
                {
                    string near = ""; foreach (var cl in Physics.OverlapSphere(cam.transform.position, 0.9f, ~0, QueryTriggerInteraction.Ignore)) near += cl.name + "(" + cl.transform.root.name + ") ";
                    Debug.Log("[LURCH] " + label + " speed " + mover.PlanarSpeed.ToString("F1") + " blocked " + InputGate.IsBlocked + " dialog " + (MissionDirector.Instance != null && MissionDirector.Instance.Hud.DialogueOpen) + " stage " + MissionState.Stage + " flags " + MissionState.Flags.Count + " reloading " + Object.FindFirstObjectByType<JackGun>().Reloading + " ts " + Time.timeScale + " dist " + tpc.CurrentDistance.ToString("F2") + "/" + tpc.DesiredDistance.ToString("F2") + " zoom " + tpc.Zoom.ToString("F2") + " kick " + tpc.KickNow.ToString("F2") + " shift " + move.ToString("F2") + " cam " + cam.transform.position + " jack " + mover.transform.position + " near: " + near);
                }
                if (turn > worstTurn) { worstTurn = turn; where = label; }
                if (move > worstMove) { worstMove = move; where = label; }
                worstFov = Mathf.Max(worstFov, fov);
                lastRot = cam.transform.rotation; lastOff = off; lastFov = cam.fieldOfView;
            };
            IEnumerator Watch(float seconds, string label) { float e = Time.realtimeSinceStartup + seconds; while (Time.realtimeSinceStartup < e) { yield return null; sample(label); } }
            controls.QueueJump(); yield return Watch(1.2f, "standing jump");
            controls.OverrideMove = new Vector2(0f, 1f); yield return Watch(0.6f, "run");
            controls.QueueJump(); yield return Watch(1.2f, "running jump");
            for (int i = 0; i < 3; i++) { controls.QueueFire(); yield return Watch(0.5f, "shot while running " + i); }
            yield return Watch(0.6f, "shot recoil settling");            // the last kick comes all the way back before anything else is judged
            controls.OverrideMove = Vector2.zero; yield return Watch(0.5f, "stop");
            for (int i = 0; i < 3; i++) { controls.QueueFire(); yield return Watch(0.5f, "shot standing " + i); }
            yield return Watch(0.6f, "shot recoil settling");
            Assert.GreaterOrEqual(gun.ShotsFired, 5);
            controls.QueueAim(); yield return Watch(1.0f, "aim button in");
            Assert.Greater(tpc.Zoom, 0.95f, "AIM zooms all the way in");
            controls.QueueFire(); yield return Watch(1.1f, "shot zoomed");
            controls.QueueAim(); yield return Watch(1.0f, "aim button out");
            Assert.Less(tpc.Zoom, 0.05f);
            Debug.Log("[VIEW] worst turn " + worstTurn.ToString("F2") + " deg, worst camera shift " + worstMove.ToString("F3") + " m, worst fov step " + worstFov.ToString("F2") + " at " + where);
            // 2026-12-15, later: the owner asked for a shot with more punch, so a shot now kicks the view up by 1.3 degrees on purpose and lets it
            // settle back. That is the only turn allowed: small, and never while jumping or running without a shot.
            Assert.Less(worstTurn, 1.4f, "the view never swings by itself beyond the recoil of a shot (worst at: " + where + ")");
            if (!where.StartsWith("shot")) Assert.Less(worstTurn, 0.2f, "outside a shot the view does not turn at all (worst at: " + where + ")");
            Assert.AreEqual(0f, tpc.KickNow, 0.01f, "and the recoil has settled back to nothing");
            Assert.AreEqual(12f, tpc.Pitch, 0.01f, "the aim itself was not moved by the recoil");
            Assert.Less(worstMove, 0.25f, "the camera never lurches against Jack in one frame (worst at: " + where + ")");
            Assert.Less(worstFov, 4f, "zoom glides");
        }

        [UnityTest]
        public IEnumerator AStraySecondFingerIsNotAPinch()
        {
            yield return Load();
            var look = Object.FindFirstObjectByType<LookArea>(); var es = UnityEngine.EventSystems.EventSystem.current;
            UnityEngine.EventSystems.PointerEventData P(int id, Vector2 pos, Vector2 delta) => new UnityEngine.EventSystems.PointerEventData(es) { pointerId = id, position = pos, delta = delta };
            look.OnPointerDown(P(1, new Vector2(1500, 400), Vector2.zero));
            look.OnPointerDown(P(2, new Vector2(1700, 300), Vector2.zero));          // a second finger lands beside a button
            look.OnDrag(P(2, new Vector2(1730, 290), new Vector2(30, -10)));         // and slides a little as it lifts
            look.OnPointerUp(P(2, new Vector2(1730, 290), Vector2.zero));
            Assert.AreEqual(0f, look.ConsumePinch(), "a brush of a second finger does not zoom");
            yield return Wait(0.2f);
            Assert.AreEqual(0f, tpc.Zoom);
            // a real pinch: two fingers held, then moved well apart
            look.OnPointerDown(P(2, new Vector2(1700, 300), Vector2.zero));
            yield return Wait(0.2f);
            for (int i = 1; i <= 12; i++) look.OnDrag(P(2, new Vector2(1700 + i * 30, 300), new Vector2(30, 0)));
            Assert.Greater(look.ConsumePinch(), 150f, "a deliberate pinch still works");
            look.OnPointerUp(P(2, Vector2.zero, Vector2.zero)); look.OnPointerUp(P(1, Vector2.zero, Vector2.zero));
        }

        [UnityTest]
        public IEnumerator SteppingSidewaysTurnsJackAtOnceKeepsHisSpeedAndAnArrowShowsTheWay()
        {
            // owner (2026-12-17): "when I move sideways while walking I can't tell which way he faces or goes"
            yield return Load();
            var cue = mover.GetComponent<DirectionCue>(); Assert.IsNotNull(cue, "a direction arrow under his feet");
            tpc.SetHeading(90f, 12f); yield return null; yield return null;        // the camera looks east
            yield return Wait(0.5f); Assert.AreEqual(0f, cue.Alpha, 0.01f, "no arrow while he stands still");
            controls.OverrideMove = new Vector2(0f, 1f); yield return Wait(1.3f);
            Assert.Greater(cue.Alpha, 0.3f, "the arrow shows while he moves"); Assert.Less(Vector3.Angle(cue.Direction, Vector3.right), 10f, "pointing east, where he goes");
            Assert.Greater(mover.PlanarSpeed, 3.4f);
            // now the stick swings to the left of the screen: that is north
            controls.OverrideMove = new Vector2(-1f, 0f);
            float faceAt = -1f, moveAt = -1f, minSpeed = 99f, t0 = Time.realtimeSinceStartup; Vector3 last = mover.transform.position;
            while (Time.realtimeSinceStartup - t0 < 0.9f)
            {
                yield return null; float t = Time.realtimeSinceStartup - t0;
                Vector3 step = mover.transform.position - last; step.y = 0f; last = mover.transform.position;
                if (faceAt < 0f && Vector3.Angle(mover.transform.forward, Vector3.forward) < 20f) faceAt = t;
                if (moveAt < 0f && step.magnitude > 0.005f && Vector3.Angle(step, Vector3.forward) < 20f) moveAt = t;
                if (t > 0.05f) minSpeed = Mathf.Min(minSpeed, mover.PlanarSpeed);
            }
            Assert.That(faceAt, Is.InRange(0f, 0.30f), "he faces the new way within 0.3 s (was: " + faceAt + ")");
            Assert.That(moveAt, Is.InRange(0f, 0.40f), "and goes that way within 0.4 s (was: " + moveAt + ")");
            Assert.Greater(minSpeed, 2.6f, "without stopping or sliding through a slow diagonal");
            Assert.Less(Vector3.Angle(cue.Direction, Vector3.forward), 12f, "the arrow follows");
            controls.OverrideMove = Vector2.zero; yield return Wait(0.8f);
            Assert.AreEqual(0f, cue.Alpha, 0.02f, "and goes when he stops");
        }

        // ------------------------------------------------------------------ weight and life (owner, 2026-12-17: "make it feel real, with what we already have")
        [UnityTest]
        public IEnumerator RunningOpensTheLensAndPullsTheCameraBackAndStoppingBringsThemHome()
        {
            yield return Load();
            var cam = Camera.main; yield return Wait(0.8f);
            float fov0 = cam.fieldOfView, d0 = tpc.DesiredDistance; Assert.AreEqual(0f, tpc.SpeedBlend, 0.02f);
            tpc.SetHeading(0f, 12f); controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(true); yield return Wait(2.2f);
            Assert.Greater(tpc.SpeedBlend, 0.8f); Assert.Greater(cam.fieldOfView, fov0 + 4f, "the lens opens at a run"); Assert.Greater(tpc.DesiredDistance, d0 + 0.3f, "and the camera drops back");
            controls.OverrideMove = Vector2.zero; controls.SetSprint(false); yield return Wait(1.6f);
            Assert.AreEqual(fov0, cam.fieldOfView, 0.6f); Assert.AreEqual(d0, tpc.DesiredDistance, 0.06f);
        }

        [UnityTest]
        public IEnumerator FeetKickUpDustAndLeaveBootPrintsInTheSandButNotOnBoards()
        {
            yield return Load();
            Decals.Clear(); var dust = mover.GetComponent<FootDust>(); Assert.IsNotNull(dust);
            tpc.SetHeading(0f, 12f); yield return null; yield return null;
            int puffs0 = dust.Puffs; controls.OverrideMove = new Vector2(0f, 1f); yield return Wait(2.0f); controls.OverrideMove = Vector2.zero;
            Assert.GreaterOrEqual(dust.Puffs - puffs0, 6, "a puff or more at every step");
            Assert.GreaterOrEqual(Decals.PrintCount, 4, "boot prints in the sand");
            var ps = dust.GetComponentInChildren<ParticleSystem>(); Assert.IsNotNull(ps);
            int landings = dust.LandingPuffs; yield return Wait(0.5f); controls.QueueJump(); yield return Wait(1.4f);
            Assert.Greater(dust.LandingPuffs, landings, "and a ring of dust when he lands");
            // boards: nothing
            var cc = mover.GetComponent<CharacterController>(); cc.enabled = false; mover.transform.position = new Vector3(-12.3f, 0.3f, -12f); cc.enabled = true; yield return Wait(0.4f);
            Decals.Clear(); int p1 = dust.Puffs; controls.OverrideMove = new Vector2(0f, 1f); yield return Wait(0.9f); controls.OverrideMove = Vector2.zero;
            Assert.AreEqual(0, Decals.PrintCount, "no prints on boards"); Assert.AreEqual(p1, dust.Puffs, "and no dust");
        }

        [UnityTest]
        public IEnumerator HeLeansIntoATurnAndStandingStillHeLooksAround()
        {
            yield return Load();
            var loco = mover.GetComponent<ProceduralLocomotion>(); var anim = mover.GetComponentInChildren<Animator>(); var head = anim.GetBoneTransform(HumanBodyBones.Head);
            tpc.SetHeading(90f, 12f); yield return null; yield return null; controls.OverrideMove = new Vector2(0f, 1f); yield return Wait(1.3f);
            Assert.Less(Mathf.Abs(loco.LeanNow), 0.6f, "no lean on a straight run");
            controls.OverrideMove = new Vector2(1f, 0f);                      // the stick swings right: south, a right turn
            float peak = 0f; float end = Time.realtimeSinceStartup + 0.6f; while (Time.realtimeSinceStartup < end) { yield return null; if (Mathf.Abs(loco.LeanNow) > Mathf.Abs(peak)) peak = loco.LeanNow; }
            Assert.Greater(peak, 1.5f, "he leans to the right as he comes round to the right (peak " + peak.ToString("F1") + ")");
            controls.OverrideMove = Vector2.zero; yield return Wait(1.0f);
            Assert.Less(Mathf.Abs(loco.LeanNow), 0.6f, "upright again");
            loco.GlanceNow(); yield return Wait(0.7f);
            Assert.Greater(loco.GlanceWeight, 0.5f);
            Assert.Greater(Vector3.Angle(Vector3.ProjectOnPlane(head.forward, Vector3.up), Vector3.ProjectOnPlane(mover.transform.forward, Vector3.up)), 12f, "his head has turned to look aside");
            yield return Wait(2.4f); Assert.Less(loco.GlanceWeight, 0.2f, "and he looks forward again");
        }
    }
}
