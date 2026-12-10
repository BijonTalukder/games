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
