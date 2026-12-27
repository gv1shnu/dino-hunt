# Model sources

Working files for the game's own models. Unity doesn't read this folder; the game uses the copies under `Assets/`.
They are ordinary Git files, not Git LFS, so builds never download them.

| File | What it is |
| --- | --- |
| `raptor/raptor-trellis-original.glb` | The raptor's first shape, as it came out of TRELLIS.2 |
| `raptor/raptor-game.blend` | The game raptor: 22,000 triangles, skeleton and moves (Blender 5.3) |
| `raptor/Raptor-with-trot.fbx` | The game raptor with one more move, Trot: frames 1 to 23, 0.8 body lengths a second |
| `raptor/raptor-moves.png` | A picture of its moves |
| `scripts/` | The Blender Python scripts that made it |

Order of the raptor scripts: `rig.py` (cut the mouth, add the skeleton), `anim.py` (run and leap), `low.py` (fewer triangles, new
texture), `prep.py` (runs `anim2.py`, the game's moves, and saves the .blend), `fbx.py` (export for Unity). The others only make
pictures and film. They expect the original as `/tmp/rap/r.glb` and write to `/tmp/rap/`.

The run covers 0.925 body lengths per cycle; at any other speed the feet slide.

`../design/fallen-base-map-sketch.png` is the sketch the first level was built from. `../design/first-map-sketch.png` is an
earlier idea, an abandoned hatchery, that was dropped.
