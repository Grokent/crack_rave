using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrackRave
{
    /// <summary>
    /// Starts the game's TentacleEvent without grabs during the rave, and puts a
    /// colored glowing tip on every local tentacle.
    /// </summary>
    public static class RaveTentacleShow
    {
        private static TentacleEvent _event;
        private static bool _serverStarted;
        private static GameObject _localRoot;

        public static void BeginServer(float duration)
        {
            if (!NetworkServer.active || _serverStarted)
            {
                return;
            }
            TentacleEvent[] events = Object.FindObjectsByType<TentacleEvent>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (events.Length == 0)
            {
                Debug.Log("[Rave] no TentacleEvent in scene; skipping tentacles.");
                return;
            }

            _event = events[0];
            AccessTools.FieldRefAccess<TentacleEvent, bool>("grabEnabled")(_event) = false;
            AccessTools.FieldRefAccess<TentacleEvent, float>("lifetimeSeconds")(_event) = Mathf.Max(30f, duration);
            _serverStarted = true;

            EventDirector director = Object.FindFirstObjectByType<EventDirector>();
            if (director == null)
            {
                Debug.Log("[Rave] no EventDirector; skipping tentacles.");
                return;
            }

            GameObject starter = new GameObject("RaveTentacleStarter");
            starter.AddComponent<TentacleStarter>().Setup(_event, director);
        }

        public static void BeginLocal()
        {
            if (!NetworkClient.active || _localRoot != null)
            {
                return;
            }
            _localRoot = new GameObject("RaveTentacleGlow");
            _localRoot.AddComponent<TentacleGlowManager>();
        }

        public static void End(bool server)
        {
            if (server && _event != null && NetworkServer.active)
            {
                EventDirector director = Object.FindFirstObjectByType<EventDirector>();
                if (director != null)
                {
                    director.ServerEnd(_event);
                }
            }
            _event = null;
            _serverStarted = false;
            if (_localRoot != null)
            {
                Object.Destroy(_localRoot);
                _localRoot = null;
            }
        }

        private sealed class TentacleStarter : MonoBehaviour
        {
            private TentacleEvent _evt;
            private EventDirector _director;
            private float _deadline;

            public void Setup(TentacleEvent evt, EventDirector director)
            {
                _evt = evt;
                _director = director;
                _deadline = Time.time + 10f;
            }

            private void Update()
            {
                if (_evt == null || _director == null)
                {
                    Destroy(this);
                    return;
                }
                if (_evt.IsRunning)
                {
                    Destroy(this);
                    return;
                }
                if (Time.time > _deadline)
                {
                    Debug.Log("[Rave] tentacle event could not start (no usable egg recesses?).");
                    Destroy(this);
                    return;
                }
                if (_evt.ServerCanRun())
                {
                    _director.ServerForceRun(_evt);
                    Debug.Log("[Rave] tentacle event started non-aggressively.");
                    Destroy(this);
                }
            }
        }
    }

    public sealed class TentacleGlowManager : MonoBehaviour
    {
        private float _nextScan;
        private int _counter;
        private readonly List<GameObject> _glows = new List<GameObject>();

        private void Update()
        {
            if (Time.time < _nextScan)
            {
                return;
            }
            _nextScan = Time.time + 0.5f;
            Tentacle[] tentacles = Object.FindObjectsByType<Tentacle>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < tentacles.Length; i++)
            {
                Tentacle tentacle = tentacles[i];
                if (tentacle == null || tentacle.Tip == null)
                {
                    continue;
                }
                if (tentacle.GetComponentInChildren<TipGlow>(true) != null)
                {
                    continue;
                }
                GameObject glow = new GameObject("RaveTipGlow");
                glow.transform.SetParent(tentacle.Tip, false);
                glow.AddComponent<TipGlow>().Init(_counter++ % RavePalette.Colors.Length);
                _glows.Add(glow);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _glows.Count; i++)
            {
                if (_glows[i] != null)
                {
                    Object.Destroy(_glows[i]);
                }
            }
            _glows.Clear();
        }
    }

    public sealed class TipGlow : MonoBehaviour
    {
        public void Init(int index)
        {
            Color color = RavePalette.Colors[Mathf.Clamp(index, 0, RavePalette.Colors.Length - 1)];
            Material material = GlowstickVisual.MakeMaterial(color, true, null);

            GameObject rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(rod.GetComponent<Collider>());
            rod.name = "GlowRod";
            rod.transform.SetParent(transform, false);
            rod.transform.localPosition = Vector3.zero;
            rod.transform.localScale = new Vector3(0.003f, 0.018f, 0.003f);
            rod.GetComponent<MeshRenderer>().sharedMaterial = material;

            if (GlowstickVisual.TrailsEnabled)
            {
                Vector3 lossy = transform.lossyScale;
                float rodLength = Mathf.Abs(rod.transform.lossyScale.y) * 2f;
                if (rodLength < 0.001f)
                {
                    rodLength = 0.2f;
                }
                GameObject trailRoot = new GameObject("TipTrails");
                trailRoot.transform.SetParent(transform, false);
                trailRoot.transform.localScale = new Vector3(
                    1f / Mathf.Max(0.0001f, Mathf.Abs(lossy.x)),
                    1f / Mathf.Max(0.0001f, Mathf.Abs(lossy.y)),
                    1f / Mathf.Max(0.0001f, Mathf.Abs(lossy.z)));
                GlowstickVisual.BuildTrailBundle(
                    trailRoot.transform,
                    color,
                    rodLength,
                    Mathf.Clamp(rodLength * 0.16f, 0.012f, 0.08f));
            }

            GameObject lightObject = new GameObject("TipLight");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = Vector3.zero;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 8f;
            light.intensity = 4f;
            light.shadows = LightShadows.None;
        }
    }
}
