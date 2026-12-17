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
        public IEnumerator PursuingOutlawsRestrainJackAndShoveHimBackWithoutShootingOrTeleporting()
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
            Vector3 caughtAt = jack.position, grabber = a.transform.position;
            dir.Hud.Continue();
            yield return Wait(0.3f);
            // owner feedback (2026-12-13): being sent back to the checkpoint felt like the game undoing progress, so Jack now stays where he was caught
            Assert.Less(Vector3.Distance(jack.position, caughtAt), 4f, "Jack stays where he was caught");
            Assert.Greater(Vector3.Distance(jack.position, cp), 5f, "he is not sent back to the checkpoint");
            Assert.Greater(Vector3.Distance(jack.position, grabber), Vector3.Distance(caughtAt, grabber) + 1.5f, "shoved away from the outlaw");
            StringAssert.Contains("shoved", dir.Hud.BarkText.ToLower());
            Assert.IsFalse(MissionNpc.AreaAlert);
            // Jack is still standing near them, so they may watch him (Suspicious / Warned), but the chase is over
            foreach (var o in dir.Outlaws) { Assert.AreNotEqual(Awareness.Pursuing, o.State); Assert.AreNotEqual(Awareness.Shooting, o.State); }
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
        public IEnumerator RunningUpToAnOutlawIsNotAnAttackJackCanTalkAndWalkOn()
        {
            yield return Load();
            var a = dir.Outlaws[0]; var controls = Object.FindFirstObjectByType<ExplorationControls>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -9f), 0f);
            tpc.SetHeading(0f, 14f); controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(true);   // sprint straight at him
            float end = Time.realtimeSinceStartup + 4f; bool pursued = false;
            while (Time.realtimeSinceStartup < end) { pursued |= a.State == Awareness.Pursuing || a.State == Awareness.Shooting; if (a.FlatDistance < 1.4f) controls.OverrideMove = Vector2.zero; yield return null; }
            controls.SetSprint(false); controls.OverrideMove = Vector2.zero;
            yield return Wait(2.5f);                      // stand right next to him
            pursued |= a.State == Awareness.Pursuing || a.State == Awareness.Shooting;
            Assert.Less(a.FlatDistance, 3f, "Jack reached him");
            Assert.IsFalse(pursued, "Nobody chases Jack for coming close");
            Assert.IsFalse(dir.Hud.DialogueOpen, "Nobody grabs him");
            Assert.IsFalse(MissionState.Has("captured_m01")); Assert.IsFalse(MissionNpc.AreaAlert);
            Assert.IsTrue(dir.Hud.PromptVisible, "TALK is offered");
            Vector3 spot = jack.position;
            dir.Hud.TapPrompt(); dir.Hud.Choose(0); dir.Hud.Continue();
            yield return Wait(0.5f);
            Assert.IsFalse(dir.Hud.DialogueOpen);
            Assert.Less(Vector3.Distance(jack.position, spot), 0.3f, "After the talk Jack is still where he stood");
            // he walks on, nobody follows
            tpc.SetHeading(180f, 14f); controls.OverrideMove = new Vector2(0f, 1f);
            yield return Wait(2.5f); controls.OverrideMove = Vector2.zero;
            Assert.Greater(a.FlatDistance, 5f, "Jack walked away");
            Assert.AreNotEqual(Awareness.Pursuing, a.State); Assert.IsFalse(MissionNpc.AreaAlert);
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
            // new design (2026-12-13, owner: the house must not be easy to find): no pin on the house, only an area to search
            Assert.IsFalse(map.ObjectiveMark.gameObject.activeSelf, "no pin while the house is unknown");
            Vector3 first = map.ObjectiveWorld;
            Assert.Greater(first.z, 15f, "pointing at the north");
            Assert.Greater(map.SearchRadius, 50f, "a wide area at first");
            var house = Environment_HouseCollider().bounds.center;
            Assert.Less(Vector3.Distance(first, house), map.SearchRadius, "the house is somewhere inside the area");
            Assert.Greater(Vector3.Distance(first, house), 20f, "but the area is not centred on it");
            Assert.IsNull(GameObject.Find("MiniMap").transform.Find("Street/ImportedHouse"), "the house is not drawn on the map");
            float r0 = map.SearchRadius;
            MissionState.SetFlag("clue_test_a"); yield return null; yield return null;
            Assert.Less(map.SearchRadius, r0, "every clue tightens the search");
            Assert.Less(Vector3.Distance(map.ObjectiveWorld, house), map.SearchRadius);
            MissionState.Stage = MissionStage.HouseFound; dir.ApplyStage();
            yield return null; yield return null;
            Assert.AreNotEqual(first, map.ObjectiveWorld, "now points at Silas");
            Assert.IsTrue(map.ObjectiveMark.gameObject.activeSelf, "Silas is a pin");
        }

        [UnityTest]
        public IEnumerator TheMillerHouseIsHiddenFromTheRoadsAndThePathUntilTheLastBend()
        {
            yield return Load();
            var hc = Environment_HouseCollider(); Vector3 house = hc.bounds.center; house.y = 2.5f;
            Assert.Greater(Vector3.Distance(house, WorldLayout.Farm), 90f, "deep in the forest, far from the last farm");
            // from the road, the landmarks and the footpath (until its last bend) something solid stands between Jack's eyes and the house
            var eyes = new System.Collections.Generic.List<Vector3> { WorldLayout.Crossroads, WorldLayout.Farm, WorldLayout.BurntTree, WorldLayout.Well, WorldLayout.Graves, new Vector3(-30f, 0f, 176f), WorldLayout.Camp };
            foreach (var road in WorldLayout.Roads) eyes.AddRange(road);
            foreach (var e in eyes)
            {
                Vector3 from = e + Vector3.up * 1.6f;
                bool blocked = Physics.Linecast(from, house, out var hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider != hc;
                Assert.IsTrue(blocked, "house visible from " + e);
            }
            // and from the gap in the ridge it is in plain view, about twenty metres off
            Vector3 gap = new Vector3(-37f, 1.6f, 190f);
            Assert.IsTrue(!Physics.Linecast(gap, house, out var h2, ~0, QueryTriggerInteraction.Ignore) || h2.collider == hc, "visible from the last bend");
            Assert.Less(Vector3.Distance(gap, hc.ClosestPoint(gap)), 25f);
            // the footpath really gets there: nothing solid on it
            foreach (var path in WorldLayout.Paths)
                for (int i = 0; i + 1 < path.Length; i++)
                    for (float t = 0f; t <= 1f; t += 0.05f)
                    {
                        Vector3 p = Vector3.Lerp(path[i], path[i + 1], t);
                        if (Vector3.Distance(p, WorldLayout.BurntTree) < 3f || Vector3.Distance(p, WorldLayout.Well) < 3f || Vector3.Distance(p, WorldLayout.Camp) < 12f || Vector3.Distance(p, WorldLayout.HunterBlind) < 3f) continue;   // the path ends at the thing itself
                        Assert.IsFalse(Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.4f, 0.3f, ~0, QueryTriggerInteraction.Ignore) && !NearNpcOrProp(p), "footpath blocked at " + p);
                    }
        }
        private static bool NearNpcOrProp(Vector3 p)
        {
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.4f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<CharacterController>() == null && c.name != "Ground") return false;
            return true;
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
            var from = WorldLayout.House + new Vector3(20f, 0f, 0f);     // the house moved into the forest clearing; its door faces east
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
            // was 4 (three outlaws and Silas). The bigger Mission 1 (owner, 2026-12-13) adds two road riders and three camp men: nine, still no two alike
            Assert.AreEqual(9, cols.Count);
            var colorsOnly = new System.Collections.Generic.HashSet<string>();
            foreach (var c in cols) colorsOnly.Add(c.Substring(c.IndexOf(':')));
            Assert.AreEqual(9, colorsOnly.Count, "nine different paint jobs: eight outlaws and Silas");
            var meshes = new System.Collections.Generic.HashSet<Mesh>();
            foreach (var n in Object.FindObjectsByType<MissionNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None)) meshes.Add(n.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMesh);
            Assert.GreaterOrEqual(meshes.Count, 8, "and at least eight different bodies and faces");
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
        /// <summary>Turns the camera until the crosshair (screen centre) is on a world point, the way a player would with the look swipe.</summary>
        private IEnumerator Crosshair(System.Func<Vector3> point)
        {
            var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>(); var cam = Camera.main;
            for (int i = 0; i < 40; i++)
            {
                Vector3 d = point() - cam.transform.position;
                tpc.SetHeading(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg);
                yield return null;
            }
        }
        private static Vector3 Chest(MissionNpc n) => n.transform.position + Vector3.up * 1.15f;

        [UnityTest]
        public IEnumerator FiringKillsAnOutlawAfterThreeHitsAndSetsTheKillFlag()
        {
            yield return LoadFight();
            var a = dir.Outlaws[0];
            foreach (var o in dir.Outlaws) o.AccuracyOverride = 0f;       // this test is about Jack's shots
            SetField(a, "pursueSpeed", 0f);        // he stands his ground, so three aimed shots can be put on him
            AimAt(a); yield return Wait(0.5f);
            Assert.IsFalse(MissionNpc.Lethal);
            // owner (2026-12-13): no aim assist any more, the shot must really be on the man. So the test aims, like a player.
            for (int i = 0; i < 3; i++) { yield return Crosshair(() => Chest(a)); Assert.IsTrue(gun.TryFire()); Assert.AreSame(a, gun.LastTarget, "shot " + i + " on the body"); Assert.IsFalse(gun.LastHeadshot); yield return null; }
            Assert.AreSame(a, gun.LastTarget, "the crosshair was on the outlaw in front of Jack");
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
        public IEnumerator AimingWhileRunningKeepsTheLegsRunningAndTheRevolverLevel()
        {
            yield return LoadFight();
            var body = jack.GetComponent<LocomotionAnimator>(); var anim = jack.GetComponentInChildren<Animator>();
            var controls = Object.FindFirstObjectByType<ExplorationControls>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            Assert.IsNotNull(body.Gun, "Jack carries a revolver in town");
            Assert.IsFalse(body.GunInHand, "holstered until he shoots");
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips), hand = anim.GetBoneTransform(HumanBodyBones.RightHand), shoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Assert.Less(Vector3.Distance(body.Gun.position, hips.position), 0.45f, "Holster is on the hip");
            // standing shot
            tpc.SetHeading(0f, 0f); yield return Wait(0.3f);
            Assert.IsTrue(gun.TryFire()); yield return Wait(0.35f);
            Assert.IsTrue(body.GunInHand, "Revolver is in the hand while aiming");
            Assert.Less(Vector3.Distance(body.Gun.position, hand.position), 0.2f);
            Vector3 arm = (hand.position - shoulder.position).normalized;
            // two-handed hold (owner, 2026-12-15): the elbows are bent, so shoulder-to-hand is no longer the barrel line; the barrel is checked below
            Assert.Greater(Vector3.Dot(arm, jack.forward), 0.78f, "Gun arm points where Jack faces (standing)");
            Assert.Greater(Vector3.Dot(body.Gun.forward, jack.forward), 0.98f, "Barrel points ahead");
            yield return Wait(1.6f);
            Assert.IsFalse(body.GunInHand, "Back in the holster");
            // running shot
            controls.OverrideMove = new Vector2(0f, 1f); yield return Wait(1.0f);
            Assert.IsTrue(gun.TryFire()); yield return Wait(0.35f);
            float run = 0f; foreach (var c in anim.GetCurrentAnimatorClipInfo(0)) if (c.clip != null && c.clip.name == "M_Run") run += c.weight;
            Assert.Greater(run, 0.5f, "Legs keep running while he shoots");
            Assert.Greater(jack.GetComponent<PlayerMover>().PlanarSpeed, 3f);
            arm = (hand.position - shoulder.position).normalized;
            Assert.Greater(Vector3.Dot(arm, jack.forward), 0.78f, "Gun arm points where Jack faces (running)");
            Assert.Greater(Vector3.Dot(body.Gun.forward, jack.forward), 0.95f, "and the barrel points ahead while running");
            controls.OverrideMove = Vector2.zero;
        }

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

        // ------------------------------------------------------------------ the bigger Mission 1: valley, people, clues
        private static long Tris(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return n / 3; }
        private static Townsfolk Citizen(string id) { foreach (var t in Townsfolk.All) if (t.id == id) return t; return null; }
        private void Duck(bool on) { Object.FindFirstObjectByType<ExplorationControls>().SetDuck(on); }

        [UnityTest]
        public IEnumerator ValleyHasKanesMenOnTheRoadAndAtTheCampAndTenCitizensWithNames()
        {
            yield return Load();
            Assert.AreEqual(5, dir.ExtraOutlaws.Length, "two riders on the road and three men at the camp");
            int road = 0, camp = 0;
            foreach (var o in dir.ExtraOutlaws) { Assert.AreEqual(Awareness.Idle, o.State); if (o.group == "Road") road++; if (o.group == "Camp") camp++; Assert.Greater(o.transform.position.z, 40f, "outside the town"); }
            Assert.AreEqual(2, road); Assert.AreEqual(3, camp);
            Assert.GreaterOrEqual(Townsfolk.All.Count, 10);
            var names = new System.Collections.Generic.HashSet<string>(); var bodies = new System.Collections.Generic.HashSet<Mesh>();
            foreach (var t in Townsfolk.All)
            {
                names.Add(t.displayName); bodies.Add(t.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMesh);
                Assert.AreEqual(3, t.options.Length, t.displayName + " has three things to say"); Assert.IsNotEmpty(t.greeting);
                var a = t.GetComponentInChildren<Animator>(true); Assert.IsTrue(a.isHuman && a.avatar.isValid, t.displayName + " has a valid humanoid rig");
                Assert.GreaterOrEqual(t.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMesh.blendShapeCount, 6, t.displayName + " has a face that can move");
                Assert.Less(Tris(t.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMesh), 14000, t.displayName + " is a light model");
            }
            Assert.AreEqual(Townsfolk.All.Count, names.Count, "everybody has their own name");
            Assert.AreEqual(Townsfolk.All.Count, bodies.Count, "and their own body and face");
        }

        [UnityTest]
        public IEnumerator TroubleIsLocalAThreatInTownDoesNotBringTheCampAndAShotAtTheCampDoesNotBringTheTown()
        {
            yield return LoadFight();
            var a = dir.Outlaws[0];
            a.RaiseAlert();
            yield return Wait(0.4f);
            foreach (var o in dir.Outlaws) Assert.AreEqual(Awareness.Pursuing, o.State, "the men on the street hear the shout");
            foreach (var o in dir.ExtraOutlaws) { Assert.AreEqual(Awareness.Idle, o.State, o.name + " is too far to hear it"); Assert.IsFalse(o.Heard); }

            yield return Load(); gun = jack.GetComponent<JackGun>(); SetField(gun, "cooldown", 0f);
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            dir.TeleportPlayer(WorldLayout.Camp + new Vector3(24f, 0f, -6f), -90f);
            yield return Wait(0.3f);
            Object.FindFirstObjectByType<ThirdPersonCamera>().SetHeading(-76f, 5f); yield return Wait(0.3f);
            Assert.IsTrue(gun.TryFire());
            yield return Wait(0.5f);
            int fighting = 0;
            foreach (var o in dir.ExtraOutlaws) if (o.group == "Camp") { Assert.AreEqual(Awareness.Shooting, o.State, "the camp hears a shot 24 m away"); fighting++; }
            Assert.AreEqual(3, fighting);
            foreach (var o in dir.Outlaws) Assert.AreEqual(Awareness.Idle, o.State, "the town is a long way off");
        }

        [UnityTest]
        public IEnumerator WalkingIntoTheCampGetsOneWarningThenTheyComeForJackWithoutShooting()
        {
            yield return Load();
            dir.TeleportPlayer(WorldLayout.Camp + new Vector3(-7f, 0f, -5f), 45f);
            yield return Wait(0.8f);
            StringAssert.Contains("Kane's camp", dir.Hud.BarkText);
            Assert.IsFalse(MissionNpc.AreaAlert, "a warning first");
            float end = Time.realtimeSinceStartup + 9f;
            while (!MissionNpc.AreaAlert && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(MissionNpc.AreaAlert, "staying in the camp is the provocation");
            Assert.IsTrue(MissionState.Has("trespassed_camp_m01"));
            yield return Wait(0.3f);
            foreach (var o in dir.ExtraOutlaws) if (o.group == "Camp") Assert.AreEqual(Awareness.Pursuing, o.State);
            foreach (var o in dir.Outlaws) Assert.AreEqual(Awareness.Idle, o.State);
            Assert.IsFalse(MissionNpc.Lethal); Assert.AreEqual(MissionDirector.MaxHealth, dir.JackHealth, "they grab, they do not shoot");
        }

        [UnityTest]
        public IEnumerator CrouchingNearTheCampFireLetsJackOverhearAClueWhileTheySit()
        {
            yield return Load();
            var map = Object.FindFirstObjectByType<MissionMap>();
            Duck(true);
            dir.TeleportPlayer(WorldLayout.Camp + new Vector3(-9f, 0f, -6f), 45f);
            yield return Wait(1.2f);
            Assert.IsTrue(dir.PlayerCrouched);
            float r0 = map.SearchRadius; int sitting = 0;
            foreach (var o in dir.ExtraOutlaws)
                if (o.group == "Camp")
                {
                    Assert.AreEqual(Awareness.Idle, o.State, "a man lying low is not noticed at ten metres");
                    if (o.sits && o.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Sit")) sitting++;
                }
            Assert.AreEqual(2, sitting, "two of them sit by the fire (sitting clip)");
            float end = Time.realtimeSinceStartup + 22f;
            while (!MissionState.Has("clue_camp") && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(MissionState.Has("clue_camp"), "he heard them out");
            Assert.AreEqual(1, MissionState.ClueCount);
            StringAssert.Contains("1/3", dir.Hud.ObjectiveText);
            StringAssert.Contains("Clue 1/3", dir.Hud.BarkText);
            yield return null; yield return null;
            Assert.Less(map.SearchRadius, r0, "the search area tightened");
            Assert.Less(Vector3.Distance(MissionState.Checkpoint, jack.position), 1f, "and the game saved here");
            Duck(false);
        }

        [UnityTest]
        public IEnumerator StandingUpWhileListeningLosesTheThread()
        {
            yield return Load();
            Duck(true);
            dir.TeleportPlayer(WorldLayout.Camp + new Vector3(-9f, 0f, -6f), 45f);
            float end = Time.realtimeSinceStartup + 6f;
            while (!dir.Eavesdropping && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(dir.Eavesdropping);
            Duck(false);
            yield return Wait(1.0f);
            Assert.IsFalse(dir.Eavesdropping);
            Assert.IsFalse(MissionState.Has("clue_camp"));
        }

        [UnityTest]
        public IEnumerator OldJosiahGivesAClueAndCitizensRunIndoorsWhenShotsAreFiredAndWillNotTalkAfter()
        {
            yield return Load();
            var josiah = Citizen("josiah"); Assert.IsNotNull(josiah);
            dir.TeleportPlayer(josiah.transform.position + new Vector3(0f, 0f, -1.8f), 0f);
            yield return Wait(0.4f);
            Assert.IsTrue(dir.Hud.PromptVisible); Assert.AreEqual("TALK", dir.Hud.PromptText);
            dir.Hud.TapPrompt();
            Assert.AreEqual("Old Josiah", dir.Hud.CurrentSpeaker); Assert.AreEqual(3, dir.Hud.ChoiceCount);
            dir.Hud.Choose(0);
            StringAssert.Contains("windmill", dir.Hud.CurrentBody);
            Assert.IsFalse(MissionState.Has("clue_josiah"), "the clue counts once he has finished speaking");
            dir.Hud.Continue();
            Assert.IsTrue(MissionState.Has("clue_josiah"));
            StringAssert.Contains("Clue 1/3", dir.Hud.BarkText);
            Assert.IsFalse(MissionNpc.AreaAlert, "talking to people starts nothing");

            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            MissionNpc.SetLethal(jack.position);
            yield return Wait(0.3f);
            Assert.IsTrue(josiah.Scared);
            var amos = Citizen("amos"); Assert.IsTrue(amos.Scared, "the whole street heard it");
            Assert.IsFalse(Citizen("tobias").Scared, "the man in the forest did not");
            float end = Time.realtimeSinceStartup + 8f;
            while (!josiah.Indoors && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(josiah.Indoors, "he got through the church door");
            Assert.IsFalse(josiah.GetComponentInChildren<SkinnedMeshRenderer>(true).enabled);
            dir.TalkTo(amos);
            Assert.AreEqual(amos.scaredLine, dir.Hud.CurrentBody, "frightened people do not answer questions");
        }

        [UnityTest]
        public IEnumerator TheGravesAreACluePlacesAreRememberedAndTheHouseGetsItsMoment()
        {
            yield return Load();
            dir.TeleportPlayer(WorldLayout.Crossroads + new Vector3(0f, 0f, -3f), 0f);
            yield return Wait(0.4f);
            Assert.IsTrue(MissionState.Has("place_crossroads"));
            StringAssert.Contains("crossroads", dir.Hud.BarkText.ToLower());
            Assert.Less(Vector3.Distance(MissionState.Checkpoint, jack.position), 1f, "dying later brings Jack back here, not to the street");

            MissionInteractable graves = null;
            foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (x.id == "graves") graves = x;
            Assert.IsNotNull(graves);
            dir.TeleportPlayer(graves.transform.position + new Vector3(0.5f, 0f, -0.5f), 0f);
            yield return Wait(0.4f);
            Assert.AreEqual("READ THE CROSSES", dir.Hud.PromptText);
            dir.Hud.TapPrompt();
            Assert.AreEqual("Jack remembers", dir.Hud.CurrentSpeaker);
            StringAssert.Contains("HENRY MILLER 1872", dir.Hud.CurrentBody);
            dir.Hud.Continue();
            Assert.IsTrue(MissionState.Has("clue_graves"));
            yield return Wait(0.3f);
            Assert.IsFalse(dir.Hud.PromptVisible && dir.Hud.PromptText == "READ THE CROSSES", "read once");

            Assert.IsFalse(MissionState.Has("saw_house_m01"));
            int whistles = Ambience.WhistleCount;
            dir.TeleportPlayer(WorldLayout.HouseDoor + new Vector3(8f, 0f, 0f), -90f);
            yield return Wait(0.4f);
            Assert.IsTrue(MissionState.Has("saw_house_m01"));
            Assert.AreEqual(whistles + 1, Ambience.WhistleCount, "the two-note whistle, far off");
            yield return null; yield return null;
            var map = Object.FindFirstObjectByType<MissionMap>();
            Assert.AreEqual(3, map.PlacesMarked, "crossroads, graves and now the house are on Jack's map");
            StringAssert.Contains("porch", dir.Hud.BarkText);
            StringAssert.Contains("door", dir.Hud.ObjectiveText.ToLower());
            Assert.IsFalse(dir.Hud.DialogueOpen, "no cutscene: Jack can keep walking");
            Assert.AreEqual(MissionStage.FindHouse, MissionState.Stage);
        }

        [UnityTest]
        public IEnumerator RoadRiderWalksHisPatrolAndFarPeopleAreNotDrawn()
        {
            yield return Load();
            MissionNpc rider = null; MissionNpc campMan = null;
            foreach (var o in dir.ExtraOutlaws) { if (o.name == "Outlaw_RoadNorth") rider = o; if (o.group == "Camp") campMan = o; }
            Assert.IsNotNull(rider); Assert.IsNotNull(campMan);
            yield return Wait(0.6f);
            Assert.IsFalse(campMan.GetComponentInChildren<SkinnedMeshRenderer>(true).enabled, "the camp is far from the street: not drawn");
            Assert.IsFalse(campMan.GetComponentInChildren<Animator>(true).enabled, "and not animated");
            Vector3 start = rider.transform.position;
            Duck(true);
            dir.TeleportPlayer(new Vector3(28f, 0f, 60f), -90f);       // off the road, low: watching him go by
            yield return Wait(4f);
            Assert.AreEqual(Awareness.Idle, rider.State);
            Assert.Greater(Vector3.Distance(rider.transform.position, start), 3f, "he walks his round");
            Assert.IsTrue(rider.GetComponentInChildren<SkinnedMeshRenderer>(true).enabled, "near Jack he is drawn");
            Assert.Greater(rider.GetComponent<LocomotionAnimator>().Speed, 0.8f, "with the walk clip, not sliding");
            Duck(false);
        }

        [UnityTest]
        public IEnumerator HouseMemoriesAreExtraAndDoNotReplaceTheThreeFinds()
        {
            yield return Load();
            dir.EnterHouse(); yield return null; dir.Hud.Continue(); yield return null;
            int memories = 0;
            foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None))
            {
                if (!x.memory || x.transform.position.x < 150f) continue;
                dir.TeleportPlayer(x.transform.position, 0f); yield return Wait(0.25f);
                Assert.IsTrue(dir.Hud.PromptVisible, x.id); dir.Hud.TapPrompt(); yield return null;
                Assert.AreEqual("Jack remembers", dir.Hud.CurrentSpeaker); dir.Hud.Continue(); yield return null; memories++;
            }
            Assert.AreEqual(3, memories, "toy horse, bullet holes, mother's chair");
            Assert.AreEqual(0, dir.FoundCount); Assert.AreEqual(MissionStage.FindHouse, MissionState.Stage, "memories are not the evidence");
        }

        [UnityTest]
        public IEnumerator OnlyAShotThatReallyLandsHurtsAndAHeadShotKillsAtOnce()
        {
            yield return LoadFight();
            var a = dir.Outlaws[0]; var b = dir.Outlaws[1];
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            AimAt(a, 8f); yield return Wait(0.5f);
            // a metre beside him: the old aim assist would have given this to Jack
            yield return Crosshair(() => Chest(a) + new Vector3(1.0f, 0f, 0f));
            Assert.IsTrue(gun.TryFire());
            Assert.IsNull(gun.LastTarget, "a near miss is a miss");
            Assert.AreEqual(3f, a.Health, "no damage");
            Assert.IsTrue(MissionNpc.Lethal, "but everybody heard it");
            // just over his hat
            SetField(a, "shootInterval", 99f); SetField(a, "pursueSpeed", 0f);
            yield return Crosshair(() => a.HeadPoint + Vector3.up * 0.45f);
            Assert.IsTrue(gun.TryFire()); Assert.IsNull(gun.LastTarget); Assert.AreEqual(3f, a.Health);
            // on the body: one of three
            yield return Crosshair(() => Chest(a));
            if (a.Exposed) { Assert.IsTrue(gun.TryFire()); Assert.AreSame(a, gun.LastTarget); Assert.IsFalse(gun.LastHeadshot); Assert.AreEqual(2f, a.Health); Assert.IsFalse(a.IsDead); }

            // the head: dead with one bullet, from full health
            yield return Load(); gun = jack.GetComponent<JackGun>(); SetField(gun, "cooldown", 0f);
            b = dir.Outlaws[1]; foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            AimAt(b, 9f); yield return Wait(0.5f);
            Assert.AreEqual(3f, b.Health);
            yield return Crosshair(() => b.HeadPoint);
            Assert.IsTrue(gun.TryFire());
            Assert.AreSame(b, gun.LastTarget); Assert.IsTrue(gun.LastHeadshot);
            Assert.IsTrue(b.IsDead, "a head shot kills at once");
            StringAssert.Contains("Head shot", dir.Hud.BarkText);
        }

        [UnityTest]
        public IEnumerator AnAlarmNobodyActsOnDiesDownAndTheValleyWorksAgain()
        {
            // a lone rider dropped with one bullet, far from everybody else: nobody is left to be alarmed
            yield return LoadFight();
            MissionNpc rider = null; foreach (var o in dir.ExtraOutlaws) if (o.name == "Outlaw_RoadEast") rider = o;
            SetField(rider, "pursueSpeed", 0f); rider.route = new Vector3[0];
            dir.TeleportPlayer(new Vector3(90f, 0f, 20f), 0f);
            rider.GetComponent<CharacterController>().enabled = false; rider.transform.position = new Vector3(90f, 0f, 30f); rider.GetComponent<CharacterController>().enabled = true;
            yield return Wait(0.5f);
            yield return Crosshair(() => rider.HeadPoint);
            Assert.IsTrue(gun.TryFire()); Assert.IsTrue(rider.IsDead, "one bullet");
            Assert.IsTrue(MissionNpc.Lethal);
            foreach (var o in dir.Outlaws) Assert.AreEqual(Awareness.Idle, o.State, "the town never heard it");
            float end = Time.realtimeSinceStartup + 12f;
            while (MissionNpc.Lethal && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(MissionNpc.Lethal, "with nobody fighting the alarm dies down"); Assert.IsFalse(MissionNpc.AreaAlert);
            // the valley works again: landmarks save, and a threat in town is only a scuffle, not a gunfight
            dir.TeleportPlayer(WorldLayout.Crossroads + new Vector3(0f, 0f, -3f), 0f); yield return Wait(0.4f);
            Assert.IsTrue(MissionState.Has("place_crossroads"));
            Assert.Less(Vector3.Distance(MissionState.Checkpoint, jack.position), 1f);
            dir.Outlaws[0].RaiseAlert(); yield return Wait(0.3f);
            Assert.AreEqual(Awareness.Pursuing, dir.Outlaws[0].State); Assert.IsFalse(MissionNpc.Lethal);
        }

        [UnityTest]
        public IEnumerator BulletsDoNotPassThroughBuildingsJackIsSafeBehindAWall()
        {
            yield return LoadFight();
            var shoot = typeof(MissionNpc).GetMethod("Shoot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(shoot);
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 1f;       // they cannot miss, if the bullet can get there
            dir.TeleportPlayer(new Vector3(24f, 0f, -8f), 0f);              // behind the bank: every town outlaw has a building between him and Jack
            yield return Wait(0.3f);
            foreach (var o in dir.Outlaws)
            {
                shoot.Invoke(o, new object[] { dir });
                Assert.IsTrue(o.LastShotBlocked, o.name + ": the bullet stops in the wall");
            }
            Assert.AreEqual(MissionDirector.MaxHealth, dir.JackHealth, "not one of them can hit a man behind a building");
            var a = dir.Outlaws[0];
            dir.TeleportPlayer(a.transform.position + new Vector3(0f, 0f, -6f), 0f);   // out in the open street
            yield return Wait(0.3f);
            shoot.Invoke(a, new object[] { dir });
            Assert.IsFalse(a.LastShotBlocked);
            Assert.Less(dir.JackHealth, MissionDirector.MaxHealth, "in the open the same shot lands");
        }

        [UnityTest]
        public IEnumerator ZoomingInRaisesTheRevolverAndAShotShowsAMuzzleFlash()
        {
            yield return LoadFight();
            var body = jack.GetComponent<LocomotionAnimator>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            yield return Wait(0.4f);
            Assert.Less(body.AimWeight, 0.05f); Assert.IsFalse(body.GunInHand, "holstered while he just walks about");
            tpc.Zoom = 1f; tpc.SetHeading(70f, 4f);
            yield return Wait(0.8f);
            Assert.Greater(body.AimWeight, 0.95f, "zoomed in, the gun arm is up and stays up");
            Assert.IsTrue(body.GunInHand);
            Assert.Less(Vector3.Angle(jack.forward, Quaternion.Euler(0f, 70f, 0f) * Vector3.forward), 12f, "and he turns to where the crosshair looks");
            yield return Wait(2.0f);
            Assert.Greater(body.AimWeight, 0.95f, "still aiming");
            int f = gun.Flashes;
            Assert.IsTrue(gun.TryFire());
            Assert.AreEqual(f + 1, gun.Flashes);
            Assert.IsNotNull(GameObject.Find("MuzzleFlash"), "a flash at the muzzle");
            Assert.Less(Vector3.Angle(body.Gun.forward, Camera.main.transform.forward), 20f, "the revolver points along the shot");
            tpc.Zoom = 0f;
            yield return Wait(2.6f);
            Assert.Less(body.AimWeight, 0.05f, "zoom out and the shot is over: the gun goes back to the holster");
            Assert.IsFalse(body.GunInHand);
        }

        // ------------------------------------------------------------------ horses
        [UnityTest]
        public IEnumerator JackCanRideAHorseFasterThanAnyOutlawRunsAndGetDownAgain()
        {
            yield return Load();
            Assert.GreaterOrEqual(Horse.All.Count, 3, "two in town, one at the camp (and one at the farm)");
            Horse bess = null; foreach (var h in Horse.All) if (h.horseName == "Bess") bess = h;
            Assert.IsNotNull(bess);
            var ha = bess.GetComponentInChildren<Animator>(); Assert.IsNotNull(ha.runtimeAnimatorController);
            float tall = bess.GetComponentInChildren<SkinnedMeshRenderer>().bounds.size.y; Assert.That(tall, Is.InRange(1.7f, 2.6f), "a horse-sized horse");
            Assert.IsFalse(dir.IsMounted);
            // lead her out onto the open road north of town, so the gallop has room
            var hcc = bess.GetComponent<CharacterController>(); hcc.enabled = false; bess.transform.SetPositionAndRotation(new Vector3(10f, 0.02f, 37f), Quaternion.identity); hcc.enabled = true;
            foreach (var o in dir.ExtraOutlaws) if (o.group == "Road") o.gameObject.SetActive(false);     // the road riders would stand in the way of the gallop
            dir.TeleportPlayer(bess.transform.position + new Vector3(-1.6f, 0f, 0f), 90f);
            yield return Wait(0.4f);
            Assert.IsTrue(dir.Hud.PromptVisible); Assert.AreEqual("RIDE", dir.Hud.PromptText);
            dir.Hud.TapPrompt(); yield return Wait(0.6f);
            Assert.IsTrue(dir.IsMounted); Assert.AreSame(bess, dir.CurrentHorse);
            Assert.IsTrue(jack.IsChildOf(bess.transform), "Jack is carried by the horse");
            Assert.Greater(jack.position.y, 0.6f, "up in the saddle");
            Assert.IsTrue(jack.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Sit"), "sitting, not standing on its back");
            Assert.IsFalse(jack.GetComponent<PlayerMover>().enabled);
            // ride north up the street at a gallop
            var controls = Object.FindFirstObjectByType<ExplorationControls>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            tpc.SetHeading(0f, 12f); yield return null; yield return null;
            Vector3 a = bess.transform.position;
            controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(true);
            yield return Wait(3.5f);
            float outlawRun = 4f;
            Assert.Greater(bess.Speed, outlawRun * 2f, "a gallop is more than twice as fast as an outlaw on foot");
            Assert.Greater(Vector3.Distance(bess.transform.position, a), 15f, "and it covers ground");
            var coat = bess.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials[0].color; Assert.Greater(coat.r, 0.3f, "a bay coat, not a black silhouette");
            Assert.Less(Vector3.Distance(jack.position, bess.Seat.position), 0.05f, "Jack stays in the saddle");
            Assert.Greater(bess.HoofBeats, 3, "hooves are heard");
            Assert.Greater(tpc.CurrentDistance, 3.2f, "the camera is not squeezed against the horse");
            Assert.IsFalse(dir.Hud.PromptVisible && dir.Hud.PromptText == "DISMOUNT", "no getting off at a gallop");
            controls.OverrideMove = Vector2.zero; controls.SetSprint(false);
            yield return Wait(2.5f);
            Assert.Less(bess.Speed, 0.2f, "she stops when the stick is let go");
            Assert.AreEqual("DISMOUNT", dir.Hud.PromptText);
            dir.Hud.TapPrompt(); yield return Wait(0.5f);
            Assert.IsFalse(dir.IsMounted); Assert.IsFalse(jack.IsChildOf(bess.transform));
            Assert.Less(jack.position.y, 0.3f, "feet on the ground"); Assert.Less(Vector3.Distance(jack.position, bess.transform.position), 2.5f, "beside the horse");
            Assert.IsTrue(jack.GetComponent<PlayerMover>().enabled);
            Vector3 b = jack.position; controls.OverrideMove = new Vector2(1f, 0f); yield return Wait(1.0f); controls.OverrideMove = Vector2.zero;
            Assert.Greater(Vector3.Distance(jack.position, b), 1.5f, "and he walks again");
        }

        [UnityTest]
        public IEnumerator BeingSentToACheckpointTakesJackOffTheHorse()
        {
            yield return Load();
            Horse bess = null; foreach (var h in Horse.All) if (h.horseName == "Bess") bess = h;
            dir.TeleportPlayer(bess.transform.position + new Vector3(-1.6f, 0f, 0f), 90f); yield return Wait(0.3f);
            dir.MountHorse(bess); yield return Wait(0.3f);
            Assert.IsTrue(dir.IsMounted);
            dir.DamageJack(500f);
            float end = Time.realtimeSinceStartup + 2f; while (!dir.Hud.DialogueOpen && Time.realtimeSinceStartup < end) yield return null;
            dir.Hud.Continue(); yield return Wait(0.4f);
            Assert.IsFalse(dir.IsMounted); Assert.IsNull(jack.parent);
            Assert.Less(Vector3.Distance(jack.position, MissionState.Checkpoint), 0.8f);
            Assert.IsTrue(jack.GetComponent<PlayerMover>().enabled); Assert.IsFalse(bess.Mounted);
        }

        [UnityTest]
        public IEnumerator ShootingBehindWhileRunningTurnsTheBodyInsteadOfTwistingTheArm()
        {
            // owner (2026-12-15): "when I shoot backwards the hand goes all wrong"
            yield return LoadFight();
            var controls = Object.FindFirstObjectByType<ExplorationControls>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            var body = jack.GetComponent<LocomotionAnimator>(); var anim = jack.GetComponentInChildren<Animator>();
            dir.TeleportPlayer(new Vector3(0f, 0.02f, -24f), 0f);
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            tpc.SetHeading(0f, 10f); yield return null; yield return null;
            controls.OverrideMove = new Vector2(0f, 1f);                   // running north
            yield return Wait(0.8f);
            tpc.SetHeading(180f, 6f); yield return null; yield return null;     // look back over his shoulder
            Assert.IsTrue(gun.TryFire());
            float worstArm = 0f, end = Time.realtimeSinceStartup + 0.9f, firedAt = Time.realtimeSinceStartup; Vector3 start = jack.position;
            Transform shoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm), hand = anim.GetBoneTransform(HumanBodyBones.RightHand), chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                if (body.AimWeight < 0.5f || Time.realtimeSinceStartup - firedAt < 0.3f) continue;      // (the first 0.14 s the revolver is still travelling from the holster to the hand)
                Vector3 arm = Vector3.ProjectOnPlane(hand.position - shoulder.position, Vector3.up);
                worstArm = Mathf.Max(worstArm, Vector3.Angle(body.Gun.forward, jack.forward));      // 2026-12-17: the barrel, not shoulder-to-hand: in a two-handed hold the hands sit by the face, so the shoulder-to-hand line is not the aim line
            }
            Assert.Less(worstArm, 80f, "the gun arm stays in front of his chest");
            Assert.Less(Vector3.Angle(jack.forward, Vector3.back), 25f, "his body has turned to the shot");
            Assert.Greater(jack.position.z - start.z, 2f, "and he is still running north (backing away from what he shoots at)");
            controls.OverrideMove = Vector2.zero;
            yield return Wait(2.2f);
            controls.OverrideMove = new Vector2(0f, 1f); yield return Wait(0.8f);
            Assert.Less(Vector3.Angle(jack.forward, Quaternion.Euler(0f, 180f, 0f) * Vector3.forward), 30f, "gun down, new push: he runs where the camera looks and faces it");
            controls.OverrideMove = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator TheValleyIsDressedGrassTelegraphLineOutcropsCrowsAndTumbleweed()
        {
            yield return Load();
            var grass = GameObject.Find("Grass"); Assert.IsNotNull(grass);
            Assert.Greater(grass.transform.childCount, 40, "grass in chunks across the valley");
            // static batching may point every chunk at one combined mesh, so each mesh is counted once
            long tris = 0; var seen = new System.Collections.Generic.HashSet<Mesh>(); foreach (var mf in grass.GetComponentsInChildren<MeshFilter>()) if (seen.Add(mf.sharedMesh)) tris += Tris(mf.sharedMesh);
            Assert.Greater(tris, 4000); Assert.Less(tris, 60000, "and still cheap");
            foreach (var lg in grass.GetComponentsInChildren<LODGroup>()) { Assert.IsNotNull(lg); break; }
            Assert.IsNotNull(GameObject.Find("TelegraphLine")); Assert.Greater(GameObject.Find("TelegraphLine").transform.childCount, 20, "poles and wire out to the farm");
            Assert.IsNotNull(GameObject.Find("Outcrops"));
            var crows = Object.FindObjectsByType<CirclingBirds>(FindObjectsSortMode.None); Assert.GreaterOrEqual(crows.Length, 3);
            var weeds = Object.FindObjectsByType<Tumbleweed>(FindObjectsSortMode.None); Assert.GreaterOrEqual(weeds.Length, 5);
            Vector3 w0 = weeds[0].transform.position; Vector3 c0 = crows[0].transform.GetChild(0).position;
            dir.TeleportPlayer(crows[0].transform.position - Vector3.up * crows[0].transform.position.y + new Vector3(6f, 0f, -6f), 0f);
            yield return Wait(1.5f);
            Assert.Greater(Vector3.Distance(weeds[0].transform.position, w0), 0.8f, "tumbleweed rolls on the wind");
            Assert.Greater(Vector3.Distance(crows[0].transform.GetChild(0).position, c0), 1.5f, "crows circle");
            Assert.GreaterOrEqual(Horse.All.Count, 4, "and a horse was left at the farm");
        }

        [UnityTest]
        public IEnumerator JackCanWalkUpLookoutHillAndReadTheValleyFromTheTop()
        {
            // owner (2026-12-15): "can't we climb the hills?"
            yield return Load();
            var controls = Object.FindFirstObjectByType<ExplorationControls>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            var hill = WorldLayout.Hills[0];
            Assert.AreEqual(hill.height, WorldLayout.HillHeight(hill.centre), 0.01f); Assert.AreEqual(0f, WorldLayout.HillHeight(hill.centre + new Vector3(hill.radius + 1f, 0f, 0f)));
            Assert.IsTrue(Physics.Raycast(hill.centre + Vector3.up * 30f, Vector3.down, out var top, 40f)); Assert.AreEqual(hill.height, top.point.y, 0.3f, "the hill is really there, as tall as the map says");
            dir.TeleportPlayer(hill.centre + new Vector3(hill.radius + 2f, 0.05f, 0f), -90f);
            tpc.SetHeading(-90f, 10f); yield return null; yield return null;
            controls.OverrideMove = new Vector2(0f, 1f);
            float end = Time.realtimeSinceStartup + 9f;
            while (jack.position.y < hill.height - 0.6f && Time.realtimeSinceStartup < end) yield return null;
            controls.OverrideMove = Vector2.zero;
            Assert.Greater(jack.position.y, hill.height - 0.6f, "he walks to the top");
            Assert.IsTrue(jack.GetComponent<PlayerMover>().IsGrounded || jack.GetComponent<CharacterController>().isGrounded, "on his feet, not sliding or floating");
            dir.TeleportPlayer(WorldLayout.Lookout + new Vector3(0.3f, 0.1f, 0f), 0f); yield return Wait(0.5f);
            Assert.AreEqual("LOOK OVER THE VALLEY", dir.Hud.PromptText); dir.Hud.TapPrompt();
            StringAssert.Contains("windmill", dir.Hud.CurrentBody); dir.Hud.Continue();
            Assert.IsTrue(MissionState.Has("saw_lookout"));
            // the house is still hidden, even from up here
            var hc = Environment_HouseCollider(); Vector3 house = hc.bounds.center; house.y = 4f;
            Assert.IsTrue(Physics.Linecast(WorldLayout.Lookout + Vector3.up * 1.7f, house, out var hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider != hc, "the ridge still hides the house from the hilltop");
        }

        [UnityTest]
        public IEnumerator JackDoesNotGetStuckInTheRocksAroundTheClearing()
        {
            // owner, phone (2026-12-15): "I keep getting stuck between the rocks"
            yield return Load();
            var controls = Object.FindFirstObjectByType<ExplorationControls>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>(); var mv = jack.GetComponent<PlayerMover>();
            Vector3 c = WorldLayout.House;
            // from inside the clearing and from outside it: run hard into the ridge at several places, then turn round. He must always get away, and never end up on top of a rock.
            foreach (var (startOff, yaw) in new[] { (new Vector3(9f, 0f, -9f), 135f), (new Vector3(-9f, 0f, -9f), 215f), (new Vector3(0f, 0f, 11f), 0f), (new Vector3(-30f, 0f, 0f), 90f), (new Vector3(0f, 0f, -31f), 0f), (new Vector3(24f, 0f, -22f), -45f) })
            {
                dir.TeleportPlayer(c + startOff + Vector3.up * 0.05f, yaw);
                tpc.SetHeading(yaw, 12f); yield return null; yield return null;
                controls.OverrideMove = new Vector2(0f, 1f); controls.SetSprint(true);
                yield return Wait(2.2f);
                controls.OverrideMove = new Vector2(0.7f, 0.7f); yield return Wait(0.8f);      // grind along it
                Assert.Less(jack.position.y, 0.8f, "he did not climb onto a rock (from " + startOff + ")");
                Vector3 stuckAt = jack.position;
                controls.OverrideMove = Vector2.zero; yield return null; yield return null;
                tpc.SetHeading(yaw + 180f, 12f); yield return null; yield return null;
                controls.OverrideMove = new Vector2(0f, 1f);
                yield return Wait(1.6f);
                controls.OverrideMove = Vector2.zero; controls.SetSprint(false);
                Assert.Greater(Vector3.Distance(jack.position, stuckAt), 4f, "turning round, he runs clear of the rocks (from " + startOff + ")");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AShotHasWeightRecoilDustHitMarkStaggerAndTheHeadShotHangsInTheAir()
        {
            // owner (2026-12-15): "the moment of firing has to feel great"
            yield return LoadFight();
            var body = jack.GetComponent<LocomotionAnimator>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>(); var cross = Object.FindFirstObjectByType<CrosshairFeedback>();
            Assert.IsNotNull(cross, "crosshair feedback on the HUD");
            foreach (var t in new System.Collections.Generic.List<Townsfolk>(Townsfolk.All)) t.gameObject.SetActive(false);   // nobody walks through the line of fire (a citizen in the way stops the bullet)
            var a = dir.Outlaws[0]; foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            SetField(a, "pursueSpeed", 0f); SetField(a, "shootInterval", 99f);
            AimAt(a, 8f); yield return Wait(0.5f);
            // a miss into the ground: recoil, a kick of the view, dust where it lands, no hit mark
            yield return Crosshair(() => a.transform.position + new Vector3(2.5f, 0.02f, 0f));
            Assert.IsFalse(cross.OnTarget);
            int imp = gun.ImpactsShown; Assert.IsTrue(gun.TryFire());
            Assert.AreEqual(1f, body.Recoil, 0.01f, "the arm is thrown by the shot");
            Assert.AreEqual(imp + 1, gun.ImpactsShown, "dust where the bullet struck the ground");
            Assert.AreEqual(0, cross.HitMarks);
            float kick = 0f, end = Time.realtimeSinceStartup + 0.6f; bool drawn = false;
            while (Time.realtimeSinceStartup < end) { yield return null; kick = Mathf.Max(kick, tpc.KickNow); if (body.GunInHand) drawn = true; }
            Assert.Greater(kick, 0.8f, "the view kicks"); Assert.Less(tpc.KickNow, 0.05f, "and comes back");
            Assert.IsTrue(drawn, "the revolver came out of the holster into his hand"); Assert.Less(body.Recoil, 0.05f);
            // on the body: the crosshair is red before the shot, the hit mark shows, he is thrown back and lives
            yield return Crosshair(() => Chest(a)); yield return null; yield return null; yield return null; yield return null;
            Assert.IsTrue(cross.OnTarget, "red crosshair on a man");
            Vector3 before = a.transform.position;
            Assert.IsTrue(gun.TryFire()); Assert.AreSame(a, gun.LastTarget);
            Assert.AreEqual(1, cross.HitMarks); yield return null; Assert.IsTrue(cross.HitMarkVisible);
            Assert.Greater(a.Stagger, 0.5f, "he feels it");
            yield return Wait(0.6f);
            Assert.Greater(Vector3.Distance(a.transform.position, before), 0.1f, "and is knocked back a step"); Assert.Less(a.Stagger, 0.05f);
            Assert.IsFalse(gun.SlowMotion); Assert.AreEqual(1f, Time.timeScale);
            // the head: time hangs for a moment, then runs again
            yield return Crosshair(() => a.HeadPoint);
            Assert.IsTrue(gun.TryFire()); Assert.IsTrue(gun.LastHeadshot); Assert.IsTrue(a.IsDead);
            Assert.IsTrue(gun.SlowMotion); Assert.Less(Time.timeScale, 0.5f, "slow motion on the killing head shot");
            Assert.AreEqual(2, cross.HitMarks);
            Assert.GreaterOrEqual(Haptics.Pulses, 4, "the phone buzzes: a shot, then a hit, a shot, a head shot"); Assert.AreEqual(70, Haptics.LastMs, "the longest buzz is for the head shot");
            yield return Wait(0.8f);
            Assert.IsFalse(gun.SlowMotion); Assert.AreEqual(1f, Time.timeScale, "and back to full speed");
        }

        // ------------------------------------------------------------------ stage A (owner, 2026-12-15): six shots, riders, Jack's face
        [UnityTest]
        public IEnumerator TheRevolverHoldsSixThenJackMustReload()
        {
            yield return LoadFight();
            var body = jack.GetComponent<LocomotionAnimator>(); var controls = Object.FindFirstObjectByType<ExplorationControls>();
            foreach (var o in dir.AllOutlaws) { o.AccuracyOverride = 0f; SetField(o, "pursueSpeed", 0f); }
            dir.TeleportPlayer(new Vector3(60f, 0.02f, 20f), 90f); yield return Wait(0.3f);     // out on the plain, firing at nothing
            Assert.AreEqual(6, gun.Ammo); Assert.AreEqual(6, gun.Capacity);
            for (int i = 0; i < 6; i++) { Assert.IsTrue(gun.TryFire(), "shot " + (i + 1)); Assert.AreEqual(5 - i, gun.Ammo); yield return null; }
            Assert.IsFalse(gun.TryFire(), "the seventh pull is a click"); Assert.AreEqual(6, gun.ShotsFired);
            float end = Time.realtimeSinceStartup + 1.5f; while (!gun.Reloading && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(gun.Reloading, "an empty gun is reloaded without being asked"); Assert.IsTrue(body.Reloading, "and it is seen: his hands work the cylinder");
            Assert.IsFalse(gun.TryFire(), "no shot while loading");
            var label = GameObject.Find("AmmoLabel").GetComponent<TMPro.TMP_Text>(); yield return null; Assert.AreEqual("RELOADING", label.text);
            end = Time.realtimeSinceStartup + 4f; while (gun.Reloading && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(gun.Reloading); Assert.AreEqual(6, gun.Ammo); yield return null; Assert.AreEqual("6 / 6", label.text);
            Assert.IsTrue(gun.TryFire()); Assert.AreEqual(5, gun.Ammo);
            controls.QueueReload(); yield return null; yield return null;          // topping up by hand
            Assert.IsTrue(gun.Reloading);
        }

        [UnityTest]
        public IEnumerator AnOutlawMountsHisHorseToChaseAndHisHorseIsFreeWhenHeFalls()
        {
            yield return LoadFight();
            MissionNpc rider = null; foreach (var o in dir.ExtraOutlaws) if (o.name == "Outlaw_RoadNorth") rider = o;
            Assert.IsNotNull(rider.horse, "the road rider has a horse tied at the crossroads");
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            foreach (var o in dir.ExtraOutlaws) if (o != rider) o.gameObject.SetActive(false);
            rider.route = new Vector3[0];
            var hcc = rider.GetComponent<CharacterController>(); hcc.enabled = false; rider.transform.position = rider.horse.transform.position + new Vector3(-5f, 0f, 0f); hcc.enabled = true;
            dir.TeleportPlayer(rider.transform.position + new Vector3(-34f, 0f, -6f), 90f);     // well beyond pistol range, out on the plain
            yield return Wait(0.3f);
            MissionNpc.SetLethal(rider.transform.position);
            float end = Time.realtimeSinceStartup + 8f; while (!rider.Riding && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(rider.Riding, "he runs to his horse and swings up"); Assert.IsTrue(rider.horse.Mounted); Assert.IsTrue(rider.horse.NpcRider);
            Assert.IsTrue(rider.transform.IsChildOf(rider.horse.transform));
            float d0 = rider.FlatDistance, fastest = 0f; end = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end && rider.FlatDistance > 12f) { fastest = Mathf.Max(fastest, rider.horse.Speed); yield return null; }
            Assert.Greater(fastest, 6f, "at a gallop"); Assert.Less(rider.FlatDistance, d0 - 12f, "closing on Jack");
            end = Time.realtimeSinceStartup + 8f; while (rider.ShotsFired == 0 && Time.realtimeSinceStartup < end) yield return null;
            Assert.Greater(rider.ShotsFired, 0, "and he shoots from the saddle");
            var his = rider.horse;
            rider.TakeHit(99f);
            Assert.IsTrue(rider.IsDead); Assert.IsFalse(rider.Riding); Assert.IsFalse(his.Mounted, "the horse is free"); Assert.IsNull(rider.transform.parent);
            yield return Wait(1.0f);
            dir.TeleportPlayer(his.transform.position + his.transform.right * -1.6f, 0f); yield return Wait(9.5f);    // the alarm dies down
            dir.MountHorse(his); yield return Wait(0.3f);
            Assert.IsTrue(dir.IsMounted, "and Jack can take it"); Assert.AreSame(his, dir.CurrentHorse);
        }

        [UnityTest]
        public IEnumerator JacksFaceIsShownCloseUpAtTheMomentsThatMatterAndHeGetsHisBreathBack()
        {
            yield return Load();
            var fc = FaceCam.Instance; Assert.IsNotNull(fc);
            yield return Wait(0.6f);
            Assert.IsFalse(fc.Showing, "not on screen while nothing is happening"); Assert.IsFalse(fc.GetComponent<Camera>().enabled, "and not rendered");
            var josiah = Citizen("josiah"); dir.TeleportPlayer(josiah.transform.position + new Vector3(0f, 0f, -1.8f), 0f); yield return Wait(0.4f);
            dir.Hud.TapPrompt(); yield return Wait(0.5f);
            Assert.IsTrue(fc.Showing, "his face is shown while he talks"); Assert.IsTrue(fc.GetComponent<Camera>().enabled);
            var head = jack.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
            Assert.Less(Vector3.Distance(fc.transform.position, head.position), 1.1f, "close on the face");
            Assert.Less(Vector3.Angle(fc.transform.forward, head.position + Vector3.up * 0.07f - fc.transform.position), 3f, "looking at it");
            Assert.Greater(Vector3.Dot(fc.transform.position - head.position, jack.forward), 0.5f, "from the front");
            Assert.IsNotNull(GameObject.Find("FacePortrait"));
            dir.Hud.Choose(2); dir.Hud.Continue(); yield return Wait(0.8f);
            Assert.IsFalse(fc.Showing, "and goes away again");
            int shown = fc.TimesShown;
            dir.DamageJack(30f); yield return Wait(0.4f);
            Assert.IsTrue(fc.Showing, "when he is hit"); Assert.AreEqual(shown + 1, fc.TimesShown);
            Assert.AreEqual(70f, dir.JackHealth, 0.5f);
            yield return Wait(7.5f);
            Assert.Greater(dir.JackHealth, 73f, "left alone for a while, he recovers");
            Assert.IsFalse(fc.Showing);
        }

        // ------------------------------------------------------------------ stage B (owner, 2026-12-15): notoriety, jobs, keepsakes, Silas, Jack's own voice
        private IEnumerator TalkAndPick(Townsfolk who, int option)
        {
            dir.TeleportPlayer(who.transform.position + who.transform.forward * 1.7f, 0f); yield return Wait(0.4f);
            dir.TalkTo(who); Assert.IsTrue(dir.Hud.DialogueOpen, "talking to " + who.displayName);
            if (dir.Hud.ChoiceCount > 0) dir.Hud.Choose(option);
        }

        [UnityTest]
        public IEnumerator ShootingInTownMakesJackWantedAndPeopleStopTalkingAndKanesMenComeIn()
        {
            yield return LoadFight();
            Assert.AreEqual(0f, MissionState.Notoriety); Assert.AreEqual("", dir.Hud.WantedText);
            foreach (var o in dir.AllOutlaws) { o.AccuracyOverride = 0f; SetField(o, "pursueSpeed", 0f); SetField(o, "shootInterval", 99f); }
            dir.TeleportPlayer(new Vector3(0f, 0.02f, -20f), 180f); yield return Wait(0.2f);
            Assert.IsTrue(gun.TryFire()); yield return null;
            Assert.AreEqual(12f, MissionState.Notoriety, 0.01f, "a shot in the street is remembered");
            dir.TeleportPlayer(new Vector3(60f, 0.02f, 20f), 90f); yield return Wait(0.2f);
            Assert.IsTrue(gun.TryFire()); yield return null;
            Assert.AreEqual(12f, MissionState.Notoriety, 0.01f, "a shot out on the plain is nobody's business");
            var amos = Citizen("amos");
            MissionNpc.ClearAlert(); amos.Calm(); yield return null;
            dir.TalkTo(amos); Assert.AreEqual(3, dir.Hud.ChoiceCount, "still on speaking terms"); dir.Hud.Choose(2); dir.Hud.Continue();
            MissionJobs.Notice(40f); yield return null;
            StringAssert.Contains("WANTED", dir.Hud.WantedText); Assert.AreEqual(2, MissionJobs.Stars);
            dir.TalkTo(amos); Assert.AreEqual(0, dir.Hud.ChoiceCount, "the storekeeper will not talk to a gunman"); StringAssert.Contains("shooting men", dir.Hud.CurrentBody); dir.Hud.Continue();
            Citizen("josiah").Calm(); dir.TalkTo(Citizen("josiah")); Assert.AreEqual(3, dir.Hud.ChoiceCount, "the old man still will"); dir.Hud.Choose(2); dir.Hud.Continue();
            MissionNpc campMan = null; foreach (var o in dir.ExtraOutlaws) if (o.group == "Camp") campMan = o;
            Vector3 post = campMan.Home;
            MissionJobs.Notice(30f); yield return Wait(0.3f);
            Assert.IsTrue(MissionState.Has("reinforcements_m01"), "at four stars Kane sends more men into town");
            Assert.IsTrue(WorldLayout.InTown(campMan.Home) && Vector3.Distance(campMan.Home, post) > 50f, "the camp men's new post is the street");
        }

        [UnityTest]
        public IEnumerator FourSmallJobsForThePeopleOfDustCreek()
        {
            yield return Load();
            var jobs = MissionJobs.Instance; Assert.IsNotNull(jobs);
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            MissionJobs.Notice(40f);
            // 1. the widow's letter
            var martha = Citizen("martha"); yield return TalkAndPick(martha, 2);
            StringAssert.Contains("letter", dir.Hud.CurrentBody.ToLower()); dir.Hud.Continue();
            Assert.IsTrue(MissionState.Has("job_martha"));
            MissionInteractable letter = null; foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None)) if (x.id == "widow_letter") letter = x;
            dir.TeleportPlayer(letter.transform.position + new Vector3(-0.4f, 0f, 0.2f), 0f); yield return Wait(0.4f);
            Assert.AreEqual("LEAVE THE WIDOW'S LETTER", dir.Hud.PromptText); dir.Hud.TapPrompt(); dir.Hud.Continue();
            Assert.IsTrue(MissionState.Has("jobdone_martha")); Assert.AreEqual(1, MissionJobs.JobsDone);
            Assert.AreEqual(25f, MissionState.Notoriety, 0.01f, "a kindness takes the edge off his name");
            // 2. Bram's mare
            var bram = Citizen("bram"); yield return TalkAndPick(bram, 2);
            StringAssert.Contains("Penny", dir.Hud.CurrentBody); dir.Hud.Continue();
            Horse penny = null; foreach (var h in Horse.All) if (h.horseName == "Penny") penny = h; Assert.IsNotNull(penny);
            var pcc = penny.GetComponent<CharacterController>(); pcc.enabled = false; penny.transform.position = new Vector3(12f, 0.02f, 21f); pcc.enabled = true;     // ridden home (the ride itself is tested elsewhere)
            float reload = gun == null ? jack.GetComponent<JackGun>().ReloadTime : gun.ReloadTime;
            yield return Wait(0.4f);
            Assert.IsTrue(MissionState.Has("jobdone_bram")); Assert.Less(jack.GetComponent<JackGun>().ReloadTime, reload, "Bram's thanks: a faster reload");
            // 3. Tobias walked to town
            var tobias = Citizen("tobias"); yield return TalkAndPick(tobias, 2); dir.Hud.Continue();
            Assert.IsFalse(MissionState.Has("job_tobias"), "a stranger does not go with him the first time they speak");
            yield return TalkAndPick(tobias, 2); StringAssert.Contains("hobble", dir.Hud.CurrentBody); dir.Hud.Continue();
            Assert.IsTrue(tobias.Escort);
            Vector3 t0 = tobias.transform.position;
            dir.TeleportPlayer(t0 + new Vector3(-9f, 0f, -9f), 0f); yield return Wait(2.5f);
            Assert.Greater(Vector3.Distance(tobias.transform.position, t0), 3f, "he follows Jack");
            var tcc = tobias.GetComponent<CharacterController>(); tcc.enabled = false; tobias.transform.position = new Vector3(-6f, 0.02f, 26f); tcc.enabled = true;
            dir.TeleportPlayer(new Vector3(-6f, 0.02f, 22f), 0f); yield return Wait(0.5f);
            Assert.IsTrue(MissionState.Has("jobdone_tobias")); Assert.IsFalse(tobias.Escort);
            // 4. Clara and the man who follows her
            MissionState.SetFlag("event_harass");
            var clara = Citizen("clara"); clara.route = new Vector3[0]; yield return TalkAndPick(clara, 2); dir.Hud.Continue();
            Assert.IsTrue(MissionState.Has("job_clara"));
            var bully = dir.Outlaws[1];
            dir.TeleportPlayer(bully.transform.position + new Vector3(0f, 0f, -2.6f), 0f);
            float end = Time.realtimeSinceStartup + 9f; while (!MissionState.Has("clara_safe") && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(MissionState.Has("clara_safe"), "standing up to him, without a shot, is enough"); Assert.IsFalse(MissionNpc.AreaAlert); Assert.IsFalse(bully.IsDead);
            yield return TalkAndPick(clara, 2); StringAssert.Contains("ring of rock", dir.Hud.CurrentBody); dir.Hud.Continue(); yield return Wait(0.4f);
            Assert.IsTrue(MissionState.Has("jobdone_clara")); Assert.IsTrue(MissionState.Has("clue_clara"), "and she tells him the way in");
            Assert.AreEqual(4, MissionJobs.JobsDone); Assert.AreEqual(0f, MissionState.Notoriety, 0.01f);
        }

        [UnityTest]
        public IEnumerator EightKeepsakesTheTallManOnTheHillAndJackTalksToHimself()
        {
            yield return Load();
            var jobs = MissionJobs.Instance;
            // keepsakes
            int found = 0;
            foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None))
            {
                if (!x.keepsake) continue;
                Assert.IsNotNull(x.transform.Find("Glint"), "something to catch the eye");
                dir.TeleportPlayer(x.transform.position + new Vector3(0.3f, 0.05f, 0.2f), 0f); yield return Wait(0.35f);
                if (!dir.Hud.PromptVisible || !dir.Hud.PromptText.StartsWith("PICK UP")) { yield return Wait(0.5f); }
                StringAssert.StartsWith("PICK UP", dir.Hud.PromptText, x.id + " at " + x.transform.position);
                dir.Hud.TapPrompt(); Assert.AreEqual("Jack remembers", dir.Hud.CurrentSpeaker); dir.Hud.Continue(); found++;
                Assert.AreEqual(found, MissionJobs.Keepsakes);
            }
            Assert.AreEqual(MissionJobs.KeepsakeTotal, found);
            float end = Time.realtimeSinceStartup + 2f; while (!dir.Hud.DialogueOpen && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(MissionState.Has("keepsakes_all_m01")); StringAssert.Contains("happy", dir.Hud.CurrentBody, "all eight: one last memory"); dir.Hud.Continue();
            // the watcher
            Assert.IsNull(GameObject.Find("SilasWatcher") != null && GameObject.Find("SilasWatcher").GetComponent<MissionNpc>() != null ? "brain" : null, "only a figure");
            dir.TeleportPlayer(new Vector3(-8f, 0.02f, -18f), 0f); yield return Wait(0.5f);
            Assert.IsFalse(jobs.WatcherVisible, "nobody watches a man who has asked no questions");
            MissionState.SetFlag("clue_test_a"); yield return Wait(0.5f);
            Assert.IsTrue(jobs.WatcherVisible, "once Jack starts asking, a tall man stands on a hill");
            var w = GameObject.Find("SilasWatcher").transform; Assert.Greater(w.position.y, 4f, "up on the hill"); Assert.Greater(Vector3.Distance(w.position, jack.position), 60f);
            dir.TeleportPlayer(w.position - Vector3.up * w.position.y + new Vector3(30f, 0f, 0f), -90f); yield return Wait(0.5f);
            Assert.IsFalse(jobs.WatcherVisible, "and is gone when Jack comes near"); Assert.IsTrue(MissionState.Has("silas_seen_m01"));
            StringAssert.Contains("tall man", dir.Hud.BarkText);
            // muttering
            MissionNpc.QuietUntil = 0f; dir.TeleportPlayer(new Vector3(-8f, 0.02f, -18f), 0f); yield return Wait(0.3f);
            jobs.MutterNow(); yield return null; yield return null;
            Assert.IsNotNull(jobs.LastMutter); StringAssert.StartsWith("Jack: ", dir.Hud.BarkText);
        }

        // ------------------------------------------------------------------ stage C (owner, 2026-12-15): day and night, dust, stealth, music
        [UnityTest]
        public IEnumerator NightAndDustChangeTheLightAndShortenHowFarMenSee()
        {
            yield return Load();
            var day = DayCycle.Instance; Assert.IsNotNull(day); var sun = RenderSettings.sun; var a = dir.Outlaws[0];
            day.TimeOfDay = 0.5f; yield return null; yield return null;
            Assert.Less(DayCycle.Night, 0.05f); Assert.AreEqual(1f, DayCycle.Sight, 0.05f);
            float noonLight = sun.intensity, noonRange = a.NoticeRangeNow(dir), noonFog = RenderSettings.fogDensity; Color noonAmbient = RenderSettings.ambientSkyColor;
            GameObject lamp = GameObject.Find("PorchLamp"); Assert.IsFalse(lamp.GetComponent<Light>().enabled, "lamps are out by day");
            day.TimeOfDay = 0.0f; yield return null; yield return null;
            Assert.Greater(DayCycle.Night, 0.95f, "midnight");
            Assert.Less(sun.intensity, noonLight * 0.3f, "moonlight, not sunlight"); Assert.Less(RenderSettings.ambientSkyColor.r, noonAmbient.r * 0.4f);
            Assert.Greater(sun.intensity, 0.2f, "but still light enough to play by");
            Assert.IsTrue(lamp.GetComponent<Light>().enabled, "lamps lit on the porches");
            Material pane = null; foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.name.StartsWith("Window")) { pane = r.sharedMaterial; break; }
            Assert.Greater(pane.GetColor("_EmissionColor").r, 0.8f, "windows glow");
            Assert.AreEqual(0.6f, DayCycle.Sight, 0.03f); Assert.Less(a.NoticeRangeNow(dir), noonRange * 0.65f, "men see less in the dark");
            day.TimeOfDay = 0.5f; yield return null;
            day.StartStorm(60f);
            float end = Time.realtimeSinceStartup + 14f; while (DayCycle.Storm < 0.35f && Time.realtimeSinceStartup < end) yield return null;
            StringAssert.Contains("Dust", dir.Hud.BarkText, "Jack is told as it arrives");
            end = Time.realtimeSinceStartup + 14f; while (DayCycle.Storm < 0.95f && Time.realtimeSinceStartup < end) yield return null;
            Assert.Greater(DayCycle.Storm, 0.95f, "the dust comes in over a few seconds");
            Assert.Greater(RenderSettings.fogDensity, noonFog * 4f, "and swallows the distance");
            Assert.Less(a.NoticeRangeNow(dir), noonRange * 0.5f);
            Assert.IsTrue(GameObject.Find("DustStorm").GetComponent<ParticleSystem>().isPlaying);
            day.EndStorm(); end = Time.realtimeSinceStartup + 14f; while (DayCycle.Storm > 0.02f && Time.realtimeSinceStartup < end) yield return null;
            Assert.Less(DayCycle.Storm, 0.02f); Assert.AreEqual(noonRange, a.NoticeRangeNow(dir), 0.3f, "and clears");
        }

        [UnityTest]
        public IEnumerator StealthMenSeeOnlyInFrontOfThemBushesHideJackAndAStoneDrawsThemOff()
        {
            yield return Load();
            var a = dir.Outlaws[0]; var cone = a.GetComponentInChildren<VisionCone>(); Assert.IsNotNull(cone);
            Vector3 fwd = a.transform.forward; fwd.y = 0f; fwd.Normalize();
            // behind his back, standing, five metres off: he does not know Jack is there. (Before: anybody within nine metres was noticed, whichever way the man faced.)
            dir.TeleportPlayer(a.transform.position - fwd * 5f, 0f); yield return Wait(0.5f);
            Assert.AreEqual(Awareness.Idle, a.State, "a man cannot see behind himself");
            Assert.IsFalse(cone.Visible, "the cone is only drawn for a man who is creeping");
            Duck(true); yield return Wait(0.5f);
            Assert.IsTrue(cone.Visible, "crouched: what he can see is drawn on the ground"); Assert.AreEqual(a.NoticeRangeNow(dir), cone.Range, 0.3f);
            Assert.Less(Vector3.Angle(cone.transform.forward, fwd), 5f, "pointing the way he faces");
            Duck(false);
            // in front of him at the same distance he sees Jack at once
            dir.TeleportPlayer(a.transform.position + fwd * 5f, 0f); yield return Wait(0.5f);
            Assert.AreEqual(Awareness.Suspicious, a.State, "in front of him is another matter");
            // a bush
            dir.TeleportPlayer(new Vector3(-8f, 0.02f, -18f), 0f); yield return Wait(0.3f);
            Vector3 bush = Vector3.zero; float best = 999f;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (mf.name == "Bush" && !WorldLayout.InForest(mf.transform.position) && WorldLayout.HillHeight(mf.transform.position) < 0.1f) { float d = Vector3.Distance(mf.transform.position, new Vector3(30f, 0f, 40f)); if (d < best) { best = d; bush = mf.transform.position; } }
            Assert.Less(best, 60f, "there is brush on the plain");
            dir.TeleportPlayer(new Vector3(bush.x + 0.4f, 0.05f, bush.z), 0f); yield return Wait(0.5f);
            Assert.IsFalse(dir.PlayerHidden, "standing in a bush hides nobody"); Assert.AreEqual("", dir.Hud.HiddenText);
            float open = a.NoticeRangeNow(dir);
            Duck(true); yield return Wait(0.6f);
            Assert.IsTrue(dir.PlayerHidden, "down in the bush he is hidden"); Assert.AreEqual("HIDDEN", dir.Hud.HiddenText);
            Assert.Less(a.NoticeRangeNow(dir), open * 0.1f);
            Duck(false); yield return Wait(0.4f); Assert.IsFalse(dir.PlayerHidden);
            // a stone
            var b = dir.Outlaws[2]; Vector3 bf = b.transform.forward; bf.y = 0f; bf.Normalize();
            dir.TeleportPlayer(b.transform.position - bf * 7f, 0f); yield return Wait(0.5f);
            Assert.AreEqual(Awareness.Idle, b.State);
            Vector3 b0 = b.transform.position, land = b.transform.position + Quaternion.Euler(0f, 90f, 0f) * bf * 7f;
            dir.ThrowStoneAt(land); yield return Wait(0.2f);
            Assert.IsTrue(b.Distracted, "he heard it"); StringAssert.Contains("What was that", dir.Hud.BarkText);
            yield return Wait(2.5f);
            Assert.Greater(Vector3.Distance(b.transform.position, b0), 1.5f, "and walks over to look"); Assert.Less(Vector3.Distance(b.transform.position, land), Vector3.Distance(b0, land) - 1.2f);
            Assert.AreEqual(Awareness.Idle, b.State, "with no idea Jack is behind him"); Assert.IsFalse(MissionNpc.AreaAlert);
            // and the button really throws one
            int thrown = dir.StonesThrown; Object.FindFirstObjectByType<ExplorationControls>().QueueThrow();
            float end = Time.realtimeSinceStartup + 4f; while (dir.LastStoneLanding == land && Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual(thrown + 1, dir.StonesThrown); Assert.Greater(Vector3.Distance(dir.LastStoneLanding, jack.position), 4f, "a real throw carries");
        }

        [UnityTest]
        public IEnumerator AGuitarPlaysInTownAndStopsWhenGunsComeOut()
        {
            yield return Load();
            var amb = Object.FindFirstObjectByType<Ambience>(); Assert.IsNotNull(amb);
            yield return Wait(1.0f);
            Assert.IsTrue(amb.MusicPlaying, "a tune from the saloon porch");
            var src = GameObject.Find("SaloonMusic").GetComponent<AudioSource>(); Assert.AreEqual(1f, src.spatialBlend, "it comes from a place: it fades as Jack walks out of town"); Assert.Less(src.maxDistance, 70f);
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            MissionNpc.SetLethal(jack.position);
            yield return Wait(2.5f);
            Assert.IsFalse(amb.MusicPlaying, "nobody plays while men are shooting");
        }

        [UnityTest]
        public IEnumerator JackHoldsTheRevolverWithBothHandsOnTheLineOfSightAndTheBulletReallyFlies()
        {
            // owner (2026-12-15): holding the gun does not feel real, and neither does the bullet
            yield return LoadFight();
            var body = jack.GetComponent<LocomotionAnimator>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>(); var anim = jack.GetComponentInChildren<Animator>();
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            dir.TeleportPlayer(new Vector3(60f, 0.02f, 20f), 90f); tpc.SetHeading(90f, 4f); tpc.Zoom = 1f; yield return Wait(1.4f);
            Assert.Greater(body.AimWeight, 0.95f); Assert.IsTrue(body.GunInHand);
            var head = anim.GetBoneTransform(HumanBodyBones.Head); var handR = anim.GetBoneTransform(HumanBodyBones.RightHand); var handL = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var foreR = anim.GetBoneTransform(HumanBodyBones.RightLowerArm); var shoulderR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 aim = Camera.main.transform.forward;
            Vector3 rel = handR.position - head.position;
            var chestB = anim.GetBoneTransform(HumanBodyBones.Chest); var spineB = anim.GetBoneTransform(HumanBodyBones.Spine);
            Debug.Log("[HOLD] body yaw vs aim " + Vector3.SignedAngle(Vector3.ProjectOnPlane(jack.forward, Vector3.up), Vector3.ProjectOnPlane(aim, Vector3.up), Vector3.up).ToString("F1")
                + " | chest fwd vs aim " + Vector3.Angle(Vector3.ProjectOnPlane(chestB.forward, Vector3.up), Vector3.ProjectOnPlane(aim, Vector3.up)).ToString("F1")
                + " | handR rel head (fwd,right,up) " + Vector3.Dot(rel, aim).ToString("F2") + "," + Vector3.Dot(rel, Vector3.Cross(Vector3.up, aim).normalized).ToString("F2") + "," + rel.y.ToString("F2")
                + " | handL-handR " + Vector3.Distance(handL.position, handR.position).ToString("F2") + " | elbowR rel shoulder up " + (foreR.position.y - shoulderR.position.y).ToString("F2"));
            Assert.That(Vector3.Dot(rel, aim), Is.InRange(0.25f, 0.6f), "the gun is held out in front of the face, not at arm's length by the hip");
            Assert.Less(Mathf.Abs(Vector3.Dot(rel, Vector3.up)), 0.28f, "at eye height: he aims along it");
            Assert.Less(Vector3.Distance(handL.position, handR.position), 0.28f, "the left hand is on the right hand: two hands on the gun");
            float armLen = Vector3.Distance(shoulderR.position, foreR.position) + Vector3.Distance(foreR.position, handR.position);
            Assert.Less(Vector3.Distance(shoulderR.position, handR.position), armLen * 0.92f, "the elbow is bent, not locked straight");
            Assert.Less(Vector3.Angle(body.Gun.forward, aim), 5f, "and the barrel points at the crosshair");
            // the bullet flies: after the trigger it is still in the air for a few frames, and it does not arrive at once
            Assert.AreEqual(0, JackGun.BulletsInFlight);
            Assert.IsTrue(gun.TryFire()); yield return null;
            Assert.AreEqual(1, JackGun.BulletsInFlight, "a bullet in flight, not a line drawn instantly");
            GameObject tr = GameObject.Find("Tracer"); Assert.IsNotNull(tr);
            yield return Wait(0.3f);
            Assert.AreEqual(0, JackGun.BulletsInFlight, "it lands");
            Assert.IsNotNull(GameObject.Find("Tracer"), "and a thread of smoke hangs where it went");
            yield return Wait(1.2f); Assert.IsNull(GameObject.Find("Tracer"), "then thins away");
        }

        [UnityTest]
        public IEnumerator BarrelsAreLooseShotsLeaveHolesAndAHitMakesJackFlinch()
        {
            yield return LoadFight();
            foreach (var o in dir.AllOutlaws) o.AccuracyOverride = 0f;
            // the barrel nearest the town's west rail (-6.2, -1.5): whatever its collider's exact pivot
            Rigidbody barrel = null; float bestD = 99f;
            foreach (var rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) { if (rb.transform.root.name != "Environment" || !rb.name.ToLower().Contains("barrel")) continue; float d = Vector2.Distance(new Vector2(rb.worldCenterOfMass.x, rb.worldCenterOfMass.z), new Vector2(-6.2f, -1.5f)); if (d < bestD) { bestD = d; barrel = rb; } }
            Assert.IsNotNull(barrel, "the barrels in town are loose"); Assert.IsFalse(barrel.gameObject.isStatic);
            // walking into it pushes it
            var controls = Object.FindFirstObjectByType<ExplorationControls>(); var tpc = Object.FindFirstObjectByType<ThirdPersonCamera>();
            yield return Wait(0.5f); Vector3 b0 = barrel.position;
            dir.TeleportPlayer(new Vector3(b0.x - 2.2f, 0.05f, b0.z), 90f); tpc.SetHeading(90f, 8f); yield return null; yield return null;
            controls.OverrideMove = new Vector2(0f, 1f); yield return Wait(1.3f); controls.OverrideMove = Vector2.zero;
            { string around = ""; foreach (var cl in Physics.OverlapSphere(jack.position + Vector3.up * 0.9f + jack.forward * 0.6f, 1.2f, ~0, QueryTriggerInteraction.Ignore)) around += cl.name + "(" + cl.transform.root.name + ") ";
              Debug.Log("[PUSH] around Jack: " + around + " | barrel collider " + barrel.GetComponentInChildren<Collider>().bounds.center + " " + barrel.GetComponentInChildren<Collider>().bounds.size + " | jack yaw " + jack.eulerAngles.y); }
            Debug.Log("[PUSH] checks " + jack.GetComponent<PlayerMover>().PushChecks + " hits " + jack.GetComponent<PlayerMover>().PushHits + " jack " + jack.position + " barrel " + barrel.position + " from " + b0 + " kin " + barrel.isKinematic + " sleep " + barrel.IsSleeping() + " mass " + barrel.mass);
            Assert.Greater(barrel.position.x - b0.x, 0.5f, "Jack shoves it along (pushed " + jack.GetComponent<PlayerMover>().PushHits + " times)");
            // shooting it
            yield return Wait(1.0f); Vector3 b1 = barrel.position;
            dir.TeleportPlayer(new Vector3(b1.x + 7f, 0.05f, b1.z), -90f); yield return Wait(0.4f);
            yield return Crosshair(() => barrel.worldCenterOfMass + Vector3.up * 0.3f);
            Decals.Clear(); Assert.IsTrue(gun.TryFire()); yield return Wait(0.3f);
            Assert.Less(barrel.position.x, b1.x - 0.15f, "a bullet throws it back (" + (barrel.position.x - b1.x).ToString("F2") + ")");
            Assert.AreEqual(1, Decals.HoleCount, "and leaves a hole");
            // a bullet hole sits flat on the surface that was hit, on the side it came from
            Assert.Greater(Vector3.Dot(Decals.LastHoleNormal, Vector3.right), 0.2f, "facing the shooter");
            // the ground too
            yield return Wait(1.2f); yield return Crosshair(() => jack.position + new Vector3(-6f, 0f, 3f)); int h = Decals.HoleCount; SetField(gun, "cooldown", 0f); Assert.IsTrue(gun.TryFire());
            Assert.AreEqual(h + 1, Decals.HoleCount); Assert.Greater(Decals.LastHoleNormal.y, 0.8f);
            // a hit on Jack: his upper body is thrown back
            var loco = jack.GetComponent<ProceduralLocomotion>(); Assert.AreEqual(0f, loco.FlinchNow, 0.01f);
            dir.DamageJack(12f); float peak = 0f; float end = Time.realtimeSinceStartup + 0.4f; while (Time.realtimeSinceStartup < end) { yield return null; peak = Mathf.Max(peak, loco.FlinchNow); }
            Assert.Greater(peak, 0.7f, "he flinches"); yield return Wait(0.5f); Assert.Less(loco.FlinchNow, 0.05f, "and recovers");
        }

        [UnityTest]
        public IEnumerator TheHouseIsLitSoTheThreeFindsCanBeSeenAndTheyGlowUntilTaken()
        {
            // owner (2026-12-17): inside the house it was too dark to find anything
            yield return Load();
            dir.EnterHouse(); yield return Wait(0.6f); dir.Hud.Continue(); yield return Wait(0.4f);
            var cam = Camera.main; var rt = new RenderTexture(256, 144, 24); var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev; RenderTexture.active = rt;
            var tex = new Texture2D(256, 144, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 256, 144), 0, 0); tex.Apply(); RenderTexture.active = null;
            float sum = 0f; var px = tex.GetPixels(); foreach (var c in px) sum += c.grayscale; float mean = sum / px.Length; Object.Destroy(rt); Object.Destroy(tex);
            Debug.Log("[LIGHT] interior mean brightness " + mean.ToString("F3"));
            Assert.Greater(mean, 0.38f, "bright enough to read the room (was 0.24)");
            int glows = 0;
            foreach (var x in Object.FindObjectsByType<MissionInteractable>(FindObjectsSortMode.None))
            {
                if (x.isExit || x.optional || x.transform.position.x < 150f) continue;
                Assert.IsNotNull(x.Glow, x.id + " glows"); Assert.IsTrue(x.Glow.activeSelf); glows++;
                dir.TeleportPlayer(x.transform.position, 0f); yield return Wait(0.3f); dir.Interact(x); yield return Wait(0.2f); dir.Hud.Continue(); yield return Wait(0.3f);
                Assert.IsFalse(x.Glow.activeSelf, "and goes out when taken");
            }
            Assert.AreEqual(3, glows);
        }

        [UnityTest]
        public IEnumerator OldJosiahHasAGoldMarkOverHimUntilHeHasToldJackWhatHeKnows()
        {
            yield return Load();
            var josiah = Citizen("josiah"); var q = josiah.GetComponentInChildren<QuestMarker>(); Assert.IsNotNull(q);
            dir.TeleportPlayer(new Vector3(-8f, 0.02f, -18f), 0f); yield return Wait(0.6f);
            Assert.IsTrue(q.Showing, "visible from the start of the street"); float far = q.Scale;
            dir.TeleportPlayer(josiah.transform.position + new Vector3(0f, 0f, -4f), 0f); yield return Wait(0.5f);
            Assert.Less(q.Scale, far - 0.3f, "smaller close up, bigger far off: readable at any distance");
            dir.TalkTo(josiah); dir.Hud.Choose(0); dir.Hud.Continue(); yield return Wait(0.4f);
            Assert.IsTrue(MissionState.Has("clue_josiah")); Assert.IsFalse(q.Showing, "gone once he has spoken");
        }

        [UnityTest, Timeout(900000)]       // the walk from town to the house and back is long: Unity's default limit is three minutes
        public IEnumerator TheWholeMissionCanBeFinishedFromTheFirstStepToTheEndingScreen()
        {
            // the bot plays it like a player: Josiah, the road, the forest, the house, the three finds, back to town, Silas, the duel, the ending
            MissionState.Reset(); Time.captureFramerate = 0; Time.timeScale = 4f; Time.fixedDeltaTime = 0.02f / 4f;
            SceneManager.LoadScene("ExplorationScene"); yield return null; yield return null; InputGate.Clear();
            var bot = DemoBot.Create();
            float end = Time.realtimeSinceStartup + 420f; string last = "";
            while (!bot.Finished && !bot.Failed && Time.realtimeSinceStartup < end) { if (bot.Step != last) { last = bot.Step; Debug.Log("[PLAY] " + last); } yield return null; }
            Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f;
            var stage = MissionState.Stage; Object.Destroy(bot.gameObject); yield return null;
            Assert.IsFalse(bot.Failed, "the bot got stuck at: " + last);
            Assert.IsTrue(bot.Finished, "did not finish in time, last step: " + last);
            Assert.AreEqual(MissionStage.Complete, stage);
            Assert.IsTrue(MissionState.Has("found_evidence_photo") && MissionState.Has("read_letter_m01") && MissionState.Has("has_locked_box"));
            Assert.IsTrue(MissionState.Has("clue_josiah"));
            Assert.IsTrue(MissionState.Has("spared_silas"));
        }


        [UnityTest]
        public IEnumerator TheOwnersHiddenMenuOpensWithFiveTapsOnTheTitleAndJumpsAnywhere()
        {
            yield return Load();
            var dev = DevMenu.Instance; Assert.IsNotNull(dev, "the menu exists but shows nothing"); yield return Wait(0.5f);
            Assert.IsFalse(dev.IsOpen);
            for (int i = 0; i < 4; i++) dev.TitleTapped(); Assert.IsFalse(dev.IsOpen, "four taps are not enough");
            dev.TitleTapped(); Assert.IsTrue(dev.IsOpen, "five open it"); Assert.AreEqual(0f, Time.timeScale, "and the game waits");
            Assert.IsNotNull(GameObject.Find("DevPanel"));
            Assert.GreaterOrEqual(dev.ActionNames.Count, 15);
            dev.Run("House door"); Assert.IsFalse(dev.IsOpen, "an action closes it"); Assert.AreEqual(1f, Time.timeScale, "and the game goes on"); yield return Wait(0.4f);
            Assert.Less(Vector3.Distance(new Vector3(jack.position.x, 0f, jack.position.z), WorldLayout.HouseDoor + new Vector3(-0.5f, 0f, -1f)), 1.5f, "Jack is at the door");
            Assert.AreEqual("ENTER HOUSE", dir.Hud.PromptText);
            int c = MissionState.ClueCount; dev.Run("+1 clue"); Assert.AreEqual(c + 1, MissionState.ClueCount);
            dir.DamageJack(60f); Assert.AreEqual(40f, dir.JackHealth, 0.5f); dev.Run("Health full"); Assert.AreEqual(MissionDirector.MaxHealth, dir.JackHealth);
            dev.Run("Cannot die"); dir.DamageJack(500f); Assert.AreEqual(MissionDirector.MaxHealth, dir.JackHealth, "nothing hurts him"); Assert.IsFalse(dir.JackDead); dev.Run("Cannot die");
            dev.Run("All 3 evidence"); Assert.AreEqual(MissionStage.HouseFound, MissionState.Stage);
            dev.Run("Night / day"); yield return Wait(0.3f); Assert.Greater(DayCycle.Night, 0.9f); dev.Run("Night / day"); yield return Wait(0.3f); Assert.Less(DayCycle.Night, 0.1f);
        }
    }
}
