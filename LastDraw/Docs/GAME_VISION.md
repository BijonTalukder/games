# LAST DRAW — Game Vision

*Permanent creative and technical direction. Changes need the owner's explicit approval.*

## Identity
- **Title:** LAST DRAW
- **World:** Dust Creek, a fictional Wild West town, 1884.
- **Genre:** third-person Western action shooter, story-driven, mission-based, cinematic gunfights, exploration and investigation.
- **Platform:** Android first (test device: Pixel 7).
- **Engine:** **Unity 6 (6000.0.85f2) with the Universal Render Pipeline. Confirmed by the owner as the official engine.** The original brief mentioned Godot 4.7; that was superseded. The project is never migrated or rewritten in another engine. Existing code, tests, assets and the APK pipeline are kept.

## Pillars
1. **Play the story, don't watch it.** Finding the old house is a walk down the street, not a cutscene. Evidence is found, not explained.
2. **Exploration and combat are one game.** The same camera, the same character, the same touch controls.
3. **Quick Draw is a special event, not the loop.** Reserved for rivals, bosses and the climax.
4. **Mobile first.** Every control must work with two thumbs on a phone. Every effect must be affordable on a phone.
5. **One connected story.** Ten missions, one mystery, revealed gradually.

## Design philosophy: clear objectives, freedom of approach
**Clear objectives, freedom of approach, dynamic enemy reactions, meaningful consequences, and the possibility of failure.**
- Every mission has one clear main objective that stays active the whole time, whatever else happens.
- Optional encounters are not scripted corridors. The player chooses: ignore, talk or threaten, shoot, start a fight with the whole nearby gang, or escape.
- Enemies react to what the player does (a gunshot is heard; allies take cover, attack, investigate or call for help).
- Individual enemy awareness is separate from the shared area alert; one enemy seeing Jack does not alert the whole gang.
- Kane's outlaws prefer to capture Jack alive. If Jack flees they pursue, block escape routes and warn him; they escalate to lethal force only if he attacks or keeps resisting.
- Decisions are recorded as simple story flags that later dialogue, NPC reactions and missions can read. No complex branching narrative system in the first version.
- Actions have consequences (the town stays on alert, bodies are found, enemies remember) and the player can fail (die and restart at the last checkpoint).
- The player can always return to the main objective after surviving or escaping.
- Missions must not become fully linear chains of scripted events. Story beats that must happen (cutscenes, the duel with a story rival) are triggered by *objectives and conditions*, not by a fixed timeline.
- First implementation stays small for Android: a few enemies, simple AI states.

## Core gameplay
- **Exploration:** left stick move, right swipe camera, sprint, jump, duck, interact.
- **Combat:** touch-aim (head/body/legs, existing), shoot, reload, dodge/roll, cover, health, hit reactions, death.
- **Cinematic moments:** short cutscenes that support play; conversations; Quick Draw duels; boss fights; revelations.
- **Progression (later, not before the campaign is fun):** mission unlocks, then weapons, outfits, coins, ratings, save/load, achievements.

## Control rules
- One consistent third-person camera. FOV and offset may shift slightly while aiming; avoid other camera transitions.
- Touch-aim from Step 0 must stay compatible in every mode.
- No gameplay-deciding input is ever consumed by a cinematic.

## Visual and audio direction
Warm sunset, dusty roads, wooden frontier buildings, fog, strong silhouettes, readable combat effects. Audio: Western ambient music, wind, footsteps, horses, revolver shots and reloads, dialogue, enemy reactions, duel audio. Free (CC0) assets only; anything CC-BY gets credited in `CREDITS.md` and in game.

## Hard rules
- Free assets with compatible licenses only. No paid, NC or ND assets. Never use the Kefla "Cowboy" model.
- Preserve working systems (DuelManager, UI, tests). Do not weaken tests.
- No commit or push without explicit permission.
- One approved step at a time: explain, implement only that scope, test, run, capture, build APK, test on the Pixel 7, report, wait for approval.
- Never claim a feature works without testing it.
