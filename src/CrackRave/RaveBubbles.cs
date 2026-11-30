using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrackRave
{
    /// <summary>
    /// Releases slow soap bubbles around the main chamber during the rave.
    /// Purely cosmetic and client-local, like the light show: each client runs
    /// its own system, so there is no network traffic and no shared state.
    ///
    /// The chamber is centred on the egg, so bubbles are emitted in the ring
    /// around it at roughly head height rather than high above the pizza tables.
    /// </summary>
    internal static class RaveBubbles
    {
        internal static float Rate = 20f;
        private const float MinSpawnHeight = 3.5f;
        private const float MaxSpawnHeight = 26f;
        internal const float MinLifetime = 30f;
        internal const float MaxLifetime = 55f;
        private const float MinRoomHalf = 18f;
        private const float MaxRoomHalf = 30f;

        private static GameObject _root;
        private static Material _material;

        private sealed class Room
        {
            public Vector3 Center;
            public float SpawnMinY;
            public float SpawnMaxY;
            public float HalfX;
            public float HalfZ;
            public Vector3 EggCenter;
            public float EggRadius;
            public float EggTopY;
        }

        internal static void Begin(int rate)
        {
            if (_root != null)
            {
                return;
            }
            if (rate <= 0)
            {
                RavePlugin.Log?.LogInfo("[Rave] bubbles disabled by BubbleRate.");
                return;
            }
            Rate = Mathf.Clamp(rate, 1, 80);

            Room room;
            if (!TryMeasureRoom(out room))
            {
                return;
            }

            _root = new GameObject("RaveBubbles");
            _root.transform.position = new Vector3(room.Center.x, room.SpawnMinY, room.Center.z);

            ParticleSystem particles = _root.AddComponent<ParticleSystem>();
            Configure(particles);
            _root.AddComponent<RaveBubbleEmitter>().Init(particles, room.Center, room.HalfX,
                room.HalfZ, room.SpawnMinY, room.SpawnMaxY, room.EggCenter, room.EggRadius,
                room.EggTopY);
            particles.Play();

            RavePlugin.Log?.LogInfo("[Rave] bubbles started: " + (room.HalfX * 2f).ToString("0.0") +
                " x " + (room.HalfZ * 2f).ToString("0.0") + " m ring, heights " +
                room.SpawnMinY.ToString("0.0") + "-" + room.SpawnMaxY.ToString("0.0") +
                ", egg radius " + room.EggRadius.ToString("0.0") +
                ", egg top " + room.EggTopY.ToString("0.0") +
                ", rate " + Rate.ToString("0") + "/s.");
        }

        internal static void End()
        {
            if (_root == null)
            {
                return;
            }
            ParticleSystem particles = _root.GetComponent<ParticleSystem>();
            if (particles != null)
            {
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            Object.Destroy(_root);
            _root = null;
            RavePlugin.Log?.LogInfo("[Rave] bubbles stopped.");
        }

        private static void Configure(ParticleSystem particles)
        {
            ParticleSystem.MainModule main = particles.main;
            main.duration = 30f;
            main.loop = true;
            main.prewarm = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(MinLifetime, MaxLifetime);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 1.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.82f, 0.9f, 1f),
                new Color(0.95f, 0.82f, 1f, 1f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Clamp(Mathf.RoundToInt(Rate * 45f), 100, 2000);
            main.gravityModifier = 0f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            // Emission is driven by RaveBubbleEmitter so the egg and the room
            // shape can be respected; the module itself stays off.
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;

            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.28f;
            noise.scrollSpeed = 0.16f;
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.62f, 0.06f),
                    new GradientAlphaKey(0.56f, 0.8f),
                    new GradientAlphaKey(0f, 1f),
                });
            color.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,
                AnimationCurve.EaseInOut(0f, 0.85f, 1f, 1.1f));

            ParticleSystem.CollisionModule collision = particles.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.collidesWith = ~(1 << Physics.IgnoreRaycastLayer);
            collision.enableDynamicColliders = true;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.lifetimeLoss = 1f;
            collision.radiusScale = 1f;
            collision.sendCollisionMessages = false;

            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            if (renderer == null)
            {
                renderer = particles.gameObject.AddComponent<ParticleSystemRenderer>();
            }
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.minParticleSize = 0.0001f;
            renderer.maxParticleSize = 3f;
            renderer.sharedMaterial = MakeBubbleMaterial();
        }

        private static Material MakeBubbleMaterial()
        {
            if (_material != null)
            {
                return _material;
            }
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Transparent");
            }
            _material = new Material(shader);
            _material.name = "RaveBubble";
            Texture2D texture = MakeBubbleTexture();
            _material.mainTexture = texture;
            _material.SetTexture("_MainTex", texture);
            _material.SetTexture("_BaseMap", texture);
            _material.SetColor("_BaseColor", Color.white);
            _material.color = Color.white;
            if (shader.name.StartsWith("Universal Render Pipeline", System.StringComparison.Ordinal))
            {
                _material.SetFloat("_Surface", 1f);
                _material.SetFloat("_Blend", 0f);
                _material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                _material.SetFloat("_ZWrite", 0f);
                _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _material.renderQueue = (int)RenderQueue.Transparent;
            }
            return _material;
        }

        private static Texture2D MakeBubbleTexture()
        {
            const int size = 256;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "RaveBubbleSprite";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            Color pink = new Color(1f, 0.82f, 0.9f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(u * u + v * v);
                    if (radius > 0.99f)
                    {
                        pixels[y * size + x] = new Color(1f, 1f, 1f, 0f);
                        continue;
                    }

                    // Soap-film rim: the hue cycles around the circle, with a
                    // softer secondary band inside it for interference.
                    float angle = Mathf.Atan2(v, u);
                    float hue = Mathf.Repeat(angle / (Mathf.PI * 2f) + 0.62f, 1f);
                    Color film = Color.HSVToRGB(hue, 0.55f, 1f);

                    float rim = Mathf.Exp(-Mathf.Pow((radius - 0.76f) / 0.085f, 2f));
                    float inner = Mathf.Exp(-Mathf.Pow((radius - 0.56f) / 0.11f, 2f)) * 0.35f;
                    float fill = Mathf.Clamp01(1f - radius) * 0.06f;
                    float highlight = Mathf.Exp(
                        -(Mathf.Pow((u + 0.26f) / 0.15f, 2f) + Mathf.Pow((v - 0.28f) / 0.15f, 2f))) * 0.7f;

                    float alpha = Mathf.Clamp01(rim + inner + fill + highlight);
                    float iridescence = Mathf.Clamp01(rim * 0.95f + inner * 0.7f);
                    Color color = Color.Lerp(pink, film, iridescence);
                    color.a = alpha;
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static bool TryMeasureRoom(out Room room)
        {
            room = new Room();
            PlayerController[] players = Object.FindObjectsByType<PlayerController>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Vector3 reference = players.Length > 0 && players[0] != null
                ? players[0].transform.position
                : Vector3.zero;

            EggMeshGenerator egg = Object.FindFirstObjectByType<EggMeshGenerator>();
            if (egg != null)
            {
                room.EggCenter = egg.transform.position;
                float scale = Mathf.Max(Mathf.Abs(egg.transform.lossyScale.x),
                    Mathf.Abs(egg.transform.lossyScale.z));
                room.EggRadius = Mathf.Max(0f, egg.Radius * scale);
                room.EggTopY = room.EggCenter.y + egg.Height * Mathf.Abs(egg.transform.lossyScale.y);
                if (players.Length == 0)
                {
                    reference = room.EggCenter;
                }
            }
            else
            {
                room.EggCenter = reference;
                room.EggRadius = 0f;
                room.EggTopY = reference.y + 10f;
                RavePlugin.Log?.LogWarning("[Rave] bubbles: no egg found; using the player's position.");
            }

            float floorY;
            RaycastHit hit;
            if (Physics.Raycast(reference + Vector3.up * 0.4f, Vector3.down, out hit, 50f, ~0,
                QueryTriggerInteraction.Ignore))
            {
                floorY = hit.point.y;
            }
            else
            {
                floorY = reference.y - 1.6f;
            }

            // The room is roughly 40 m tall and the egg fills the centre, so the
            // spawn column is fixed rather than derived from raycasts that hit
            // the egg shell or overhead props.
            room.SpawnMinY = floorY + MinSpawnHeight;
            room.SpawnMaxY = floorY + MaxSpawnHeight;
            if (room.SpawnMaxY < room.SpawnMinY + 1f)
            {
                room.SpawnMaxY = room.SpawnMinY + 1f;
            }

            float reach = room.EggRadius + 1f;
            float probeY = floorY + 8f;
            float right = CastDistance(new Vector3(room.EggCenter.x + reach, probeY, room.EggCenter.z),
                Vector3.right);
            float left = CastDistance(new Vector3(room.EggCenter.x - reach, probeY, room.EggCenter.z),
                Vector3.left);
            float forward = CastDistance(new Vector3(room.EggCenter.x, probeY, room.EggCenter.z + reach),
                Vector3.forward);
            float back = CastDistance(new Vector3(room.EggCenter.x, probeY, room.EggCenter.z - reach),
                Vector3.back);

            float rightExtent = reach + right;
            float leftExtent = reach + left;
            float forwardExtent = reach + forward;
            float backExtent = reach + back;

            room.HalfX = Mathf.Clamp((rightExtent + leftExtent) * 0.5f - 1f, MinRoomHalf, MaxRoomHalf);
            room.HalfZ = Mathf.Clamp((forwardExtent + backExtent) * 0.5f - 1f, MinRoomHalf, MaxRoomHalf);
            room.Center = new Vector3(
                room.EggCenter.x + (rightExtent - leftExtent) * 0.5f,
                room.SpawnMinY,
                room.EggCenter.z + (forwardExtent - backExtent) * 0.5f);

            if (float.IsNaN(room.Center.x) || float.IsNaN(room.Center.z))
            {
                room.Center = room.EggCenter;
            }
            return true;
        }

        private static float CastDistance(Vector3 origin, Vector3 direction)
        {
            RaycastHit hit;
            if (Physics.Raycast(origin, direction, out hit, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                return Mathf.Max(0.5f, hit.distance);
            }
            return 10f;
        }
    }

    /// <summary>
    /// Emits bubbles by hand so the egg's volume can be skipped and the room
    /// ring can be filled evenly, at a controlled height and fall speed.
    /// </summary>
    internal sealed class RaveBubbleEmitter : MonoBehaviour
    {
        private ParticleSystem _particles;
        private Vector3 _center;
        private float _halfX;
        private float _halfZ;
        private float _spawnMinY;
        private float _spawnMaxY;
        private Vector3 _eggCenter;
        private float _minRadius;
        private float _eggTopY;
        private float _accumulator;
        private int _emitted;
        private float _nextReport = 3f;

        internal void Init(ParticleSystem particles, Vector3 center, float halfX, float halfZ,
            float spawnMinY, float spawnMaxY, Vector3 eggCenter, float eggRadius, float eggTopY)
        {
            _particles = particles;
            _center = center;
            _halfX = halfX;
            _halfZ = halfZ;
            _spawnMinY = spawnMinY;
            _spawnMaxY = spawnMaxY;
            _eggCenter = eggCenter;
            _minRadius = eggRadius + 1f;
            _eggTopY = eggTopY;
        }

        private void Update()
        {
            if (_particles == null)
            {
                return;
            }
            _accumulator += RaveBubbles.Rate * Time.deltaTime;
            int count = Mathf.Min(8, Mathf.FloorToInt(_accumulator));
            if (count <= 0)
            {
                return;
            }
            _accumulator -= count;
            for (int i = 0; i < count; i++)
            {
                EmitOne();
            }
            if (Time.time >= _nextReport)
            {
                _nextReport = Time.time + 10f;
                RavePlugin.Log?.LogInfo("[Rave] bubbles emitted: " + _emitted + ".");
            }
        }

        private void EmitOne()
        {
            Vector3 position = Vector3.zero;
            bool found = false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float x = _center.x + Random.Range(-_halfX, _halfX);
                float z = _center.z + Random.Range(-_halfZ, _halfZ);
                float y = Random.Range(_spawnMinY, _spawnMaxY);
                float dx = x - _eggCenter.x;
                float dz = z - _eggCenter.z;
                if (y < _eggTopY - 0.5f && dx * dx + dz * dz < _minRadius * _minRadius)
                {
                    continue;
                }
                position = new Vector3(x, y, z);
                if (Physics.CheckSphere(position, 0.16f, ~0, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
                found = true;
                break;
            }
            if (!found)
            {
                return;
            }

            ParticleSystem.EmitParams emit = default;
            emit.position = position;
            emit.applyShapeToPosition = false;
            emit.velocity = new Vector3(
                Random.Range(-0.07f, 0.07f),
                -Random.Range(0.6f, 1.1f),
                Random.Range(-0.07f, 0.07f));
            emit.startLifetime = Random.Range(RaveBubbles.MinLifetime, RaveBubbles.MaxLifetime);
            float roll = Random.value;
            emit.startSize = roll < 0.18f
                ? Random.Range(0.85f, 1.45f)
                : Random.Range(0.2f, 0.75f);
            emit.startColor = Color.Lerp(
                new Color(1f, 0.8f, 0.9f, 1f),
                new Color(0.93f, 0.82f, 1f, 1f),
                Random.value);
            _particles.Emit(emit, 1);
            _emitted++;
        }
    }
}
