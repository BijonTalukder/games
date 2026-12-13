# LAST DRAW — Mission Design

**Philosophy for every mission:** one clear main objective that stays active, freedom in how the player approaches it, dynamic enemy reactions, consequences, and the possibility of failure. Required story moments are triggered by conditions, not by a fixed script.

*Proposal for approval. Reveals follow STORY_BIBLE.md section 4. Each mission introduces one new mechanic and reuses the rest.*

Legend: **E** exploration, **I** investigation, **C** combat, **D** Quick Draw, **S** stealth/other. "New" = new system needed (see GAMEPLAY_SYSTEMS.md).

| # | Title | Place | Core activity | New mechanic | Ends with |
|---|---|---|---|---|---|
| 01 | Homecoming | Main street, Jack's old house | E, I, C (3 outlaws), D (Silas) | movement, camera, interaction, cover, dialogue | Silas duel; letter origin unclear; locked box taken |
| 02 | The Old Saloon | Saloon | I, talk, light brawl | dialogue choices, bribe/persuade | Someone has been searching for Jack |
| 03 | The Sheriff's Secret | Sheriff's office, night | S, I | stealth/line-of-sight, document search | Fire report forged; Sheriff caught, decision D2 |
| 04 | Wanted Alive | Street, rooftops, stable | pursuit, C | chase/escape, horse | Bounty hunter Voss defeated; Kane named as client |
| 05 | The Old Friend | Stable, barn | protect, C | escort/protect NPC, waves | Sarah reveals Daniel may be alive; decision D3 |
| 06 | Blood and Betrayal | Abandoned church, old gang hideout | I, C | evidence board, locked box puzzle | Sheriff was the betrayer; box opened (deed) |
| 07 | The Prisoner | Kane's jail | infiltration | disguise, keys, optional silent route | Jack finds a cell, not Daniel; follows a trail |
| 08 | The Last Gang | Abandoned mine | C (hard), mid-boss | heavier enemies, ammo management | Kane's territory reached |
| 09 | Brothers | Kane's ranch | I, dialogue, D (Daniel optional) | branching dialogue (D5) | Daniel is Kane's willing son; letter was his |
| 10 | Last Draw | Main street at dusk | C, D | final duel | One of three endings |

---

## Mission 01 — Homecoming (first playable; full detail)

**Narrative purpose:** show the town's fear, give Jack a simple goal, plant S1 (the letter, someone knew he'd come).

**Main objective (always active): "Find Jack's old house."** The player may do it however they want, in any order of encounters.

**Flow**
1. **Arrival cutscene** (about 6 s): Jack rides to the edge of Dust Creek. Control is handed over at the street entrance. Objective text and a faint direction hint appear.
2. **Free exploration of the main street.** Townspeople avoid eye contact. One says "That house has been empty a long time." Three outlaws loiter near the saloon and the well (the **Kane lookouts**; Kane told them to *bring Jack alive*, see below).
3. **Optional encounters with the outlaws (the player chooses):**
   - **Ignore** and keep walking. Outlaws watch (Suspicious) but do not attack while Jack is not threatening.
   - **Talk / threaten** with the interact button. Dialogue options: ask about the house, say you're just passing, or threaten. They answer in character; hostile choices raise the alert.
   - **Shoot one of them.** Gunshot noise puts nearby outlaws on Alarmed: some take cover and fire, one calls for help, one goes to investigate.
   - **Fight the whole gang** using cover points and the existing touch-aim.
   - **Escape** by breaking line of sight, hiding in the house or an alley. Outlaws pursue, block exits and warn first; they do not shoot to kill unless Jack fights back. If he gets away they search, then calm down. The mission continues.
4. **Reach the house** (east end). Explore two rooms: broken furniture, a family photograph with a two-note whistle written on the back, a burned beam. Interact with: photograph, letter on the table, loose floorboard.
5. **The letter** reads *"The house is still standing. Come home. — D."* (S1). A locked metal box under the floorboard is taken (opened in M06). Objective complete.
6. **Silas arrives.** Condition: house found AND letter read (or the alert reaches Hunted for long enough). Silas Reed appears at the end of the street. If Jack killed lookouts, Silas mentions it; if Jack spared them, he does not. Cinematic face-off and the existing Quick Draw.
7. Win: Silas on his knees. Decision **D1** (spare or kill). Silas says, *"Mr. Kane said you'd come back."* Mission ends.

