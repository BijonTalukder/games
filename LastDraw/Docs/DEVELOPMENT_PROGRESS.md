# LAST DRAW — Development Progress

*Updated: 2026-12-10 (Mission 01 playable build, look pass, locomotion pass).*

## Status by step

| Step | Scope | State |
|---|---|---|
| Prototype | Two cowboys, 3-2-1, DRAW, bullets, slow motion, headshot, DUCK, CAM, game-style HUD | **Done**, committed and pushed (`1578006`), installed on the Pixel 7 |
| 0 | Drag-to-aim on the Outlaw, red crosshair marker | **Coded, tests pass, APK built. Not yet seen on the phone** (the Pixel 7 was not connected). Uncommitted |
| 1 | Camera stability (Part A): 3.5 s intro with tap-to-skip, no close-ups while aiming, cinematic only on kills | **Coded, 35/35 tests pass (1 skipped). No APK built and not seen on the phone yet.** Uncommitted. Lighting/fog/color grade (Part B) **not started** |
| 2 | Third-person exploration prototype: joystick, swipe camera, sprint, jump, duck, follow camera with collision, Idle/Walk/Run | **Coded and tested in the editor (see below). Not yet seen on the phone.** Cover is NOT part of this step (it moves to Step 3 with combat). Uncommitted |
| 3 | Enemy AI, combat, health, damage, death | Planned |
| 4 | Boss Quick Draw, story intro, ending, complete first mission | Planned |
| 5 | Progression | Deferred |

## Mission 01 "Homecoming" (2026-12-10, playable vertical slice on the existing street)
Done and tested (83 PlayMode tests: 80 pass, 0 fail, 3 skipped capture harnesses):
- Objective "Find Jack's old house" (always on screen), top-right north-up mini-map (buildings, Jack, pulsing objective, outlaws only when aware).
- House (Quaternius CC0 glb via glTFast): ENTER HOUSE gives photograph, letter ("The house is still standing. Come home. - D."), locked box; flags set; checkpoint saved.
- Three outlaws with individual awareness (Idle, Suspicious, Warned, Pursuing). They warn, pursue and restrain (1 s grab, Jack can run away), never shoot (Kane wants Jack alive). Only the Threaten dialogue option raises the shared area alert. Dialogue freezes all escalation. Far away: they give up.
- TALK menu (ask about the house / just passing / threaten), text-only dialogue boxes.
- Silas Reed arrives after the house; face-off dialogue (shorter if Jack was loud), then the existing Quick Draw duel. Win: "Mr. Kane said you'd come back.", decision D1 (spare / finish), MISSION 01 COMPLETE, back to town.
- Checkpoints: street entrance, inside the house, before the Silas duel. Story flags: threatened_outlaw_m01, captured_m01, found_evidence_photo, read_letter_m01, has_locked_box, spared_silas / killed_silas.
- Fight (added last): FIRE button + F key, aim-assist cone, 3 hits kill an outlaw (killed_outlaw_m01, fired_in_town_m01). Any shot ends the non-lethal phase: outlaws shoot back (accuracy 0.38, lower when Jack ducks or runs, 9 damage, line of sight needed). Jack health bar and hit flash; death restores the last checkpoint (outlaws killed before it stay dead, later kills return, health full). Killing the gang sets cleared_gang_m01 and saves a checkpoint. Not seen on the phone yet (the owner was using the phone when the build was installed).
- Last pass: marked cover points (7 crates/barrels with colliders): shooting outlaws run behind one, crouch, stand up for about one second to fire, then duck again; shots at a hidden man hit the cover, only a peeking man can be hit. Enterable house interior: ENTER HOUSE teleports Jack into a small burned room (table with photograph and letter, loose floorboard with the locked box, burned beam, fireplace, warm lamp), three finds counted (n/3), LEAVE HOUSE returns to the door; checkpoint inside the house; finds persist across scene loads. Silas and the three outlaws now have their own paint (shirt, coat, build); Silas is taller with a black coat (same mesh, recoloured, not new models).
Not done (honest list): face expressions (the mesh has no face bones or blendshapes), real separate character models, house interior art is simple boxes
Old list (kept for history): cover points, enterable house interior (text only), separate Silas/outlaw models, face expressions (the character mesh has no face bones or blendshapes; only head-look is possible), phone playthrough of the whole flow by the owner.
Look pass: own procedural sky, light sand ground, weathered paint palette (ochre, sage, dusty blue), lighter ambient and fog; reference image from the owner used as the target. Town scene now sets 60 FPS (measured 59.9 on Pixel 7; before 30). Locomotion: feet pulled in under the hips (walk) and almost on one line (run), upper-body twist, bigger run arm pump and knee lift, shorter stride at higher cadence so the legs no longer form a V; planted-foot slide tests still pass. Sprite import settings are forced by an AssetPostprocessor (fixes the white-square icons).

