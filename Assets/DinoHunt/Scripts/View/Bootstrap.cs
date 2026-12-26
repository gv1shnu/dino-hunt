using System;
using System.Collections.Generic;
using System.IO;
using DinoHunt.Arena;
using DinoHunt.Batch;
using DinoHunt.Core;
using DinoHunt.Logging;
using DinoHunt.Sim;
using Unity.AI.Navigation;
using UnityEngine.AI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DinoHunt.View
{
    /// <summary>
    /// Entry point for a played (rendered) match. Configures the fixed timestep, builds the
    /// greybox, bakes the NavMesh, and shows the match setup screen over the arena. Once the player
    /// presses Start it plays the match round by round: it spawns the agent views (art models, or capsules
    /// as fallback) and drives the round's Simulation from FixedUpdate. Each rendered frame it copies sim
    /// state onto the view transforms. Between rounds only the units are replaced; the map stays.
    /// Going back to setup reloads the scene, so every match starts from a clean slate.
    ///
    /// Deliberately thin: it hosts and visualizes the Simulation but contains no game logic,
    /// so the exact same Simulation can be driven headless in batch mode without this class.
    /// </summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        [SerializeField] private MatchConfig config = new MatchConfig();
        [SerializeField] private ArenaLayout layout = new ArenaLayout();

        [Tooltip("Replay config.seed every match instead of rolling a fresh one. Turn on to reproduce a match from its log.")]
        [SerializeField] private bool useConfigSeed;

        [Tooltip("Uniform scale of the agent capsules. Bumped up so agents read from the top-down camera; purely cosmetic.")]
        [SerializeField] private float agentVisualScale = 7.5f;

        [Tooltip("Uniform scale of the egg spheres. Cosmetic; smaller than agents.")]
        [SerializeField] private float eggVisualScale = 1.8f;

        [Tooltip("Uniform scale of the raptor capsules. Larger than agents (GDD).")]
        [SerializeField] private float raptorVisualScale = 10.8f;

        [Tooltip("Tracer bullet travel speed (units/second). Cosmetic only.")]
        [SerializeField] private float bulletSpeed = 160f;

        [Tooltip("Tracer bullet thickness in units.")]
        [SerializeField] private float bulletThickness = 0.35f;

        [Header("Art models (empty prefab = greybox capsule)")]
        [SerializeField] private SoldierSlot soldierModel = new SoldierSlot();
        [SerializeField] private UnitModelSlot raptorModel = new UnitModelSlot { moveClipSpeed = 10f };

        [Tooltip("NavMesh wall clearance (agent radius) in world units. Keeps paths far enough from cover that the soldier and raptor models don't clip into it.")]
        [SerializeField] private float navClearance = 4f;

        [Tooltip("Seconds between commentary situation reports. Keeps the audience oriented during quiet stretches; 0 disables.")]
        [SerializeField] private float commentaryReportInterval = 20f;

        private float _nextReportTime;

        /// <summary>The round being played. Null until the player starts the match from the setup screen.</summary>
        public Simulation Simulation { get; private set; }

        private Match _match;
        private PlayerSide? _playAs;
        private bool _roundClosed;
        private Transform _unitsRoot; // everyone and everything of the current round
        private IntentOverlay _intents;
        private ChatterOverlay _chatter;

        private ArenaPoints _points;
        private int _navAgentType;
        private Transform _arenaRoot;
        private SpectatorCamera _camera;

        private readonly List<Transform> _agentViews = new List<Transform>();
        private readonly List<Transform> _agentGuns = new List<Transform>();
        private readonly List<Transform> _eggViews = new List<Transform>();
        private readonly List<Transform> _raptorViews = new List<Transform>();
        private readonly List<SoldierModel> _agentModels = new List<SoldierModel>();
        private readonly List<float> _lastHealth = new List<float>();
        private readonly List<UnitModel> _raptorModels = new List<UnitModel>();
        private readonly List<float> _lastAgentCooldown = new List<float>();
        private readonly List<float> _lastRaptorCooldown = new List<float>();
        private readonly List<bool> _raptorLeapt = new List<bool>();
        private const float LeapDistance = 15f, BodyStays = 8f; // units: a leap at full charge comes down with the prey in reach; seconds
        private static readonly Quaternion ReloadTilt = Quaternion.Euler(-78f, 0f, 0f); // gun raised while reloading
        private JsonlFileSink _logSink;
        private JsonlFileSink _snapshotSink;
        private MatchNarrator _narrator;
        private PersonView _player; // null = nobody plays, only AI
        private bool _playing;
        private Vector3[] _raptorAside; // how far packmates are drawn from where they are, for whoever plays a raptor
        private Vector3[] _agentWas, _raptorWas; // positions one tick ago, to draw smoothly between ticks

        private void Awake()
        {
            // Fixed timestep for all simulation. FixedUpdate now fires at exactly config.fixedDeltaTime.
            Time.fixedDeltaTime = config.fixedDeltaTime;
            Application.runInBackground = true;

            // Rolled before the arena is built, because the arena and the simulation must share it. Each
            // match reloads the scene, so this runs once per match.
            if (!useConfigSeed) config.seed = MatchSeed.FromTime(DateTime.UtcNow.Ticks);

            _camera = GetOrCreateCamera();
            layout.map = WalkRequested ? ArenaMap.FallenBase : MatchSetupPrefs.LoadMap();
            BuildArena();
            // Off until the match starts, so clicking the setup screen doesn't drag the view. Added
            // now because the web page messages it as soon as the cursor enters the canvas.
            _camera.gameObject.AddComponent<FreeCameraController>().enabled = false;

            if (WalkRequested)
            {
                WalkMap(MatchSetupPrefs.Load(), !Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer);
                return;
            }
            MatchSetupScreen.Show(MatchSetupPrefs.Load(), layout.map, MatchSetupPrefs.LoadSide(), (setup, side, learn) => StartMatch(setup, side, learn), setup => StartMatch(setup),
                ChangeMap, setup => WalkMap(setup, true));
        }

        // "?walk" in the web address or -walk on the command line goes straight into the fallen base on foot,
        // once: BACK TO SETUP then shows the setup screen as usual.
        private static bool _walked;
        private static bool WalkRequested => !_walked &&
            (Application.absoluteURL.Contains("?walk") || Array.IndexOf(Environment.GetCommandLineArgs(), "-walk") >= 0);

        private void BuildArena()
        {
            var arena = new ArenaBuilder(layout);
            arena.Build(config.seed);
            _arenaRoot = arena.Root;
            _navAgentType = BakeNavMesh(arena.Root);

            // Use the RESOLVED layout — procedural variation may have changed the arena for this seed,
            // and the waypoints must match the geometry that was actually built.
            _points = ArenaGeometry.MakePoints(arena.ResolvedLayout);
            _camera.ShowSky = OnBase;
            BaseLook.SetUp(_camera.GetComponent<Camera>(), OnBase);
            _camera.Frame(arena.NestCenter, arena.HalfX, arena.HalfZ);

            // Behind the setup screen the base is seen from the ground, as a soldier leaving camp sees it.
            Vector3 eye = FallenBaseMap.ToWorld(19.8f, 51.5f, 2.6f);
            _camera.HoldView(OnBase ? new Pose(eye, Quaternion.LookRotation(FallenBaseMap.ToWorld(46f, 46.5f, 3.4f) - eye)) : (Pose?)null);
        }

        private bool OnBase => layout.map == ArenaMap.FallenBase;

        /// <summary>The player picked another map on the setup screen: swap the arena behind it.</summary>
        private void ChangeMap(ArenaMap map)
        {
            MatchSetupPrefs.SaveMap(map);
            _arenaRoot.gameObject.SetActive(false); // gone now; Destroy only acts at the end of the frame
            Destroy(_arenaRoot.gameObject);
            NavMesh.RemoveSettings(_navAgentType);
            layout.map = map;
            BuildArena();
        }

        private const float PersonEyes = 1.65f * FallenBaseMap.UnitsPerMetre; // both maps are played at the same scale

        private void WalkMap(MatchSetup setup, bool captureNow)
        {
            MatchSetupPrefs.Save(setup);
            _walked = true;
            for (int i = 0; i < setup.Eggs; i++) // where a match would put them, to look at
            {
                float angle = i / (float)setup.Eggs * Mathf.PI * 2f;
                MakeEgg(_arenaRoot, _points.Nest + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (_points.NestRadius * 0.45f));
            }
            if (OnBase)
                WalkRaptors.Show(raptorModel, RaptorSize, config.raptorSpeed, config.raptorChargeSpeed,
                    new NavMeshPathfinder(NavClearance * 2f, _navAgentType), OnGround);
            FirstPersonWalk.Begin(_camera.GetComponent<Camera>(), _points.BlueBase, _points.Nest, PersonEyes, 0.8f,
                config.agentSpeed, _points.GroundHeight, captureNow, ReloadScene);
        }

        private static void ReloadScene() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        /// <summary>Drawn position of something at a simulated spot. The simulation walks on flat ground.</summary>
        private Vector3 OnGround(Vector3 p) => _points.GroundHeight == null ? p : p + Vector3.up * _points.GroundHeight(p);

        // The models are drawn several times life size on the random arena, to read from above. The base
        // is seen at eye level, and so is any map by a player, so there they get their real size: a 1.8 m soldier, a 5 m raptor.
        private bool LifeSize => OnBase || _playing;
        private float SoldierSize => LifeSize ? 1.8f * FallenBaseMap.UnitsPerMetre / (agentVisualScale * 2f) : 1f;
        private float RaptorSize => LifeSize ? 5f * FallenBaseMap.UnitsPerMetre / RaptorModelLength : 1f;
        private float EggSize => LifeSize ? 0.5f : 1f;
        private const float PreyBrightness = 1.2f; // a raptor picks out soldiers a little better than a person does
        private const float RaptorModelLength = 23.4f;

        /// <param name="playAs">The side a person joins, or null for a match of AI only.</param>
        /// <param name="learn">Not the match set up, but the small one that teaches how to play.</param>
        private void StartMatch(MatchSetup setup, PlayerSide? playAs = null, bool learn = false)
        {
            MatchSetupPrefs.Save(setup);
            _playing = playAs.HasValue;
            if (_playing)
            {
                MatchSetupPrefs.SaveSide(playAs.Value);
                _points.EyeHeight = PersonEyes; // the random arena looks on from lower down
            }
            _learning = learn;
            if (_playing && !learn) MatchSetupPrefs.SaveKnows(playAs.Value);
            config = (learn ? MatchSetup.FirstMatch : setup).ApplyTo(config, _playing);
            if (learn) config.challenge = ChallengeConfig.ForFirstMatch();
            _camera.HoldView(null);

            // Disk logging is a desktop/editor concern. On a WebGL build the Emscripten
            // filesystem is in-memory and never synced back to the browser, so a per-event
            // log would only burn memory writing a file the player can never retrieve. Skip
            // it there; the live narrator below still receives every event for commentary.
#if UNITY_WEBGL && !UNITY_EDITOR
            _logSink = null;
            _snapshotSink = null;
#else
            _logSink = CreateLogSink(config.seed, "jsonl");
            _snapshotSink = config.logStateSnapshots ? CreateLogSink(config.seed, "snapshots.csv") : null;
#endif
            _playAs = playAs;
            _match = new Match(config, _points, new NavMeshPathfinder(NavClearance * 2f, _navAgentType), new RaycastLineOfSight(),
                _logSink, _snapshotSink, MatchReplay.Settings(config, layout, "navmesh"), Application.version);
            if (soldierModel.HasModel || raptorModel.HasModel) EnsureModelLighting();
            _board = _camera.gameObject.AddComponent<ScoreboardOverlay>();
            _board.Init(_match, NameOf, playAs.HasValue ? playAs.Value.ToString().ToLowerInvariant() : null);
            _bites = _kills = 0;

            StartRound();

            Debug.Log($"[DinoHunt] Match started. seed={config.seed} dt={config.fixedDeltaTime:F5} " +
                      $"teamSize={config.teamSize} agents={Simulation.Agents.Count} rounds={_match.Rounds} " +
                      $"eggs={config.eggCount} raptors={config.raptorCount} timer={config.matchTimerSeconds}s");
            if (_logSink != null)
                Debug.Log($"[DinoHunt] Event log: {_logSink.Path}");
            if (_snapshotSink != null)
                Debug.Log($"[DinoHunt] Training snapshots: {_snapshotSink.Path}");
        }

        /// <summary>Everyone back at camp, a full nest, and the clock at zero.</summary>
        private void StartRound()
        {
            ClearRound();
            _narrator = new MatchNarrator(config.raptorCount > 0); // live radio and commentary
            PlayerBrain brain = !_playing ? null : PlaysRaptor ? PlayerBrain.ForRaptor() :
                new PlayerBrain(PlayerBrain.IdFor(_playAs == PlayerSide.Blue ? Team.Blue : Team.Red, config.teamSize));
            bool wasSwapped = _match.Swapped;
            Simulation = _match.NextRound(brain, _narrator);
            if (_match.Swapped != wasSwapped) ChangeCampColors();
            _roundClosed = false;
            _nextReportTime = 0f;
            _agentWas = new Vector3[Simulation.Agents.Count];
            _raptorWas = new Vector3[Simulation.Raptors.Count];
            _raptorAside = new Vector3[Simulation.Raptors.Count];
            RememberPlaces();
            Simulation.ShotFired += OnShotFired;
            _unitsRoot = new GameObject("Round " + _match.Round).transform;
            SpawnAgentViews();
            SpawnEggViews();
            SpawnRaptorViews();

            Simulation.Start();
            if (_playing)
            {
                if (_player == null)
                {
                    var eyes = _camera.GetComponent<Camera>();
                    Func<Raptor, Vector3> place = r => OnGround(RaptorPlace(r, r.Position));
                    _player = PlaysRaptor
                        ? RaptorView.Begin(eyes, raptorModel, RaptorSize, place, ReloadScene)
                        : (PersonView)PlayerView.Begin(eyes, soldierModel, _playAs == PlayerSide.Blue, place, ReloadScene);
                    _player.BodyChanged += HideOwnBody;
                    _player.Teaches = _learning;
                }
                _firstBody = brain.AgentId;
                _player.Enter(_match, brain, _narrator);
                HideOwnBody();
            }
            else WatchFromAbove();
        }

        /// <summary>The one the person plays is seen from inside.</summary>
        private void HideOwnBody() =>
            (PlaysRaptor ? _raptorViews[Simulation.PlayedRaptor.Id] : _agentViews[(Simulation.Player ?? Simulation.Agents[_firstBody]).Id]).gameObject.SetActive(false);

        private ScoreboardOverlay _board;
        private int _bites, _kills, _firstBody = -1;

        private bool _learning;
        private bool PlaysRaptor => _playAs == PlayerSide.Raptors;

        private void ClearRound()
        {
            if (Simulation == null) return;
            Simulation.ShotFired -= OnShotFired;
            Destroy(_unitsRoot.gameObject);
            _agentViews.Clear(); _agentGuns.Clear(); _agentModels.Clear(); _lastHealth.Clear(); _lastAgentCooldown.Clear();
            _raptorViews.Clear(); _raptorModels.Clear(); _lastRaptorCooldown.Clear(); _raptorLeapt.Clear();
            _eggViews.Clear();
        }

        /// <summary>The round has just ended: count it, then either pause and go on, or show how the match went.</summary>
        private void CloseRound()
        {
            _roundClosed = true;
            RoundResult result = _match.EndRound();
            Debug.Log($"[DinoHunt] Round {result.Number} over: {result.Stats.Winner ?? "draw"}, eggs {result.Stats.BlueEggs}-{result.Stats.RedEggs}, " +
                      $"{result.Stats.DurationSeconds:F0}s, {result.Stats.EndReason}");
            _bites += Simulation.PersonBites;
            _kills += Simulation.PersonKills;
            if (PlaysRaptor) _board.SetDeeds(RoundBreak.Deeds(_bites, _kills));
            if (_learning) MatchSetupPrefs.SaveKnows(_playAs.Value);
            if (_match.Over) ShowEndMenu();
            else RoundBreak.Show(_match, result, NameOf, PlaysRaptor ? RoundBreak.Deeds(Simulation.PersonBites, Simulation.PersonKills) : null, StartRound);
        }

        /// <summary>Each camp shows its team's colour: flags on the fallen base, a painted floor in the random arena.</summary>
        private void ChangeCampColors()
        {
            BaseScenery.ShowCamps(_arenaRoot, _match.Swapped);
            Transform blue = _arenaRoot.Find("BlueBase"), red = _arenaRoot.Find("RedBase");
            if (blue == null || red == null) return;
            Renderer a = blue.GetComponent<Renderer>(), b = red.GetComponent<Renderer>();
            (a.sharedMaterial, b.sharedMaterial) = (b.sharedMaterial, a.sharedMaterial);
        }

        private string NameOf(string logId)
        {
            foreach (Agent a in Simulation.Agents)
                if (logId == (a.Team == Team.Blue ? "blue_" : "red_") + a.Id) return a.Id == _firstBody ? "You" : a == Simulation.Player ? a.Name + " (you)" : a.Name;
            return logId;
        }

        private void WatchFromAbove()
        {
            _camera.GetComponent<FreeCameraController>().enabled = true;

            if (_intents == null) _intents = _camera.gameObject.AddComponent<IntentOverlay>();
            _intents.Init(_camera.GetComponent<Camera>(), Simulation.Agents, Simulation.Raptors);

            if (_chatter == null) _chatter = _camera.gameObject.AddComponent<ChatterOverlay>();
            _chatter.Init(_narrator);
        }

        private void FixedUpdate()
        {
            if (Simulation == null) return;
            _player?.BeforeStep();
            _outFor = Simulation.PersonIsOut ? _outFor + Time.fixedDeltaTime : 0f;
            for (int steps = _outFor > SeesTheEnd ? HurrySteps : 1; steps > 0; steps--)
            {
                RememberPlaces();
                Simulation.Step();
            }
            _player?.AfterStep();
        }

        // With their whole side down there is nothing left for a person to do, so the rest of the round goes by fast.
        private const float SeesTheEnd = 5f;
        private const int HurrySteps = 6;
        private float _outFor;

        private void RememberPlaces()
        {
            for (int i = 0; i < _agentWas.Length; i++) _agentWas[i] = Simulation.Agents[i].Position;
            for (int i = 0; i < _raptorWas.Length; i++) _raptorWas[i] = Simulation.Raptors[i].Position;
        }

        private const float PreyRoom = 4.6f;

        /// <summary>A soldier is drawn no closer to a raptor's eyes than this, or its gun would fill the whole view.</summary>
        private Vector3 PreyPlace(Vector3 at)
        {
            if (!(_player is RaptorView) || !_player.Ready || !_player.Alive) return at;
            Vector3 away = at - _player.Place; away.y = 0f;
            float far = away.magnitude;
            return far >= PreyRoom || far < 0.01f ? at : at + away * (PreyRoom / far - 1f);
        }

        /// <summary>A raptor is drawn no closer than its own length allows, or its head would be inside the player's.</summary>
        private Vector3 RaptorPlace(Raptor raptor, Vector3 at) =>
            _player is PlayerView && _player.Ready && _player.Alive ? HitZones.RaptorPlace(at, _player.Place) : at;

        private void Update()
        {
            if (Simulation == null) return; // still on the setup screen

            var agents = Simulation.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var view = _agentViews[i];
                if (view == null) continue; // body already removed

                var agent = agents[i];
                if (!agent.IsAlive)
                {
                    _agentModels[i]?.Die();
                    Destroy(view.gameObject, _agentModels[i] != null ? BodyStays : 0f);
                    _agentViews[i] = null;
                    continue;
                }

                view.position = OnGround(PreyPlace(Vector3.Lerp(_agentWas[i], agent.Position, PersonView.Blend)));
                if (agent.Facing.sqrMagnitude > 1e-6f)
                    view.rotation = Quaternion.LookRotation(agent.Facing);

                // Raise the gun while reloading (mag of 30 -> a reload every 30 rounds).
                var gun = _agentGuns[i];
                if (gun != null)
                {
                    Quaternion target = agent.Weapon.IsReloading ? ReloadTilt : Quaternion.identity;
                    gun.localRotation = Quaternion.Slerp(gun.localRotation, target, Time.deltaTime * 10f);
                }

                // A jump in weapon cooldown means a shot was fired this frame.
                float cd = agent.Weapon.Cooldown;
                bool fired = cd > _lastAgentCooldown[i] + 1e-4f;
                _lastAgentCooldown[i] = cd;
                SoldierModel model = _agentModels[i];
                if (model == null) continue;
                WeaponState w = agent.Weapon;
                model.HasEgg = agent.CarriedEgg != null;
                model.Reloading = w.IsReloading ? 1f - w.ReloadTimer / w.Active.reloadTime : -1f;
                model.AimAt = Simulation.Clock.Time - agent.AimedLast < LowersGun ? AimedPlace(agent.AimedAt) : null;
                if (fired) model.Fire();
                if (agent.Health < _lastHealth[i] - 1f) model.Hurt();
                _lastHealth[i] = agent.Health;
            }

            SyncEggViews();
            SyncRaptorViews();
            UpdateCommentaryReport();

            if (!Simulation.IsRunning && !_roundClosed) CloseRound();
        }

        private const float LowersGun = 1.2f; // seconds after it last aimed at something

        private Vector3? AimedPlace(object at) =>
            at is Agent a ? OnGround(a.Position) + Vector3.up * (1.3f * SoldierMetre) :
            at is Raptor r ? OnGround(r.Position) + Vector3.up * (1.2f * SoldierMetre) : (Vector3?)null;

        /// <summary>World units in one metre of a soldier.</summary>
        private float SoldierMetre => agentVisualScale * 2f / 1.8f * SoldierSize;

        /// <summary>The button under the scoreboard that leads back to the setup screen.</summary>
        private void ShowEndMenu()
        {
            Canvas canvas = MenuUi.CreateCanvas("EndMenu");
            Button back = MenuUi.Button(canvas.transform, "BackToSetupButton", MenuUi.BottomMiddle, new Vector2(0f, 24f),
                new Vector2(240f, 46f), "BACK TO SETUP", 18, ReloadScene);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(back.gameObject);
        }

        /// <summary>
        /// Feed the commentator the live state of the whole match at intervals. Event-driven chatter
        /// alone leaves long silences while agents cross the map; this keeps the observer oriented.
        /// Read-only — the simulation never learns this happened.
        /// </summary>
        private void UpdateCommentaryReport()
        {
            if (_narrator == null || commentaryReportInterval <= 0f) return;
            if (!Simulation.IsRunning || Simulation.Clock.Time < _nextReportTime) return;
            _nextReportTime = (float)Simulation.Clock.Time + commentaryReportInterval;

            int blueAlive = 0, redAlive = 0, raptorsAlive = 0;
            string blueCarrier = null, redCarrier = null;

            foreach (var a in Simulation.Agents)
            {
                if (!a.IsAlive) continue;
                if (a.Team == Team.Blue) blueAlive++; else redAlive++;
                if (a.CarriedEgg == null) continue;
                string who = string.IsNullOrEmpty(a.Name) ? "blue_" + a.Id : a.Name;
                if (a.Team == Team.Blue) blueCarrier = who; else redCarrier = who;
            }

            foreach (var r in Simulation.Raptors)
                if (r.IsAlive) raptorsAlive++;

            _narrator.StatusReport(blueAlive, redAlive, raptorsAlive, blueCarrier, redCarrier,
                                   Simulation.TimeLimit - (float)Simulation.Clock.Time);
        }

        private void SyncRaptorViews()
        {
            var raptors = Simulation.Raptors;
            for (int i = 0; i < raptors.Count; i++)
            {
                var view = _raptorViews[i];
                if (view == null) continue;

                var raptor = raptors[i];
                if (!raptor.IsAlive)
                {
                    bool falls = _raptorModels[i] != null && _raptorModels[i].Die();
                    Destroy(view.gameObject, falls ? BodyStays : 0f);
                    _raptorViews[i] = null;
                    continue;
                }

                // Face the direction of travel while walking a path around cover (sim Facing points
                // at the prey, which would make the model slide sideways round corners).
                Vector3 place = RaptorPlace(raptor, Vector3.Lerp(_raptorWas[i], raptor.Position, PersonView.Blend));
                if (PlaysRaptor)
                {
                    Vector3 aside = _player != null && _player.Ready && _player.Alive && raptor != Simulation.PlayedRaptor
                        ? HitZones.PackmateAside(place, view.forward, _player.Place) : Vector3.zero;
                    _raptorAside[i] = Vector3.Lerp(_raptorAside[i], aside, 1f - Mathf.Exp(-16f * Time.deltaTime));
                    place += _raptorAside[i];
                }
                Vector3 ground = OnGround(place);
                Vector3 step = ground - view.position; step.y = 0f;
                bool atPlayer = Simulation.Player != null && raptor.Committed && raptor.Target == Simulation.Player;
                Vector3 look = step.sqrMagnitude > 1e-4f && !atPlayer ? step : raptor.Facing;
                view.position = ground;
                if (look.sqrMagnitude > 1e-6f)
                    view.rotation = Quaternion.Slerp(view.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-10f * Time.deltaTime));

                // A jump in attack cooldown means the raptor just struck.
                float cd = raptor.AttackCooldown;
                if (cd > _lastRaptorCooldown[i] + 1e-4f) _raptorModels[i]?.TriggerAction();
                _lastRaptorCooldown[i] = cd;

                // The leap that ends a charge, once for each charge.
                bool leaping = raptor.Committed && raptor.Target != null &&
                               (raptor.Target.Position - raptor.Position).sqrMagnitude < LeapDistance * LeapDistance;
                if (leaping && !_raptorLeapt[i]) _raptorModels[i]?.TriggerLunge();
                _raptorLeapt[i] = raptor.Committed && (_raptorLeapt[i] || leaping);
            }
        }

        private const float EggInArm = 0.22f; // metres across, for the arm to go round it
        private float EggScale => (LifeSize ? 0.85f : 1f) * eggVisualScale * EggSize;

        private void SyncEggViews()
        {
            var eggs = Simulation.Eggs;
            for (int i = 0; i < eggs.Count; i++)
            {
                var view = _eggViews[i];
                if (view == null) continue;

                var egg = eggs[i];
                switch (egg.State)
                {
                    case EggState.Delivered:
                        Destroy(view.gameObject);
                        _eggViews[i] = null;
                        break;
                    case EggState.Carried:
                        view.gameObject.SetActive(egg.Carrier != Simulation.Player); // the player sees it under the own arm
                        SoldierModel holder = _agentModels[egg.Carrier.Id];
                        view.localScale = Vector3.one * (holder != null && LifeSize ? EggInArm * SoldierMetre : EggScale);
                        if (holder != null && LifeSize) holder.Egg = view;
                        else if (LifeSize) // held before the chest
                            view.position = OnGround(egg.Carrier.Position) + egg.Carrier.Facing * 0.75f + Vector3.up * 1.9f;
                        else
                            view.position = OnGround(egg.Carrier.Position) + Vector3.up * (agentVisualScale * 2f * SoldierSize + eggVisualScale * EggSize);
                        break;
                    default: // InNest or Dropped
                        view.gameObject.SetActive(true);
                        view.localScale = Vector3.one * EggScale;
                        view.position = OnGround(egg.Position) + Vector3.up * (eggVisualScale * EggSize * 0.6f + (LifeSize ? 0f : eggVisualScale * 0.4f));
                        break;
                }
            }
        }

        private void OnDestroy()
        {
            if (Simulation != null) Simulation.ShotFired -= OnShotFired;
            _logSink?.Dispose();
            _snapshotSink?.Dispose();
            NavMesh.RemoveSettings(_navAgentType); // each scene load creates its own
        }

        private JsonlFileSink CreateLogSink(ulong seed, string extension)
        {
            string dir = Path.Combine(Application.persistentDataPath, "DinoHunt", "logs");
            string file = $"match_{seed}_{DateTime.Now:yyyyMMdd_HHmmss}.{extension}";
            return new JsonlFileSink(Path.Combine(dir, file));
        }

        private float NavClearance => OnBase ? FallenBaseMap.Clearance : navClearance;

        private int BakeNavMesh(Transform arenaRoot)
        {
            // Runtime bake: the arena is procedural, so there is no pre-baked scene NavMesh.
            // A dedicated agent type sets the wall clearance: the default 0.5 radius let routes hug
            // cover so closely that the soldier and raptor models clipped into the blocks.
            var settings = NavMesh.CreateSettings();
            settings.agentRadius = NavClearance;
            settings.agentHeight = OnBase ? ArenaBox.Headroom : 2f;
            settings.agentClimb = 0.75f;
            settings.agentSlope = 45f;

            var surfaceGo = new GameObject("NavMeshSurface");
            surfaceGo.transform.SetParent(arenaRoot, false);
            var surface = surfaceGo.AddComponent<NavMeshSurface>();
            surface.agentTypeID = settings.agentTypeID;
            surface.collectObjects = CollectObjects.All;
            if (OnBase) surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; // scenery has none on purpose
            surface.BuildNavMesh();
            return settings.agentTypeID;
        }

        /// <summary>
        /// The greybox is unlit and the scene ships with no lights, but the art models use lit
        /// shaders. Add a sun and a flat ambient so they don't render near-black. Cosmetic only.
        /// </summary>
        private static void EnsureModelLighting()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
        }

        private void SpawnAgentViews()
        {
            var agentsRoot = new GameObject("Agents").transform;
            agentsRoot.SetParent(_unitsRoot, false);
            foreach (var agent in Simulation.Agents)
            {
                // The root is what we move and rotate (to the agent's facing). Capsule + gun are
                // unscaled children so the sim never has to know about visual scale.
                var root = new GameObject($"Agent_{agent.Team}_{agent.Id}").transform;
                root.SetParent(agentsRoot, false);

                root.position = OnGround(agent.Position);
                root.localScale = Vector3.one * SoldierSize;
                root.rotation = Quaternion.LookRotation(agent.Facing);
                _agentViews.Add(root);
                _lastAgentCooldown.Add(agent.Weapon.Cooldown);
                _lastHealth.Add(agent.Health);

                if (soldierModel.HasModel)
                {
                    _agentModels.Add(SoldierModel.Spawn(soldierModel, root, agent.Team == Team.Blue, agentVisualScale * 2f / 1.8f, PlaysRaptor ? PreyBrightness : 1f));
                    _agentGuns.Add(null); // the model carries its own weapon
                    continue;
                }
                _agentModels.Add(null);

                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                cap.transform.SetParent(root, false);
                cap.GetComponent<Renderer>().sharedMaterial =
                    GreyboxMaterials.Get(agent.Team == Team.Blue ? GreyboxMaterials.BlueAgent : GreyboxMaterials.RedAgent);
                // Visualization only; drop the collider so no physics enters the deterministic world.
                Destroy(cap.GetComponent<Collider>());
                cap.transform.localScale = Vector3.one * agentVisualScale;
                cap.transform.localPosition = Vector3.up * agentVisualScale;

                // A thin gun rectangle held forward on the right side, at roughly hand height.
                var gun = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gun.name = "Gun";
                gun.transform.SetParent(root, false);
                Destroy(gun.GetComponent<Collider>());
                gun.GetComponent<Renderer>().sharedMaterial = GreyboxMaterials.Get(GreyboxMaterials.Gun);
                float s = agentVisualScale;
                gun.transform.localScale = new Vector3(0.22f * s, 0.22f * s, 1.1f * s);
                gun.transform.localPosition = new Vector3(0.45f * s, 1.0f * s, 0.7f * s);
                _agentGuns.Add(gun.transform);
            }
        }

        private void OnShotFired(Vector3 shooterPos, Vector3 targetPos)
        {
            float muzzle = agentVisualScale * SoldierSize; // roughly gun/hand height
            Vector3 from = OnGround(shooterPos) + Vector3.up * muzzle;
            for (int i = 0; i < _agentModels.Count; i++)
                if (_agentModels[i] != null && _agentViews[i] != null && _agentViews[i].gameObject.activeSelf && Simulation.Agents[i].Position == shooterPos) from = _agentModels[i].Muzzle;
            BulletFx.Spawn(from, OnGround(targetPos) + Vector3.up * muzzle, bulletSpeed, bulletThickness * SoldierSize);
        }

        private void SpawnRaptorViews()
        {
            var raptorsRoot = new GameObject("Raptors").transform;
            raptorsRoot.SetParent(_unitsRoot, false);
            foreach (var raptor in Simulation.Raptors)
            {
                var root = new GameObject($"Raptor_{raptor.Id}").transform;
                root.SetParent(raptorsRoot, false);
                root.position = OnGround(raptor.Position);
                root.localScale = Vector3.one * RaptorSize;
                root.rotation = Quaternion.LookRotation(raptor.Facing);
                _raptorViews.Add(root);
                _lastRaptorCooldown.Add(raptor.AttackCooldown);
                _raptorLeapt.Add(false);

                if (raptorModel.HasModel)
                {
                    _raptorModels.Add(UnitModel.Spawn(raptorModel, root, RaptorSize));
                    continue;
                }
                _raptorModels.Add(null);

                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                cap.transform.SetParent(root, false);
                cap.GetComponent<Renderer>().sharedMaterial = GreyboxMaterials.Get(GreyboxMaterials.Raptor);
                Destroy(cap.GetComponent<Collider>());
                cap.transform.localScale = Vector3.one * raptorVisualScale;
                cap.transform.localPosition = Vector3.up * raptorVisualScale;
            }
        }

        private void SpawnEggViews()
        {
            var eggsRoot = new GameObject("Eggs").transform;
            eggsRoot.SetParent(_unitsRoot, false);
            foreach (var egg in Simulation.Eggs)
                _eggViews.Add(MakeEgg(eggsRoot, egg.Position));
        }

        private Transform MakeEgg(Transform parent, Vector3 position)
        {
            if (LifeSize)
            {
                Transform real = PlayerArms.WorldEgg(parent);
                real.localScale = Vector3.one * EggScale;
                real.localRotation = Quaternion.Euler(68f, position.x * 90f + position.z * 40f, 0f); // lying on its side
                real.position = OnGround(position) + Vector3.up * (eggVisualScale * EggSize * 0.5f);
                return real;
            }
            var egg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            egg.name = "Egg";
            egg.transform.SetParent(parent, false);
            egg.GetComponent<Renderer>().sharedMaterial = GreyboxMaterials.Get(GreyboxMaterials.Egg);
            Destroy(egg.GetComponent<Collider>());

            float size = eggVisualScale * EggSize;
            egg.transform.localScale = Vector3.one * size;
            egg.transform.position = OnGround(position) + Vector3.up * size;
            return egg.transform;
        }

        private SpectatorCamera GetOrCreateCamera()
        {
            var existing = Camera.main;
            if (existing != null)
            {
                return existing.GetComponent<SpectatorCamera>() ?? existing.gameObject.AddComponent<SpectatorCamera>();
            }

            var go = new GameObject("SpectatorCamera");
            go.tag = "MainCamera";
            go.AddComponent<Camera>();
            return go.AddComponent<SpectatorCamera>();
        }
    }
}
