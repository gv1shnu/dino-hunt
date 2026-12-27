> **Kept for reference.** This plan was written on 25 December 2026, before the game was built. Where it differs from [CONTINUATION.md](CONTINUATION.md), the README or the code, those are right.

# Dino Hunt build plan: Raptors vs Soldiers


Dino Hunt becomes a first-person game with three sides: Blue soldiers and Red soldiers race to steal eggs, and a raptor family hunts them both. The standard setup is people as soldiers against AI raptors, and people can also play the raptors. Desktop is the premium version, with a lighter web version anyone can open from a link. It is free to play, every asset is original, and matches are logged to train the AI.

## Choices to approve

**Set by Vishnu on 25 December 2026**

- Two soldier teams and one raptor family. All three sides can be multiplayer; the standard setup has AI raptors.
- Soldiers per team, number of eggs and number of raptors can be changed for each match.
- First-person camera, Valorant style, so raptor jumpscares happen in the player’s own view.
- Builds for web, macOS and Windows, with AAA-quality mechanics and graphics on desktop.
- No free models or asset packs. The current characters stay only as placeholders.
- Free to play until the game has traction.
- Everything in a match is logged to train AI.

**Going ahead with these unless Vishnu changes them**

| Choice | Plan | Why | Alternative |
| --- | --- | --- | --- |
| Match rules | Keep the current egg scoring and no respawns, and give raptors their own way to win | They already work in AI matches, and permanent death makes every pounce matter | Limited respawns, if waiting after death proves dull |
| Multiplayer | Private matches by join code; one player’s game hosts | No servers to pay for | Public matchmaking on rented servers, once there is traction |
| Watch-only AI mode | Keep it as a “Spectate” menu option | The AI research tools become the way to balance the sides | Remove it and simplify the code |

