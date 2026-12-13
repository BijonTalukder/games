using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDraw.Tests
{
    /// <summary>Mission 01 "Homecoming": objective, outlaw awareness (warn, pursue, restrain), the house, Silas and the ending.</summary>
    public class MissionTests
    {
        private MissionDirector dir;
        private Transform jack;

        private static void SetField(object o, string n, object v)
        {
            var f = o.GetType().GetField(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(f, n); f.SetValue(o, v);
        }

        private IEnumerator Load(bool fresh = true)
        {
            Time.captureFramerate = 0; Time.timeScale = 1f;
            if (fresh) MissionState.Reset();
            SceneManager.LoadScene("ExplorationScene");
            yield return null; yield return null;
            dir = Object.FindFirstObjectByType<MissionDirector>();
            Assert.IsNotNull(dir, "MissionDirector in the town scene");
            jack = dir.Player; Assert.IsNotNull(jack);
            InputGate.Clear();
            yield return null;
        }

        private static IEnumerator Wait(float s) { float e = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < e) yield return null; }

        [UnityTest]
        public IEnumerator MissionStartsWithTheFindTheHouseObjective()
        {
            yield return Load();
            Assert.AreEqual(MissionStage.FindHouse, MissionState.Stage);
            StringAssert.Contains("old house", dir.Hud.ObjectiveText.ToLower());
            Assert.AreEqual(3, dir.Outlaws.Length);
            foreach (var o in dir.Outlaws) Assert.AreEqual(Awareness.Idle, o.State);
            Assert.IsTrue(MissionState.HasCheckpoint, "street entrance checkpoint");
        }

        [UnityTest]
        public IEnumerator OutlawNoticesJackButDoesNotAlertTheOthers()
        {
            yield return Load();
            var a = dir.Outlaws[0]; var b = dir.Outlaws[1];
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -7f), 0f);
            yield return Wait(0.3f);
            Assert.AreEqual(Awareness.Suspicious, a.State, "the nearby outlaw is suspicious");
            Assert.AreEqual(Awareness.Idle, b.State, "individual awareness: the others do not know");
            Assert.IsFalse(MissionNpc.AreaAlert);
        }

        [UnityTest]
        public IEnumerator WalkingAwayCalmsAnOutlawDown()
        {
            yield return Load();
            var a = dir.Outlaws[0];
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -7f), 0f);
            yield return Wait(0.3f);
            Assert.AreEqual(Awareness.Suspicious, a.State);
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -24f), 0f);
            yield return Wait(0.3f);
            Assert.AreEqual(Awareness.Idle, a.State);
        }

        [UnityTest]
        public IEnumerator TalkMenuOffersThreeAnswersAndThreateningRaisesTheAreaAlert()
        {
            yield return Load();
            var a = dir.Outlaws[0];
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -2.5f), 0f);
            yield return Wait(0.3f);
            Assert.IsTrue(dir.Hud.PromptVisible); Assert.AreEqual("TALK", dir.Hud.PromptText);
            dir.Hud.TapPrompt();
            Assert.IsTrue(dir.Hud.DialogueOpen); Assert.AreEqual(3, dir.Hud.ChoiceCount);
            dir.Hud.Choose(0);                                  // ask about the house
            StringAssert.Contains("Miller", dir.Hud.CurrentBody);
            dir.Hud.Continue();
            Assert.IsFalse(MissionNpc.AreaAlert, "asking is harmless");
            dir.Hud.TapPrompt();
            dir.Hud.Choose(2);                                  // threaten
            dir.Hud.Continue();
            Assert.IsTrue(MissionNpc.AreaAlert);
            Assert.IsTrue(MissionState.Has("threatened_outlaw_m01"));
            yield return Wait(0.2f);
            foreach (var o in dir.Outlaws) Assert.AreEqual(Awareness.Pursuing, o.State);
        }

        [UnityTest]
        public IEnumerator PursuingOutlawsRestrainJackAndSendHimToTheCheckpointWithoutShooting()
        {
            yield return Load();
            Vector3 cp = MissionState.Checkpoint;
            var a = dir.Outlaws[0];
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -6f), 0f);
            a.RaiseAlert();
            float end = Time.realtimeSinceStartup + 5f;
            while (!dir.Hud.DialogueOpen && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(dir.Hud.DialogueOpen, "caught: the outlaws speak, they do not shoot");
            StringAssert.Contains("breathing", dir.Hud.CurrentBody);
            dir.Hud.Continue();
            yield return Wait(0.3f);
            Assert.Less(Vector3.Distance(jack.position, cp), 0.6f, "restarted at the last checkpoint");
            Assert.IsFalse(MissionNpc.AreaAlert);
            foreach (var o in dir.Outlaws) Assert.AreEqual(Awareness.Idle, o.State);
            Assert.AreEqual(MissionStage.FindHouse, MissionState.Stage, "the mission goes on");
            Assert.AreEqual(MissionDirector.MaxHealth, dir.JackHealth, "restraining is not shooting");
        }

        [UnityTest]
        public IEnumerator TalkingToAnOutlawNeverTurnsIntoAnAmbushOrSendsJackBack()
        {
            yield return Load();
            var a = dir.Outlaws[0];
            Vector3 spot = a.transform.position + new Vector3(0f, 0f, -1.7f);   // well inside the warning range
            dir.TeleportPlayer(spot, 0f);
            yield return Wait(0.3f);
            Assert.IsTrue(dir.Hud.PromptVisible);
            dir.Hud.TapPrompt();
            Assert.IsTrue(dir.Hud.DialogueOpen);
            yield return Wait(3f);                       // reading the dialogue
            Assert.IsTrue(dir.Hud.DialogueOpen, "the conversation is still open");
            Assert.AreNotEqual(Awareness.Pursuing, a.State);
            Assert.Less(Vector3.Distance(jack.position, spot), 0.3f, "Jack stayed where he was");
            dir.Hud.Choose(1);                          // just passing through
            dir.Hud.Continue();
            yield return Wait(2.5f);
            Assert.AreNotEqual(Awareness.Pursuing, a.State, "walking up to talk is not an attack");
            Assert.Less(Vector3.Distance(jack.position, spot), 0.5f);
            Assert.IsFalse(MissionState.Has("captured_m01"));
        }

        [UnityTest]
        public IEnumerator ThreatenedOutlawsNeedAMomentToGrabJackSoHeCanRunAway()
        {
            yield return Load();
            var a = dir.Outlaws[0];
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -2.5f), 0f);
            a.RaiseAlert();
            yield return Wait(0.5f);
            Assert.IsFalse(dir.Hud.DialogueOpen, "no instant capture: there is a grab time");
            Assert.IsFalse(MissionState.Has("captured_m01"));
        }

        [UnityTest]
        public IEnumerator MiniMapShowsTheObjectiveAndSwitchesToSilasAfterTheHouse()
        {
            yield return Load();
            var map = Object.FindFirstObjectByType<MissionMap>();
            Assert.IsNotNull(map);
            yield return null;
            Assert.IsTrue(map.ObjectiveMark.gameObject.activeSelf);
            Vector3 first = map.ObjectiveWorld;
            Assert.Greater(first.z, 15f, "pointing at the house in the north");
            MissionState.Stage = MissionStage.HouseFound; dir.ApplyStage();
            yield return null; yield return null;
            Assert.AreNotEqual(first, map.ObjectiveWorld, "now points at Silas");
        }

        [UnityTest]
        public IEnumerator EscapingFarAwayMakesThemGiveUp()
        {
            yield return Load();
            var a = dir.Outlaws[0];
            a.RaiseAlert();
            dir.TeleportPlayer(new Vector3(-20f, 0f, -30f), 0f);
            yield return Wait(0.5f);
            Assert.IsTrue(a.State == Awareness.Pursuing || a.State == Awareness.Suspicious);
            foreach (var o in dir.Outlaws) { SetField(o, "giveUpRange", 5f); SetField(o, "pursueSpeed", 0.1f); }
            yield return Wait(7.5f);
            Assert.AreNotEqual(Awareness.Pursuing, a.State, "lost him and searched, then calmed down");
            Assert.IsFalse(MissionNpc.AreaAlert);
        }

        [UnityTest]
        public IEnumerator HouseHasARealInteriorWithThreeFindsAndAnExit()
        {
            yield return Load();
            Assert.IsFalse(dir.Hud.PromptVisible);
            var hc = Environment_HouseCollider(); Assert.IsNotNull(hc);
            var from = new Vector3(13f, 0f, 10f);
            var spot = hc.ClosestPoint(from); spot.y = 0f;
            Vector3 door = spot + (from - spot).normalized * 1.0f;
            dir.TeleportPlayer(door, 0f);
            yield return Wait(0.3f);
            Assert.IsTrue(dir.Hud.PromptVisible); Assert.AreEqual("ENTER HOUSE", dir.Hud.PromptText);
            dir.Hud.TapPrompt(); yield return null;
            Assert.IsTrue(dir.InInterior, "Jack is inside the house room");
            Assert.IsTrue(dir.Hud.DialogueOpen); dir.Hud.Continue(); yield return null;
            StringAssert.Contains("(0/3)", dir.Hud.ObjectiveText);
            Assert.Greater(MissionState.Checkpoint.x, 150f, "checkpoint inside the house");

            foreach (var id in new[] { "photo", "letter", "box" })
            {
                MissionInteractable it = null;
                foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (x.id == id) it = x;
                Assert.IsNotNull(it, id);
                dir.TeleportPlayer(it.transform.position, 0f);
                yield return Wait(0.25f);
                Assert.IsTrue(dir.Hud.PromptVisible, id + " prompt");
                dir.Hud.TapPrompt(); yield return null;
                Assert.IsTrue(dir.Hud.DialogueOpen, id + " text");
                dir.Hud.Continue(); yield return null;
            }
            Assert.IsTrue(MissionState.Has("found_evidence_photo") && MissionState.Has("read_letter_m01") && MissionState.Has("has_locked_box"));
            Assert.AreEqual(MissionStage.HouseFound, MissionState.Stage);
            StringAssert.Contains("Leave", dir.Hud.ObjectiveText);
            Assert.IsNotNull(GameObject.Find("Silas"), "Silas appears");

            MissionInteractable exit = null;
            foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (x.isExit) exit = x;
            dir.TeleportPlayer(exit.transform.position, 0f); yield return Wait(0.25f);
            Assert.AreEqual("LEAVE HOUSE", dir.Hud.PromptText);
            dir.Hud.TapPrompt(); yield return Wait(0.2f);
            Assert.IsFalse(dir.InInterior, "back on the street");
            Assert.Less(Vector3.Distance(jack.position, door), 1f);
            StringAssert.Contains("Silas", dir.Hud.ObjectiveText);
        }

        [UnityTest]
        public IEnumerator OutlawsTakeCoverAndOnlyBeHitWhenTheyPeek()
        {
            yield return LoadFight();
            var a = dir.Outlaws[0];
            foreach (var o in dir.Outlaws) o.AccuracyOverride = 0f;
            AimAt(a, 8f); yield return Wait(0.4f);
            Assert.IsTrue(gun.TryFire());                 // the first shot starts the fight
            float end = Time.realtimeSinceStartup + 10f;
            while (!a.InCover && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(a.InCover, "the outlaw ran to a cover point and crouched behind it");
            float hp = a.Health;
            Assert.IsFalse(a.TakeHit(1f)); Assert.AreEqual(hp, a.Health, "a shot at a hidden man hits the cover");
            end = Time.realtimeSinceStartup + 6f;
            while (!a.Exposed && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(a.Exposed, "he stands up to shoot");
            a.TakeHit(1f);
            Assert.Less(a.Health, hp, "peeking makes him hittable");
        }

        [UnityTest]
        public IEnumerator SilasAndTheOutlawsDoNotLookLikeClones()
        {
            yield return LoadFight();
            var cols = new System.Collections.Generic.HashSet<string>();
            foreach (var n in Object.FindObjectsByType<MissionNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var r = n.GetComponentInChildren<SkinnedMeshRenderer>(true);
                cols.Add(n.name + ":" + r.sharedMaterial.color);
            }
            Assert.AreEqual(4, cols.Count);
            var colorsOnly = new System.Collections.Generic.HashSet<string>();
            foreach (var c in cols) colorsOnly.Add(c.Substring(c.IndexOf(':')));
            Assert.AreEqual(4, colorsOnly.Count, "four different paint jobs: three outlaws and Silas");
            var silas = Object.FindObjectsByType<MissionNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var n in silas) if (n.npcName == "Silas Reed") Assert.Greater(n.transform.GetChild(0).localScale.y, 1.05f, "Silas is taller");
        }

        private static Collider Environment_HouseCollider()
        {
            var d = Object.FindFirstObjectByType<MissionDirector>();
            var f = typeof(MissionDirector).GetField("houseCollider", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (Collider)f.GetValue(d);
        }

        [UnityTest]
        public IEnumerator SilasStartsTheDuelAndTheMissionEndsWithKanesLineAfterTheWin()
        {
            yield return Load();
            MissionState.Stage = MissionStage.HouseFound;
            dir.ApplyStage();
            dir.TeleportPlayer(GameObject.Find("Silas") == null ? new Vector3(0f, 0f, 8f) : new Vector3(1f, 0f, 11f), 0f);
            yield return Wait(0.4f);
            Assert.IsTrue(dir.Hud.DialogueOpen, "Silas speaks");
            Assert.AreEqual("Silas Reed", dir.Hud.CurrentSpeaker);
            dir.Hud.Continue();               // second line
            Assert.IsTrue(dir.Hud.DialogueOpen);
            dir.Hud.Continue();               // starts the duel scene
            yield return null; yield return null; yield return null;
            Assert.AreEqual("DuelScene", SceneManager.GetActiveScene().name);
            Assert.AreEqual(MissionStage.SilasDuel, MissionState.Stage);
            InputGate.Clear();

            var manager = Object.FindFirstObjectByType<DuelManager>();
            var enemy = Object.FindFirstObjectByType<EnemyAI>();
            var hook = Object.FindFirstObjectByType<DuelMissionHook>();
            Assert.IsNotNull(hook);
            SetField(manager, "prepareDuration", 0f);
            SetField(manager, "countdownDelayRange", new Vector2(0f, 0f));
            SetField(manager, "resultDelay", 0f);
            SetField(manager, "playerAccuracy", 1f); SetField(manager, "enemyAccuracy", 1f);
            SetField(enemy, "reactionTimeRange", new Vector2(0.4f, 0.4f));
            SetField(hook, "endDelay", 0.05f);
            manager.StartDuel();
            float end = Time.realtimeSinceStartup + 3f;
            while (manager.State != DuelState.Draw && Time.realtimeSinceStartup < end) yield return null;
            manager.HandlePlayerTap();
            end = Time.realtimeSinceStartup + 6f;
            while (!hook.EndingShown && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(hook.EndingShown, "ending panel after the win");
            Assert.AreEqual("\"Mr. Kane said you'd come back.\"", hook.EndingLine);
            hook.Choose(0);                  // spare
            Assert.IsTrue(MissionState.Has("spared_silas"));
            Assert.AreEqual(MissionStage.Complete, MissionState.Stage);
            StringAssert.Contains("COMPLETE", hook.EndingTitle);
        }

        // ------------------------------------------------------------------ shooting back (Mission 01 fight)
        private JackGun gun;
        private IEnumerator LoadFight()
        {
            yield return Load();
            gun = jack.GetComponent<JackGun>(); Assert.IsNotNull(gun);
            SetField(gun, "cooldown", 0f);
        }
        private void AimAt(MissionNpc n, float dist = 7f)
        {
            dir.TeleportPlayer(n.transform.position + new Vector3(0f, 0f, -dist), 0f);
        }

        [UnityTest]
        public IEnumerator FiringKillsAnOutlawAfterThreeHitsAndSetsTheKillFlag()
        {
            yield return LoadFight();
            var a = dir.Outlaws[0];
            foreach (var o in dir.Outlaws) o.AccuracyOverride = 0f;       // this test is about Jack's shots
            AimAt(a); yield return Wait(0.5f);
            Assert.IsFalse(MissionNpc.Lethal);
            for (int i = 0; i < 3; i++) { Assert.IsTrue(gun.TryFire()); yield return null; }
            Assert.AreSame(a, gun.LastTarget, "aim assist picked the outlaw in front of Jack");
            Assert.IsTrue(a.IsDead);
            Assert.IsTrue(MissionState.Has("killed_outlaw_m01"));
            Assert.IsTrue(MissionState.Has("fired_in_town_m01"));
            Assert.IsTrue(MissionNpc.Lethal, "a gunshot ends the non-lethal phase");
        }

        [UnityTest]
        public IEnumerator FireButtonShootsAndOutlawsShootBackOnlyAfterJackFired()
        {
            yield return LoadFight();
            var a = dir.Outlaws[0];
            AimAt(a, 8f); yield return Wait(2f);
            Assert.AreEqual(MissionDirector.MaxHealth, dir.JackHealth, "before any shot nobody hurts Jack");
            foreach (var o in dir.Outlaws) o.AccuracyOverride = 1f;
            var controls = Object.FindFirstObjectByType<ExplorationControls>();
            controls.QueueFire();
            yield return null; yield return null;
            Assert.AreEqual(1, gun.ShotsFired, "FIRE button reaches the gun");
            yield return Wait(4f);
            Assert.Less(dir.JackHealth, MissionDirector.MaxHealth, "they shoot back");
            Assert.Less(dir.Hud.HealthFill, 1f, "health bar drops");
        }

        [UnityTest]
        public IEnumerator DyingRestoresTheCheckpointKeepsEarlierKillsAndRevivesLaterOnes()
        {
            yield return LoadFight();
            var a = dir.Outlaws[0]; var b = dir.Outlaws[1];
            foreach (var o in dir.Outlaws) o.AccuracyOverride = 0f;
            a.TakeHit(3f);
            MissionState.SaveCheckpoint(new Vector3(-8f, 0.02f, -18f), 0f);   // checkpoint with the first outlaw already dead
            b.TakeHit(3f);
            Assert.IsTrue(a.IsDead && b.IsDead);
            dir.DamageJack(500f);
            float end = Time.realtimeSinceStartup + 2f;
            while (!dir.Hud.DialogueOpen && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(dir.Hud.DialogueOpen);
            dir.Hud.Continue(); yield return Wait(0.3f);
            Assert.IsTrue(a.IsDead, "killed before the checkpoint: stays dead");
            Assert.IsFalse(b.IsDead, "killed after the checkpoint: returns");
            Assert.AreEqual(MissionDirector.MaxHealth, dir.JackHealth);
            Assert.Less(Vector3.Distance(jack.position, new Vector3(-8f, 0.02f, -18f)), 0.6f);
            Assert.IsFalse(MissionNpc.Lethal);
        }

        [UnityTest]
        public IEnumerator KillingTheWholeGangCalmsTheStreetAndSavesACheckpoint()
        {
            yield return LoadFight();
            dir.TeleportPlayer(new Vector3(0f, 0.02f, -2f), 0f);
            foreach (var o in dir.Outlaws) o.TakeHit(3f);
            Assert.IsTrue(MissionState.Has("cleared_gang_m01"));
            Assert.IsFalse(MissionNpc.AreaAlert); Assert.IsFalse(MissionNpc.Lethal);
            Assert.Less(Vector3.Distance(MissionState.Checkpoint, jack.position), 0.5f, "checkpoint after the encounter");
            yield return Wait(0.3f);
            Assert.IsFalse(dir.Hud.PromptVisible || dir.Hud.DialogueOpen, "dead men do not talk");
        }

        [UnityTest]
        public IEnumerator QuickDrawDemoStillWorksWithoutTheMissionEnding()
        {
            MissionState.Reset();
            Time.captureFramerate = 0; Time.timeScale = 1f;
            SceneManager.LoadScene("DuelScene");
            yield return null; yield return null;
            InputGate.Clear();
            var hook = Object.FindFirstObjectByType<DuelMissionHook>();
            Assert.IsNotNull(hook);
            Assert.IsFalse(hook.EndingShown);
            Assert.AreEqual(MissionStage.FindHouse, MissionState.Stage);
        }

        [UnityTest]
        public IEnumerator PursuingOutlawWalksWithAnAnimationClipInsteadOfSliding()
        {
            yield return Load();
            var o = dir.Outlaws[0]; var la = o.GetComponent<LocomotionAnimator>();
            Assert.IsNotNull(la); Assert.IsTrue(la.Active);
            yield return Wait(0.4f);
            Assert.Less(la.Speed, 0.05f, "Standing outlaw is idle");
            mover().Teleport(o.transform.position + new Vector3(0f, 0f, -9f));
            o.Provoke();
            float best = 0f, end = Time.realtimeSinceStartup + 2.0f; Vector3 p0 = o.transform.position;
            while (Time.realtimeSinceStartup < end) { best = Mathf.Max(best, la.Speed); yield return null; }
            Assert.Greater((o.transform.position - p0).magnitude, 0.8f, "The outlaw came after Jack");
            Assert.Greater(best, 0.8f, "and his legs moved with him");
        }

        private PlayerMover mover() => jack.GetComponent<PlayerMover>();

        [UnityTest]
        public IEnumerator FiringRaisesTheGunArmAndDeadMenPlayTheDyingClip()
        {
            yield return LoadFight();
            var body = jack.GetComponent<LocomotionAnimator>(); var gun = jack.GetComponent<JackGun>();
            Assert.IsTrue(body.HasAimLayer, "Jack's controller has the upper-body aim layer");
            Assert.Less(body.AimWeight, 0.05f, "Arms are free until he shoots");
            Assert.IsTrue(gun.TryFire());
            yield return Wait(0.3f);
            Assert.AreEqual(1, body.ShotsShown);
            Assert.Greater(body.AimWeight, 0.9f, "Gun arm is up right after the shot");
            yield return Wait(1.6f);
            Assert.Less(body.AimWeight, 0.1f, "and comes back down");
            var o = dir.Outlaws[0]; var ob = o.GetComponent<LocomotionAnimator>(); var oa = o.GetComponentInChildren<Animator>();
            Transform hips = oa.GetBoneTransform(HumanBodyBones.Hips);
            float standing = hips.position.y - o.transform.position.y;
            for (int i = 0; i < 5 && !o.IsDead; i++) o.TakeHit(1f);
            Assert.IsTrue(o.IsDead);
            yield return Wait(3.0f);
            Assert.IsTrue(ob.Dead);
            Assert.IsTrue(oa.GetCurrentAnimatorStateInfo(0).IsName("Dead"), "Dying clip");
            Assert.Less(hips.position.y - o.transform.position.y, standing * 0.45f, "He ends up on the ground");
        }


        [UnityTest]
        public IEnumerator FacesHaveBlendshapesAndReactToMood()
        {
            yield return Load();
            var jf = jack.GetComponent<FaceController>(); Assert.IsNotNull(jf, "Jack face controller");
            var o = dir.Outlaws[0]; var of = o.GetComponent<FaceController>(); Assert.IsNotNull(of);
            foreach (var n in new[] { "Happy", "Laugh", "Sad", "Angry", "Surprised", "Fear", "Confused", "Skeptical", "Disgusted", "Determined", "Wink", "Blink", "Talk" })
            {
                Assert.GreaterOrEqual(jf.Weight(n), 0f, "Jack mesh has the " + n + " blendshape");
                Assert.GreaterOrEqual(of.Weight(n), 0f, "Outlaw mesh has the " + n + " blendshape");
            }
            jf.Current = FaceController.Mood.Happy; yield return Wait(0.6f);
            Assert.Greater(jf.Weight("Happy"), 0.8f);
            jf.Current = FaceController.Mood.Sad; yield return Wait(0.8f);
            Assert.Greater(jf.Weight("Sad"), 0.8f); Assert.Less(jf.Weight("Happy"), 0.1f, "only one expression at a time");
            jf.Current = FaceController.Mood.Neutral;
            o.Provoke(); yield return Wait(0.6f);
            Assert.Greater(of.Weight("Angry"), 0.8f, "pursuing outlaw looks angry");
            // being shot at frightens Jack for a moment
            dir.DamageJack(1f); yield return Wait(0.4f);
            Assert.Greater(jf.Weight("Fear"), 0.6f, "Jack flinches when hit");
            // blink happens within a few seconds
            float max = 0f; float end = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end) { max = Mathf.Max(max, jf.Blink); yield return null; }
            Assert.Greater(max, 0.8f, "Jack blinks");
        }
    }
}