**Why the outlaws do not just kill Jack on sight:** Kane needs Jack alive (STORY_BIBLE 3b). Until Jack fires on them, they escalate warn, threaten, restrain (or a leg shot), and only then lethal force, with dialogue announcing it. If Jack runs without having fired, they pursue, block the street exits and warn him, not shoot to kill; lethal force starts only if he shoots, fights the grab or keeps breaking through. One outlaw noticing Jack does not alert the others; only gunshots, bodies and calls for help raise the area alert (GAMEPLAY_SYSTEMS 2b).

**Possible outcomes in one mission:** no fights until Silas; one outlaw shot and escape to the house; whole gang killed; Jack killed and restarted from the last checkpoint; Jack finds the house with the street on high alert, so Silas shows up sooner.

**Checkpoints:** street entrance, after the encounter ends (all outlaws dead or the area alert has calmed), inside the house, and before the Silas duel. On death the latest checkpoint snapshot is restored: enemies dead at that checkpoint stay dead, enemies killed later return, and flags set after it are rolled back.

**Story flags set in M01 (examples):** `killed_outlaw_m01`, `spared_outlaws_m01`, `threatened_outlaw_m01`, `helped_civilian_m01`, `found_evidence_photo`, `spared_silas`. They only affect later dialogue and NPC reactions.

**Failure and consequences:** dying restarts at the checkpoint. A loud approach means Silas is more aggressive (slightly shorter reaction range) and fewer townspeople talk to Jack in later missions; a quiet one means the opposite.

**Environment (small):** one street about 40 m, 6–8 buildings, only the house has an enterable interior, 6–8 cover points, wagon, well, barrels.

**Difficulty:** friendly. Outlaw accuracy low, long reaction time (3 enemies max in M01); Silas's reaction range matches the current "user-friendly" duel setting.

### Mission 01, enlarged (owner request 2026-12-13, built)

The owner asked for a bigger, less obvious Mission 01 that "feels like real life": road, forest, more people, the house hard to find, a 15–25 minute small adventure. What changed against the flow above:

