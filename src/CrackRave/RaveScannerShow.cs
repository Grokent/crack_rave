using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrackRave
{
    /// <summary>
    /// Makes the egg scanner sweep the room during the rave and project a
    /// rotating laser show (fan, grid and figure-8 patterns).
    /// </summary>
    public static class RaveScannerShow
    {
        private static GameObject _serverRoot;
        private static GameObject _localRoot;

        public static void BeginServer()
        {
            if (!NetworkServer.active || _serverRoot != null)
            {
                return;
            }
            ScannerRig rig = ScannerRig.instance;
            if (rig == null)
            {
                rig = Object.FindFirstObjectByType<ScannerRig>();
            }
            if (rig == null)
            {
                Debug.Log("[Rave] no ScannerRig in the scene; scanner show skipped.");
                return;
            }
            _serverRoot = new GameObject("RaveScannerAim");
            _serverRoot.AddComponent<RaveScannerAim>().Init(rig);
            Debug.Log("[Rave] scanner aim director started.");
        }

        public static void BeginLocal()
        {
            if (_localRoot != null)
            {
                return;
            }
            ScannerArm arm = Object.FindFirstObjectByType<ScannerArm>();
            if (arm == null)
            {
                Debug.Log("[Rave] no ScannerArm in the scene; laser show skipped.");
                return;
            }
            Transform lens = AccessTools.Field(typeof(ScannerArm), "lens")?.GetValue(arm) as Transform;
            if (lens == null)
            {
                Debug.Log("[Rave] scanner has no lens transform; laser show skipped.");
                return;
            }
            _localRoot = new GameObject("RaveScannerLaser");
            _localRoot.AddComponent<RaveScannerLaser>().Init(lens);
            ScannerArm[] arms = Object.FindObjectsByType<ScannerArm>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            _localRoot.AddComponent<RaveScannerNoise>().Init(arms);
            Debug.Log("[Rave] scanner laser show started.");
        }

        public static void End()
        {
            if (_serverRoot != null)
            {
                Object.Destroy(_serverRoot);
                _serverRoot = null;
            }
            if (_localRoot != null)
            {
                Object.Destroy(_localRoot);
                _localRoot = null;
            }
        }
    }

    public sealed class RaveScannerAim : MonoBehaviour
    {
        private ScannerRig _rig;
        private float _time;
        private float _nextLog;

        public void Init(ScannerRig rig)
        {
            _rig = rig;
        }

        private void Update()
        {
            if (_rig == null || !NetworkServer.active)
            {
                return;
            }
            float dt = Time.deltaTime;
            // Sweep around the egg continuously, drifting up and down slowly.
            float azDelta = 24f * dt;
            float latDelta = Mathf.Cos(_time * 0.45f) * 0.055f * dt;
            _rig.ServerDriveAim(azDelta, latDelta, 0f, 0f, false);
            _time += dt;
            if (Time.time >= _nextLog)
            {
                _nextLog = Time.time + 5f;
                Debug.Log("[Rave] scanner aim az=" + _rig.Azimuth.ToString("0") +
                          " lat=" + _rig.Latitude.ToString("0.00"));
            }
        }
    }

    /// <summary>
    /// Drops the scanner arm's motor loop volume to 10% while the show runs.
    /// </summary>
    public sealed class RaveScannerNoise : MonoBehaviour
    {
        private sealed class Saved
        {
            public BotMotorLoop Loop;
            public Vector2 Range;
        }

        private readonly List<Saved> _saved = new List<Saved>();

        public void Init(ScannerArm[] arms)
        {
            for (int i = 0; i < arms.Length; i++)
            {
                if (arms[i] == null)
                {
                    continue;
                }
                Lower(AccessTools.Field(typeof(ScannerArm), "rotateLoop")?.GetValue(arms[i]) as BotMotorLoop);
                Lower(AccessTools.Field(typeof(ScannerArm), "liftLoop")?.GetValue(arms[i]) as BotMotorLoop);
            }
            Debug.Log("[Rave] scanner motor volume at 10% (" + _saved.Count + " loops).");
        }

        private static readonly FieldInfo RangeField =
            AccessTools.Field(typeof(BotMotorLoop), "volumeRange");

        private void Lower(BotMotorLoop loop)
        {
            if (loop == null || RangeField == null)
            {
                return;
            }
            Vector2 range = (Vector2)RangeField.GetValue(loop);
            _saved.Add(new Saved { Loop = loop, Range = range });
            RangeField.SetValue(loop, range * 0.1f);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _saved.Count; i++)
            {
                Saved saved = _saved[i];
                if (saved.Loop != null)
                {
                    RangeField.SetValue(saved.Loop, saved.Range);
                }
            }
            Debug.Log("[Rave] scanner motor volume restored (" + _saved.Count + " loops).");
            _saved.Clear();
        }
    }

    public sealed class RaveScannerLaser : MonoBehaviour
    {
        private enum Pattern
        {
            Fan,
            Grid,
            FigureEight,
            Spread,
            Floor,
        }

        private enum Tint
        {
            Rainbow,
            Green,
            Blue,
            White,
        }

        private readonly struct Mode
        {
            public readonly Pattern Pattern;
            public readonly Tint Tint;

            public Mode(Tint tint, Pattern pattern)
            {
                Tint = tint;
                Pattern = pattern;
            }
        }

        // Rainbow is a single mode; the rest are solid colors.
        private static readonly Mode[] Modes =
        {
            new Mode(Tint.Rainbow, Pattern.Fan),
            new Mode(Tint.Green, Pattern.Grid),
            new Mode(Tint.Blue, Pattern.FigureEight),
            new Mode(Tint.White, Pattern.Spread),
            new Mode(Tint.Green, Pattern.Floor),
            new Mode(Tint.Blue, Pattern.Spread),
            new Mode(Tint.White, Pattern.Fan),
            new Mode(Tint.Green, Pattern.FigureEight),
        };

        private static readonly float[] SpreadYaw = { -85f, -62f, -40f, 40f, 62f, 85f };
        private static readonly float[] SpreadPitch = { -32f, -11f, 11f, 32f };

        private const int FanBeams = 11;
        private const int GridSide = 5;
        private const int GridBeams = GridSide * GridSide;
        private const int FloorBeams = 11;
        private const int TotalBeams = 30;
        private const float ModeSeconds = 9f;

        private sealed class Beam
        {
            public LineRenderer Line;
            public Material Material;
        }

        private Transform _lens;
        private Transform _orb;
        private Material _material;
        private readonly List<Beam> _beams = new List<Beam>();
        private float _time;
        private int _lastMode = -1;

        private static readonly Color Green = new Color(0.06f, 1f, 0.18f);
        private static readonly Color Blue = new Color(0.1f, 0.3f, 1f);
        private static readonly Color White = new Color(1f, 1f, 1f);

        public void Init(Transform lens)
        {
            _lens = lens;
            _material = MakeLaserMaterial();
            Debug.Log("[Rave] laser material shader: " + (_material != null && _material.shader != null
                ? _material.shader.name
                : "missing"));
            for (int i = 0; i < TotalBeams; i++)
            {
                GameObject go = new GameObject("Laser" + i);
                go.transform.SetParent(transform, false);
                LineRenderer line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.startWidth = 0.055f;
                line.endWidth = 0.022f;
                line.numCapVertices = 2;
                line.numCornerVertices = 2;
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                Material own = new Material(_material);
                line.sharedMaterial = own;
                line.enabled = false;
                _beams.Add(new Beam { Line = line, Material = own });
            }

            AddLensGlow();
        }

        private void AddLensGlow()
        {
            GameObject glow = new GameObject("LensGlow");
            glow.transform.SetParent(_lens, false);
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.35f, 0.9f, 1f);
            light.range = 6f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;

            // Keep the visible lens dot in world units: the scanner lens is under a
            // 100x FBX scale, so a local-scale sphere becomes an enormous ball.
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(orb.GetComponent<Collider>());
            orb.name = "LensOrb";
            orb.transform.SetParent(transform, false);
            orb.transform.localScale = Vector3.one * 0.1f;
            orb.GetComponent<MeshRenderer>().sharedMaterial =
                GlowstickVisual.MakeMaterial(new Color(0.4f, 0.95f, 1f), true, null);
            _orb = orb.transform;
        }

        private void Update()
        {
            if (_lens == null)
            {
                return;
            }
            _time += Time.deltaTime;
            if (_orb != null)
            {
                _orb.position = _lens.position + _lens.forward * 0.05f;
                _orb.rotation = _lens.rotation;
            }

            int modeIndex = Mathf.FloorToInt(_time / ModeSeconds) % Modes.Length;
            if (modeIndex != _lastMode)
            {
                _lastMode = modeIndex;
                Debug.Log("[Rave] laser mode: " + Modes[modeIndex].Tint + " " + Modes[modeIndex].Pattern);
            }
            Mode mode = Modes[modeIndex];

            Vector3 origin = _lens.position + _lens.forward * 0.15f;
            Vector3 forward = _lens.forward;
            Vector3 right = _lens.right;
            Vector3 up = _lens.up;

            int used = 0;
            switch (mode.Pattern)
            {
                case Pattern.Fan:
                    used = FanBeams;
                    for (int i = 0; i < used; i++)
                    {
                        float t = used == 1 ? 0.5f : i / (float)(used - 1);
                        float yaw = Mathf.Lerp(-55f, 55f, t) + Mathf.Sin(_time * 1.2f) * 12f;
                        float pitch = Mathf.Sin(_time * 2.1f + i * 0.8f) * 9f;
                        Vector3 dir = Quaternion.AngleAxis(yaw, up) *
                                      Quaternion.AngleAxis(pitch, right) * forward;
                        Draw(i, origin, dir, BeamColor(mode.Tint, i));
                    }
                    break;

                case Pattern.Grid:
                    used = GridBeams;
                    for (int i = 0; i < used; i++)
                    {
                        int ix = i % GridSide;
                        int iy = i / GridSide;
                        float yaw = (ix - 2) * 11f + Mathf.Sin(_time * 0.8f) * 9f;
                        float pitch = (iy - 2) * 6.5f + Mathf.Cos(_time * 0.65f) * 5f;
                        Vector3 dir = Quaternion.AngleAxis(yaw, up) *
                                      Quaternion.AngleAxis(pitch, right) * forward;
                        Draw(i, origin, dir, BeamColor(mode.Tint, i));
                    }
                    break;

                case Pattern.FigureEight:
                    used = 3;
                    float phase = _time * 1.25f;
                    for (int i = 0; i < used; i++)
                    {
                        float t = phase + i * 0.055f;
                        float yaw = Mathf.Sin(t) * 38f;
                        float pitch = Mathf.Sin(t * 2f) * 20f;
                        Vector3 dir = Quaternion.AngleAxis(yaw, up) *
                                      Quaternion.AngleAxis(pitch, right) * forward;
                        Draw(i, origin, dir, BeamColor(mode.Tint, i));
                    }
                    break;

                case Pattern.Spread:
                    // Wide walls/ceiling sweep, deliberately skipping the egg's center.
                    used = Mathf.Min(TotalBeams, SpreadYaw.Length * SpreadPitch.Length);
                    for (int i = 0; i < used; i++)
                    {
                        float yaw = SpreadYaw[i % SpreadYaw.Length] +
                                    Mathf.Sin(_time * 0.7f + i) * 8f;
                        float pitch = SpreadPitch[i / SpreadYaw.Length] +
                                      Mathf.Cos(_time * 0.9f + i * 0.4f) * 6f;
                        Vector3 dir = Quaternion.AngleAxis(yaw, up) *
                                      Quaternion.AngleAxis(pitch, right) * forward;
                        Draw(i, origin, dir, BeamColor(mode.Tint, i));
                    }
                    break;

                case Pattern.Floor:
                    // Horizontal fan tilted down so the beams sweep the floor around
                    // the room rather than bunching up on the egg.
                    used = FloorBeams;
                    Vector3 flat = Vector3.ProjectOnPlane(forward, Vector3.up);
                    if (flat.sqrMagnitude < 0.0001f)
                    {
                        flat = Vector3.ProjectOnPlane(right, Vector3.up);
                    }
                    flat.Normalize();
                    for (int i = 0; i < used; i++)
                    {
                        float t = used == 1 ? 0.5f : i / (float)(used - 1);
                        float yaw = Mathf.Lerp(-80f, 80f, t) + Mathf.Sin(_time * 0.6f) * 18f;
                        float down = 32f + Mathf.Sin(_time * 0.9f + t * 2.5f) * 12f;
                        Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * flat;
                        dir = (dir * Mathf.Cos(down * Mathf.Deg2Rad) +
                               Vector3.down * Mathf.Sin(down * Mathf.Deg2Rad)).normalized;
                        Draw(i, origin, dir, BeamColor(mode.Tint, i));
                    }
                    break;
            }

            for (int i = used; i < _beams.Count; i++)
            {
                _beams[i].Line.enabled = false;
            }
        }

        private Color BeamColor(Tint tint, int index)
        {
            switch (tint)
            {
                case Tint.Green:
                    return Green;
                case Tint.Blue:
                    return Blue;
                case Tint.White:
                    return White;
                default:
                    int colorIndex = (index + Mathf.FloorToInt(_time * 0.35f)) % RavePalette.Colors.Length;
                    return RavePalette.Colors[colorIndex];
            }
        }

        private void Draw(int index, Vector3 origin, Vector3 dir, Color color)
        {
            Beam beam = _beams[index];
            Vector3 end = Raycast(origin, dir);
            beam.Line.SetPosition(0, origin);
            beam.Line.SetPosition(1, end);
            beam.Line.enabled = true;
            beam.Material.SetColor("_BaseColor", color);
            beam.Material.SetColor("_Color", color);
            beam.Line.startColor = new Color(1f, 1f, 1f, 0.95f);
            beam.Line.endColor = new Color(1f, 1f, 1f, 0.08f);
        }

        private static Vector3 Raycast(Vector3 origin, Vector3 dir)
        {
            if (Physics.Raycast(origin, dir, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return origin + dir * 45f;
        }

        private static Material MakeLaserMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }
            Material material;
            if (shader != null)
            {
                material = new Material(shader);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 2f);
                material.SetFloat("_SrcBlend", 1f);
                material.SetFloat("_DstBlend", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.SetColor("_BaseColor", Color.white);
                material.SetColor("_Color", Color.white);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3000;
            }
            else
            {
                material = GlowstickVisual.MakeTrailMaterial();
            }
            return material;
        }
    }
}
