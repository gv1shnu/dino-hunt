# Dino Hunt

![Unity](https://img.shields.io/badge/unity-6-222222)
![C#](https://img.shields.io/badge/C%23-scripts-68217A)
![Rendering](https://img.shields.io/badge/rendering-URP-0B7285)
![Platforms](https://img.shields.io/badge/platforms-WebGL%20%7C%20macOS%20%7C%20Windows-blue)
![Deploy](https://img.shields.io/badge/deploy-GitHub%20Actions-2088FF)

![A raptor leaps at the player on the fallen base](docs/media/dino-hunt-loop.webp)

Two squads of soldiers fight over a nest of eggs, and the raptors who laid them want them back.
You play one soldier, or one raptor of the pack; the computer plays everyone else.

**[Play in your browser](https://www.vishnugandarapu.in/dino-hunt/)** - free, nothing to install.

**Better graphics on Mac and Windows:** the same page has the downloads. The apps are not signed by a
company, so the first start needs one more step:

- Mac: open it once, then System Settings > Privacy & Security > Open Anyway.
- Windows: More info > Run anyway.

**[Watch the v0.1 demo](https://youtu.be/brlU8Y6j_qY)**

## The game

- Three sides: Blue team, Red team and one raptor family. Take any of them.
- A round is won by the side with the most eggs: carried home by a team, or kept by the raptors.
- Raptors hunt as a pack. They stalk through tall grass, come from the side, and leap.
- Teammates with a mind of their own: one stays close, two go for an egg, and they tell you what they see.
  Three orders: follow me, hold here, get an egg.
- Rivals who go round the side, lie in wait for whoever carries an egg, and fall back when outnumbered.
- A fallen military base by the sea, in rain and evening light, or a random arena.
- Choose the number of soldiers, eggs, raptors and rounds, and one of three difficulties.
- Or just watch a match the computer plays against itself.

![A raptor in the evening light](docs/media/dino-hunt-raptor.jpg)

## Controls

| Soldier | |
| --- | --- |
| W A S D | Run |
| Shift | Walk quietly |
| Mouse | Aim, left button to shoot |
| R | Reload |
| E | Pick up an egg |
| G | Drop the egg |
| 1, 2, 3 | Orders: follow me, hold here, get an egg |
| Esc | Pause |

| Raptor | |
| --- | --- |
| W A S D | Run |
| Shift | Charge |
| C | Stalk, hard to see |
| Mouse | Look, left button to bite |
| Space or right button | Leap |
| R | Roar |
| Esc | Pause |

## How it works

- The match runs on its own, in fixed steps, and knows nothing about pictures or sound. The same settings and seed always give the same match.
- People and computer players send the same kind of commands into the match, so either can take any side.
- Soldiers only know what they see, hear or are told over their team's radio.
- The base, the guns and every sound are made by code when the game starts. The raptor and the soldiers are 3D models.
- Whole matches can run without a screen, which is how the difficulty levels were measured.

More in [docs](docs/README.md): [how the code is built](docs/ARCHITECTURE.md), [why things are the way they are](docs/DECISIONS.md)
and [running many matches at once](docs/BATCH.md).

## Known limits

- One player only. There is no multiplayer yet.
- The Windows version has not been tried on a real Windows PC, and Safari has not been tested.
- It needs a keyboard and mouse, so it does not suit phones.
- Soldiers' feet still slide a little.
- You start behind a sandbag wall: step sideways first.
- The random arena is much harder than the fallen base.

## Next

Version 0.2 is on the branch [`v0.2-wip`](https://github.com/gv1shnu/dino-hunt/tree/v0.2-wip): a first match that teaches the game, a trot for the
raptor, and clearer pause and end screens. After that: a fairer random arena, more maps, and multiplayer later.

## Working on it

You need Unity 6000.5.4f1 (with the Web or desktop build support you want) and [Git LFS](https://git-lfs.com),
which holds the models and textures.

1. Run `git lfs install` once, then clone the repository. If models are missing, run `git lfs pull`.
2. Open the folder in Unity Hub, then the scene `Assets/DinoHunt/Scenes/Arena.unity`, and press Play.

Tests: Window > General > Test Runner > EditMode > Run All, or without opening the editor:

```bash
/Applications/Unity/Hub/Editor/6000.5.4f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics \
  -projectPath . -runTests -testPlatform EditMode -testResults results.xml
```

The match itself (`Assets/DinoHunt/Scripts/Core`, `Sim`) knows nothing about pictures or sound, and the
same settings and seed always give the same match. `Scripts/View` shows it. The desktop versions write a
log of every match, from which it can be replayed.

A pull request to master builds the web, Windows and Mac versions. A push to master also puts them on the website.

## Credits

- [Unity 6](https://unity.com) with its Universal Render Pipeline, Input System and uGUI packages, under Unity's own licences.
- [Blender](https://www.blender.org) for the models, their skeletons and their movements.
- [TRELLIS.2](https://github.com/microsoft/TRELLIS.2) by Microsoft (MIT licence), an AI tool, for the first shape and colours of the soldier and the raptor.
- [GameCI](https://game.ci) (MIT licence) for the builds.
- The raptor, the soldiers, the base, the sounds and the effects are made for this game. No asset packs.

## Licence

There is no open licence yet. You are welcome to play the game and read the code; please ask before reusing any of it.

The raptor and soldier textures need extra care: one tool behind them, NVIDIA's nvdiffrast, is licensed for non-commercial use only.
They will be redone before the game earns any money.
