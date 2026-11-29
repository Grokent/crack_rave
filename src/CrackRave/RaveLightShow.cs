using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrackRave
{
    /// <summary>
    /// Client-side light show: room signs chase/alternate/pulse, and golf-cart
    /// roof light bars strobe red/blue like police vehicles. Everything restores
    /// on End().
    /// </summary>
    public static class RaveLightShow
    {
        private static GameObject _root;
        private static RaveSignShow _signs;
        private static RaveCartLights _carts;

        public static void Begin(bool signs, bool carts)
        {
            End();
            _root = new GameObject("RaveLightShow");
            if (signs)
            {
                _signs = _root.AddComponent<RaveSignShow>();
                _signs.Init();
            }
            if (carts)
            {
                _carts = _root.AddComponent<RaveCartLights>();
                _carts.Init();
            }
        }

        public static void End()
        {
            _signs = null;
            _carts = null;
            if (_root != null)
            {
                Object.Destroy(_root);
                _root = null;
            }
        }
    }

    public sealed class RaveSignShow : MonoBehaviour
    {
        private sealed class SignGroup
        {
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public Vector3 Center;
            public int Count;
        }

        private static readonly Color[][] Profiles =
        {
            new[]
            {
                new Color(1f, 0.03f, 0.02f),
                new Color(0.55f, 0.05f, 1f),
                new Color(0.05f, 0.2f, 1f),
            },
            new[]
            {
                new Color(1f, 0.05f, 0.75f),
                new Color(1f, 0.85f, 0.02f),
                new Color(1f, 0.9f, 0.85f),
            },
            new[]
            {
                new Color(0.2f, 1f, 0.05f),
                new Color(0.02f, 0.9f, 1f),
                new Color(0.05f, 0.2f, 1f),
            },
        };

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private List<SignGroup> _groups;
        private float _start;

        public void Init()
        {
            Renderer[] renderers = Object.FindObjectsByType<Renderer>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            Dictionary<string, SignGroup> map = new Dictionary<string, SignGroup>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !IsSignRenderer(renderer))
                {
                    continue;
                }
                Vector3 position = renderer.transform.position;
                string key = Mathf.RoundToInt(position.x * 2f) + "_" +
                             Mathf.RoundToInt(position.y * 2f) + "_" +
                             Mathf.RoundToInt(position.z * 2f);
                if (!map.TryGetValue(key, out SignGroup group))
                {
                    group = new SignGroup();
                    map[key] = group;
                }
                group.Renderers.Add(renderer);
                group.Center += position;
                group.Count++;
            }

            _groups = new List<SignGroup>();
            foreach (SignGroup group in map.Values)
            {
                group.Center /= Mathf.Max(1, group.Count);
                _groups.Add(group);
            }
            _groups.Sort((a, b) =>
            {
                int z = a.Center.z.CompareTo(b.Center.z);
                return z != 0 ? z : a.Center.x.CompareTo(b.Center.x);
            });
            _start = Time.time;
            Debug.Log("[Rave] sign groups: " + _groups.Count);
        }

        private static bool IsSignRenderer(Renderer renderer)
        {
            bool sign = false;
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material != null &&
                    (material.name.IndexOf("EmissiveSign", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     material.name.IndexOf("Sign", System.StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    sign = true;
                    break;
                }
            }
            if (!sign)
            {
                return false;
            }

            Transform transform = renderer.transform;
            while (transform != null)
            {
                string name = transform.name;
                if (name.IndexOf("Ghost", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("GolfCart", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
                transform = transform.parent;
            }
            return true;
        }

        private void Update()
        {
            if (_groups == null || _groups.Count == 0)
            {
                return;
            }
            float t = Time.time - _start;
            int profileIndex = (int)(t / 20f) % Profiles.Length;
            float local = t % 20f;
            int phase = Mathf.Clamp((int)(local / (20f / 3f)), 0, 2);
            Color[] profile = Profiles[profileIndex];
            Color blockColor = profile[phase];
            Color edgeColor = profile[(phase + 1) % 3];

            int n = _groups.Count;
            int beat = Mathf.FloorToInt(local * 2f);
            int blockStart;
            float intensity = 3f;
            if (local < 8f)
            {
                blockStart = beat;
            }
            else if (local < 12f)
            {
                blockStart = 16;
                intensity = 2.4f + 1.6f * (0.5f + 0.5f * Mathf.Sin(local * 10f));
            }
            else if (local < 16f)
            {
                blockStart = 16 - Mathf.FloorToInt((local - 12f) * 2f);
            }
            else
            {
                int p = Mathf.FloorToInt((local - 16f) * 2f);
                blockStart = 16 + ((p % 2 == 0) ? 0 : Mathf.Max(1, n / 2));
                intensity = 2.2f + 1.4f * ((beat % 2 == 0) ? 1f : 0f);
            }
            blockStart = ((blockStart % n) + n) % n;

            int window = Mathf.Min(3, n);
            for (int i = 0; i < n; i++)
            {
                int offset = ((i - blockStart) % n + n) % n;
                Color color = offset < window ? blockColor : edgeColor;
                SetGroup(_groups[i], color, intensity);
            }
        }

        private void SetGroup(SignGroup group, Color color, float intensity)
        {
            Color emission = color * intensity;
            for (int i = 0; i < group.Renderers.Count; i++)
            {
                Renderer renderer = group.Renderers[i];
                if (renderer == null)
                {
                    continue;
                }
                renderer.GetPropertyBlock(_block);
                _block.SetColor(EmissionColor, emission);
                renderer.SetPropertyBlock(_block);
            }
        }

        private void OnDestroy()
        {
            if (_groups == null)
            {
                return;
            }
            for (int i = 0; i < _groups.Count; i++)
            {
                SignGroup group = _groups[i];
                for (int j = 0; j < group.Renderers.Count; j++)
                {
                    if (group.Renderers[j] != null)
                    {
                        group.Renderers[j].SetPropertyBlock(null);
                    }
                }
            }
        }
    }

    public sealed class RaveCartLights : MonoBehaviour
    {
        private readonly List<CartPoliceBar> _bars = new List<CartPoliceBar>();

        public void Init()
        {
            // Scan every renderer in the scene, not just objects with a GolfCart
            // component: parked/display carts have the same roof bar but no
            // GolfCart, and they were being left on their original white cycle.
            MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int candidates = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                if (renderer == null || renderer.GetComponent<CartPoliceBar>() != null)
                {
                    continue;
                }
                if (!HasFlashBulb(renderer))
                {
                    continue;
                }
                candidates++;
                if (!UnderGolfCart(renderer.transform) || UnderGhost(renderer.transform))
                {
                    continue;
                }
                CartPoliceBar bar = renderer.gameObject.AddComponent<CartPoliceBar>();
                if (bar.Init(renderer))
                {
                    _bars.Add(bar);
                }
                else
                {
                    Object.Destroy(bar);
                }
            }
            Debug.Log("[Rave] cart police bars: " + _bars.Count + " of " + candidates +
                      " flash-bulb renderer(s).");
        }

        private static bool UnderGolfCart(Transform t)
        {
            while (t != null)
            {
                if (t.name.IndexOf("GolfCart", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                t = t.parent;
            }
            return false;
        }

        private static bool UnderGhost(Transform t)
        {
            while (t != null)
            {
                if (t.name.IndexOf("Ghost", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.GetComponent<PlacementGhost>() != null)
                {
                    return true;
                }
                t = t.parent;
            }
            return false;
        }

        private static bool HasFlashBulb(Renderer renderer)
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null &&
                    materials[i].name.IndexOf("FlashBulb", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _bars.Count; i++)
            {
                if (_bars[i] != null)
                {
                    Object.Destroy(_bars[i]);
                }
            }
        }
    }

    /// <summary>
    /// Turns a cart's white flash into a police alternation.
    ///
    /// SH_FlashBulb only ever *emits* _OnColor: the compiled shader does
    /// `flash = lerp(_OffColor, _OnColor, on); final = flash * on + lit`, so
    /// _OffColor is merely the unlit albedo and contributes no light. The shader's
    /// own per-bulb phase also cannot give the two bulbs different colours from a
    /// single material. So pin the shader always-on (`_Step = 1`) and animate
    /// _OnColor from this component: red, dark, blue, dark at the vanilla 1 Hz.
    /// The real bar geometry and emission are kept; the material is restored on
    /// End().
    /// </summary>
    public sealed class CartPoliceBar : MonoBehaviour
    {
        // HDR, like the vanilla _OnColor (~24). Blue is given a slightly higher
        // luminance because the eye reads it dimmer at the same output.
        private static readonly Color Red = new Color(1f, 0.02f, 0.02f) * 20f;
        private static readonly Color Blue = new Color(0.03f, 0.12f, 1f) * 36f;
        private static readonly Color Off = new Color(0.02f, 0.02f, 0.02f);

        private const float CycleSeconds = 1f;      // vanilla _CycleSpeed = 1
        private const float OnSeconds = 0.42f;      // rest of each half is a dark gap

        private enum Phase
        {
            Unknown = -1,
            Dark = 0,
            Red = 1,
            Blue = 2,
        }

        private sealed class SlotBackup
        {
            public int Index;
            public Material Original;
        }

        private readonly List<SlotBackup> _slots = new List<SlotBackup>();
        private readonly List<Material> _materials = new List<Material>();
        private MeshRenderer _renderer;
        private Phase _phase = Phase.Unknown;

        public bool Init(MeshRenderer renderer)
        {
            _renderer = renderer;
            Material[] materials = renderer.sharedMaterials;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                Material material = materials[slot];
                if (material == null ||
                    material.name.IndexOf("FlashBulb", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                if (!material.HasProperty("_OnColor") || !material.HasProperty("_Step"))
                {
                    Debug.LogWarning("[Rave] police bar: '" + material.name +
                                     "' has no _OnColor/_Step; skipped.");
                    continue;
                }

                Material police = new Material(material)
                {
                    name = material.name + " (RavePolice)",
                };
                // Freeze the shader's own cycle and force its "on" branch for every
                // vertex, so the whole bar shows exactly the colour we set below.
                police.SetFloat("_CycleSpeed", 0f);
                police.SetFloat("_Step", 1f);
                police.SetColor("_OnColor", Off);
                _materials.Add(police);

                Material[] replaced = (Material[])materials.Clone();
                replaced[slot] = police;
                renderer.sharedMaterials = replaced;
                _slots.Add(new SlotBackup { Index = slot, Original = material });
            }

            if (_slots.Count == 0)
            {
                return false;
            }
            Debug.Log("[Rave] police bar on '" + renderer.name + "': " +
                      _slots.Count + " flash-bulb slot(s).");
            return true;
        }

        private void Update()
        {
            if (_materials.Count == 0)
            {
                return;
            }
            float phase = Mathf.Repeat(Time.time, CycleSeconds);
            Phase next;
            Color color;
            if (phase < OnSeconds)
            {
                next = Phase.Red;
                color = Red;
            }
            else if (phase < CycleSeconds * 0.5f)
            {
                next = Phase.Dark;
                color = Off;
            }
            else if (phase < CycleSeconds * 0.5f + OnSeconds)
            {
                next = Phase.Blue;
                color = Blue;
            }
            else
            {
                next = Phase.Dark;
                color = Off;
            }
            if (next == _phase)
            {
                return;
            }
            _phase = next;
            for (int i = 0; i < _materials.Count; i++)
            {
                if (_materials[i] != null)
                {
                    _materials[i].SetColor("_OnColor", color);
                }
            }
        }

        private void OnDestroy()
        {
            if (_renderer != null)
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    SlotBackup slot = _slots[i];
                    Material[] materials = _renderer.sharedMaterials;
                    if (slot.Index < materials.Length)
                    {
                        materials[slot.Index] = slot.Original;
                        _renderer.sharedMaterials = materials;
                    }
                }
            }
            _slots.Clear();
            for (int i = 0; i < _materials.Count; i++)
            {
                if (_materials[i] != null)
                {
                    Object.Destroy(_materials[i]);
                }
            }
            _materials.Clear();
        }
    }
}
