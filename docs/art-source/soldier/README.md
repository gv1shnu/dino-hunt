# The soldier's source files

Unity doesn't read this folder. The game uses `Assets/DinoHunt/Art/Soldier/`, which `scripts/08_export.py` writes.
These are ordinary Git files, not Git LFS, so builds never download them.

| File | What it is |
| --- | --- |
| `soldier-original.glb` | The first shape, as it came out of TRELLIS |
| `soldier-game.blend` | The finished soldier (Blender 4.5): the original as `High`, the game model `Soldier`, the far model `SoldierFar`, the skeleton `Rig`, all 19 moves, and stand-ins for the rifle, pistol and egg. Its textures are inside the file |
| `scripts/` | The Python scripts that made it |

## The scripts, in order

They run with Blender's Python module: `pip install bpy==4.5.*` (it needs Python 3.11), then `python scripts/01_look.py` and so on.
They write to `work/` beside `scripts/`, which Git ignores.

1. `01_look.py`: pictures of the original
2. `02_clean.py`: joins the seams, drops loose bits, makes it 1.8 m tall. Writes `work/clean.blend`
3. `03_views.py`: pictures of the hands
4. `04_low.py`: the game model, the far model, and the blue, red and normal textures. Writes `work/low.blend`
5. `05_rig.py`: the skeleton and which bone moves what. Writes `work/rig.blend`
6. `06_try.py`: pictures of the main poses
7. `07_clips.py`: all the moves, and how far planted feet drift. Writes `work/anim.blend`
8. `08_export.py`: writes `Soldier.fbx`, `SoldierArms.fbx` (the first-person arms) and the textures into `Assets/`

Shared parts: `look.py` (scene and camera), `skel.py` (bones), `poses.py`, `moves.py` and `clips.py` (the moves).

To change only the moves, start at step 7: it needs `work/rig.blend`, so run steps 2, 4 and 5 once. To export again without
that, copy `soldier-game.blend` to `work/anim.blend` and the three textures from `Assets/DinoHunt/Art/Soldier/` to `work/`,
then run step 8.

## What has no source file

The rifle and pistol (`GunShapes.cs`), the fallen base (`Scripts/View/FallenBase/`) and every sound (`GameSounds.cs`) are made by
the game's own code when it starts. `../raptor/trot.py` makes the raptor's trot from `Raptor.fbx`.