- **The house is not on the street any more.** It stands in a forest clearing behind a rock ridge, about 190 m north of town (`WorldLayout.House`). It cannot be seen from the road, the landmarks or the footpath until the last bend (about 20 m). It is never drawn on the map.
- **The valley** (`WorldLayout`, 210 x 245 m, about 15 times the old street): wagon road out of town to a **crossroads** with a signpost (the west board is torn off); **north** to the burned Hollis farm and the broken windmill, where the road ends and a footpath enters the pines (burnt tree, old well, family graves, the ridge); **east** to the dry river, the wooden bridge and a wrecked wagon (a false trail with a piece of story); **west** to Kane's camp (three tents, a fire). A side path leads to a hunter's lean-to.
- **Finding the house is done with clues, not a pin.** The map shows a search area in the northern forest that shrinks with each clue (62 m, 44 m, 28 m, 14 m). Four clues exist, any three in any order: Old Josiah (he dug Henry Miller's grave), the family graves, overhearing the camp while crouched (or the note pinned at the camp), Tobias the frightened hunter. The house can always be entered when found; clues only help.
- **People (ten citizens, `Townsfolk`)**: Old Josiah (church bench), Amos Pike (store, uneasy about the Millers), Gus (pours at Mabel's saloon), Kid Billy (card table), Widow Hart (hotel porch, knows where the road riders are right now), Clara (walks the street, bothered by an outlaw), Mr. Vance (Kane's man in a clean suit: lies, sends Jack east, then follows him at a distance), Hank (walks to the farm and back), Bram (smith), Tobias (hiding in the forest). Each has three answers. When a shot is fired within 60 m they run indoors and afterwards refuse to talk.
- **Kane's men (eight)**: three in town as before, two walking the roads, three at the camp (two sit at the fire). Rule unchanged and now stricter: nobody attacks first. Trouble is local: a shout carries 30 m, a gunshot 55 m, and only men who hear it join. Walking into the camp gets one warning, then they come to grab Jack. A crouching man is noticed at less than half the distance.
- **Small events**: the card argument that stops when Jack is seen, an outlaw bothering Clara, a far gunshot and birds at the crossroads, a line about each landmark the first time Jack reaches it.
- **The house**: a bark and a warm flash when Jack first sees it (no cutscene), the swollen door, and inside three optional memories (toy horse, bullet holes, mother's chair) next to the three required finds.
- **Shooting** (owner, same day): no aim assist. The bullet goes to the crosshair; body hit = one of three, head hit = dead at once, anything else is a miss that still makes noise.
- **Checkpoints** added at every landmark, every clue and the first sight of the house.
- **Horses** (owner asked twice, built the same day): Bess and Dusty stand at the hitching rails in town, Ghost at Kane's camp. RIDE when next to one; the joystick steers the horse (same direction rule as on foot), SPRINT gallops at about 10 m/s (an outlaw runs at 4), DISMOUNT appears once she has slowed down. Jack can shoot from the saddle. Being grabbed, dying or a checkpoint restore takes him off the horse. Stealing Ghost has no consequence yet.
- **AUTO RUN** button (owner): Jack keeps running the way the camera looked; tap again or pull the stick back to stop. **Aiming**: zooming in raises the revolver and it follows the crosshair; a shot shows a muzzle flash.
- **Not built yet from the owner's wish list:** mounting and dismounting animations, horses for anybody but Jack, saloon / store / sheriff interiors (buildings are still closed boxes; the scenes play on the porches), a beggar event beyond Josiah's opening line.

---

## Missions 02–10 (outline)

### 02 — The Old Saloon
**Purpose:** show the town's social layer and seed S2.
**Flow:** enter the saloon, overhear conversations (tutorial for the interact button), talk to Mabel; choose to pay, persuade or threaten for information; a drunk picks a fight (light brawl, no gun). Mabel tells Jack a stranger has been asking about "the Miller boys" for years. Leave via the back door because Cutter's men are coming.
**Reuse:** dialogue UI, interaction. **New:** dialogue choices with consequences stored as flags.

### 03 — The Sheriff's Secret
**Purpose:** S3 (the fire was not an accident).
**Flow:** sneak into the Sheriff's office at night, avoid deputies' lantern cones (simple sight cones), search the desk, find the forged report and a torn page of the original inquest. The Sheriff catches Jack at the end and begs. Decision **D2**: let him go or take him (affects M06 and ending).
**New:** line-of-sight stealth, document pickup.

### 04 — Wanted Alive
**Purpose:** pace change; raise stakes; introduce Kane as the unseen client (S4).
**Flow:** wanted posters appear; Eli Voss arrives. A chase through the street and stable (run, jump, duck, cover), ending in a hard fight with Voss, who can be disarmed instead of killed.
**New:** pursuit section with moving camera, horse (optional).

### 05 — The Old Friend
**Purpose:** introduce Sarah, S5.
**Flow:** Sarah is found hiding in the stable. Kane's men attack. Jack protects her through three short waves while she reloads for him. She tells him Daniel's name appeared in Kane's accounts after 1877. Decision **D3**: trust her with the box's existence or not.
**New:** escort/protect AI.

### 06 — Blood and Betrayal
**Purpose:** S6. The old gang hideout is a church. Jack finds the 1877 evidence board, learns who tipped Kane (the Sheriff), and opens the locked box: the deed with Kane's surveyor stamp. If Jack spared the Sheriff in M03, the Sheriff is here, ashamed, and gives a key witness; if not, Jack finds the evidence alone.
**New:** puzzle/lock box, evidence viewer.

### 07 — The Prisoner
**Purpose:** S7. Infiltrate Kane's jail. Optional silent route (steal keys) or loud route (fight through). The cell is empty but has Daniel's initials and a child's carving, and a guard says "the boss moved him to the ranch."
**New:** disguise/key mechanic. Reuse stealth from M03.

### 08 — The Last Gang
**Purpose:** a combat showcase before the finale. Abandoned mine, lantern lighting, tougher enemies, a mid-boss (Cutter). Ammo and reload matter. Ends at the gate of Kane's territory.
**New:** mine environment; heavier enemy types.

### 09 — Brothers
**Purpose:** S8, S9, S10 partially. Kane's ranch. Jack and Daniel meet. Long dialogue with decision **D5**; Daniel admits he wrote the letter and believes Kane is a father. Optional duel with Daniel if D5 goes badly (Quick Draw).
**New:** branching conversation that changes outcomes.

### 10 — Last Draw
**Purpose:** final showdown at dusk on the main street (returns to M01's street, now changed by the player's choices). Short fight with Kane's last men, then a Quick Draw against Victor Kane with a slower, more dangerous profile. Decision **D4** at the end.
**Reuse:** all systems.

---

## Variety check
M01 explore/fight/duel, M02 social, M03 stealth, M04 chase, M05 protect, M06 investigate, M07 infiltrate, M08 combat, M09 dialogue, M10 climax. No two consecutive missions share the same structure.

## Open points
- **Decided:** on defeat the player restarts from the last encounter or checkpoint (placed before every fight, duel and story gate), never from the start of the mission.
- **Decided:** dialogue is text-only in cinematic boxes with a character name and readable subtitles; voice later.
- **Decided:** cover uses marked cover points in the first version; free cover detection is a future option.
- Open: is horse riding in scope? Proposed: only a short ride in M04 if cheap; otherwise a run.
