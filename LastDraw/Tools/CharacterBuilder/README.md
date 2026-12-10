# Character builder

Generates the Last Draw cast (Jack, three outlaws, Silas) with Blender 4.5 and the MPFB extension
(MakeHuman base mesh and system assets, all CC0). Everything else (hat, hat band, star, gloves, belt,
bandana, vest paint, stubble, recolouring, the 13 face shape keys) is made by `build.py`.

    blender -b -P build.py -- <Name> <output folder> <preview prefix>

`chars.py` holds the look of each character, `expr.py` the face expressions (mixes of MakeHuman face units).
The output folder gets `<Name>.fbx`, `<Name>.json` (material slot order) and `Textures/`; copy it to
`Assets/Art/Characters/Cast/<Name>/` and run LastDraw > Configure Imported Assets, then rebuild both scenes.
