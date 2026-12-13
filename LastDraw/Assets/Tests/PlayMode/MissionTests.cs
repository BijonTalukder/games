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
            Assert.Greater(Vector3.Dot(arm, jack.forward), 0.95f, "Gun arm points where Jack faces (standing)");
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
            Assert.Greater(Vector3.Dot(arm, jack.forward), 0.95f, "Gun arm points where Jack faces (running)");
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
            Assert.GreaterOrEqual(Horse.All.Count, 3, "two in town, one at the camp");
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
    }
}
