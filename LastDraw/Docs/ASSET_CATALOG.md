# LAST DRAW — Asset Catalog

*All assets are free; only CC0 or CC-BY 4.0 are accepted, with one exception approved by the project owner on 2026-12-10: Mixamo animation clips (Adobe, royalty-free, not Creative Commons). NC, ND, paid or unclear licenses are rejected. CC-BY items are credited in `CREDITS.md` and the in-game credits line.*

## In the project now

| Asset | Source / author | License | Used for | Changes |
|---|---|---|---|---|
| MakeHuman base mesh + system assets via MPFB | MakeHuman community | CC0 | Jack, Outlaw, Outlaw2, Outlaw3, Silas (`Assets/Art/Characters/Cast`, built by `Tools/CharacterBuilder`) | Per-character body, recoloured clothes, painted vest and stubble, modelled hat/gloves/belt/bandana, 13 face blendshapes; about 28k verts, 10 materials each |
| Mixamo clips (18 files in `Assets/Art/Animations/Mixamo`) | Mixamo / Adobe | Royalty-free (not CC), owner-approved exception | In use: Idle, Walking, Fast Run (locomotion), Crouching Idle, Crouched Walking (crouch), Falling Idle (air), Dying, Pistol Idle and Shooting (upper-body layer). Imported but not wired: Walking Backwards, Left/Right Turn, Run To Stop, Jumping, Falling To Landing, Reloading, Pistol Walk, Sitting Idle | Humanoid retarget, 180° rotation offset |
| Cowboy – western 01 | ALTEREGO (Sketchfab) | CC BY 4.0 | Earlier Sheriff/Outlaw models, no longer placed in the scenes | Decimated, re-rigged, recolored Outlaw, long coat, second holster |
| Colt Navy revolver | Steven Jurriaans (Sketchfab) | CC BY 4.0 | All revolvers | Decimated (~14k tris), re-oriented, muzzle marker |
| Universal Animation Library 2 | Quaternius | CC0 | Skeleton and base poses; duel clips authored procedurally in Blender | — |
| House (glb), quaternius_house.glb | Quaternius (file name "quaternius_cc0-house-1085"; CC0 taken from the name, source page not yet confirmed) | CC0 | Background house at the street end, imported with glTFast | 19.7k tris |
| Barrels, crate, bucket, mud/plank textures, Qwantani Dusk HDRI | Poly Haven | CC0 | Props, sky | — |
| Buildings, mesas, cacti, UI icons, VFX sprites, all audio | Generated in this project | — | — | — |

**Rejected:** "Cowboy" black-coat model by Kefla (CC BY-NC-ND), Poly Molly "Free License" model.

### Added 2026-12-13
| Asset | Source | Licence | Use | Notes |
|---|---|---|---|---|
| 14 light crowd characters (`Characters/Cast/Eli` ... `Rider4`) | `Tools/CharacterBuilder` light mode, MakeHuman / MPFB | CC0 | Mission 01 citizens and Kane's road and camp men | About 10–11k triangles, 5–6 materials, 13 face blendshapes each; modern MakeHuman clothes recoloured (short skirts, short sleeves) |
| Valley meshes (`Art/Environment/Generated/*.asset`) | generated in `Editor/Wilderness.cs` | own work | pines, broadleaf trees, bushes, dead trees, rocks, road and path strips | low-poly, flat shaded |
| `gen_road.png`, `gen_forestfloor.png` | generated | own work | road and forest floor | |
| Footsteps (`Audio/Footsteps/*.ogg`, 20 files) | Kenney "Impact Sounds", kenney.nl/assets/impact-sounds | CC0 | Jack's steps: snow set = sand, grass set = forest, wood set = porches | recorded foley; the earlier synthesised steps did not sound real (owner, 2026-12-15) |
| Horse (`Art/Animals/Horse/Horse.fbx`) | Quaternius, poly.pizza/m/qvTrSG9pZF | CC0 1.0 | three saddle horses (Bess, Dusty, Ghost) | 2,182 triangles, 50 bones, 13 clips (Idle, Walk, Gallop, Eating used); Jack rides with the chair-sitting Mixamo clip and spread legs, there is no real riding clip |

## Missing for the planned campaign

| Need | Needed by | Source ideas (must be CC0 / CC-BY) |
|---|---|---|
| Wiring of the already imported take-off / landing, run-to-stop, turn-in-place, reload and aim-walk clips; a revolver in Jack's hand in the town scene | M01 | Clips are in the project (Mixamo); the revolver model is the duel one |
| NPC characters (townsfolk, bartender, deputy, Sarah, Daniel, Kane, Silas, Voss) | M01–M10 | More `Tools/CharacterBuilder` characters (MakeHuman, CC0), Quaternius packs, Kenney |
| Interior kit: house, saloon, sheriff's office, jail, church, mine | M01–M08 | Poly Haven (CC0) props, Kenney kits, Blender-built boxes |
| Wagons, carts, hitching posts, lamps, windmill, well, wanted posters | M01 | Poly Haven, Quaternius, Kenney |
| Horse + animations | M04 (optional) | Quaternius animals (CC0) |
| Real sound effects: gunshot, reload, footsteps, wind, ambience, horse | M01 onward | Freesound CC0 filter, Kenney audio, OpenGameArt CC0 |
| Western music loops | M01 onward | OpenGameArt / Incompetech-style CC0 or CC-BY (credit required) |
| Voice | Later | Text-only dialogue in the first version; no voice acting |
| Fonts | M01 | Google Fonts OFL (e.g. a western display face) |
| Documents and photograph textures | M01 | Generated in Blender / Texture generation, no third-party |

## Known asset issues
- The Outlaw coat texture has red patches; the Sheriff face texture is blocky.
- Revolver meshes are too heavy for several enemies on screen.
- Audio is entirely synthesised; replace with CC0 recordings before the first public build.
- Each new third-party file must be added to this table and `CREDITS.md` the day it is imported.