## Step 2 summary (2026-12-10)
New `ExplorationScene` (first scene in the APK; a small QUICK DRAW DEMO button reaches the duel scene, there is no way back except restarting the app). Jack Miller is the Sheriff model temporarily. Files: `Scripts/Exploration/*` (ExplorationControls, VirtualJoystick, LookArea, PlayerMover, ThirdPersonCamera, ProceduralLocomotion, ExplorationButton, SceneButton), `Editor/ExplorationSceneBuilder.cs`, `Tests/PlayMode/ExplorationTests.cs`, capture test `CaptureExploration`, new JUMP/SPRINT icons in `WesternAssets`, `AndroidBuild` now lists both scenes.
Not included by design: enemies, combat, alert system, cover, interactions, interiors.
Known limitations: Walk/Run/Jump/Duck are procedural (UAL2 Standard has no plain walk/run clip); feet slide a little; no jump landing animation; Jack has no holstered revolver; houses are solid boxes; camera is not tuned on a real screen; frame rate unmeasured; sprint is a held button or full stick; DUCK is a toggle.

## Tests
76 PlayMode tests: **74 passed, 0 failed, 2 skipped** (was 58 / 56 before Mission 01) (the two capture harnesses, which run only when `CAPTURE_DIR` is set). Includes 21 new exploration tests and the existing 35 duel tests, unchanged. Run on 2026-12-10 after the Step 2 changes.

## APK
`LastDraw/Builds/Android/LastDraw.apk`, 48.6 MB, build result Success (scenes: ExplorationScene then DuelScene). Built 2026-12-10 15:50. Not installed on a phone.

## Known issues
- Step 0 and Step 1 not verified on a device; CAM button and headshot slow-motion preview never seen on the phone; no frame-rate measurement.
- Revolvers 14k tris each; Outlaw coat red patches; Sheriff face texture blocky; audio synthetic.
- Working tree has 12 uncommitted files. No commit or push without permission.

## Decisions (owner, 2026-12-10)
- **Engine:** Unity 6 is official. No migration. `GAME_VISION.md` updated.
- **Mission 01 ending:** approved ("Mr. Kane said you'd come back."). Daniel's survival is revealed in Mission 07.
- **Cover:** marked cover points first; free cover later.
- **Characters:** Silas Reed, Daniel, Mabel, Eli Voss, Sheriff Thomas Hale approved provisionally. Sheriff betrayal and Daniel as Kane's willing son approved. Motivations are in `STORY_BIBLE.md` section 3b.
- **Death and restart:** restart from the last encounter/checkpoint.
- **Dialogue:** text-only cinematic boxes with names and subtitles.
- **Design philosophy (2026-12-10):** clear objectives, freedom of approach, dynamic enemy reactions, meaningful consequences, possibility of failure. Not implemented yet; see GAME_VISION, GAMEPLAY_SYSTEMS 2b and MISSION_DESIGN M01.
- **Clarifications (2026-12-10):** individual awareness vs. area alert are separate; outlaws capture first and use lethal force only on escalation; checkpoint snapshots restore enemies/flags consistently; story flags stay simple. All approved as design only; implementation is Step 3, after phone verification, Step 1 and Step 2.
- **Refinement (2026-12-10):** when Jack flees, outlaws pursue, block escape routes and warn first; lethal force depends on the situation and continued resistance. Design only.
- **Process:** do not commit or push. Each step: tests, APK, phone test, screenshots/recording, performance, wait for approval. Step 2 does not start until the phone-tested results of Steps 0 and 1 are approved.

## Next action
In this order: (1) Pixel 7 verification of Step 0; (2) Step 1 Part A APK and phone test; (3) Part B lighting, fog, color grade; (4) measure FPS on the Pixel 7; (5) prepare, but do not start, Step 2.

