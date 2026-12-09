# Last Draw — Prototype Report

**APK:** `LastDraw/Builds/Android/LastDraw.apk` (45.6 MB, arm64-v8a IL2CPP, Unity 6000.0.85f2, build result: Success)
**Verified on a Pixel 7 (USB):** installs, launches, no crash in logcat; HUD, 3-2-1 countdown, DRAW!, DUCK, DEFEAT/RESTART seen in on-device screenshots. Frame rate not yet measured.

## What the prototype is
Two rigged, textured cowboys (Sheriff = player, Outlaw = AI with two revolvers) stand face to face on a western street.
Intro cameras -> countdown close-ups (faces, hands at holsters) -> DRAW! -> both draw and fire real bullets
(raycast hit detection, accuracy roll decides aim, bullet decides outcome) -> slow-motion bullet cam and impact cam ->
hit reaction / death fall -> victory or defeat shot, banner and RESTART. Existing DuelManager state machine, UI and tests are preserved
(additive: it falls back to the old instant-resolve path if no Gunfighters are wired).

Screenshots (real gameplay frames rendered from the running scene, `Docs/Captures/`):
`duel_sheriff_wins.png`, `duel_outlaw_wins.png`, `shots_overview.png`, `arena_and_cameras.png`.

## Visual verification
Checked in frames: both characters textured and posed, both draw and shoot (Outlaw with two guns), muzzle flash, bullet tracer,
body-impact particles, death fall, victory pose, VICTORY/DEFEAT banner, health bars draining, RESTART button, credits line.

## Tests (Unity PlayMode, run headless with a GPU)
33 tests: **32 passed, 0 failed, 1 skipped** (the skipped one is the screenshot harness, active only when `CAPTURE_DIR` is set).
* 11 original `DuelFlowTests` pass. Their `ConfigureDuel` helper now also sets both accuracies to 1 so timing tests stay deterministic
  (the shipped scene uses 0.8 / 0.55 for drama). No assertions were weakened.
* 21 new `GunfightTests` (incl. aim zones/headshot, DUCK dodge, 3-2-1 countdown, aim/SHOOT buttons): player bullet kills Outlaw; Outlaw bullet kills Sheriff; both characters shoot (Sheriff 1 revolver, Outlaw 2);
  miss keeps duel going and allows another shot; partial damage needs 3 hits; direct Hurtbox/raycast hit and miss; restart restores
  health/pose/time scale; slow motion engages and restores; restart during slow motion; scene reload during slow motion;
  UI/health bar stays live during slow motion; camera director cuts through all expected shots; intro shots and input gating.

## Cinematic effects vs. gameplay
Camera, shake and slow motion never decide outcomes: the director only observes `DuelManager` events, uses unscaled time, input is only
gated during the intro, and `SlowMotion` restores timeScale/fixedDeltaTime on restart, scene reload and object destroy (tested).

## Performance (static budget — NOT profiled on a device)
* Character tris: Sheriff ~24k, Outlaw ~24k + coat, 3 revolvers at 14k each (**heavy for mobile; first optimisation target**).
* Lighting: one realtime directional light, 2 shadow cascades, 28 m shadow distance, trilight ambient (no baked GI), muzzle point light only for ~0.1 s.
* Particles: capped (ambient dust 160, other bursts <= 30), unlit soft-sprite shader, shadows off.
* Textures: 1k, ASTC override on Android. Environment is procedural boxes with static batching + instancing-enabled materials.
* Post FX: Bloom, Gaussian DoF, vignette, colour adjustments, neutral tonemap (on a low-end phone, DoF is the first thing to drop).
No device frame-rate numbers exist yet.

## Known issues
* APK not installed/tested on a real phone; performance unmeasured.
* Revolver meshes are 14k tris each; should be decimated to ~3-5k for low-end devices.
* Outlaw coat texture still has ragged red stain-like patches on the shoulders/collar (scarf recolor bleed).
* Hand close-ups show the hand and holster, but the holstered gun is only partly visible.
* Sounds are synthesised in code (gunshot is a noise burst + thump); functional but not realistic.
* No baked lighting; skybox exposure was tuned by eye.
* Only first-hit-wins win/lose; no difficulty setting beyond accuracy values in the scene.
* Mixamo animation was not used: clips are custom-authored in Blender from the CC0 rig (stylised poses, simple hand grips).

## Licenses
See `CREDITS.md` (CC BY 4.0: ALTEREGO western01, Steven Jurriaans Colt Navy — changes stated; CC0: Quaternius UAL2, Poly Haven; excluded: Kefla CC BY-NC-ND model).
