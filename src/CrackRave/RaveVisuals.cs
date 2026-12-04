using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrackRave
{
    public static class RavePalette
    {
        public static readonly string[] Names =
        {
            "Cyan", "Magenta", "Lime", "Orange", "Yellow", "Red", "Blue", "Violet",
        };

        public static readonly Color[] Colors =
        {
            new Color(0.00f, 0.85f, 1.00f),
            new Color(1.00f, 0.05f, 0.75f),
            new Color(0.25f, 1.00f, 0.05f),
            new Color(1.00f, 0.25f, 0.02f),
            new Color(1.00f, 0.85f, 0.02f),
            new Color(1.00f, 0.02f, 0.03f),
            new Color(0.05f, 0.25f, 1.00f),
            new Color(0.55f, 0.05f, 1.00f),
        };
    }

    /// <summary>
    /// Hotbar/inventory sprites for the glowsticks, one per palette colour. The
    /// PNGs are embedded from art/icons so the icon always matches the stick
    /// colour and the flashlight-style diagonal framing.
    /// </summary>
    internal static class RaveIconSprites
    {
        private static Sprite[] _sprites;

        public static Sprite For(int index)
        {
            Ensure();
            if (_sprites == null)
            {
                return null;
            }
            return _sprites[Mathf.Clamp(index, 0, _sprites.Length - 1)];
        }

        private static void Ensure()
        {
            if (_sprites != null)
            {
                return;
            }
            Assembly assembly = Assembly.GetExecutingAssembly();
            _sprites = new Sprite[RavePalette.Names.Length];
            for (int i = 0; i < RavePalette.Names.Length; i++)
            {
                string resource = "CrackRave.icons.glowstick-" +
                                  RavePalette.Names[i].ToLowerInvariant() + ".png";
                try
                {
                    using (Stream stream = assembly.GetManifestResourceStream(resource))
                    {
                        if (stream == null)
                        {
                            Debug.LogWarning("[Rave] missing icon resource: " + resource);
                            continue;
                        }
                        byte[] bytes = new byte[stream.Length];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int chunk = stream.Read(bytes, read, bytes.Length - read);
                            if (chunk <= 0)
                            {
                                break;
                            }
                            read += chunk;
                        }
                        Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (!texture.LoadImage(bytes))
                        {
                            Debug.LogWarning("[Rave] icon decode failed: " + resource);
                            continue;
                        }
                        texture.filterMode = FilterMode.Bilinear;
                        texture.wrapMode = TextureWrapMode.Clamp;
                        texture.name = "GlowstickIcon_" + RavePalette.Names[i];
                        Sprite sprite = Sprite.Create(texture,
                            new Rect(0f, 0f, texture.width, texture.height),
                            new Vector2(0.5f, 0.5f), 100f);
                        sprite.name = texture.name;
                        _sprites[i] = sprite;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Rave] icon load failed (" + resource + "): " + e.Message);
                }
            }
            Debug.Log("[Rave] glowstick icons loaded: " + Count());
        }

        private static int Count()
        {
            int count = 0;
            if (_sprites != null)
            {
                for (int i = 0; i < _sprites.Length; i++)
                {
                    if (_sprites[i] != null)
                    {
                        count++;
                    }
                }
            }
            return count;
        }
    }

    public sealed class GlowstickVisual : MonoBehaviour
    {
        private Material _body;
        private Light _light;
        private readonly List<TrailRenderer> _trails = new List<TrailRenderer>();
        private int _color;
        private static Mesh _loopMesh;

        internal static float ThrowMultiplier = 3f;
        internal static bool TrailsEnabled = true;
        internal static float TrailWidth = 0.09f;
        internal static float TrailSpan = 0.55f;
        internal static int TrailStrands = 7;

        public string DisplayName => RavePalette.Names[_color] + " Glowstick";

        public Sprite Icon => RaveIconSprites.For(_color);

        public static void Attach(GameObject root, byte colorIndex)
        {
            if (root == null)
            {
                return;
            }
            GlowstickVisual visual = root.GetComponent<GlowstickVisual>();
            if (visual == null)
            {
                visual = root.AddComponent<GlowstickVisual>();
                visual.Build(root, colorIndex);
            }
            visual.SetColor(colorIndex);
        }

        private void Build(GameObject root, byte colorIndex)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Material template = renderers.Length > 0 ? renderers[0].sharedMaterial : null;
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].enabled = false;
            }

            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].enabled = false;
            }

            GameObject visual = new GameObject("GlowstickVisual");
            visual.transform.SetParent(root.transform, false);

            _body = MakeMaterial(RavePalette.Colors[colorIndex], true, template);
            Material cap = MakeMaterial(new Color(0.025f, 0.028f, 0.034f), false, template);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(body.GetComponent<Collider>());
            body.name = "Tube";
            body.transform.SetParent(visual.transform, false);
            body.transform.localScale = new Vector3(0.066f, 0.28f, 0.066f);
            body.GetComponent<MeshRenderer>().sharedMaterial = _body;

            if (TrailsEnabled)
            {
                _trails.AddRange(BuildTrailBundle(
                    root.transform, RavePalette.Colors[colorIndex], TrailSpan, TrailWidth));
            }

            AddCap(visual.transform, cap, 0.306f);
            AddCap(visual.transform, cap, -0.306f);
            AddLoop(visual.transform, cap);

            GameObject lightObject = new GameObject("GlowLight");
            lightObject.transform.SetParent(visual.transform, false);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.range = 20f;
            _light.intensity = 35f;
            AddVolumetricLight(lightObject);

            SetColor(colorIndex);
        }

        /// <summary>
        /// Give the runtime light the same volumetric registration the game's lantern
        /// and flashlight have. A bare Light tints nearby surfaces but contributes
        /// nothing to Buto's fog, which is why the glowsticks looked flat next to a
        /// lantern.
        /// </summary>
        internal static void AddVolumetricLight(GameObject lightObject)
        {
            if (lightObject == null)
            {
                return;
            }
            try
            {
                Type type = AccessTools.TypeByName("OccaSoftware.Buto.Runtime.ButoLight");
                if (type == null)
                {
                    return;
                }
                Component component = lightObject.AddComponent(type);
                AccessTools.Method(type, "SetInheritance")?.Invoke(component, new object[] { true });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Rave] couldn't add the volumetric light: " + ex.Message);
            }
        }

        private static void AddCap(Transform parent, Material material, float y)
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(cap.GetComponent<Collider>());
            cap.name = "Cap";
            cap.transform.SetParent(parent, false);
            cap.transform.localPosition = new Vector3(0f, y, 0f);
            cap.transform.localScale = new Vector3(0.074f, 0.026f, 0.074f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void AddLoop(Transform parent, Material material)
        {
            if (_loopMesh == null)
            {
                _loopMesh = TorusMesh.Create(0.026f, 0.0045f, 20, 8);
            }
            GameObject loop = new GameObject("Loop");
            loop.transform.SetParent(parent, false);
            loop.transform.localPosition = new Vector3(0f, 0.365f, 0f);
            loop.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MeshFilter filter = loop.AddComponent<MeshFilter>();
            filter.sharedMesh = _loopMesh;
            MeshRenderer renderer = loop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }

        private void SetColor(byte colorIndex)
        {
            int index = Mathf.Clamp(colorIndex, 0, RavePalette.Colors.Length - 1);
            _color = index;
            Color color = RavePalette.Colors[index];
            if (_body != null)
            {
                SetMaterialColor(_body, color, true);
            }
            if (_light != null)
            {
                _light.color = color;
            }
            for (int i = 0; i < _trails.Count; i++)
            {
                if (_trails[i] != null)
                {
                    _trails[i].colorGradient = MakeTrailGradient(color);
                }
            }
        }

        internal static Gradient MakeTrailGradient(Color color)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(color, 0f),
                    new GradientColorKey(color, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.7f, 0f),
                    new GradientAlphaKey(0f, 1f),
                });
            return gradient;
        }

        /// <summary>
        /// Builds several parallel trails spread along the stick's long axis, so the
        /// tracer covers the whole length of the glowstick instead of a thin line.
        /// </summary>
        internal static List<TrailRenderer> BuildTrailBundle(
            Transform parent, Color color, float span, float strandWidth)
        {
            List<TrailRenderer> trails = new List<TrailRenderer>();
            int strands = Mathf.Clamp(TrailStrands, 1, 15);
            Material material = MakeTrailMaterial();
            Gradient gradient = MakeTrailGradient(color);
            for (int i = 0; i < strands; i++)
            {
                float t = strands == 1 ? 0f : (i / (float)(strands - 1)) - 0.5f;
                GameObject trailObject = new GameObject("Trail" + i);
                trailObject.transform.SetParent(parent, false);
                trailObject.transform.localPosition = new Vector3(0f, t * span, 0f);
                TrailRenderer trail = trailObject.AddComponent<TrailRenderer>();
                trail.time = 0.45f;
                trail.startWidth = strandWidth;
                trail.endWidth = 0.006f;
                trail.minVertexDistance = 0.03f;
                trail.numCapVertices = 4;
                trail.alignment = LineAlignment.View;
                trail.textureMode = LineTextureMode.Stretch;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.material = material;
                trail.colorGradient = gradient;
                trails.Add(trail);
            }
            return trails;
        }

        internal static Material MakeTrailMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            Material material = new Material(shader);
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", Color.white);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.renderQueue = 3000;
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            return material;
        }

        internal static Material MakeMaterial(Color color, bool emissive, Material template, float emissionMultiplier = 3f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            Material material = shader != null
                ? new Material(shader)
                : new Material(template != null ? template.shader : Shader.Find("Unlit/Color"));
            SetMaterialColor(material, color, emissive, emissionMultiplier);
            return material;
        }

        internal static void SetMaterialColor(Material material, Color color, bool emissive, float emissionMultiplier = 3f)
        {
            if (material == null)
            {
                return;
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.35f);
            }
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0.1f);
            }
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", color * emissionMultiplier);
                }
            }
        }
    }

    public sealed class NecklaceVisual : MonoBehaviour
    {
        private const float NecklaceEmission = 1.5f;

        private Material _ring;
        private Light _light;
        private int _color;
        private static Mesh _necklaceMesh;

        public static void Attach(GameObject root, byte colorIndex)
        {
            if (root == null)
            {
                return;
            }
            NecklaceVisual visual = root.GetComponent<NecklaceVisual>();
            if (visual == null)
            {
                visual = root.AddComponent<NecklaceVisual>();
                visual.Build(root, colorIndex);
            }
            visual.SetColor(colorIndex);
        }

        private void Build(GameObject root, byte colorIndex)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Material template = renderers.Length > 0 ? renderers[0].sharedMaterial : null;
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].enabled = false;
            }
            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].enabled = false;
            }

            GameObject visual = new GameObject("NecklaceVisual");
            visual.transform.SetParent(root.transform, false);

            _ring = GlowstickVisual.MakeMaterial(
                RavePalette.Colors[colorIndex], true, template, NecklaceEmission);

            if (_necklaceMesh == null)
            {
                _necklaceMesh = TorusMesh.Create(0.13f, 0.009f, 32, 10);
            }
            GameObject ring = new GameObject("Ring");
            ring.transform.SetParent(visual.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            MeshFilter filter = ring.AddComponent<MeshFilter>();
            filter.sharedMesh = _necklaceMesh;
            MeshRenderer renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _ring;

            GameObject lightObject = new GameObject("GlowLight");
            lightObject.transform.SetParent(visual.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.range = 8f;
            _light.intensity = 6f;
            GlowstickVisual.AddVolumetricLight(lightObject);

            SetColor(colorIndex);
        }

        private void SetColor(byte colorIndex)
        {
            int index = Mathf.Clamp(colorIndex, 0, RavePalette.Colors.Length - 1);
            _color = index;
            Color color = RavePalette.Colors[index];
            if (_ring != null)
            {
                GlowstickVisual.SetMaterialColor(_ring, color, true, NecklaceEmission);
            }
            if (_light != null)
            {
                _light.color = color;
            }
        }

        internal static Material MakeTrailMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            Material material = new Material(shader);
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", Color.white);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.renderQueue = 3000;
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            return material;
        }
    }

    public static class TorusMesh
    {
        public static Mesh Create(float majorRadius, float minorRadius, int majorSegments, int minorSegments)
        {
            Vector3[] vertices = new Vector3[(majorSegments + 1) * (minorSegments + 1)];
            Vector3[] normals = new Vector3[vertices.Length];
            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[majorSegments * minorSegments * 6];

            for (int i = 0; i <= majorSegments; i++)
            {
                float u = (float)i / majorSegments;
                float theta = u * Mathf.PI * 2f;
                Vector3 center = new Vector3(Mathf.Cos(theta) * majorRadius, 0f, Mathf.Sin(theta) * majorRadius);
                for (int j = 0; j <= minorSegments; j++)
                {
                    float v = (float)j / minorSegments;
                    float phi = v * Mathf.PI * 2f;
                    Vector3 normal = new Vector3(
                        Mathf.Cos(theta) * Mathf.Cos(phi),
                        Mathf.Sin(phi),
                        Mathf.Sin(theta) * Mathf.Cos(phi));
                    int index = i * (minorSegments + 1) + j;
                    vertices[index] = center + normal * minorRadius;
                    normals[index] = normal;
                    uvs[index] = new Vector2(u, v);
                }
            }

            int t = 0;
            for (int i = 0; i < majorSegments; i++)
            {
                for (int j = 0; j < minorSegments; j++)
                {
                    int a = i * (minorSegments + 1) + j;
                    int b = a + minorSegments + 1;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                    triangles[t++] = a + 1;
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "RaveTorus";
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    [HarmonyPatch(typeof(HeldItem), "GetDisplayName")]
    internal static class GlowstickDisplayNamePatch
    {
        [HarmonyPostfix]
        private static void Postfix(HeldItem __instance, ref string __result)
        {
            GlowstickVisual visual = __instance.GetComponent<GlowstickVisual>();
            if (visual != null)
            {
                __result = visual.DisplayName;
            }
        }
    }

    /// <summary>
    /// The glowstick is built from the flashlight prefab, so ItemIcons would hand
    /// the hotbar the flashlight sprite. Give it the matching glowstick artwork.
    /// </summary>
    [HarmonyPatch(typeof(ItemIcons), "For")]
    internal static class GlowstickIconPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HeldItem item, ref Sprite __result)
        {
            GlowstickVisual visual = item != null ? item.GetComponent<GlowstickVisual>() : null;
            if (visual == null)
            {
                return;
            }
            Sprite icon = visual.Icon;
            if (icon != null)
            {
                __result = icon;
            }
        }
    }

    [HarmonyPatch(typeof(HeldItem), "ModifyDropVelocity")]
    internal static class GlowstickThrowPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HeldItem __instance, ref Vector3 __result)
        {
            if (__instance.GetComponent<GlowstickVisual>() != null)
            {
                __result *= GlowstickVisual.ThrowMultiplier;
            }
        }
    }

    [HarmonyPatch(typeof(Flashlight), "GetActionPrompts")]
    internal static class GlowstickPromptPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Flashlight __instance, List<string> list)
        {
            if (__instance.GetComponent<GlowstickVisual>() != null)
            {
                list.Clear();
            }
        }
    }

    [HarmonyPatch(typeof(Flashlight), "OnUseStart")]
    internal static class GlowstickUsePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Flashlight __instance)
        {
            return __instance.GetComponent<GlowstickVisual>() == null;
        }
    }
}
