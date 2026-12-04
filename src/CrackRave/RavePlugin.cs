using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CrackRave
{
    [BepInPlugin(Guid, "Rave", Version)]
    public sealed class RavePlugin : BaseUnityPlugin
    {
        public const string Guid = "Grokent.CrackRave";
        public const string Version = "1.2.1";

        internal static RavePlugin Instance;
        internal static ManualLogSource Log;

        internal static readonly string[] TrackFiles =
        {
            "sunrise-trance-01.ogg",
            "sunrise-trance-02.ogg",
            "get-cracking.ogg",
            "morale-will-be-raised.ogg",
            "eggscelent.ogg",
            "work.ogg",
            "i-dream-of-eggs.ogg",
        };

        internal static readonly float[] TrackLengths =
        {
            186.9f,
            183.8f,
            214.4f,
            219.96f,
            229.88f,
            243.2f,
            283.44f,
        };

        private const float CrossfadeSeconds = 3f;

        private ConfigEntry<float> _duration;
        private ConfigEntry<int> _stickCount;
        private ConfigEntry<bool> _blackout;
        private ConfigEntry<float> _musicVolume;
        private ConfigEntry<float> _throwMultiplier;
        private ConfigEntry<bool> _trails;
        private ConfigEntry<float> _trailThickness;
        private ConfigEntry<bool> _signShow;
        private ConfigEntry<bool> _cartLights;
        private ConfigEntry<bool> _bubbles;
        private ConfigEntry<int> _bubbleRate;
        private ConfigEntry<bool> _verbose;
        private ConfigEntry<bool> _testHotkeys;
        private ConfigEntry<bool> _station;

        private bool _active;
        private bool _handlersRegistered;
        private Coroutine _timer;
        private byte _track;
        private int _lastTrack = -1;
        private readonly List<GameObject> _sticks = new List<GameObject>();
        private readonly List<HatItem> _hats = new List<HatItem>();
        private readonly List<GameObject> _dressing = new List<GameObject>();
        private GameObject _raveTable;
        // Not exactly the mixer's -80 dB floor: a player slider at 0% also lands
        // on -80, so muting to -79.5 keeps that change detectable.
        private const float MusicMuteDb = -79.5f;

        private static bool _musicSuppressed;
        private static bool _musicSaved;
        private static float _musicSavedValue;
        private float _nextVolumePoll;

        private AudioSource _sourceA;
        private AudioSource _sourceB;
        private AudioSource _activeSource;
        private Coroutine _musicLoad;
        private Coroutine _crossfade;
        private Coroutine _fade;
        private Coroutine _trackRoutine;
        private int _requestedTrack = -1;
        private int _activeTrack = -1;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            _duration = Config.Bind("Rave", "DurationSeconds", 360f, "Event length in seconds.");
            _stickCount = Config.Bind("Rave", "Glowsticks", 8, "Number of glowsticks to spawn.");
            _blackout = Config.Bind("Rave", "Blackout", true, "Cut the lights for the event.");
            _musicVolume = Config.Bind("Rave", "MusicVolume", 0.65f,
                "Trim applied on top of the game's music/master volume settings (0..1).");
            _throwMultiplier = Config.Bind("Rave", "ThrowMultiplier", 3f, "Glowstick throw velocity multiplier.");
            _trails = Config.Bind("Rave", "GlowTrails", true, "Give thrown glowsticks a colored trail.");
            _trailThickness = Config.Bind("Rave", "TrailThickness", 0.09f, "Thickness of each glowstick trail strand.");
            _signShow = Config.Bind("Rave", "SignLightShow", true, "Animate the room signs during the rave.");
            _cartLights = Config.Bind("Rave", "CartPoliceLights", true,
                "Flash the golf-cart roof light bars red/blue in a police wig-wag.");
            _bubbles = Config.Bind("Rave", "Bubbles", true,
                "Release floating bubbles from the ceiling during the event.");
            _bubbleRate = Config.Bind("Rave", "BubbleRate", 20,
                new ConfigDescription(
                    "Bubbles emitted per second during the event. Lower this on slower GPUs; 0 disables them.",
                    new AcceptableValueRange<int>(0, 80)));
            _verbose = Config.Bind("Debug", "VerboseLogging", false, "Log event details.");
            _testHotkeys = Config.Bind("Debug", "EnableTestHotkeys", false,
                "Enable F10 (start) and F9 (end) test hotkeys for development.");
            _station = Config.Bind("Radio", "RaveStation", true,
                "Add a RAVE station to the boombox radio with the same music.");
            GlowstickVisual.ThrowMultiplier = _throwMultiplier.Value;
            GlowstickVisual.TrailsEnabled = _trails.Value;
            GlowstickVisual.TrailWidth = Mathf.Clamp(_trailThickness.Value, 0.02f, 0.2f);

            new Harmony(Guid).PatchAll();
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (_station.Value)
            {
                Harmony stationHarmony = new Harmony(Guid + ".station");
                RaveStation.Initialize(stationHarmony);
            }
            Logger.LogInfo("Rave loaded. Runs from the random event rotation, the lab console, or test hotkeys.");
        }

        private static void WriteState(NetworkWriter writer, RaveStateMessage message)
        {
            writer.WriteByte(message.state);
            writer.WriteByte(message.track);
        }

        private static RaveStateMessage ReadState(NetworkReader reader)
        {
            return new RaveStateMessage
            {
                state = reader.ReadByte(),
                track = reader.ReadByte(),
            };
        }

        private static void WriteVisual(NetworkWriter writer, RaveVisualMessage message)
        {
            writer.WriteUInt(message.netId);
            writer.WriteByte(message.color);
            writer.WriteByte(message.kind);
        }

        private static RaveVisualMessage ReadVisual(NetworkReader reader)
        {
            return new RaveVisualMessage
            {
                netId = reader.ReadUInt(),
                color = reader.ReadByte(),
                kind = reader.ReadByte(),
            };
        }

        private void EnsureHandlers()
        {
            if (!NetworkClient.active)
            {
                _handlersRegistered = false;
                return;
            }
            if (_handlersRegistered)
            {
                return;
            }
            Writer<RaveStateMessage>.write = WriteState;
            Reader<RaveStateMessage>.read = ReadState;
            Writer<RaveVisualMessage>.write = WriteVisual;
            Reader<RaveVisualMessage>.read = ReadVisual;
            NetworkClient.RegisterHandler<RaveStateMessage>(OnRaveState, false);
            NetworkClient.RegisterHandler<RaveVisualMessage>(OnRaveVisual, false);
            _handlersRegistered = true;
            Log?.LogInfo("[Rave] network handlers registered.");
        }

        private void Update()
        {
            EnsureHandlers();
            PollMusicVolume();
            if (!_testHotkeys.Value || Keyboard.current == null)
            {
                return;
            }
            // Test-only hotkeys. Enable Debug/EnableTestHotkeys in the config to use them.
            if (Keyboard.current.f10Key.wasPressedThisFrame)
            {
                if (_active)
                {
                    Log?.LogInfo("[Rave] already running; F9 ends it.");
                }
                else if (NetworkServer.active)
                {
                    bool hasEvent = RaveEventRegistration.Instance != null;
                    bool hasDirector = EventDirector.instance != null;
                    Log?.LogInfo("[Rave] F10 test path: event=" + hasEvent + " director=" + hasDirector);
                    if (hasEvent && hasDirector)
                    {
                        EventDirector.instance.ServerForceRun(RaveEventRegistration.Instance);
                    }
                    else
                    {
                        StartRave();
                    }
                }
                else
                {
                    Log?.LogWarning("[Rave] F10 only works on the host/server.");
                }
            }
            if (Keyboard.current.f9Key.wasPressedThisFrame && _active)
            {
                if (RaveEventRegistration.Instance != null && EventDirector.instance != null)
                {
                    EventDirector.instance.ServerEnd(RaveEventRegistration.Instance);
                }
                else
                {
                    EndRave("F9");
                }
            }
        }

        internal static string PluginDirectory =>
            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        private void StartRave()
        {
            if (_active || !NetworkServer.active)
            {
                return;
            }

            PlayerController[] players = Object.FindObjectsByType<PlayerController>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (players.Length == 0)
            {
                Log?.LogWarning("[Rave] no player found; the event needs a player position.");
                return;
            }

            _active = true;
            int track = UnityEngine.Random.Range(0, TrackFiles.Length);
            if (TrackFiles.Length > 1 && track == _lastTrack)
            {
                track = (track + UnityEngine.Random.Range(1, TrackFiles.Length)) % TrackFiles.Length;
            }
            _lastTrack = track;
            _track = (byte)track;
            SetBlackout(_blackout.Value);

            NetworkServer.SendToAll(new RaveStateMessage
            {
                state = 1,
                track = _track,
            });
            if (IsLocalHost())
            {
                StartMusic(_track);
            }
            EnsureTable();
            SetMusicSuppressed(true);
            RaveRadio.SetMuted(true);

            SpawnSticks(players[0].transform.position);
            SpawnHats(players[0].transform.position);
            if (NetworkServer.active)
            {
                RaveTentacleShow.BeginServer(_duration.Value);
            }
            if (IsLocalHost())
            {
                RaveTentacleShow.BeginLocal();
            }
            RaveScannerShow.BeginServer();
            if (IsLocalHost())
            {
                RaveScannerShow.BeginLocal();
            }
            if (_bubbles.Value)
            {
                RaveBubbles.Begin(_bubbleRate.Value);
            }
            _timer = StartCoroutine(TimerRoutine());
            _trackRoutine = StartCoroutine(TrackRoutine());

            Log?.LogInfo("[Rave] started: " + _sticks.Count + " glowstick(s), " +
                         _hats.Count + " necklace(s), track " + (_track + 1) + ".");
        }

        private IEnumerator TimerRoutine()
        {
            yield return new WaitForSeconds(_duration.Value);
            _timer = null;
            if (_active)
            {
                EndRave("timer");
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_active || (_sourceA != null && _sourceA.isPlaying) ||
                (_sourceB != null && _sourceB.isPlaying))
            {
                AbortRave("scene " + scene.name);
            }
        }

        /// <summary>
        /// Stops the rave locally without network traffic. Used when the player
        /// leaves the level (main menu, disconnect) so the music cannot outlive
        /// the scene it belongs to.
        /// </summary>
        internal void AbortRave(string reason)
        {
            bool wasActive = _active;
            _active = false;
            if (_timer != null)
            {
                StopCoroutine(_timer);
                _timer = null;
            }
            if (_trackRoutine != null)
            {
                StopCoroutine(_trackRoutine);
                _trackRoutine = null;
            }
            if (_musicLoad != null)
            {
                StopCoroutine(_musicLoad);
                _musicLoad = null;
            }
            if (_crossfade != null)
            {
                StopCoroutine(_crossfade);
                _crossfade = null;
            }
            if (_fade != null)
            {
                StopCoroutine(_fade);
                _fade = null;
            }

            StopMusic(false);
            SetMusicSuppressed(false);
            _musicSuppressed = false;
            _musicSaved = false;
            RaveRadio.SetMuted(false);
            ReleaseTable();
            _sticks.Clear();
            _hats.Clear();
            RaveLightShow.End();
            RaveTentacleShow.End(false);
            RaveScannerShow.End();
            RaveBubbles.End();
            if (wasActive)
            {
                Log?.LogInfo("[Rave] aborted (" + reason + ").");
            }
        }

        private void EndRave(string reason)
        {
            if (!_active)
            {
                return;
            }
            _active = false;
            if (_timer != null)
            {
                StopCoroutine(_timer);
                _timer = null;
            }
            if (_trackRoutine != null)
            {
                StopCoroutine(_trackRoutine);
                _trackRoutine = null;
            }

            NetworkServer.SendToAll(new RaveStateMessage
            {
                state = 0,
                track = _track,
            });
            if (IsLocalHost())
            {
                StopMusic(true);
            }
            SetMusicSuppressed(false);
            RaveRadio.SetMuted(false);
            ReleaseTable();

            for (int i = 0; i < _sticks.Count; i++)
            {
                if (_sticks[i] != null)
                {
                    NetworkServer.Destroy(_sticks[i]);
                }
            }
            _sticks.Clear();

            PlayerHatWearer[] wearers = Object.FindObjectsByType<PlayerHatWearer>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < _hats.Count; i++)
            {
                HatItem hat = _hats[i];
                if (hat == null)
                {
                    continue;
                }
                bool worn = false;
                for (int j = 0; j < wearers.Length; j++)
                {
                    if (wearers[j] != null && wearers[j].ServerWornHat == hat)
                    {
                        wearers[j].ServerDestroyWornHat();
                        worn = true;
                        break;
                    }
                }
                if (!worn)
                {
                    NetworkServer.Destroy(hat.gameObject);
                }
            }
            _hats.Clear();
            SweepVisuals();
            RaveLightShow.End();
            RaveTentacleShow.End(true);
            RaveScannerShow.End();
            RaveBubbles.End();

            SetBlackout(false);
            Log?.LogInfo("[Rave] ended (" + reason + ").");
        }

        private void EnsureTable()
        {
            PizzaPartyEvent[] events = Object.FindObjectsByType<PizzaPartyEvent>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (events.Length == 0)
            {
                return;
            }
            FieldInfo field = AccessTools.Field(typeof(PizzaPartyEvent), "dressing");
            GameObject[] dressing = field?.GetValue(events[0]) as GameObject[];
            if (dressing == null)
            {
                return;
            }
            for (int i = 0; i < dressing.Length; i++)
            {
                GameObject piece = dressing[i];
                if (piece == null || piece.activeSelf)
                {
                    continue;
                }
                if (piece.name.IndexOf("Table", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                piece.SetActive(true);
                _dressing.Add(piece);
                Log?.LogInfo("[Rave] enabled table dressing: " + piece.name);
            }

            if (_raveTable == null && dressing.Length > 0)
            {
                for (int i = 0; i < dressing.Length; i++)
                {
                    GameObject piece = dressing[i];
                    if (piece == null || piece.name.IndexOf("Table", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    _raveTable = Object.Instantiate(piece);
                    _raveTable.name = "Rave Glow Table";
                    Transform table = _raveTable.transform;
                    table.SetParent(piece.transform.parent, true);
                    float length = 2.15f;
                    BoxCollider box = piece.GetComponent<BoxCollider>();
                    if (box != null)
                    {
                        length = box.size.z * Mathf.Abs(piece.transform.lossyScale.z);
                    }
                    // Place the second table one full table-length away along the
                    // long axis, leaving a table-length gap between them.
                    table.position = piece.transform.position + piece.transform.forward * (length * 2f);
                    table.rotation = piece.transform.rotation;
                    _raveTable.SetActive(true);
                    Log?.LogInfo("[Rave] spawned necklace table beside the pizza table.");
                    break;
                }
            }
        }

        private void ReleaseTable()
        {
            if (_raveTable != null)
            {
                Object.Destroy(_raveTable);
                _raveTable = null;
            }
            for (int i = 0; i < _dressing.Count; i++)
            {
                if (_dressing[i] != null && _dressing[i].name.IndexOf("Table", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _dressing[i].SetActive(false);
                }
            }
            _dressing.Clear();
        }

        private static AudioMixer GetMixer()
        {
            SettingsManager manager = Object.FindFirstObjectByType<SettingsManager>();
            return manager == null
                ? null
                : AccessTools.Field(typeof(SettingsManager), "mixer")?.GetValue(manager) as AudioMixer;
        }

        private static float ReadMixerDb(AudioMixer mixer, string parameter, float fallback)
        {
            return mixer != null && mixer.GetFloat(parameter, out float value) ? value : fallback;
        }

        /// <summary>
        /// The rave plays on its own AudioSources that bypass the game mixer, so
        /// reproduce the level the mixer would give game music: the player's music
        /// volume (times master volume), in dB, converted to linear.
        /// </summary>
        private float EffectiveMusicVolume()
        {
            AudioMixer mixer = GetMixer();
            float musicDb = _musicSuppressed
                ? _musicSavedValue
                : ReadMixerDb(mixer, "MusicVolume", 0f);
            float masterDb = ReadMixerDb(mixer, "MasterVolume", 0f);
            return _musicVolume.Value * Mathf.Pow(10f, (musicDb + masterDb) / 20f);
        }

        /// <summary>
        /// Follows the options slider while the rave runs: the game re-applies the
        /// mixer value on change, so adopt it, restore the rave level, and re-mute
        /// the game music.
        /// </summary>
        private void PollMusicVolume()
        {
            if (!_active || !_musicSuppressed || Time.time < _nextVolumePoll)
            {
                return;
            }
            _nextVolumePoll = Time.time + 0.5f;
            AudioMixer mixer = GetMixer();
            if (mixer == null || !mixer.GetFloat("MusicVolume", out float value))
            {
                return;
            }
            if (Mathf.Abs(value - MusicMuteDb) < 0.01f)
            {
                return;
            }
            _musicSavedValue = value;
            _musicSaved = true;
            mixer.SetFloat("MusicVolume", MusicMuteDb);
            ApplyMusicVolume();
            Log?.LogInfo("[Rave] music volume changed: " +
                         EffectiveMusicVolume().ToString("0.00") + ".");
        }

        private void ApplyMusicVolume()
        {
            float volume = EffectiveMusicVolume();
            if (_activeSource != null && _activeSource.isPlaying)
            {
                _activeSource.volume = volume;
            }
            if (_crossfade == null && _fade == null)
            {
                if (_sourceA != null && _sourceA.isPlaying)
                {
                    _sourceA.volume = volume;
                }
                if (_sourceB != null && _sourceB.isPlaying)
                {
                    _sourceB.volume = volume;
                }
            }
        }

        private static void SetMusicSuppressed(bool suppressed)
        {
            if (_musicSuppressed == suppressed)
            {
                return;
            }
            AudioMixer mixer = GetMixer();
            if (mixer == null)
            {
                VerboseStatic("[Rave] no audio mixer found for music suppression.");
                return;
            }
            if (suppressed)
            {
                if (mixer.GetFloat("MusicVolume", out float value))
                {
                    _musicSavedValue = value;
                    _musicSaved = true;
                }
                mixer.SetFloat("MusicVolume", MusicMuteDb);
                Log?.LogInfo("[Rave] game music muted (player music level " +
                             _musicSavedValue.ToString("0.0") + " dB).");
            }
            else
            {
                if (_musicSaved)
                {
                    mixer.SetFloat("MusicVolume", _musicSavedValue);
                    _musicSaved = false;
                }
                Log?.LogInfo("[Rave] game music restored.");
            }
            _musicSuppressed = suppressed;
            if (Instance != null)
            {
                Instance.ApplyMusicVolume();
            }
        }

        private static void VerboseStatic(string message)
        {
            if (Instance != null && Instance._verbose.Value)
            {
                Log?.LogInfo(message);
            }
        }

        private void SpawnSticks(Vector3 basePosition)
        {
            GameObject prefab = FindPrefab("PF_Item_Flashlight") ?? FindPrefab("PF_Item_Lantern");
            if (prefab == null)
            {
                Log?.LogError("[Rave] could not find a flashlight/lantern prefab for glowsticks.");
                return;
            }

            int count = Mathf.Max(1, _stickCount.Value);
            List<int> colors = new List<int>();
            for (int i = 0; i < RavePalette.Colors.Length; i++)
            {
                colors.Add(i);
            }
            for (int i = colors.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int tmp = colors[i];
                colors[i] = colors[j];
                colors[j] = tmp;
            }

            List<Vector3> tablePoints;
            List<Vector3> hatPoints;
            bool onTable = TryGetTablePoints(out tablePoints, out hatPoints);
            List<Vector3> points = onTable
                ? PickPoints(tablePoints, count)
                : null;

            for (int i = 0; i < count; i++)
            {
                Vector3 point;
                if (onTable)
                {
                    point = points[i] + Vector3.up * 0.06f;
                }
                else
                {
                    float angle = Mathf.PI * 2f * i / count;
                    point = basePosition + new Vector3(Mathf.Cos(angle) * 1.15f, 0f, Mathf.Sin(angle) * 1.15f);
                    Vector3 center = point + Vector3.up * 2f;
                    if (Physics.Raycast(center, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        point = hit.point + Vector3.up * 0.35f;
                    }
                    else
                    {
                        point = basePosition + new Vector3(Mathf.Cos(angle) * 1.15f, 0.6f, Mathf.Sin(angle) * 1.15f);
                    }
                }

                GameObject stick = Object.Instantiate(
                    prefab, point, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                HeldItem held = stick.GetComponent<HeldItem>();
                held?.ServerExemptFromSave();
                NetworkServer.Spawn(stick);
                _sticks.Add(stick);

                byte color = (byte)colors[i % colors.Count];
                NetworkIdentity identity = stick.GetComponent<NetworkIdentity>();
                if (identity != null)
                {
                    NetworkServer.SendToAll(new RaveVisualMessage
                    {
                        netId = identity.netId,
                        color = color,
                        kind = 0,
                    });
                }
                if (IsLocalHost())
                {
                    GlowstickVisual.Attach(stick, color);
                }
            }
            Log?.LogInfo("[Rave] glowsticks spawned " + (onTable ? "on the pizza table" : "around the player"));
        }

        private void SpawnHats(Vector3 basePosition)
        {
            GameObject prefab = FindPrefab("PF_Hat_Party");
            if (prefab == null)
            {
                Log?.LogError("[Rave] could not find PF_Hat_Party.");
                return;
            }

            int count = RavePalette.Colors.Length;
            List<Vector3> tablePoints;
            List<Vector3> hatPoints;
            bool onTable = TryGetTablePoints(out tablePoints, out hatPoints);
            List<Vector3> source = GetRaveTablePoints();
            if (source.Count == 0)
            {
                source = hatPoints.Count > 0 ? hatPoints : tablePoints;
            }
            List<Vector3> points = onTable && source.Count > 0 ? PickPoints(source, count) : null;

            for (int i = 0; i < count; i++)
            {
                Vector3 point;
                if (onTable)
                {
                    point = points[i] + Vector3.up * 0.06f;
                }
                else
                {
                    float angle = Mathf.PI * 2f * i / count;
                    point = basePosition + new Vector3(Mathf.Cos(angle) * 1.15f, 0.6f, Mathf.Sin(angle) * 1.15f);
                }

                GameObject hatObject = Object.Instantiate(prefab, point, Quaternion.identity);
                NetworkServer.Spawn(hatObject);
                HatItem hat = hatObject.GetComponent<HatItem>();
                if (hat == null)
                {
                    Log?.LogWarning("[Rave] spawned hat has no HatItem; skipping.");
                    NetworkServer.Destroy(hatObject);
                    continue;
                }
                _hats.Add(hat);

                byte color = (byte)i;
                NetworkIdentity identity = hatObject.GetComponent<NetworkIdentity>();
                if (identity != null)
                {
                    NetworkServer.SendToAll(new RaveVisualMessage
                    {
                        netId = identity.netId,
                        color = color,
                        kind = 1,
                    });
                }
                if (IsLocalHost())
                {
                    NecklaceVisual.Attach(hatObject, color);
                }
            }
            Log?.LogInfo("[Rave] necklaces spawned " + (onTable ? "on the separate rave table" : "around the player"));
        }

        private List<Vector3> GetRaveTablePoints()
        {
            List<Vector3> points = new List<Vector3>();
            if (_raveTable == null)
            {
                return points;
            }
            Transform[] all = _raveTable.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null &&
                    all[i].name.StartsWith("PizzaSpawn", StringComparison.OrdinalIgnoreCase))
                {
                    points.Add(all[i].position);
                }
            }
            return points;
        }

        private static List<Vector3> PickPoints(List<Vector3> source, int count)
        {
            List<Vector3> pool = new List<Vector3>(source);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                Vector3 tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }
            if (pool.Count >= count)
            {
                return pool.GetRange(0, count);
            }
            return ExpandPoints(pool, count, 0.16f);
        }

        internal static bool TryGetTablePoints(out List<Vector3> stickPoints, out List<Vector3> hatPoints)
        {
            stickPoints = new List<Vector3>();
            hatPoints = new List<Vector3>();
            PizzaPartyEvent[] events = Object.FindObjectsByType<PizzaPartyEvent>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (events.Length == 0)
            {
                return false;
            }

            PizzaPartyEvent pizza = events[0];
            PizzaPartyEvent.PizzaPlace[] pizzaPoints =
                AccessTools.FieldRefAccess<PizzaPartyEvent, PizzaPartyEvent.PizzaPlace[]>("pizzaPoints")(pizza);
            Transform[] hats =
                AccessTools.FieldRefAccess<PizzaPartyEvent, Transform[]>("hatPoints")(pizza);
            if (pizzaPoints != null)
            {
                for (int i = 0; i < pizzaPoints.Length; i++)
                {
                    if (pizzaPoints[i].point != null)
                    {
                        stickPoints.Add(pizzaPoints[i].point.position);
                    }
                }
            }
            if (hats != null)
            {
                for (int i = 0; i < hats.Length; i++)
                {
                    if (hats[i] != null)
                    {
                        hatPoints.Add(hats[i].position);
                    }
                }
            }
            if (stickPoints.Count == 0 && hatPoints.Count > 0)
            {
                stickPoints.AddRange(hatPoints);
            }
            if (hatPoints.Count == 0 && stickPoints.Count > 0)
            {
                hatPoints.AddRange(stickPoints);
            }
            return stickPoints.Count > 0;
        }

        private static List<Vector3> ExpandPoints(List<Vector3> source, int count, float offset)
        {
            List<Vector3> result = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                Vector3 point = source[i % source.Count];
                int cycle = i / source.Count;
                if (cycle > 0)
                {
                    point += new Vector3(offset * cycle, 0f, 0f);
                }
                result.Add(point);
            }
            return result;
        }

        internal static bool IsRaving => Instance != null && Instance._active;

        internal static void TriggerFromEvent()
        {
            if (Instance != null)
            {
                Instance.StartRave();
            }
        }

        internal static void EndFromEvent()
        {
            if (Instance != null && Instance._active)
            {
                Instance.EndRave("event");
            }
        }

        public static void TriggerFromConsole()
        {
            if (Instance == null)
            {
                return;
            }
            if (Instance._active)
            {
                Log?.LogInfo("[Rave] dance break already active.");
                return;
            }
            Instance.StartRave();
        }

        private static GameObject FindPrefab(string name)
        {
            foreach (KeyValuePair<uint, GameObject> pair in NetworkClient.prefabs)
            {
                if (pair.Value != null && pair.Value.name == name)
                {
                    return pair.Value;
                }
            }
            GameObject[] loaded = Resources.FindObjectsOfTypeAll<GameObject>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && loaded[i].name == name)
                {
                    return loaded[i];
                }
            }
            return null;
        }

        private static void DestroyVisual(GameObject go)
        {
            NetworkIdentity identity = go.GetComponent<NetworkIdentity>();
            if (NetworkServer.active && identity != null && identity.netId != 0)
            {
                NetworkServer.Destroy(go);
            }
            else
            {
                Object.Destroy(go);
            }
        }

        private void SetBlackout(bool on)
        {
            PowerCutController[] controllers = Object.FindObjectsByType<PowerCutController>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (controllers.Length > 0)
            {
                controllers[0].SetReason(PowerCutReason.Event, on);
            }
            else
            {
                Verbose("[Rave] no PowerCutController found");
            }
        }

        private void OnRaveState(RaveStateMessage message)
        {
            if (!NetworkClient.active)
            {
                return;
            }
            if (message.state == 1)
            {
                SetBlackout(_blackout.Value);
                if (_signShow.Value || _cartLights.Value)
                {
                    RaveLightShow.Begin(_signShow.Value, _cartLights.Value);
                }
                RaveTentacleShow.BeginLocal();
                RaveScannerShow.BeginLocal();
                StartMusic(message.track);
                EnsureTable();
                if (_bubbles.Value)
                {
                    RaveBubbles.Begin(_bubbleRate.Value);
                }
                SetMusicSuppressed(true);
                RaveRadio.SetMuted(true);
            }
            else if (message.state == 2)
            {
                CrossfadeTo(message.track);
            }
            else
            {
                RaveLightShow.End();
                RaveTentacleShow.End(false);
                RaveScannerShow.End();
                RaveBubbles.End();
                SetBlackout(false);
                StopMusic(true);
                SetMusicSuppressed(false);
                RaveRadio.SetMuted(false);
                ReleaseTable();
                SweepVisuals();
            }
        }

        private static void SweepVisuals()
        {
            NecklaceVisual[] necklaces = Object.FindObjectsByType<NecklaceVisual>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < necklaces.Length; i++)
            {
                if (necklaces[i] != null)
                {
                    DestroyVisual(necklaces[i].gameObject);
                }
            }
            GlowstickVisual[] sticks = Object.FindObjectsByType<GlowstickVisual>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sticks.Length; i++)
            {
                if (sticks[i] != null)
                {
                    DestroyVisual(sticks[i].gameObject);
                }
            }
        }

        private void OnRaveVisual(RaveVisualMessage message)
        {
            if (!NetworkClient.active)
            {
                return;
            }
            if (!NetworkClient.spawned.TryGetValue(message.netId, out NetworkIdentity identity) || identity == null)
            {
                Verbose("[Rave] visual message for missing netId " + message.netId);
                return;
            }
            if (message.kind == 0)
            {
                GlowstickVisual.Attach(identity.gameObject, message.color);
            }
            else
            {
                NecklaceVisual.Attach(identity.gameObject, message.color);
            }
        }

        private static bool IsLocalHost()
        {
            return !NetworkServer.listen || NetworkClient.active;
        }

        private void EnsureSources()
        {
            if (_sourceA == null)
            {
                _sourceA = CreateSource("RaveMusicA");
            }
            if (_sourceB == null)
            {
                _sourceB = CreateSource("RaveMusicB");
            }
        }

        private AudioSource CreateSource(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        private void StartMusic(byte track)
        {
            if (!NetworkClient.active)
            {
                return;
            }
            if (_requestedTrack == track)
            {
                return;
            }
            StopMusic(false);
            EnsureSources();
            _requestedTrack = track;
            _activeTrack = track;
            _activeSource = _sourceA;
            _musicLoad = StartCoroutine(LoadInto(_sourceA, track));
        }

        private IEnumerator LoadInto(AudioSource source, byte track)
        {
            AudioClip clip = null;
            yield return LoadClip(track, c => clip = c);
            if (clip == null || source == null)
            {
                yield break;
            }
            source.clip = clip;
            source.volume = EffectiveMusicVolume();
            source.Play();
            _musicLoad = null;
            Log?.LogInfo("[Rave] music playing: " + TrackFiles[Mathf.Clamp(track, 0, TrackFiles.Length - 1)]);
        }

        private IEnumerator LoadClip(byte track, Action<AudioClip> result)
        {
            int index = Mathf.Clamp(track, 0, TrackFiles.Length - 1);
            string file = Path.Combine(PluginDirectory, "audio", TrackFiles[index]);
            if (!File.Exists(file))
            {
                Log?.LogError("[Rave] music file missing: " + file);
                yield break;
            }
            string uri = new Uri(Path.GetFullPath(file)).AbsoluteUri;
            using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Log?.LogError("[Rave] music load failed: " + request.error);
                    yield break;
                }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                if (clip == null)
                {
                    Log?.LogError("[Rave] music decode failed.");
                    yield break;
                }
                result?.Invoke(clip);
            }
        }

        private void CrossfadeTo(byte track)
        {
            if (!NetworkClient.active)
            {
                return;
            }
            if (_requestedTrack == track)
            {
                return;
            }
            EnsureSources();
            if (_activeSource == null || !_activeSource.isPlaying)
            {
                _requestedTrack = -1;
                StartMusic(track);
                return;
            }

            AudioSource next = _activeSource == _sourceA ? _sourceB : _sourceA;
            if (_musicLoad != null)
            {
                StopCoroutine(_musicLoad);
                _musicLoad = null;
            }
            if (_crossfade != null)
            {
                StopCoroutine(_crossfade);
                _crossfade = null;
            }
            _requestedTrack = track;
            _activeTrack = track;
            _musicLoad = StartCoroutine(LoadCrossfade(next, track));
        }

        private IEnumerator LoadCrossfade(AudioSource next, byte track)
        {
            AudioClip clip = null;
            yield return LoadClip(track, c => clip = c);
            if (clip == null || next == null)
            {
                _musicLoad = null;
                yield break;
            }
            next.clip = clip;
            next.volume = 0f;
            next.Play();
            _musicLoad = null;
            _crossfade = StartCoroutine(CrossfadeRoutine(next));
        }

        private IEnumerator CrossfadeRoutine(AudioSource next)
        {
            AudioSource old = _activeSource;
            float t = 0f;
            while (t < CrossfadeSeconds && next != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / CrossfadeSeconds);
                float target = EffectiveMusicVolume();
                next.volume = target * k;
                if (old != null)
                {
                    old.volume = target * (1f - k);
                }
                yield return null;
            }
            if (old != null)
            {
                old.Stop();
                old.clip = null;
                old.volume = EffectiveMusicVolume();
            }
            if (next != null)
            {
                next.volume = EffectiveMusicVolume();
            }
            _activeSource = next;
            _activeTrack = _requestedTrack;
            _crossfade = null;
        }

        private void StopMusic(bool fade)
        {
            if (_musicLoad != null)
            {
                StopCoroutine(_musicLoad);
                _musicLoad = null;
            }
            if (_crossfade != null)
            {
                StopCoroutine(_crossfade);
                _crossfade = null;
            }
            if (_fade != null)
            {
                StopCoroutine(_fade);
                _fade = null;
            }
            if (_activeSource == null || !_activeSource.isPlaying)
            {
                StopSources();
                return;
            }
            _requestedTrack = -1;
            if (fade)
            {
                _fade = StartCoroutine(FadeOutRoutine());
            }
            else
            {
                StopSources();
            }
        }

        private void StopSources()
        {
            if (_sourceA != null)
            {
                _sourceA.Stop();
                _sourceA.clip = null;
            }
            if (_sourceB != null)
            {
                _sourceB.Stop();
                _sourceB.clip = null;
            }
            _activeTrack = -1;
            _activeSource = null;
        }

        private IEnumerator FadeOutRoutine()
        {
            AudioSource source = _activeSource;
            float start = source != null ? source.volume : 0f;
            float time = 0f;
            const float duration = 3f;
            while (time < duration && source != null)
            {
                time += Time.deltaTime;
                source.volume = Mathf.Lerp(start, 0f, time / duration);
                yield return null;
            }
            StopSources();
            _fade = null;
        }

        private IEnumerator TrackRoutine()
        {
            while (_active)
            {
                int index = Mathf.Clamp(_track, 0, TrackLengths.Length - 1);
                float length = TrackLengths[index];
                yield return new WaitForSeconds(Mathf.Max(1f, length - CrossfadeSeconds - 0.2f));
                if (!_active)
                {
                    yield break;
                }
                int next = UnityEngine.Random.Range(0, TrackFiles.Length);
                if (TrackFiles.Length > 1 && next == _track)
                {
                    next = (next + 1) % TrackFiles.Length;
                }
                _track = (byte)next;
                NetworkServer.SendToAll(new RaveStateMessage
                {
                    state = 2,
                    track = _track,
                });
                if (IsLocalHost())
                {
                    CrossfadeTo(_track);
                }
            }
        }

        private void Verbose(string message)
        {
            if (_verbose != null && _verbose.Value)
            {
                Log?.LogInfo(message);
            }
        }

        [HarmonyPatch(typeof(MyNetworkManager), "ReturnToMenu", new Type[0])]
        private static class ReturnToMenuPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                Instance?.AbortRave("return to menu");
            }
        }

        [HarmonyPatch(typeof(MyNetworkManager), "ReturnToMenu", new[] { typeof(string) })]
        private static class ReturnToMenuErrorPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                Instance?.AbortRave("return to menu");
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

    }

    public struct RaveStateMessage : NetworkMessage
    {
        public byte state;
        public byte track;
    }

    public struct RaveVisualMessage : NetworkMessage
    {
        public uint netId;
        public byte color;
        public byte kind;
    }
}
