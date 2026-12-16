using System.Collections;
using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CarParty.Fx
{
    /// <summary>What every map gets on top of its own look, set up a moment after it loads: low mist and a hazy horizon
    /// (Map Haze), far ridges round it, a reflection probe over it, dust at the foot of its walls, rim light on what stands up
    /// and on the cars, light under its lamps at night, and real water where its water was plain paint. Looks only.</summary>
    public sealed class MapLook : MonoBehaviour
    {
        // the map has this long after its key changes to build what it builds in code
        const float SettleSeconds = 1.2f;
        const int GroundCells = 160;
        const float GroundCellMin = 1.5f;
        const int RaysPerFrame = 3000;
        const int MaxLamps = 24;

        static readonly int HazeParamsId = Shader.PropertyToID("_HazeParams"), HazeSkyId = Shader.PropertyToID("_HazeSky"),
            HazeColourId = Shader.PropertyToID("_HazeColour"), HazeSunColourId = Shader.PropertyToID("_HazeSunColour"),
            HazeSunDirId = Shader.PropertyToID("_HazeSunDir");
        static readonly int RimId = Shader.PropertyToID("_MapRim"), CarRimId = Shader.PropertyToID("_CarRim"),
            RimColourId = Shader.PropertyToID("_MapRimColour"), GroundOnId = Shader.PropertyToID("_MapGroundOn"),
            GroundRectId = Shader.PropertyToID("_MapGroundRect"), GroundHeightId = Shader.PropertyToID("_MapGroundHeight"),
            DustColourId = Shader.PropertyToID("_MapDustColour");

        static readonly int SkyZenithId = Shader.PropertyToID("_SkyZenith"), WindId = Shader.PropertyToID("_MapWind");

        static MapLook instance;

        /// <summary>Kind of sky over the map now, read from its light; Day before a map is up.</summary>
        public static SkyStyle Style { get; private set; } = SkyStyle.Day;

        /// <summary>The loaded map's ground and walls, for the grass and anything else that scatters over it.</summary>
        public static Bounds MapBounds { get; private set; }

        public static bool Ready { get; private set; }

        // the map's flat water: box round each surface and its level, for spray under the wheels
        static readonly List<(Bounds box, float level)> WaterPlanes = new();

        /// <summary>True when the point is over one of the map's water surfaces, from a little above it to deep under it</summary>
        public static bool WaterAt(Vector3 point, out float level)
        {
            level = 0f;
            foreach (var (box, y) in WaterPlanes)
            {
                if (point.x < box.min.x || point.x > box.max.x || point.z < box.min.z || point.z > box.max.z) continue;
                if (point.y > y + 0.3f || point.y < y - 2f) continue;
                level = y;
                return true;
            }
            return false;
        }

        string key;
        float keyChangedAt;
        bool built;
        Coroutine building;
        readonly List<GameObject> made = new();
        // DontSave: Resources.UnloadUnusedAssets never takes them, so they go with the map here
        readonly List<Material> waters = new();
        Texture2D groundHeight;
        Material hazeMaterial, horizonMaterial;
        HazePass pass;
        ReflectionProbe probe;
        float nextStyleCheck;
        float groundY;
        readonly RaycastHit[] hits = new RaycastHit[16];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            Style = SkyStyle.Day;
            Ready = false;
            WaterPlanes.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.isBatchMode || instance) return;
            var go = new GameObject("MapLook") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MapLook>();
            go.AddComponent<MapGrass>();
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += OnCamera;

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnCamera;

        void OnDestroy()
        {
            Clear();
            if (instance == this) instance = null;
        }

        void LateUpdate()
        {
            string now = PartyAtmosphere.MapKey;
            if (now != key)
            {
                key = now;
                keyChangedAt = Time.unscaledTime;
                Clear();
            }
            if (!built && Time.unscaledTime - keyChangedAt > SettleSeconds)
            {
                built = true;
                building = StartCoroutine(Build());
            }
            if (Time.unscaledTime >= nextStyleCheck)
            {
                nextStyleCheck = Time.unscaledTime + 1f;
                ReadStyle();
            }
        }

        // the sky a rig's light means (night rounds dim the same map, so this is read again every second)
        void ReadStyle()
        {
            var sun = RenderSettings.sun;
            var style = MapSky.Resolve(MapSky.StyleFor(key ?? string.Empty),
                sun ? sun.transform.eulerAngles : new Vector3(50f, -30f, 0f), sun ? sun.color : Color.white, sun ? sun.intensity : 1f,
                RenderSettings.fogColor, RenderSettings.fogDensity, RenderSettings.ambientSkyColor);
            bool changed = style != Style;
            Style = style;
            PushGlobals();
            // the water mirrors the sky it is under now (a night round dims the same map)
            foreach (var water in waters)
                if (water) water.SetColor(SkyZenithId, RenderSettings.ambientSkyColor);
            if (changed && probe) RenderProbe();
        }

        static bool Open(SkyStyle style) => style is not (SkyStyle.Indoor or SkyStyle.Space or SkyStyle.Underwater);

        void PushGlobals()
        {
            var style = Style;
            var sun = RenderSettings.sun;
            Color sky = RenderSettings.ambientSkyColor;
            Color sunColour = sun ? sun.color * Mathf.Min(sun.intensity, 1.4f) : Color.white;
            // rim from the sky behind, warmed by a low sun; stronger in the dark where shapes need it most
            Color rim = Color.Lerp(sky * 1.25f, sunColour, style is SkyStyle.GoldenHour or SkyStyle.Dusk ? 0.45f : 0.15f);
            float rimAmount = style switch
            {
                SkyStyle.Night => 0.55f,
                SkyStyle.Dusk or SkyStyle.GoldenHour => 0.45f,
                SkyStyle.Indoor => 0.2f,
                _ => 0.3f,
            };
            Shader.SetGlobalColor(RimColourId, rim);
            Shader.SetGlobalFloat(RimId, rimAmount);
            Shader.SetGlobalFloat(CarRimId, rimAmount * 1.4f);
            var dust = style == SkyStyle.Night ? new Color(0.7f, 0.68f, 0.66f, 0.35f) : new Color(0.8f, 0.72f, 0.62f, 0.5f);
            Shader.SetGlobalColor(DustColourId, dust);
            // leaves (Map Foliage) move under an open sky, a touch more in the dark and grey ones
            Shader.SetGlobalFloat(WindId, !Open(style) ? 0f : style is SkyStyle.Night or SkyStyle.Overcast ? 1.2f : 1f);
        }

        void Clear()
        {
            if (building != null) StopCoroutine(building);
            building = null;
            built = false;
            Ready = false;
            foreach (var go in made)
                if (go) Destroy(go);
            made.Clear();
            foreach (var water in waters)
                if (water) Destroy(water);
            waters.Clear();
            WaterPlanes.Clear();
            probe = null;
            Shader.SetGlobalFloat(GroundOnId, 0f);
        }

        IEnumerator Build()
        {
            ReadStyle();
            var renderers = MapRenderers();
            if (renderers.Count == 0) yield break;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            MapBounds = bounds;
            yield return Ground(bounds);
            if (Open(Style)) Horizon(bounds);
            Probe(bounds);
            if (Style == SkyStyle.Night) Lamps(renderers, bounds.center);
            Water(renderers);
            Ready = true;
            building = null;
        }

        // the map's own drawn world: not cars, not players' things, nothing kept across scenes
        static List<Renderer> MapRenderers()
        {
            var list = new List<Renderer>();
            foreach (var r in FindObjectsByType<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.gameObject.scene.name == "DontDestroyOnLoad") continue;
                if (r.GetComponentInParent<Cars.CarController>() || r.GetComponentInParent<Rigidbody>() is { isKinematic: false }) continue;
                var size = r.bounds.size;
                if (size.x > 6000f || size.z > 6000f) continue;
                list.Add(r);
            }
            return list;
        }

        // height of the floor under every point, the lowest level face a ray finds: a wall's foot takes the dust from it
        IEnumerator Ground(Bounds bounds)
        {
            float span = Mathf.Max(bounds.size.x, bounds.size.z);
            int cells = Mathf.Clamp(Mathf.CeilToInt(span / GroundCellMin), 16, GroundCells);
            float step = span / cells;
            var origin = new Vector2(bounds.center.x - span * 0.5f, bounds.center.z - span * 0.5f);
            var heights = new float[cells * cells];
            float top = bounds.max.y + 5f, reach = bounds.size.y + 10f;
            var found = new List<float>();
            int rays = 0;
            for (int z = 0; z < cells; z++)
            {
                for (int x = 0; x < cells; x++)
                {
                    var from = new Vector3(origin.x + (x + 0.5f) * step, top, origin.y + (z + 0.5f) * step);
                    heights[z * cells + x] = Lowest(from, reach, out float y) ? y : float.NaN;
                    if (!float.IsNaN(heights[z * cells + x])) found.Add(y);
                    if (++rays % RaysPerFrame == 0) yield return null;
                }
            }
            if (found.Count == 0) yield break;
            found.Sort();
            groundY = found[found.Count / 2];
            // holes (nothing below) take the map's usual floor, so their walls do not all read as standing on air
            for (int i = 0; i < heights.Length; i++)
                if (float.IsNaN(heights[i])) heights[i] = groundY;

            if (groundHeight) Destroy(groundHeight);
            groundHeight = new Texture2D(cells, cells, TextureFormat.RFloat, false, true)
            {
                name = "MapGroundHeight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            groundHeight.SetPixelData(heights, 0);
            groundHeight.Apply(false, true);
            Shader.SetGlobalTexture(GroundHeightId, groundHeight);
            Shader.SetGlobalVector(GroundRectId, new Vector4(origin.x, origin.y, 1f / span, 1f / span));
            Shader.SetGlobalFloat(GroundOnId, 1f);
        }

        bool Lowest(Vector3 from, float reach, out float y)
        {
            y = 0f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.normal.y < 0.7f || h.rigidbody && !h.rigidbody.isKinematic) continue;
                if (!any || h.point.y < y) y = h.point.y;
                any = true;
            }
            return any;
        }

        // ridges in the air's colour all round, far past the map: it stands somewhere, not on an island at the end of the world
        void Horizon(Bounds bounds)
        {
            var cam = Camera.main;
            float far = cam ? cam.farClipPlane : 1000f;
            float radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.6f + 200f, 450f, far * 0.88f);
            if (radius < 300f) return;
            var shader = Shader.Find("Hidden/CarParty/Map Horizon");
            if (!shader) return;
            Color fog = RenderSettings.fogColor;
            Color sky = RenderSettings.ambientSkyColor;
            Color land = RenderSettings.ambientGroundColor;
            var farTone = Color.Lerp(fog, Color.Lerp(sky, fog, 0.4f) * 0.85f, 0.4f);
            var nearTone = Color.Lerp(fog, land * 1.3f + fog * 0.25f, 0.5f);
            if (Style == SkyStyle.Night) { farTone *= 0.6f; nearTone *= 0.5f; }

            var go = new GameObject("MapHorizon") { hideFlags = HideFlags.DontSave };
            go.transform.position = new Vector3(bounds.center.x, groundY - 25f, bounds.center.z);
            var mesh = new Mesh { name = "MapHorizon", hideFlags = HideFlags.DontSave };
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            Ridges(verts, cols, tris, radius, radius * 0.07f, radius * 0.2f, 96, farTone, 3.1f);
            Ridges(verts, cols, tris, radius * 0.8f, radius * 0.03f, radius * 0.11f, 120, nearTone, 8.7f);
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            horizonMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            horizonMaterial.SetColor("_HorizonFog", fog);
            horizonMaterial.SetFloat("_FootHeight", radius * 0.09f);
            r.sharedMaterial = horizonMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            made.Add(go);
        }

        // one ring of flat-faced peaks: a ridge line from layered noise, each span two triangles from the foot
        static void Ridges(List<Vector3> verts, List<Color> cols, List<int> tris, float radius, float low, float high, int count, Color tone, float seed)
        {
            var tops = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                float n = Mathf.PerlinNoise(seed + Mathf.Cos(a) * 2.2f, seed + Mathf.Sin(a) * 2.2f) * 0.7f
                          + Mathf.PerlinNoise(seed * 2f + Mathf.Cos(a) * 7f, Mathf.Sin(a) * 7f) * 0.3f;
                float h = Mathf.Lerp(low, high, Mathf.SmoothStep(0f, 1f, n));
                float r = radius * (1f + (Mathf.PerlinNoise(seed + i * 0.37f, 1.3f) - 0.5f) * 0.08f);
                tops[i] = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
            }
            for (int i = 0; i < count; i++)
            {
                var a = tops[i];
                var b = tops[(i + 1) % count];
                var fa = new Vector3(a.x, 0f, a.z);
                var fb = new Vector3(b.x, 0f, b.z);
                // faces alternate a touch in tone, like lit and shaded slopes
                var c = tone * (i % 2 == 0 ? 1f : 0.93f);
                c.a = 1f;
                int v = verts.Count;
                verts.Add(fa); verts.Add(a); verts.Add(b); verts.Add(fb);
                cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
            }
        }

        // one probe over the whole map, drawn once: car paint and glass show the map round them, not only the sky
        void Probe(Bounds bounds)
        {
            foreach (var existing in FindObjectsByType<ReflectionProbe>())
                if (existing.enabled && existing.gameObject.scene.name != "DontDestroyOnLoad") return;
            var go = new GameObject("MapReflections") { hideFlags = HideFlags.DontSave };
            go.transform.position = new Vector3(bounds.center.x, groundY + 6f, bounds.center.z);
            probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.size = new Vector3(Mathf.Min(bounds.size.x, 3000f) + 40f, Mathf.Min(bounds.size.y, 600f) + 60f, Mathf.Min(bounds.size.z, 3000f) + 40f);
            probe.center = new Vector3(0f, bounds.center.y - go.transform.position.y, 0f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.nearClipPlane = 0.5f;
            probe.farClipPlane = 1500f;
            probe.importance = 0;
            probe.blendDistance = 20f;
            probe.shadowDistance = 60f;
            made.Add(go);
            RenderProbe();
        }

        void RenderProbe()
        {
            if (!probe) return;
            probe.RenderProbe();
        }

        // night: a soft light under each small lamp of the map, so it lights the road below it (no cones, no shadows)
        void Lamps(List<Renderer> renderers, Vector3 middle)
        {
            if (GraphicsOptions.Detail.Value < 0.8f) return;
            int own = 0;
            foreach (var l in FindObjectsByType<Light>())
                if (l.type is LightType.Point or LightType.Spot && l.enabled && l.gameObject.scene.name != "DontDestroyOnLoad") own++;
            if (own >= 4) return;

            var picks = new List<(Vector3 at, Color colour, float d)>();
            var taken = new HashSet<Vector2Int>();
            foreach (var r in renderers)
            {
                var m = r.sharedMaterial;
                if (!m) continue;
                string n = m.name.ToLowerInvariant();
                if (!(n.Contains("lamp") || n.Contains("bulb") || n.Contains("lantern") || n.Contains("streetlight"))) continue;
                var size = r.bounds.size;
                if (Mathf.Max(size.x, size.y, size.z) > 8f) continue;
                Color c = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                float peak = Mathf.Max(c.r, c.g, c.b);
                if (peak < 0.05f) continue;
                var at = r.bounds.center;
                var cell = new Vector2Int(Mathf.FloorToInt(at.x / 10f), Mathf.FloorToInt(at.z / 10f));
                if (!taken.Add(cell)) continue;
                picks.Add((at, c / peak, (at - middle).sqrMagnitude));
            }
            picks.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < picks.Count && i < MaxLamps; i++)
            {
                var go = new GameObject("MapLampLight") { hideFlags = HideFlags.DontSave };
                go.transform.position = picks[i].at + Vector3.down * 0.4f;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 11f;
                light.intensity = 2.2f;
                light.color = Color.Lerp(picks[i].colour, new Color(1f, 0.85f, 0.6f), 0.3f);
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                made.Add(go);
            }
        }

        // water left as plain paint (Lit or Map Painted) gets the maps' water: depth colour, ripples, shore foam
        void Water(List<Renderer> renderers)
        {
            foreach (var r in renderers)
            {
                var b = r.bounds;
                if (b.size.y > 3f || b.size.x < 1f || b.size.z < 1f) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !IsWater(m)) continue;
                    WaterPlanes.Add((b, b.size.y < 0.3f ? b.max.y : b.center.y));
                    break;
                }
            }
            var template = Resources.Load<Material>("MapLook/MapWaterTemplate");
            if (!template) return;
            var swapped = new Dictionary<Material, Material>();
            foreach (var r in renderers)
            {
                var shared = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    var m = shared[i];
                    if (!m || !IsPlainWater(m)) continue;
                    if (!swapped.TryGetValue(m, out var water))
                    {
                        water = new Material(template) { name = m.name + "_MapWater", hideFlags = HideFlags.DontSave };
                        Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
                        water.SetColor("_ShallowColor", Color.Lerp(c, Color.white, 0.15f));
                        water.SetColor("_DeepColor", c * 0.4f);
                        water.SetColor("_SkyZenith", RenderSettings.ambientSkyColor);
                        water.SetFloat("_VertexFoam", 0f);
                        water.SetFloat("_WaveHeight", 0f);
                        // a bold foam edge and lines running in to the shore, as the world's clean forms
                        water.SetFloat("_FoamWidth", 0.16f);
                        water.SetFloat("_ShoreLines", 1f);
                        waters.Add(water);
                        water.SetFloat("_Flow", 0f);
                        water.DisableKeyword("_FLOW");
                        swapped[m] = water;
                    }
                    shared[i] = water;
                    any = true;
                }
                if (any) r.sharedMaterials = shared;
            }
        }

        static bool IsWater(Material m)
        {
            string shader = m.shader ? m.shader.name : string.Empty;
            if (shader.Contains("Waterfall")) return false;
            return shader.Contains("Water") || shader.Contains(" Sea") || IsPlainWater(m);
        }

        static bool IsPlainWater(Material m)
        {
            string shader = m.shader ? m.shader.name : string.Empty;
            if (shader.Contains("Water") || shader.Contains("Ice") || shader.Contains("Lava")) return false;
            if (!(shader.Contains("Universal Render Pipeline/Lit") || shader.Contains("Map Painted") || shader.Contains("Simple Lit"))) return false;
            string n = m.name.ToLowerInvariant();
            if (n.Contains("waterfall") || n.Contains("tower") || n.Contains("bottle") || n.Contains("glass")) return false;
            return n.Contains("water") || n.Contains("sea") && !n.Contains("seat") || n.Contains("lake") || n.Contains("river")
                   || n.Contains("pond") || n.Contains("ocean") || n.Contains("canal");
        }

        // --- the haze pass

        void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera != Camera.main || !Ready) return;
            if (GraphicsOptions.Effects.Value < 0.5f || !Open(Style)) return;
            if (!hazeMaterial)
            {
                var shader = Shader.Find("Hidden/CarParty/Map Haze");
                if (!shader) return;
                hazeMaterial = new Material(shader) { name = "MapHaze", hideFlags = HideFlags.HideAndDontSave };
            }
            var (density, sky, glow) = Style switch
            {
                SkyStyle.GoldenHour => (0.0045f, 0.65f, 0.8f),
                SkyStyle.Dusk => (0.005f, 0.6f, 0.7f),
                SkyStyle.Overcast => (0.006f, 0.7f, 0.2f),
                SkyStyle.Night => (0.004f, 0.45f, 0.15f),
                _ => (0.0032f, 0.55f, 0.45f),
            };
            var sun = RenderSettings.sun;
            Vector3 toSun = sun ? -sun.transform.forward : Vector3.up;
            Color sunColour = sun ? sun.color : Color.white;
            hazeMaterial.SetVector(HazeParamsId, new Vector4(density, 0.07f, groundY + 1f, 0.55f));
            hazeMaterial.SetVector(HazeSkyId, new Vector4(sky, 0.09f, 0f, 0f));
            hazeMaterial.SetColor(HazeColourId, RenderSettings.fogColor);
            hazeMaterial.SetColor(HazeSunColourId, Color.Lerp(RenderSettings.fogColor, sunColour, 0.6f));
            hazeMaterial.SetVector(HazeSunDirId, new Vector4(toSun.x, toSun.y, toSun.z, glow));
            pass ??= new HazePass();
            pass.material = hazeMaterial;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        sealed class HazePass : ScriptableRenderPass
        {
            public Material material;

            class Data
            {
                public TextureHandle source;
                public Material material;
            }

            public HazePass()
            {
                // after the water and smoke too (they stand in the same air), on the resolved picture
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!material || resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                var description = renderGraph.GetTextureDesc(source);
                description.name = "MapHaze";
                description.clearBuffer = false;
                description.depthBufferBits = 0;
                var target = renderGraph.CreateTexture(description);
                using (var builder = renderGraph.AddRasterRenderPass<Data>("MapHaze", out var data))
                {
                    data.source = source;
                    data.material = material;
                    builder.UseTexture(source);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(target, 0);
                    builder.SetRenderFunc((Data d, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, 0));
                }
                resources.cameraColor = target;
            }
        }
    }
}
