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
        static readonly int RimId = Shader.PropertyToID("_MapRim"), CarRimId = Shader.PropertyToID("_CarRim"), CarHorizonId = Shader.PropertyToID("_CarHorizon"),
            RimColourId = Shader.PropertyToID("_MapRimColour"), GroundOnId = Shader.PropertyToID("_MapGroundOn"), NightId = Shader.PropertyToID("_MapNight"),
            GroundRectId = Shader.PropertyToID("_MapGroundRect"), GroundHeightId = Shader.PropertyToID("_MapGroundHeight"),
            DustColourId = Shader.PropertyToID("_MapDustColour"), SunToneId = Shader.PropertyToID("_MapSunTone"), WetId = Shader.PropertyToID("_MapWet");

        static readonly int SkyZenithId = Shader.PropertyToID("_SkyZenith"), WindId = Shader.PropertyToID("_MapWind");

        static MapLook instance;

        /// <summary>The hour over the map now (its <see cref="MapMood"/>): as the map's own rig states it, read from the light only
        /// where no rig is up (the light alone takes a night bright enough to drive in for a day). Day before a map is up.</summary>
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
        Material horizonMaterial;
        static Material hazeMaterial;
        static HazePass pass;
        ReflectionProbe probe;
        // the probes' own strength before the night turned them down (the map's own probes as well as this one)
        readonly System.Collections.Generic.Dictionary<ReflectionProbe, float> probeStrength = new();
        // at night the probe's floodlights and lit sky spread over every roof and bonnet as a pale sheen: reflections held down
        const float NightReflections = 0.5f, DuskReflections = 0.75f;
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
            Sweep();
            // no DontSave on what this makes: with it every play session's rings, probe and lamps outlived the session in
            // the editor and piled up (three sets of rings, one across a combat track)
            var go = new GameObject("MapLook");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MapLook>();
            go.AddComponent<MapGrass>();
            go.AddComponent<MapAir>();
            go.AddComponent<MapSun>();
        }

        static readonly string[] Made = { "MapLook", "MapHorizon", "MapReflections", "MapLampLight" };

        // what earlier sessions left behind while these were still DontSave
        static void Sweep()
        {
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (!go || !go.scene.IsValid() || (go.hideFlags & HideFlags.DontSave) == 0) continue;
                if (System.Array.IndexOf(Made, go.name) >= 0) Destroy(go);
            }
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

        /// <summary>Another sky is up over the same map: its reflections with it.</summary>
        internal static void SkyChanged()
        {
            if (instance && instance.probe) instance.RenderProbe();
        }

        // the sky a rig's light means (night rounds dim the same map, so this is read again every second)
        void ReadStyle()
        {
            var sun = RenderSettings.sun;
            var style = DriftAtmosphere.StyleShown ?? MapHours.StyleShown ?? MapSky.Resolve(MapSky.StyleFor(key ?? string.Empty),
                sun ? sun.transform.eulerAngles : new Vector3(50f, -30f, 0f), sun ? sun.color : Color.white, sun ? sun.intensity : 1f,
                // the style reads the map's fog as it was set, before FogScale turned it down
                RenderSettings.fogColor, RenderSettings.fogDensity / MapSky.FogScale, RenderSettings.ambientSkyColor);
            bool changed = style != Style;
            Style = style;
            Shader.SetGlobalFloat(NightId, style == SkyStyle.Night ? 1f : style == SkyStyle.Dusk ? 0.5f : 0f);
            RoadPuddles.Wet = GraphicsOptions.WetRoads.Value > 0f ? Wetness(key, style) : 0f;
            Shader.SetGlobalFloat(WetId, RoadPuddles.Wet);
            PushGlobals();
            // the water mirrors the sky it is under now (a night round dims the same map)
            foreach (var water in waters)
                if (water) water.SetColor(SkyZenithId, RenderSettings.ambientSkyColor);
            if (changed && probe) RenderProbe();
            if (changed) DimProbes();
        }

        // where it doesn't rain, or snows
        static readonly string[] Dry = { "Desert", "Marina", "Summit" };

        /// <summary>How much of the rain a race or drift map's asphalt still holds: an evening and an overcast day come after it. Looks only, the grip is the same.</summary>
        internal static float Wetness(string map, SkyStyle style)
        {
            if (map == null || !(map.StartsWith("Map_Race_") || map.StartsWith("Map_Drift_"))) return 0f;
            foreach (string dry in Dry)
                if (map.Contains(dry)) return 0f;
            return style switch { SkyStyle.Night => 0.6f, SkyStyle.Overcast => 0.75f, _ => 0f };
        }

        void DimProbes()
        {
            float scale = Style == SkyStyle.Night ? NightReflections : Style == SkyStyle.Dusk ? DuskReflections : 1f;
            foreach (var each in FindObjectsByType<ReflectionProbe>())
            {
                if (!probeStrength.TryGetValue(each, out float strength))
                    probeStrength[each] = strength = each.intensity;
                each.intensity = strength * scale;
            }
        }

        void PushGlobals()
        {
            ShadeFor(MapMood.Now);
            HorizonAmbient();
        }

        // what the map shaders take from the hour
        static void ShadeFor(in MapMood mood)
        {
            var sun = RenderSettings.sun;
            Color sky = RenderSettings.ambientSkyColor;
            Color sunColour = sun ? sun.color * Mathf.Min(sun.intensity, 1.4f) : Color.white;
            // rim from the sky behind, warmed by a low sun; stronger in the dark where shapes need it most
            Color rim = Color.Lerp(sky * 1.25f, sunColour, mood.rimSun);
            Shader.SetGlobalColor(RimColourId, rim);
            Shader.SetGlobalFloat(RimId, mood.rim);
            Shader.SetGlobalFloat(CarRimId, mood.rim * 1.4f);
            // paint and glass mirror this at the horizon (CarMirror.hlsl); alpha: how strongly. In the dark a full one covers the paint like fog
            Color horizon = RenderSettings.fog ? RenderSettings.fogColor : RenderSettings.ambientEquatorColor;
            horizon.a = Style == SkyStyle.Night ? 0.35f : Style == SkyStyle.Dusk ? 1f : 0.8f;
            Shader.SetGlobalColor(CarHorizonId, horizon);
            // warm light, cool shade (RaceSunTone): full by day, a little under a low sun, faint under the moon
            Shader.SetGlobalFloat(SunToneId, !sun ? 0f : Style == SkyStyle.Night ? 0.3f : Style == SkyStyle.Dusk ? 0.8f : 1f);
            Shader.SetGlobalColor(DustColourId, mood.dust);
            // leaves (Map Foliage) move under an open sky, a touch more in the dark and grey ones
            Shader.SetGlobalFloat(WindId, mood.wind);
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
            foreach (var pair in probeStrength)
                if (pair.Key) pair.Key.intensity = pair.Value;
            probeStrength.Clear();
            Shader.SetGlobalFloat(GroundOnId, 0f);
            Shader.SetGlobalFloat(NightId, 0f);
            Shader.SetGlobalFloat(WetId, 0f);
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
            // the rays took several frames: what a map change destroyed meanwhile is not read again
            renderers.RemoveAll(r => !r);
            // the far mountain rings stand round the lobby only (owner, 2026-12-16)
            if (MapMood.Now.open && key == "Map_Lobby") Horizon(SceneBounds(renderers, key, bounds));
            Probe(bounds);
            // the map may bring its own probe (then Probe made none): it is held down at night just the same
            DimProbes();
            if (MapMood.Now.lampsLight) made.AddRange(Lamps(renderers, bounds.center));
            Water(renderers);
            Ready = true;
            building = null;
        }

        // what the named scene alone draws: the lobby sits 600 m off the Playground's origin, and the Playground's own things
        // dragged the middle of everything halfway there, so the rings stood off to one side of the lobby
        static Bounds SceneBounds(List<Renderer> renderers, string scene, Bounds fallback)
        {
            bool any = false;
            var bounds = fallback;
            foreach (var r in renderers)
            {
                if (!r || r.gameObject.scene.name != scene) continue;
                if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                any = true;
            }
            return any ? bounds : fallback;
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
                if (r.GetComponentInParent<MapBackdrop>()) continue;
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
            bool arid = MapSky.IsAridMap(key), cold = MapSky.IsColdMap(key);
            // rock, grass at the foot (alpha: how much of it), snow line as a share of the tallest a far peak gets
            Color rock = arid ? new Color(0.72f, 0.5f, 0.35f) : cold ? new Color(0.44f, 0.48f, 0.56f) : new Color(0.27f, 0.29f, 0.33f);
            Color foot = arid ? new Color(0.66f, 0.52f, 0.36f, 0.5f) : cold ? new Color(0.52f, 0.58f, 0.62f, 0.4f) : new Color(0.17f, 0.29f, 0.15f, 1f);
            float snowLine = arid ? 9f : cold ? 0.5f : 0.74f;

            var go = new GameObject("MapHorizon");
            go.transform.position = new Vector3(bounds.center.x, groundY - 25f, bounds.center.z);
            var mesh = new Mesh { name = "MapHorizon", hideFlags = HideFlags.DontSave };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var cols = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // near, middle and far: ridges on true circles, each ring's slope kept inside its own band so no ring cuts the one in
            // front; taller outwards so each shows over the last. Alpha of the colour is the air in front, a little more each ring
            // out (light, since Map Haze lays its own on top: more washed the lit faces out to white)
            float snowRef = radius * 0.2f;
            Ridges(verts, normals, cols, uvs, tris, radius * 0.66f, radius * 0.12f, radius * 0.025f, radius * 0.06f, 110, 0.05f, 8.7f, snowRef);
            Ridges(verts, normals, cols, uvs, tris, radius * 0.82f, radius * 0.14f, radius * 0.05f, radius * 0.11f, 104, 0.14f, 5.3f, snowRef);
            Ridges(verts, normals, cols, uvs, tris, radius, radius * 0.16f, radius * 0.08f, radius * 0.2f, 96, 0.26f, 3.1f, snowRef);
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            horizonMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            horizonMaterial.SetColor("_HorizonFog", fog);
            horizonMaterial.SetFloat("_FootHeight", radius * 0.05f);
            horizonMaterial.SetColor("_Rock", rock);
            horizonMaterial.SetColor("_Foot", foot);
            horizonMaterial.SetColor("_Snow", cold ? new Color(0.92f, 0.95f, 1f) : new Color(0.95f, 0.96f, 0.98f));
            horizonMaterial.SetFloat("_SnowLine", snowLine);
            HorizonAmbient();
            r.sharedMaterial = horizonMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            made.Add(go);
        }

        // the horizon is lit by the sun (Map Horizon reads the main light); the sky's share comes from here, darker at night
        void HorizonAmbient()
        {
            if (!horizonMaterial) return;
            Color air = Color.Lerp(RenderSettings.ambientSkyColor, RenderSettings.ambientGroundColor, 0.35f);
            // kept low so sunlit and shaded faces part clearly; more washed the whole ring out to a pale grey
            Color ambient = Color.Lerp(RenderSettings.fogColor * 0.45f, air, 0.5f) * 0.75f;
            ambient *= MapMood.Now.horizon;
            ambient.a = 1f;
            horizonMaterial.SetColor("_Ambient", ambient);
        }

        const int RidgeRows = 4;

        static float Hash(int a, int b, float seed) => Mathf.Repeat(Mathf.Sin(a * 12.9898f + b * 78.233f + seed * 37.719f) * 43758.5453f, 1f);

        // one ring of faceted mountains: the ridge on a circle of radius, its height from layered noise, the slope down to the
        // foot leaning towards the map and never further in than band * 0.85, broken into jittered flat faces.
        // Colour: a per-face tint, alpha the haze in front; uv.x the height over snowRef (the snow line reads it)
        static void Ridges(List<Vector3> verts, List<Vector3> normals, List<Color> cols, List<Vector2> uvs, List<int> tris,
            float radius, float band, float low, float high, int count, float haze, float seed, float snowRef)
        {
            var heights = new float[count];
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                float n = Mathf.PerlinNoise(seed + Mathf.Cos(a) * 2.2f, seed + Mathf.Sin(a) * 2.2f) * 0.7f
                          + Mathf.PerlinNoise(seed * 2f + Mathf.Cos(a) * 7f, Mathf.Sin(a) * 7f) * 0.3f;
                // every other column a notch lower so the line reads as peaks, not a wall
                float h = Mathf.Lerp(low, high, Mathf.SmoothStep(0f, 1f, n)) * (i % 2 == 0 ? 1f : 0.82f + Hash(i, 7, seed) * 0.1f);
                heights[i] = h;
            }

            var grid = new Vector3[count, RidgeRows + 1];
            float step = Mathf.PI * 2f / count;
            for (int i = 0; i < count; i++)
                for (int k = 0; k <= RidgeRows; k++)
                {
                    float t = (float)k / RidgeRows;
                    float h = heights[i];
                    // taller peaks reach further in, all inside the band (the jitter below stays inside too)
                    float depth = band * (0.6f + 0.25f * Mathf.Clamp01(h / high));
                    float y = h * Mathf.Pow(t, 1.25f);
                    float r = radius - depth * (1f - t);
                    float a = i * step;
                    if (k > 0 && k < RidgeRows)
                    {
                        y += (Hash(i, k, seed) - 0.5f) * h * 0.14f;
                        r += (Hash(i, k + 11, seed) - 0.5f) * depth * 0.18f;
                        a += (Hash(i, k + 23, seed) - 0.5f) * step * 0.4f;
                    }
                    grid[i, k] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                }

            void Face(Vector3 a, Vector3 b, Vector3 c, float tint)
            {
                var normal = Vector3.Cross(b - a, c - a).normalized;
                var centre = (a + b + c) / 3f;
                // lit side faces the map
                if (Vector3.Dot(normal, new Vector3(-centre.x, 0f, -centre.z)) < 0f)
                {
                    (b, c) = (c, b);
                    normal = -normal;
                }
                var colour = new Color(tint, tint, tint, haze);
                int v = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                for (int j = 0; j < 3; j++) { normals.Add(normal); cols.Add(colour); }
                uvs.Add(new Vector2(a.y / snowRef, 0f)); uvs.Add(new Vector2(b.y / snowRef, 0f)); uvs.Add(new Vector2(c.y / snowRef, 0f));
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            }

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                for (int k = 0; k < RidgeRows; k++)
                {
                    var p00 = grid[i, k];
                    var p10 = grid[next, k];
                    var p01 = grid[i, k + 1];
                    var p11 = grid[next, k + 1];
                    float tint = 0.93f + Hash(i, k + 31, seed) * 0.1f;
                    if ((i + k) % 2 == 0)
                    {
                        Face(p00, p01, p11, tint);
                        Face(p00, p11, p10, tint * 0.97f);
                    }
                    else
                    {
                        Face(p00, p01, p10, tint);
                        Face(p10, p01, p11, tint * 0.97f);
                    }
                }
            }
        }

        // one probe over the whole map, drawn once: car paint and glass show the map round them, not only the sky
        void Probe(Bounds bounds)
        {
            foreach (var existing in FindObjectsByType<ReflectionProbe>())
                if (existing.enabled && existing.gameObject.scene.name != "DontDestroyOnLoad") return;
            var go = new GameObject("MapReflections");
            go.transform.position = new Vector3(bounds.center.x, groundY + 6f, bounds.center.z);
            probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.size = new Vector3(Mathf.Min(bounds.size.x, 3000f) + 40f, Mathf.Min(bounds.size.y, 600f) + 60f, Mathf.Min(bounds.size.z, 3000f) + 40f);
            probe.center = new Vector3(0f, bounds.center.y - go.transform.position.y, 0f);
            probe.boxProjection = false;
            // the cars mirror this on every panel the whole round: at 128 the world in them was a smear; drawn once a map, so cheap
            probe.resolution = 256;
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
        static List<GameObject> Lamps(List<Renderer> renderers, Vector3 middle)
        {
            var lit = new List<GameObject>();
            if (GraphicsOptions.Detail.Value < 0.8f) return lit;
            int own = 0;
            foreach (var l in FindObjectsByType<Light>())
                if (l.type is LightType.Point or LightType.Spot && l.enabled && l.gameObject.scene.name != "DontDestroyOnLoad") own++;
            if (own >= 4) return lit;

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
                var go = new GameObject("MapLampLight");
                go.transform.position = picks[i].at + Vector3.down * 0.4f;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 11f;
                light.intensity = 2.2f;
                light.color = Color.Lerp(picks[i].colour, new Color(1f, 0.85f, 0.6f), 0.3f);
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                lit.Add(go);
            }
            return lit;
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

        /// <summary>A mode that wants its air clear (the labyrinth), while it is played.</summary>
        public static bool NoHaze { get; set; }

        void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera != Camera.main || !Ready) return;
            if (GraphicsOptions.Effects.Value < 0.5f || NoHaze) return;
            AirLight.Draw(camera, MapMood.Now, groundY, (int)GraphicsOptions.AirLight.Value);
            Haze(camera, MapMood.Now, groundY, key == "Map_Lobby" || key == "Map_Combat_Gen_Summit");
        }

        static void Haze(Camera camera, in MapMood mood, float groundY, bool lobby)
        {
            if (!mood.open) return;
            if (!hazeMaterial)
            {
                var shader = Shader.Find("Hidden/CarParty/Map Haze");
                if (!shader) return;
                hazeMaterial = new Material(shader) { name = "MapHaze", hideFlags = HideFlags.HideAndDontSave };
            }
            // turned well down on 2026-12-16 (the owner found the air thick everywhere): a light veil far off, nothing near
            var sun = RenderSettings.sun;
            Vector3 toSun = sun ? -sun.transform.forward : Vector3.up;
            Color sunColour = sun ? sun.color : Color.white;
            // the lobby stays almost clear (owner, 2026-12-16): its haze never covers more than 2 % of the view
            hazeMaterial.SetVector(HazeParamsId, new Vector4(mood.hazeDensity, mood.hazeFalloff, Mathf.Min((DriftAtmosphere.MistShown ?? groundY) + 1f, camera.transform.position.y + mood.hazeDeep), lobby ? 0.02f : mood.hazeMost));
            hazeMaterial.SetVector(HazeSkyId, new Vector4(lobby ? 0.02f : mood.hazeSky, 0.09f, 0f, 0f));
            hazeMaterial.SetColor(HazeColourId, RenderSettings.fogColor);
            hazeMaterial.SetColor(HazeSunColourId, Color.Lerp(RenderSettings.fogColor, sunColour, 0.6f));
            hazeMaterial.SetVector(HazeSunDirId, new Vector4(toSun.x, toSun.y, toSun.z, mood.hazeSun));
            pass ??= new HazePass();
            pass.material = hazeMaterial;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

#if UNITY_EDITOR
        /// <summary>A still in the editor (<see cref="MapStill"/>) takes the hour as the game does: shader globals here, the haze on
        /// its camera.</summary>
        internal static void Preview(in MapMood mood, List<Renderer> renderers, Vector3 middle, float wet = 0f)
        {
            Shader.SetGlobalFloat(WetId, wet);
            ShadeFor(mood);
            if (mood.lampsLight && renderers != null) Lamps(renderers, middle);
        }

        internal static void PreviewHaze(Camera camera, in MapMood mood, float groundY, bool lobby) => Haze(camera, mood, groundY, lobby);
#endif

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