## Log
- 2026-12-09: prototype committed and pushed; APK installed on the Pixel 7.
- 2026-12-10: Step 0 touch-aim + marker and Step 1 camera changes implemented and tested; documentation set written (this folder).
- 2026-12-10: new cast (MakeHuman / MPFB, CC0) with 13 face blendshapes for Jack, three outlaws and Silas; `FaceController`; Mixamo Idle / Walking / Fast Run blend tree. Committed and pushed at the owner's request before the full suite had run.
- 2026-12-13: character movement pass. Root cause of the foot slide found by measurement: the Mixamo clips face +Z while the cast rig faces -Z, so the body was turned backwards and the planted foot moved at twice the ground speed (slide ratio 1.9). Fixed with a 180° rotation offset at import: slide ratio walk 0.11, run 0.21, sprint 0.38 (limits 0.5 / 0.4 / 0.55, unchanged). Animator states added from Mixamo clips: Crouch (idle + walk blend tree), Air (falling), Dead (dying) and an arms-only UpperBody layer (aim, shoot) for Jack and the mission NPCs. Duel fixes for the new rig: leg shots aim at a knee instead of the empty point between the feet, the chest aim point is the sternum with its own hurtbox. 92 PlayMode tests: 88 passed, 0 failed, 4 skipped (capture harnesses). Not done: take-off / landing clips, run-to-stop, turn-in-place, reload and aim-walk are imported but not wired; Jack holds no revolver in the town scene; with the arms-only mask the aim pose points higher than level; not yet built or tested on the Pixel 7.

- 2026-12-13 (later): the owner reported that walking up to an outlaw and tapping sent Jack back to the start. Fixed: being grabbed now shoves Jack a few steps back where he stands (no teleport), and running at an outlaw is no longer treated as an attack. Then, at the owner's request, **Mission 01 was enlarged** (details in `MISSION_DESIGN.md`, "Mission 01, enlarged"): the valley (`WorldLayout`, `Editor/Wilderness.cs`, `Editor/TownLife.cs`), the house hidden behind a ridge, clues and a shrinking search area instead of a map pin, ten citizens (`Townsfolk`), five more of Kane's men (road patrol, camp) with local alerts, camp eavesdropping, landmark checkpoints, house memories, synthesised ambience (wind, birds, fire, footsteps, a two-note whistle at the house and at memories), found places marked on the map. Also on the owner's instruction the same day: only the joystick steers Jack (direction is locked when the stick is pushed; turning the camera no longer bends his path), pinch to zoom, and shooting without aim assist (body hit = 1 of 3, head shot kills, crosshair at screen centre). 14 light crowd characters built (about 11k triangles each against 54k for the main cast). After a review the same day: an alarm nobody acts on now dies down after 8 s (it used to stay on for ever after a shot nobody heard), outlaw bullets are stopped by walls, trees and rocks, the Miller house got an aged look and a porch, a clearly new stick direction re-reads the camera, people are drawn further out when zoomed. Tests: full PlayMode run **111 total, 106 passed, 0 failed, 5 skipped** (the capture harnesses). Tests changed to the new approved design, each with a dated comment: boundary test (wall moved from the end of the street to the edge of the valley), minimap test (search area instead of a pin), clone test (9 instead of 4), house door approach point, three-hit test (aims instead of relying on aim assist).
- 2026-12-13 (phone check and follow-ups): first reading on the Pixel 7: **59.9 FPS average, worst frame 17 ms** (logcat `[FPS]`, standing in the north-west forest). The owner got lost in that corner: the cliff meshes reached inside the walkable area and the invisible wall pushed the camera into Jack's hat. Fixed (cliffs moved 26 m outside the wall, the wall is on the Ignore Raycast layer and the camera ignores it), with assertions added to the boundary test. Footsteps rebuilt (triggered by the feet, a soft scuff instead of a thud). Added at the owner's request: AUTO RUN button, the revolver comes up while zoomed in and a muzzle flash on every shot, and **horses** (Quaternius, CC0).
- 2026-12-15 (owner played the horse build): reported that the view lurched on jumping and shooting, that a finger on the screen sent Jack off sideways, that the arm went wrong when shooting backwards, that the footsteps did not sound real, and asked for a better open world. Changes: a stray second finger no longer counts as a pinch (55 px and 0.12 s dead zone) and zoom glides instead of jumping; an AIM button toggles the zoom; the stick no longer re-reads the camera in the middle of a push (that was the sudden turn); while the gun is up the body turns to the shot and the arm is kept within 70 degrees of the chest; the muzzle-flash quad's collider is removed at once (for one frame it pushed the camera in); footsteps are recorded samples (Kenney, CC0) chosen by surface; the valley got grass, scrub patches, a telegraph line, rock outcrops, cactus, crows, tumbleweed and a fourth horse at the farm. New test `JumpingShootingAndZoomingNeverJerkTheView` measures the camera frame by frame (worst turn 0.00 degrees, worst shift 0.10 m in the first run after the fixes). **The cause of the lurch on the phone was not reproduced before fixing**, so it is not proven that these were the causes; the owner has to confirm on the device.
- 2026-12-15 (later): more from the owner the same day. *Rocks:* Jack wedged himself between the ridge rocks; every solid rock now has a plain upright cylinder collider instead of its lumpy shape (test `JackDoesNotGetStuckInTheRocksAroundTheClearing`). *Hills:* four walkable hills (`WorldLayout.Hills`), the first a lookout with a view of the valley. *The shot:* the revolver travels from holster to hand, arm recoil, a 1.3 degree kick of the view that settles back, the duel's flash / smoke / dust / blood effects, a heavier synthesised report with an echo, recorded impact sounds (Kenney, CC0), a crosshair that turns red on a man and flashes a hit mark, outlaws stagger when hit, a 0.4 s slow motion on a killing head shot. *Stage A of the owner's list:* six shots then a reload (Mixamo reloading clip on the arms, RELOAD button, ammunition readout), Kane's road and camp men have horses and ride after a mounted or distant Jack (and shoot from the saddle, worse), a face portrait (`FaceCam`) that appears while Jack talks, remembers, is hit, sees the house or kills with a head shot, and slow health recovery after six quiet seconds. A map picture for the owner is in `Docs/Captures/mission01_valley_map.png`.
- Still to do from the owner's list (agreed order): stage B wanted meter, four side jobs, collectibles, Silas seen early, Jack talking to himself; stage C day and night, dust storm, stealth cones and hiding, music; stage D interiors, money, smarter enemies.
- Known gaps after this pass: frame rate on the Pixel 7 **not measured** (`PerfProbe` shows it at the top of the screen and logs `[FPS]` to logcat; nobody has read it yet); no mount / dismount animation and only Jack rides; building interiors other than the Miller house do not exist; crowd clothes are recoloured modern MakeHuman clothes; trees and rocks are plain low-poly shapes; pursuing outlaws steer around obstacles with a simple slide, which has only been tested in town; pinch zoom and the two-finger gesture were tested through the input override, not with real fingers.
---

