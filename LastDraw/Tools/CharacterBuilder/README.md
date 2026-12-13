# Character builder

Generates the Last Draw cast (Jack, three outlaws, Silas) with Blender 4.5 and the MPFB extension
(MakeHuman base mesh and system assets, all CC0). Everything else (hat, hat band, star, gloves, belt,
bandana, vest paint, stubble, recolouring, the 13 face shape keys) is made by `build.py`.

    blender -b -P build.py -- <Name> <output folder> <preview prefix>

`chars.py` holds the look of each character, `expr.py` the face expressions (mixes of MakeHuman face units).
The output folder gets `<Name>.fbx`, `<Name>.json` (material slot order) and `Textures/`; copy it to
`Assets/Art/Characters/Cast/<Name>/` and run LastDraw > Configure Imported Assets, then rebuild both scenes.

## Light crowd characters

A character with `light=True` in `chars.py` (townsfolk Eli, Martha, Clara, Amos, Billy, Hank, Gus, Bram, Tobias, Vance and Kane's riders
Rider1..Rider4) is built for crowds: low-poly eyes, no tongue, every part collapse-decimated (the face stays
denser; the 13 shape keys survive as point attributes through the decimation), about 10-11.5k triangles.
Brows, lashes and hair share one alpha atlas (`Hair`), eyes and teeth one texture (`Eyes`), so the model has
at most 6 material slots: Skin, Eyes, Hair, Suit, Boots, Props (no Props slot when there is no hat, belt or bandana).
Extra per-character switches: `hat`, `belt`, `bandana`, `gloves`, `vest` (False to leave out), `shoes`,
`flat` (0..1, washes logos and prints out of modern MakeHuman clothes), `budget` (triangle target per part).
The five main cast members are not light and build exactly as before.
