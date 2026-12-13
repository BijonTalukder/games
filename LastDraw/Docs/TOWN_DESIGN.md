# LAST DRAW — Dust Creek Town Design (PROPOSAL, nothing built)

*For owner approval before any environment work. Source documents: GAME_VISION, STORY_BIBLE, MISSION_DESIGN, ASSET_CATALOG. Layout diagram: `Proposals/town_layout_proposal.png`.*

> **2026-12-13: the valley around the town is built** (see `MISSION_DESIGN.md`, "Mission 01, enlarged"). The town itself is still the six-building street below plus a smith's yard, a card table on the saloon porch and notices on the sheriff's wall; the layout proposal in sections 1–10 is still a proposal. Coordinates of the valley are in `Assets/Scripts/Mission/WorldLayout.cs`: crossroads (10, 62), Hollis farm (0, 108), bridge (76, 74), camp (-66, 76), burnt tree (14, 146), old well (-22, 160), graves (-14, 169), Miller house (-58, 192). The family graves moved from the proposed town graveyard to the old well.

## 0. Setting check (1884, American Southwest)
Period-correct: wooden false-front buildings, board sidewalks and verandas, oil lanterns (no electricity), telegraph poles and wire, hitching posts and horse troughs, wind pumps, barbed-wire and rail fences, tintype photographs and wanted posters, a brick or stone bank at most. Tin roofs are rare, so most roofs are wood shingle. The railroad is *coming*, so there are survey stakes and notices, not tracks or a station (STORY_BIBLE: the railroad wants Dust Creek's water).
Story constraints to respect:
- The Miller *ranch* burned in 1872. The letter says "the house is still standing", so Jack's house is the **scorched but standing ranch house**; the **barn is a burned foundation**.
- The dry creek is the town's name and the railroad's goal (water). It is a visible landmark.
- Mission 01 beats: arrive, explore, optional outlaw encounters, find the house, photograph + letter + locked box, Silas Reed duel at the end of the street.

## 1. Town layout (top-down, metres, x east / z north)

```
                         N
          GRAVEYARD  CHURCH      Church Rd (W)         Miller Lane (E)      [house] [house]   JACK'S OLD HOUSE
  (z 34..50)  [x -48..-33] [x -30..-18]                                       [house] [house]   + burned barn + windmill
                                      \                                                          (z 38..47, x 53..63)
                    BANK  ----- Church Rd / Miller Lane crossing (z 26..31) ----- 
                    (W)                  \ Silas arrives here (N end of main street, z ~34)
   GENERAL STORE (W)     PLAZA (z 2..16): well, trough, wagon, benches, lamp posts      SHERIFF + JAIL (E)
                                                                                         SALOON (E, largest)
   BLACKSMITH (W)  + forge yard                                                          HOTEL (E, 2 storeys)
   STABLE + CORRAL (W)                                                                   TELEGRAPH (E, poles)
                         ROAD IN (south, spawn)  ---> desert; road out blocked by a wagon wreck and rocks
```
- **Main Street:** north-south, 12 m wide, z -58 to +40. Jack arrives from the south. Buildings face it on both sides, close together (street 12 m, not the current 34 m).
- **Plaza (town centre):** the street widens to 24 m between z 2 and z 16. Well in the middle, trough, wagon, crates, benches, lamp posts. The only open gathering space.
- **Church Road (west) / Miller Lane (east):** one cross street at z 26 to 31. West leads to the church and graveyard, east to the houses and Jack's house.
- **Jack's old house:** about 55 m east-north-east of the plaza, on a small rise above the dry creek, reached by Miller Lane. A **working windmill** stands behind it and is visible above the rooftops from the plaza (wayfinding without UI). Separate from the busy centre, with its own quiet atmosphere.
- **Dry creek (wash):** a sunken sandy channel on the east edge, running north-south, with survey stakes (red-flag markers) on its bank.

### Not equally important
| Tier | Buildings | Treatment |
|---|---|---|
| Landmark (hero) | Saloon, Jack's house, Church | Unique silhouette, more detail, lit, readable at distance |
| Important | Sheriff + Jail, General Store, Hotel, Bank | Distinct sign, colour and roofline |
| Supporting | Stable, Blacksmith, Telegraph | Functional, medium detail |
| Background | 4 small houses, abandoned shack, burned barn | Few modules, reused |

## 2. Buildings and landmarks
| # | Place | Position | Role in Mission 01 |
|---|---|---|---|
| 1 | Saloon | E, z -3..11 | Outlaw lookout on the veranda; Mabel by the swing doors (interior is Mission 02) |
| 2 | Hotel | E, z -20..-6 | Boarded windows on one side, drunk on the porch |
| 3 | General Store | W, z -4..6 | Amos Pike, the old photographs, a notice board outside |
| 4 | Bank | W, z 17..26 | Shuttered; a clue (railroad notice) on the door |
| 5 | Sheriff's Office + Jail | E, z 13..23 | Closed, Sheriff Hale seen through the window only; wanted posters (Mission 03 interior) |
| 6 | Stable + corral | W, z -30..-17 | Outlaw at the hitching post nearby; horses |
| 7 | Blacksmith | W, z -15..-8 | Forge yard, anvil, working-site detail |
| 8 | Telegraph office | E, z -31..-24 | Poles and wire leave town toward the east (railroad hint) |
| 9 | Church + bell tower | NW, z 34..48 | Whitewashed, readable landmark at the north end |
| 10 | Graveyard | NW, z 34..50 | Henry Miller (1872) and Ruth Miller (1862) graves, plus a marker "Daniel Miller 1860–1877" (Kane's false grave; pays off in Mission 07) |
| 11 | Houses x4 | NE, z 33..46 | Residents, fences, laundry lines, one empty |
| 12 | Jack's old house | ENE, rise at (58, 42) | Scorched ranch house, two rooms enterable, burned beam, loose floorboard |
| 13 | Burned barn foundation | (47, 47) | The 1872 fire made visible |
| 14 | Abandoned shack | W outskirts (-56, -11) | Environmental story: people who left |
| 15 | Windmill | NE (66, 50) | Landmark and water motif |

## 3. Reusable and new props
**Reuse (already in the project):** wooden barrels, crate, bucket (Poly Haven CC0), hitching posts, water trough, rails, planks and normal-map textures, TMP shop signs, dust particles, the cacti, rocks and mesas (to be redone).
**New props (all to be modelled by us, so no licence risk; one shared plank atlas):**
wooden fence sections and gate, wagon (+ broken wagon), cart, hay bales, benches, lantern post and hanging lantern, notice board, wanted-poster quads (generated textures), well, windmill (animated rotor), telegraph pole + wire, gravestones and crosses, survey stakes, hanging signs, chimneys, laundry line, tree stump and dead tree, sagebrush and dry-grass cards (alpha-cut, generated), cacti.
**Placement rule:** every prop has a stated reason (see table in section 6). No random scattering; vegetation scatter only on the outskirts, never on roads.

## 4. Visual direction and colour palette
Not a global orange filter: neutral sunlight, local colour variety, muted sky, natural haze.
| Element | Colours (sRGB hex) |
|---|---|
| Sky | zenith `#6F8FB0` muted blue, horizon `#C9D2D6` pale dusty blue. Procedural skybox (replaces the purple dusk HDRI) |
| Ground (street) | dusty tan `#B7A07C`, worn path `#C2AD8B`, wheel tracks and umber `#7A6248` |
| Ground (desert) | `#A8946F` with olive scrub patches `#6F7550` |
| Buildings | weathered oak `#8B7355`, walnut `#5C4632`, faded grey wood `#8E8A80`, muted accents: sage `#5E6B5A`, dusty blue `#5F6F7A`, faded ochre `#A58B5B`; church whitewash `#CFC8B8` |
| Roofs | dark desaturated brown `#4B4038`, grey-brown `#55504A`, rare tin `#6B6E6C` |
| Vegetation | olive `#6B7048`, sage `#8A9275`, dry grass `#A89B6A` |
| Sun | soft golden `#FFE2B8`, elevation ~32°, late afternoon |
| Shadows / ambient | sky `#8FA3BE`, equator `#8D8678`, ground `#54493D` (neutral, readable) |
| Fog | linear distance haze `#B9BFC2` starting 40 m, full at ~220 m, so nothing near is hazy |
| Grade | white balance near neutral (about -3), contrast +10, saturation -4, vignette 0.2; no colour filter |
Character readability: Jack's brown vest is close to the wood tones, so check luminance contrast in captures; fallback is a slightly lighter shirt or a subtle ambient rim, not a shader.

## 5. Mission 01 environmental storytelling
- **Wayfinding:** windmill silhouette above the rooftops, a faded "MILLER" signpost at Miller Lane, a worn footpath to the house.
- **History of the place:** bullet holes in the saloon wall, boarded shops, empty hitching posts, a bank door with a *Dust Creek & Western Railway: water survey* notice, survey stakes along the wash, wanted posters of gang members, graves (Henry, Ruth, "Daniel").
- **Interactables (Mission 01):** photograph on the house table (two-note whistle written on the back), letter ("The house is still standing. Come home. — D."), loose floorboard and locked box.
- **Deed:** the docs say the full deed is read in Mission 06. I propose that Mission 01 shows only a **torn, water-stained fragment** (Henry Miller's name and "creek" land description; stamp and clause illegible), so the player sees the Millers owned the creek land but not Kane's role. *Decision needed.*
- **NPCs:** Amos Pike (store), Mabel (saloon door), a drunk (hotel), a woman at the well. Outlaws: saloon veranda, well, stable hitching post (all within sight of the entrance road, so they can warn, threaten or ignore). Silas arrives at the north end of Main Street with low sun behind him.
- **Exits:** the road out is blocked by a wagon wreck and rock fall ("the gang closed the road"), instead of invisible walls. Outskirts beyond are visible but unreachable.

## 6. Prop purpose table (examples)
| Prop | Where | Why |
|---|---|---|
| Hitching posts + horses | Saloon, Sheriff, Stable | Riders tied up while inside |
| Trough, well | Plaza | Water; gathering point; cover for the later combat step |
| Wagon + crates + barrels | Beside the General Store, plaza | Deliveries; cover points for Step 3 |
| Lantern posts | Plaza corners, saloon porch | Light at dusk |
| Benches | Hotel and Sheriff porches | Idle residents |
| Fences + laundry | Houses, Miller house | Lived-in residential feel |
| Hay bales | Stable, corral | Feed |
| Wheel tracks, footpaths | Main Street, to saloon and to Miller house | Show where people actually walk |
| Chimneys + faint smoke | Hotel, houses | Life; wind direction |
| Survey stakes | Creek bank near Miller house | Kane's railroad plan |

## 7. Technical plan and Android budget
**Terrain:** one Unity Terrain (about 260 x 260 m, 129 x 129 heightmap, 3 ground layers), generated by script: flat pad for the town, a sunken creek wash, gentle rise for Jack's house, low hills beyond. A ring of low-poly vertex-coloured hills/mountains at 250 to 400 m, fog-tinted, one mesh.
**Buildings:** modular kit (wall, corner, porch/veranda, door, window, false front, roof, chimney, sign) assembled in the editor builder, merged per building. About 1.5k to 3k triangles each. Interiors only for Jack's house (two small rooms, no loading, one warm point light).
**Materials:** 8 to 10 shared materials (plank atlas, painted-wood variants via tint, roof, ground x3, foliage cards, props). SRP Batcher, static batching, GPU instancing for repeated props.
**Culling and LOD:** small props and vegetation cull at 45 to 60 m (layer cull distances), no per-building LOD needed at this poly count, one LOD level on windmill and trees. Shadows: 2 cascades, 35 m, small props do not cast.
**Estimated cost (not yet measured):**
| Item | Estimate |
|---|---|
| Visible triangles | 150k to 250k (target limit 400k) |
| Draw calls (with batching) | 120 to 180 |
| Real-time lights | 1 directional, plus 1 point light inside the house |
| Texture memory | under 15 MB (1k ASTC) |
| APK size | +8 to 15 MB |
| Frame rate target | 60 fps on Pixel 7; measure after the greybox and again after props |
Risks: foliage overdraw, terrain splat cost, shadow cost with 20 buildings. All checked on the phone at each phase.

## 8. New assets needed (and only those)
1. **Ground textures:** 2 to 3 CC0 (sand/dust, gravel, dry grass) from Poly Haven, selected and licence-verified before download. The current brown mud is the main cause of the muddy look and will be retired.
2. **Everything else we author ourselves** (kit, props, vegetation cards, hills, skybox is procedural), so no new licences.
3. Optional later: CC0 cloud HDRI or card clouds (the procedural sky has none), real CC0 ambient sounds.

## 9. Build plan (each phase: tests, APK, phone check, then approval)
- **A. Greybox layout** in a new scene (colliders only, correct sizes) to prove the layout, camera and walking. Measure FPS.
- **B. Terrain, roads, sky, light and fog** (palette above).
- **C. Building kit and the 15 buildings** (exteriors).
- **D. Props and vegetation** with the placement table.
- **E. Jack's house interior, graves and mission props** (interaction hooks only; interaction logic belongs to Step 3 and later).
The current `ExplorationScene` environment stays until phase A is approved. `DuelScene` is not touched.

## 10. Decisions needed
1. Deed in Mission 01: **torn fragment only** (recommended) or the full deed.
2. Jack's house: **scorched but standing** ranch house, burned barn foundation (recommended, matches the story bible).
3. Road out blocked by a wagon wreck and rocks, instead of invisible walls (recommended).
4. Procedural blue skybox now, clouds later (recommended) instead of a downloaded HDRI.
5. Build the new town in a new scene first, then replace the exploration environment after approval (recommended).