## Potential plot holes (to resolve before writing dialogue)
1. **Why does Kane need Jack's signature if he already owns the town by force?** The railroad will only pay for land with clean legal title. Kane's claim to the water depends on Henry's deed having an heir to sign it over. Must be said clearly in M03/M04.
2. **Why didn't Kane just forge the signature?** Proposed answer: the deed requires a living heir in front of a land office judge in the county seat. State this in M06 evidence.
3. **Why did Kane let Jack leave in 1877 and then call him back?** He believed Jack would never return, and only needed him once the railroad deadline arrived in 1884.
4. **Why does Daniel send a letter that lures Jack into danger?** Kane lied to him: "Jack can come home and be safe if he signs." Daniel believes it. Must be shown in M09, otherwise Daniel looks like a villain.
5. **Why does Sarah keep silent for seven years?** Fear for her life and an unfinished debt to Kane. Needs one line in M05.
6. **Why does the Sheriff stay in town and not flee?** He cannot leave without Kane noticing; he drinks. Show it in M03.
7. **Ambush in M01:** why attack Jack right after he finds the house? Proposed: the outlaws were watching the house because Kane expected him there. Show a lookout earlier.
8. **Silas's survival (D1):** if Jack kills Silas, M08 needs another mid-boss (Cutter) and nothing depends on Silas afterwards.

## Technical risks
| Risk | Impact | Mitigation |
|---|---|---|
| Moving from fixed-camera duel to free third-person camera breaks the Step 0 aim | High | `InputRouter` by mode, aim reuses `AimAtScreenPoint`, tests for each mode |
| `DuelManager` assumes one scene-wired pair of fighters | High | Parameterise via `DuelEncounter`; keep existing tests unchanged |
| Scene is generated by the editor builder; hand edits get overwritten | Medium | Extend the builder or make mission scenes separate files |
| Phone FPS unknown, heavy meshes | High | Measure on the Pixel 7 at every step, decimate revolvers, LODs |
| Two-finger input (stick plus swipe) behaves differently on device | Medium | Test on the phone at the Step 2 milestone, not just in editor |
| Humanoid retargeting of walk/run onto our rig may look rough | Medium | Test one clip first; fall back to manual fixes in Blender |
| Cover and enemy AI are new, complex systems | High | Marked cover points first, simple AI states, friendly accuracy |
| Scope: ten missions are many months of content | High | Deliver M01 end to end first, then reuse systems |
| Unity project allows one batch instance at a time; test and build runs are slow (10+ min) | Low | Run sequentially, keep the Pixel 7 connected |

## Missing assets
See `ASSET_CATALOG.md` ("Missing for the planned campaign"). The urgent ones for Mission 01 are locomotion clips, a few NPC models, the house interior props, a wagon, wanted posters and real footsteps/gunshot/wind sounds.
