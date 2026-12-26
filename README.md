# Dino Hunt

![A raptor leaps at the player on the fallen base](docs/media/dino-hunt-loop.webp)

Two squads of soldiers fight over a nest of eggs, and the raptors who laid them want them back.
You play one soldier, or one raptor of the pack; the computer plays everyone else.

**[Play in your browser](https://www.vishnugandarapu.in/dino-hunt/)** - free, nothing to install.

**Better graphics on Mac and Windows:** the same page has the downloads. The apps are not signed by a
company, so the first start needs one more step:

- Mac: open it once, then System Settings > Privacy & Security > Open Anyway.
- Windows: More info > Run anyway.

<!-- YOUTUBE LINK GOES HERE: replace this line with  **[Watch the trailer](https://youtu.be/...)**  -->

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
- TRELLIS by Microsoft (MIT licence) for the first shape of the soldier and the raptor.
- [GameCI](https://game.ci) (MIT licence) for the builds.
- The raptor, the soldiers, the base, the sounds and the effects are made for this game. No asset packs.
