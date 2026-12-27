# Picking this up again

Read this first, then the **To do** list in the [main README](../README.md#to-do), which says what the current version needs.
Written 27 December 2026, after v0.1 went live.

## Where things stand

- **Dino Hunt is now a game people play**, in first person: Blue soldiers and Red soldiers steal eggs, one raptor family defends them. A person plays one of them, the computer plays the rest. It began as a match you only watch; "Watch an AI match" is still in the menu.
- **v0.1.0 is live** at https://www.vishnugandarapu.in/dino-hunt/, with downloads for Mac and Windows.
- **Continue on the branch `v0.2-wip`.** It holds everything in v0.1 plus the unfinished v0.2: the raptor's trot, a first match that teaches the game, the version number in the game, clearer pause and end screens, and the soldier's source files. All 234 tests passed. Its README has the newest To do list. Nobody has played the teaching match in the real game yet.
- **Demo video:** https://youtu.be/brlU8Y6j_qY
- **Not tested:** the Windows version on a real PC, slower computers, the real Safari browser.
- `GDD.md`, `RESEARCH.md`, `PYTHON.md` and the first part of `DECISIONS.md` were mostly written for the watch-only version. The match rules, determinism and batch tools in them still hold; "no human player" does not.

## What was decided

Vishnu's decisions of 25 to 27 December 2026. They come before anything older in `docs/`.

| Subject | Decision |
| --- | --- |
| Sides | Two soldier teams and one raptor family. All three can be played by people one day; the usual setup is soldiers against AI raptors |
| Camera | First person, Valorant style, so a raptor's leap lands in the player's own view |
| Order of work | A great single-player game against AI first, multiplayer later. Don't build anything that blocks multiplayer |
| Match setup | Soldiers per team, eggs and raptors can always be changed |
| Radio | Private to teammates. It never gives a player away to raptors or rivals |
| First level | A fallen military base, with open ocean on the other side |
| Quality | AAA quality for desktop. No free models or asset packs |
| Platforms | Web, Mac and Windows. Desktop has the better graphics |
| Cost | Free to make and to play until the game has traction |
| Match data | Everything in a match is logged, to train AI later. Desktop writes the logs; nothing is uploaded yet |
| Versions | Each release gets a new number in the game and its own demo video that shows the number |
| Repository | Stays private, so nothing public links to it. The website has the downloads |
| Credits | No AI attribution in commits, pull requests, code, the game or its pages |
| Testing | Play each version through properly before calling it done; mute the game in tests |

Chosen while building, and open to change: three rounds by default, soldier rounds of 75 seconds (90 on Easy), raptor rounds of 150 seconds.

## How a release works

1. Raise the version in Unity's Player settings and update the README's To do list.
2. Open a pull request to `master`. GitHub builds web, Windows and Mac. The first build after a long pause starts from scratch and can take about 45 minutes; that is not a hang.
3. Merge with **Squash and merge**. Merging puts the web version and both downloads on the live site. Changes to only `.md` files or `docs/` don't rebuild it.
4. Check the live game and both downloads, then publish the video.

The builds need the repository secrets `UNITY_EMAIL` and `UNITY_PASSWORD`, already set. Models and textures are in Git LFS: run `git lfs install` before cloning.

The Mac and Windows apps aren't signed, so both systems warn on the first start. Removing the Mac warning needs a paid Apple developer account.

## Rules for the code

- The match gives the same result for the same settings and seed. No `UnityEngine.Random` or `Time.deltaTime` in match logic. See `ARCHITECTURE.md`.
- People and AI send the same kind of commands into the match, through `IAgentBrain`. Multiplayer should plug in there.
- `MatchConfig` is also saved in the scene. A new default in code doesn't reach the scene until it is changed there too.
- Measure balance with many simulated matches, and check that simulated players aren't stuck on corners: that once gave wrong win rates.

Win rates in simulated matches on the fallen base, Easy, as a soldier: a new player wins 40 to 49% and an average one 62 to 63%. The random arena is much harder.

## Models

`art-source/` holds the originals (the soldier's are on `v0.2-wip`), so the models can be changed without starting over. See [its README](art-source/README.md).

**Licence, to settle before the game earns money:** the raptor and soldier shapes came from TRELLIS.2 (MIT). Its texture step uses nvdiffrast, which NVIDIA licenses for research and non-commercial use only (checked 26 December 2026). The raptor's colours were baked again in Blender but still come from that step. Paint or bake new textures from another source first.

What was tried: Tripo's free plan makes public models with no commercial use, so nothing from it is in the game. Its raptor was bulkier than the one we use, and its automatic rig gave the raptor a human skeleton. The free TRELLIS.2 demo on Hugging Face makes about one model a day.

## Known problems

Version 0.1:

- The pause menu and end table are hard to read (fixed on `v0.2-wip`).
- Soldiers start behind a sandbag wall, so holding only W gets a new player stuck until they step sideways.
- Soldiers' feet slide 7 to 10%.
- Names overlap the radio boxes when watching an AI match.

## For multiplayer later

The plan is in [BUILD-PLAN.md](BUILD-PLAN.md): private matches by join code, one player's game hosts, Unity Netcode for GameObjects with Relay. Use its ordinary client and server mode, not "distributed authority", which had an open bug with browser hosts on this Unity version ([issue 4111](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/issues/4111)).