One thing costs money: original assets need Tripo’s Professional plan, [about $20 a month](https://tripo3d.ai/pricing), because the free plan cannot reliably supply riggable, private models. Everything else in the plan uses free tiers.

## What makes it different

Playable raptors against soldiers is not new, so the game has to win on how it feels.

| Game | What it already does | What it leaves open |
| --- | --- | --- |
| [Primal Carnage: Extinction](https://store.steampowered.com/app/321360) (2015) | Human team against player-controlled dinosaurs, including an egg-stealing mode; 84% positive from about 5,200 English reviews | It is over ten years old and spread across 17 classes and many modes |
| [Eggspedition](https://store.steampowered.com/app/3970880) (listed for 2026) | Co-op horror for up to 4: get the egg, get out, dinosaurs hunt you | Its page does not mention playing as the dinosaurs |

Dino Hunt’s own combination is:

1. **The stalk.** One predator, perfected, seen from inside both the hunter’s and the victim’s head.
2. **Three sides, one nest.** Your rivals want the same eggs, and the raptors want all of you.
3. **Play from a link.** Friends try it in a browser, then move to desktop for the full version.
4. **Raptors that learn.** AI trained on real matches gets better at hunting people.

### Why players come back

- **Replays from the other side:** after a jumpscare, watch it through the raptor’s eyes and save the clip to share.
- **Two games in one:** soldiers and raptors take different skills to master.
- **A map that shifts:** cover and routes are rearranged each match, so ambush spots are never memorised.
- **Earned looks:** raptor patterns and soldier gear unlocked by playing, never by paying for an advantage.

## The game today

The current game is a match you watch, not one you play. Two AI soldier teams, Blue and Red, raid a raptor nest for eggs while five neutral raptors attack both. It runs on Unity 6000.5.4f1 and deploys to the web on every push to `master`. This review is from reading the code; the game was not run.

**What carries over**

- The match logic is separate from the graphics, so the same rules can run for one player, for a host, or with no screen at all.
- AI decisions already sit behind one interface (`IAgentBrain`), which is where a human player can be swapped in.
- Eggs, weapons, raptor packs, line of sight, the event log and scoreboard all exist.
- The batch runner can play thousands of AI matches to check team balance.

**What has to change**

| Gap | What the code does now | What a played game needs |
| --- | --- | --- |
| Raptors are not a team | `Team` is Blue or Red, and raptors are a separate class with fixed behaviour | Raptors as a full third side, with every soldier and raptor controlled by a person or AI |
| No player control | Units only follow computed paths, and the only input moves the spectator camera | Direct movement that stops at walls and slides along them |
| Shots cannot miss | Any target in range and in sight is hit | Shots go where the player aims |
| World scale is off | A soldier is roughly 14 units tall but runs 11 units a second and shoots 45, about 1.4 m/s and 6 m at human size | Everything in metres, with a running speed and rifle range that feel right up close |
| Cover is too short | Cover blocks are 10 units tall, shorter than a soldier, and sight is checked from 1.2 units, about ankle height | Cover that hides you, with sight checked from the eyes |
| No menus, sound or networking | One scene that starts by itself | Menus, HUD, audio and online play |
| Tests do not run on push | The workflow builds and deploys only | Tests run before each deploy |

## The match

Blue and Red start at opposite ends and race to steal eggs from the nest in the middle, where the raptor family lives. Every number here is a starting value, to be tuned in AI-only matches and then in real play.

| Match setting | Default | Who can change it |
| --- | --- | --- |
| Soldiers per team | 5 | The player, or the host online |
| Eggs | 5 | The player, or the host online |
| Raptors | 5 | The player, or the host online |
| Raptors played by | AI | The host: AI only, or open to people |

|  | Blue and Red soldiers | Raptor family |
| --- | --- | --- |
| How to win | Have the most points when all eggs are banked or time runs out | Kill every soldier, or have more eggs left in the nest at the end than either team banked |
| Points | 3 for a fresh egg, 1 for taking one off a rival, 2 for banking a stolen one; none for kills | None |
| After death | Out for the match; watch through a teammate’s eyes | Out for the match, so the nest can be cleared |
| Attack | Rifle with limited ammo, and a sidearm that never runs out | Claw and bite at close range |
| Movement | Run, sprint, crouch behind cover | Faster run, and a pounce that closes distance |
| Senses | Sight, and a private team radio: one-button callouts for enemies, carriers, raptors and eggs, which only teammates hear | Scent shows nearby soldiers through cover, further if wounded |
| Special | Carrying an egg slows you; banking it heals you fully | Screech briefly reveals nearby soldiers, but gives away your position |
| Dropped eggs | Anyone can pick one up, including rivals | A raptor can carry one back to the nest |

- **Joining a side:** choose Blue, Red or, when the host allows it, Raptor. Auto-assign keeps Blue and Red even.
- **Empty slots:** AI fills them, so one person or a full lobby can play. If someone leaves, AI takes over their character.
- **Single-player:** you and AI teammates against the other soldier team and the raptors, with Easy, Normal and Hard settings that change AI reaction time, aim and teamwork.

### First person and jumpscares

All three sides play in first person. Soldiers see their arms and rifle with a crosshair; raptors see their snout and claws from a lower, faster viewpoint.

- **The jumpscare:** when a raptor pounces on a soldier who has not seen it, the soldier’s view is knocked round to the raptor’s open jaws for under a second, with a screech. It is earned by stalking, so it stays rare.
- **Fair play:** the soldier survives a pounce at full health and can fight back. A raptor that was in view gets a normal hit, with no view takeover.
- **Building dread:** raptor footsteps are silent, but tall grass moves, and a distant screech means one is hunting.
- **Comfort:** settings for field of view, camera shake and a reduced-jumpscare option.

## Quality bar

The way to reach AAA feel with a small project is to do very little, extremely well: one arena, one raptor, one soldier, one rifle. More content waits until those are excellent.

### Graphics

|  | Desktop | Web |
| --- | --- | --- |
| Target | 1440p at 60 frames a second on a mid-range gaming PC; 1080p at 60 on an M1 Mac | 1080p at 60 on a mid-range laptop |
| Models | Full detail, up to 80,000 triangles for the raptor | Reduced copies of the same models |
| Textures | 4K for characters, arms and rifle | 1K to 2K |
| Lighting | Baked bounce light, sharp near shadows, reflections on wet ground, drifting fog and light shafts | Baked light, simple shadows, basic fog |
| Effects | Muzzle flash, sparks, dust, wet mud, blood, grass that parts around bodies | Fewer particles |

The game stays on Unity’s Universal Render Pipeline (URP). Unity’s other pipeline, HDRP, [does not run on the web](https://docs.unity.com/en-us/engine/6000.7/manual/render-pipelines/choose-a-render-pipeline/feature-comparison) and [gets no new features](https://unity.com/topics/render-pipelines-strategy-for-2026). Tall grass hides raptors equally in both versions, so neither has an advantage.

### Mechanics

| Area | What “polished” means |
| --- | --- |
| Shooting | Learnable recoil, clear hit feedback, weighty reloads, shots that land where the crosshair was |
| Soldier movement | Instant start and stop, lean and crouch behind cover, a carried egg you can feel slowing you |
| Raptor movement | Speed that builds, tight turns at a cost, pounces you aim and can miss, low cover you can vault |
| Raptor behaviour | AI raptors stalk, wait, flank and break off when hurt, instead of running straight in |
| Sound | You can tell direction and distance by ear; silence is a warning |
| Response | Your own movement and shots show on the next frame, even online |

## How it works

People, AI and online friends all send the same commands into one match simulation, so a rule is written and tested once.

*Diagram: Single-player and multiplayer run the same match (how a match runs · one simulation, three kinds of player)*

Dashed boxes are used only in multiplayer\
You · Keyboard and mouse, · or a gamepad\
AI players · Soldier brain, raptor brain; · fill every empty slot\
Friends online · Join by code; send only · their button presses\
move, aim, attack, use\
Match simulation · Movement, hits, eggs, respawns and the winner are decided only here · Runs on your device alone, or on the host player's device in multiplayer\
positions and events\
Your screen · Tripo models, HUD, sound; · never changes the result\
Balance checks · Many AI-only matches, · run without graphics\
Friends' screens · Own movement shows at once, · then follows the host

Online play uses Unity’s Netcode for GameObjects and Relay, with web, Mac and Windows players in the same match. Relay [lets a browser act as host](https://docs.unity3d.com/Packages/com.unity.transport@2.5/manual/websockets.html), and its free tier covers an [average of 50 players online at once](https://unity.com/products/gaming-services/pricing) across a month. The host checks each shot against what the shooter saw, so aiming stays fair with lag. Because the host’s device decides the result, this suits friends rather than ranked play.

## Match data for training AI

Every match, single-player or online, saves one file that can rebuild the whole match.

| Recorded | Used for |
| --- | --- |
| Every player’s and AI’s commands on every tick: move, aim, attack, use | Teaching AI to play like people |
| Positions, health, eggs and what each player could see, 10 times a second | Training without replaying the match |
| Events: shots, hits, kills, pounces, screeches, deliveries, result | Balance and statistics |
| Map seed, rules version, game version, platform, team, person or AI | Sorting old data from new |

- **Where it goes:** the host uploads the file when the match ends, to Cloudflare R2, whose free tier holds [10 GB](https://developers.cloudflare.com/r2/pricing). At an estimated 1 MB or less a match, that is about 10,000 matches. Desktop builds also keep a local copy.
- **If the free space fills up:** uploads stop rather than cost money, and older files can be downloaded and cleared.
- **Privacy:** players get a random ID. Names, chat and addresses are not stored. A first-launch notice says matches train AI, with an off switch in Settings.
- **First use:** AI trained on this data replaces the hand-written AI only when it beats it in AI-only matches.

## Build phases

Each phase is one or more pull requests and ends with something you can try. Phase 3 is the quality gate: it proves the look and feel before the rest of the art is made.

| Phase | What gets built | Done when |
| --- | --- | --- |
| 1. Foundations | A match setup screen for soldiers, eggs and raptors; tests on every push; Mac and Windows builds next to the web one; world rescaled to metres; a small online connection test | Tests pass in the workflow, all three builds open, and a browser and a desktop on different networks see each other move |
| 2. Teams and rules | Raptors as a third side that a person or AI can control, the shared command system, match recording, wall collision, aimed shots, the raptor win rule, smarter raptor AI | Over 1,000 AI-only matches Blue and Red win equally often, within 5 points, and raptors win a fair share; and a recorded match replays to the same result |
| 3. Showpiece | One small area at final desktop quality: a soldier, a rifle, tall grass and a raptor that stalks and pounces, playable from both sides | Vishnu plays it on a Mac and says it looks and feels right. Nothing else gets made until it does |
| 4. Single-player | All abilities, HUD, main menu, team choice, difficulty, match upload, replay from the other side | You can play a full match as a soldier or a raptor, from menu to scoreboard, and its file arrives in storage |
| 5. Full art and sound | The rest of the arena, props, animations, effects and audio, in desktop and web versions | No placeholder or stock asset remains, and both versions meet the graphics targets |
| 6. Multiplayer | Host and join by code, lobby with team choice, AI fill-in, lag smoothing and fair hits, handling players who leave | Ten players on web, Mac and Windows finish a match across different networks, and it stays playable at 150 ms of lag |
| 7. Release polish | Settings, key rebinding, how-to-play, unlocks, balance from real matches, load time, trailer clips | New players understand their team’s goal without help, and most testers choose to play a second match |

The online connection is tested in phase 1 because it is the least certain part. If browser hosting fails there, the choice becomes a desktop host or a rented server before much is built on it.

## Tripo asset list

The list is 2 characters, 2 sets of first-person arms, 5 gameplay props, 14 environment pieces and their animations, all made for this game. First person puts the raptor’s face, the rifle and the arms right against the camera, so those get the most detail. The look is realistic: an overgrown, abandoned dinosaur research site at dusk, wet from rain.

### Characters

Blue and Red share one soldier body in team colours. Gear and skin variations keep teammates and raptors from looking identical.

| Model | Description | Triangles: desktop / web | Desktop texture | Rig |
| --- | --- | --- | --- | --- |
| Raptor | Feathered-crest velociraptor, about 1.8 m tall and 4 m long, sickle claws, jaw that opens; teeth, tongue and eyes that hold up filling the screen; 3 skin patterns | 80,000 / 20,000 | 4K body, 4K head | Non-human |
| Soldier | Field operative with vest, helmet and backpack, about 1.8 m tall, hands posed to hold a rifle; 3 gear colours | 60,000 / 15,000 | 4K | Human |
| Soldier arms (first person) | Gloved hands and forearms matching the soldier | 25,000 / 6,000 | 4K | Arms only |
| Raptor claws and snout (first person) | Cut from the raptor model, not made separately | 25,000 / 5,000 | Shared | Shared |

### Animations

All movement clips stay in place, because the game moves the character.

**Seen by other players**

| Raptor (12) | Soldier (13) |
| --- | --- |
| Idle, alert idle | Idle with rifle, crouch idle |
| Walk, run | Walk, run, sprint, crouch walk |
| Pounce: leap, land | Aim and fire, reload |
| Claw swipe, bite | Pick up egg, carry-egg run |
| Screech | Throw or point (radio ping) |
| Pick up egg with mouth | Hit reaction, death |
| Hit reaction, death |  |

**Seen in your own view**

| Raptor (4) | Soldier (6) |
| --- | --- |
| Claw swipe, bite | Idle, sprint |
| Pounce | Fire, reload |
| Screech | Carry egg one-handed |
|  | Pounced on: knocked down, shoving the raptor off |

### Gameplay props

Triangle and texture figures here and in the environment kit are for the web version. Desktop uses about four times the triangles and twice the texture size, and the rifle gets 40,000 triangles and a 4K texture because it is always on screen.

| Model | Description | Triangles | Texture |
| --- | --- | --- | --- |
| Rifle | Modern carbine, separate magazine for the reload | 4,000 | 1K |
| Sidearm | Compact pistol | 2,000 | 1K |
| Raptor egg | Speckled, about 30 cm, with a cracked version | 800 | 1K |
| Nest | Mud, bone and branch ring, about 4 m wide, 5 egg hollows | 6,000 | 2K |
| Extraction pad | Landing pad with crates, beacon and floodlight | 6,000 | 2K |

### Environment kit

The environment is a set of reusable pieces rather than one large model. The match can then rearrange them, and each keeps a simple box or cylinder for collision.

| Piece | Variations | Triangles each | Used for |
| --- | --- | --- | --- |
| Ruined lab building | 2 | 5,000 | Large blocks that break sight lines |
| Broken concrete wall | 2 | 1,000 | Cover on all three routes |
| Shipping container | 1 | 1,000 | Cover |
| Wrecked off-road vehicle | 1 | 5,000 | Cover and landmark |
| Supply crate stack | 1 | 1,000 | Cover near the pads |
| Large rock | 2 | 1,500 | Cover near the nest |
| Fallen tree trunk | 1 | 2,000 | Cover on the side routes |
| Jungle tree | 2 | 4,000 | Map edges and landmarks |
| Fern and tall-grass clump | 1 | 300 | Raptor hiding spots |
| Broken perimeter fence | 1 | 800 | Map boundary |

Ground materials (mud, grass, cracked concrete), sky, fog and lighting are made in Unity, not Tripo.

### Order and cost

1. **Raptor first.** It carries the jumpscare and is the hardest to animate, so it decides the approach for everything else.
2. **Soldier, arms, rifle, egg and nest,** which are on screen most of the time.
3. **Remaining props, then the environment kit.**

Tripo’s Professional plan has [3,000 credits a month, private models, commercial use and rig export](https://tripo3d.ai/pricing). One clean pass over this list is roughly 1,200–2,300 credits plus texturing, based on [Tripo’s listed prices](https://www.tripo3d.ai/product-doc/getting-started/pricing-credits). With retries, allow one to three months of the plan, then cancel it.

Tripo gives a strong starting model, not a finished one. Every asset also goes through these steps:

- **Clean-up in Blender:** fix the mesh, join the texture seams, make the web copy.
- **Rig and animation:** start from Tripo’s rig and clips, then hand-adjust timing and weight. The raptor needs the most work, since most ready-made clips are for humans.
- **Materials in Unity:** wet mud, skin, metal and glass that react to light.
- **Check in first person:** nothing is accepted from a render, only from inside the game.

Tripo does not make sound. The raptor’s screech, footsteps, gunfire and ambience need an original source, chosen before phase 3: recorded by us, made with a paid sound tool, or commissioned.

## Risks

| Risk | Plan |
| --- | --- |
| AAA quality is normally made by large teams over years | Keep the scope tiny, and use the phase 3 showpiece to judge honestly whether the bar is reachable before making the rest |
| Raptor animation is the hardest part to get right with AI tools | Make it first. If hand-adjusted clips still look wrong, the raptor’s clips are the one thing worth paying an animator for |
| Browser hosting: there is an [open bug on this exact Unity version](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/issues/4111) when a browser hosts a “distributed authority” session | Use the ordinary host mode instead, and prove it in phase 1 |
| Host leaves or switches browser tab: the match can stop for everyone | Suggest that a desktop player hosts, warn the host, and end the match cleanly |
| macOS blocks apps that are not registered with Apple; players must [allow it in System Settings](https://support.apple.com/bn-in/102445) | Show the steps on the download page. Removing the warning costs [$99 a year](https://flaviocopes.com/macos-open-anyway/), so it waits for traction |
| Three sides with changeable numbers are hard to balance | Balance the default 5, 5 and 5 first with AI-only matches, then adjust from recorded matches; other numbers are for fun |
| Recording players’ matches raises privacy duties, more so for children | Store no personal details, give notice and an off switch, and check the rules before a wide public launch |
| 4K art is too heavy for a browser download | Separate desktop and web versions of each asset, with a 60 MB target for the web build |

## Needed from Vishnu

- [ ] Phase 1: a free Unity Cloud project linked to the game, with Relay turned on
- [ ] Phase 1: someone with a Windows PC to open that build
- [ ] Before phase 3: Tripo connected on the Professional plan, about $20 a month
- [ ] Before phase 3: a choice of where original sound comes from
- [ ] Phase 4: a free Cloudflare account for match files

## Sources

- [dino-hunt repository](https://github.com/gv1shnu/dino-hunt), `master` at commit 3bd4d9a
- [Unity Transport: web support](https://docs.unity3d.com/Packages/com.unity.transport@2.5/manual/websockets.html)
- [Unity: Relay with Netcode for GameObjects](https://docs.unity.com/en-us/mps-sdk/tutorials/relay-and-ngo.md)
- [Unity multiplayer pricing](https://unity.com/products/gaming-services/pricing)
- [Netcode issue 4111](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/issues/4111)
- [Tripo rigging](https://developers.tripo3d.com/en/models/rig) and [animation](https://developers.tripo3d.com/en/models/animation)
- [Tripo pricing and credits](https://www.tripo3d.ai/product-doc/getting-started/pricing-credits)
- [Independent test of Tripo’s free plan](https://marcandrews.com/tripo-free-plan-2026-what-200-credits-and-13-models-get-you/)

* [Cloudflare R2 pricing](https://developers.cloudflare.com/r2/pricing)
* [Apple: opening apps safely](https://support.apple.com/bn-in/102445) and [cost of notarizing a Mac app](https://flaviocopes.com/macos-open-anyway/)

- Similar games: [Primal Carnage: Extinction](https://store.steampowered.com/app/321360), [Eggspedition](https://store.steampowered.com/app/3970880)
- [Unity render pipeline strategy for 2026](https://unity.com/topics/render-pipelines-strategy-for-2026) and [feature comparison](https://docs.unity.com/en-us/engine/6000.7/manual/render-pipelines/choose-a-render-pipeline/feature-comparison)
- [Tripo plans](https://tripo3d.ai/pricing)
