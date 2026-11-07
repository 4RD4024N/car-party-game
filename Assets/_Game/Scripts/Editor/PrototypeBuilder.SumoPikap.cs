using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Sumo's "Dev Pikap" (MapPlan 3.2 #1, the retheme of ARENA 01): a giant vinyl turntable in a night club. The model
    /// comes from ArtSource/Maps/_build/SumoPikap.py - either built into SumoArenas.fbx by build_sumo.py (its
    /// <c>a01</c> in the spec) or on its own as Art/Arenas/SumoPikap.fbx. Here the arena node gets what the generic
    /// prefix setup cannot give it:
    /// <list type="bullet">
    /// <item>the record turning (its collider split off onto a still twin, the floor being round), the cars carried
    /// round, the tonearm swinging in as the sweeper (kinematic body, convex box colliders), the speakers, DJ,
    /// equalizer, lasers and beams moving on the beat - <see cref="SumoPikapMotion"/>;</item>
    /// <item>glowing neon (the palette lit by itself), additive lasers and light beams, none casting shadows;</item>
    /// <item>the club's own light: a dark violet night (<see cref="DriftAtmosphere"/>), coloured spots from the truss
    /// onto the record, glows down in the club and at the booth.</item>
    /// </list>
    /// Nothing outside the record and the tonearm has a collider: a car knocked off falls past everything to the
    /// mode's elimination height.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoPikapVersion = 1;
        const string SumoPikapModelPath = Root + "/Art/Arenas/SumoPikap.fbx";
        const string SumoPikapStampPrefix = "SumoPikap #";
        const string SumoPikapRecordName = "ROAD_pikap_record";

        /// <summary>
        /// The sumo set's hook (call it in <see cref="BuildSumoArenas"/> right after the model is instantiated, before
        /// the arena list is read): dresses the Dev Pikap arena node. When the set's model has none (SumoArenas.fbx
        /// still built without SumoPikap.a01), the standalone SumoPikap.fbx's arena takes the place of ARENA_01,
        /// keeping that node's name and spot (so the map scene's name and the mode's checks stay as they were).
        /// </summary>
        public static void SumoPikapIntoSet(Transform setRoot)
        {
            var arena = SumoPikapNode(setRoot);
            if (!arena && File.Exists(SumoPikapModelPath)) arena = SwapInSumoPikap(setRoot);
            if (arena) DressSumoPikap(arena);
        }

        /// <summary>The set's arena node holding the turntable, if any.</summary>
        static Transform SumoPikapNode(Transform setRoot) =>
            setRoot.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("ARENA_") && FindPrefixed(t, SumoPikapRecordName));

        static Transform SwapInSumoPikap(Transform setRoot)
        {
            var old = setRoot.Cast<Transform>().Where(t => t.name.StartsWith("ARENA_01")).OrderBy(t => t.name).FirstOrDefault();
            var model = InstantiatePrefixedModel(SumoPikapModelPath, "SumoPikapModel", setRoot.position);
            var arena = model.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("ARENA_"));
            if (!arena)
            {
                Object.DestroyImmediate(model);
                Debug.LogError("[CarParty] SumoPikap.fbx holds no ARENA_ node.");
                return null;
            }
            arena.SetParent(setRoot, false);
            if (old)
            {
                arena.localPosition = old.localPosition;
                arena.localRotation = old.localRotation;
                arena.name = old.name;
                arena.SetSiblingIndex(old.GetSiblingIndex());
                Object.DestroyImmediate(old.gameObject);
            }
            Object.DestroyImmediate(model);
            return arena;
        }

        /// <summary>Everything Dev Pikap needs on top of the prefix setup. Safe to run on a fresh instance only.</summary>
        public static void DressSumoPikap(Transform arena)
        {
            var center = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;

            // Anything that moves must not be static (the prefix setup made DECO_ children static).
            foreach (var moving in FindAllPrefixed(arena, "ANIM_").Append(FindPrefixed(arena, SumoPikapRecordName)))
                if (moving)
                    foreach (var t in moving.GetComponentsInChildren<Transform>(true))
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            // The record turns; its collider stays still on a twin (the floor is round, so it is the same floor).
            var record = FindPrefixed(arena, SumoPikapRecordName);
            if (record && record.TryGetComponent(out MeshFilter recordMesh))
            {
                foreach (var c in record.GetComponents<Collider>()) Object.DestroyImmediate(c);
                var twin = new GameObject("PikapRecordFloor").transform;
                twin.SetParent(record.parent, false);
                twin.SetLocalPositionAndRotation(record.localPosition, record.localRotation);
                twin.localScale = record.localScale;
                twin.gameObject.AddComponent<MeshCollider>().sharedMesh = recordMesh.sharedMesh;
                MakeStatic(twin.gameObject);
            }

            // The tonearm: a kinematic body turning about its pivot, its two collider boxes convex.
            var arm = FindPrefixed(arena, "ANIM_pikap_tonearm");
            Rigidbody armBody = null;
            float sweep = 61f;
            if (arm)
            {
                foreach (var c in arm.GetComponents<Collider>()) Object.DestroyImmediate(c);
                // The arm's own children (its collider boxes, the stylus marker) come in from the FBX still turned a
                // quarter about X (their meshes already in Unity's axes): the boxes stood 18 m up over the pivot and
                // the stylus marker with them (sweep 0). Turned back flat.
                var quarter = Quaternion.Euler(-90f, 0f, 0f);
                foreach (Transform child in arm)
                    if (Quaternion.Angle(child.localRotation, Quaternion.Euler(90f, 0f, 0f)) < 1f)
                    {
                        child.localPosition = quarter * child.localPosition;
                        child.localRotation = Quaternion.identity;
                    }
                foreach (var col in FindAllPrefixed(arm, "COL_pikap_tonearm"))
                {
                    if (!col.TryGetComponent(out MeshCollider meshCollider))
                    {
                        if (!col.TryGetComponent(out MeshFilter f)) continue;
                        meshCollider = col.gameObject.AddComponent<MeshCollider>();
                        meshCollider.sharedMesh = f.sharedMesh;
                    }
                    meshCollider.convex = true;
                }
                if (!arm.TryGetComponent(out armBody)) armBody = arm.gameObject.AddComponent<Rigidbody>();
                armBody.isKinematic = true;
                armBody.useGravity = false;
                armBody.interpolation = RigidbodyInterpolation.Interpolate;
                // The swing: from rest round to the label, the side the stylus nears the centre (3 degrees short of it).
                var tip = FindPrefixed(arm, "MK_PIKAP_TIP");
                Vector3 tipAt = tip ? tip.position : arm.position;
                if (Vector3.ProjectOnPlane(tipAt - arm.position, Vector3.up).magnitude >= 1f)
                {
                    Vector3 toTip = Vector3.ProjectOnPlane(tipAt - arm.position, Vector3.up);
                    Vector3 toMiddle = Vector3.ProjectOnPlane(center.position - arm.position, Vector3.up);
                    float angle = Vector3.SignedAngle(toTip, toMiddle, Vector3.up);
                    sweep = Mathf.Sign(angle) * Mathf.Max(0f, Mathf.Abs(angle) - 3f);
                }
            }

            var speakers = FindAllPrefixed(arena, "ANIM_pikap_speaker_");
            var lasers = FindAllPrefixed(arena, "ANIM_pikap_laser_");
            var beams = FindAllPrefixed(arena, "ANIM_pikap_beam_");
            var equalizer = FindAllPrefixed(arena, "ANIM_pikap_eq_")
                .OrderBy(t => int.TryParse(t.name.Substring("ANIM_pikap_eq_".Length), out int n) ? n : 0).ToArray();
            var spinning = new[] { record, FindPrefixed(arena, "ANIM_pikap_platter") }.Where(t => t).ToArray();
            if (!arena.TryGetComponent(out SumoPikapMotion motion)) motion = arena.gameObject.AddComponent<SumoPikapMotion>();
            motion.Configure(center, spinning, armBody, sweep, speakers, FindPrefixed(arena, "ANIM_pikap_dj"), equalizer, lasers, beams);
            EditorUtility.SetDirty(motion);

            // Glow, lasers, beams.
            var glow = SumoPikapGlow();
            var laserMaterial = SumoPikapAdditive("Laser", 1f);
            var beamMaterial = SumoPikapAdditive("Beam", 0.22f);
            foreach (var r in arena.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                Material m = n.StartsWith("ANIM_pikap_beam_") ? beamMaterial
                    : n.StartsWith("ANIM_pikap_laser_") ? laserMaterial
                    : n.Contains("_neon") || n.StartsWith("ANIM_pikap_eq_") ? glow : null;
                if (!m) continue;
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = m == glow;
            }

            SumoPikapLights(arena, center);
            new GameObject(SumoPikapStampPrefix + SumoPikapStamp()).transform.SetParent(arena, false);
            Debug.Log($"[CarParty] Dev Pikap dressed: {speakers.Length} speakers, {lasers.Length} lasers, {beams.Length} beams, " +
                      $"{equalizer.Length} equalizer bars, tonearm sweep {sweep.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} deg.");
        }

        // The club at night: a dim violet moon for shape, dark purple haze, spots from the truss on the record.
        static void SumoPikapLights(Transform arena, Transform center)
        {
            arena.gameObject.AddComponent<DriftAtmosphere>().Within(110f).ClearToSky().Configure(new Vector3(62f, 35f, 0f),
                new Color(0.55f, 0.48f, 1f), 0.35f, new Color(0.06f, 0.025f, 0.1f), 0.0065f, new Color(0.03f, 0.015f, 0.06f),
                new Color(0.3f, 0.2f, 0.55f), new Color(0.42f, 0.14f, 0.38f), new Color(0.07f, 0.08f, 0.2f), 1f);
            var lights = new GameObject("PikapLights").transform;
            lights.SetParent(arena, false);
            Vector3 c = center.position;
            void Add(string name, LightType type, Vector3 at, Vector3 aim, Color colour, float intensity, float range, float angle = 70f)
            {
                var l = new GameObject(name).AddComponent<Light>();
                l.transform.SetParent(lights, true);
                l.transform.position = at;
                if (type == LightType.Spot) l.transform.rotation = Quaternion.LookRotation(aim - at);
                l.type = type;
                l.color = colour;
                l.intensity = intensity;
                l.range = range;
                if (type == LightType.Spot)
                {
                    l.spotAngle = angle;
                    l.innerSpotAngle = angle * 0.6f;
                }
                l.shadows = LightShadows.None;
            }
            // Two warm keys and two coloured ones from the truss's corners, onto the record.
            Add("Key warm", LightType.Spot, c + new Vector3(18f, 24f, 18f), c, new Color(1f, 0.9f, 0.8f), 520f, 60f);
            Add("Key warm", LightType.Spot, c + new Vector3(-18f, 24f, -18f), c, new Color(1f, 0.9f, 0.8f), 520f, 60f);
            Add("Key magenta", LightType.Spot, c + new Vector3(-18f, 24f, 18f), c, new Color(1f, 0.3f, 0.85f), 420f, 60f);
            Add("Key cyan", LightType.Spot, c + new Vector3(18f, 24f, -18f), c, new Color(0.3f, 0.85f, 1f), 420f, 60f);
            // The club below: coloured glows over the dance floor.
            Add("Club magenta", LightType.Point, c + new Vector3(0f, -30f, 36f), c, new Color(1f, 0.25f, 0.8f), 70f, 50f);
            Add("Club cyan", LightType.Point, c + new Vector3(32f, -30f, -20f), c, new Color(0.2f, 0.85f, 1f), 70f, 50f);
            Add("Club violet", LightType.Point, c + new Vector3(-32f, -30f, -20f), c, new Color(0.55f, 0.3f, 1f), 70f, 50f);
            // The booth's LED front lights the air in front of it.
            var booth = FindPrefixed(arena, "DECO_pikap_booth");
            if (booth && booth.TryGetComponent(out Renderer boothRenderer))
            {
                Vector3 front = boothRenderer.bounds.center;
                Vector3 toMiddle = Vector3.ProjectOnPlane(c - front, Vector3.up).normalized;
                Add("Booth glow", LightType.Point, front + toMiddle * 7f + Vector3.up * 1f, c, new Color(0.9f, 0.3f, 1f), 30f, 20f);
            }
        }

        static Material SumoPikapGlow()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Pikap.mat";
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * 3f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // Unlit, additive, the palette's colour: light in the air, brighter where beams cross.
        static Material SumoPikapAdditive(string name, float strength)
        {
            string path = $"{Root}/Art/Arenas/Palette_{name}_Pikap.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, strength));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // What the arena was dressed from: the models it can come from and this file's version.
        static string SumoPikapStamp()
        {
            var md5 = System.Security.Cryptography.MD5.Create();
            string Hash(string path) => File.Exists(path) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))) : "-";
            return Hash128.Compute(Hash(SumoPikapModelPath) + "|" + Hash(SumoModelPath) + "|v" + SumoPikapVersion).ToString().Substring(0, 10);
        }

        /// <summary>
        /// For the upkeep (with <see cref="SumoMapsOutOfDate"/>): the turntable's model exists but no sumo map scene
        /// holds it dressed from today's models - run <see cref="RebuildSumoMaps"/>.
        /// </summary>
        public static bool SumoPikapOutOfDate()
        {
            bool inSet = AssetDatabase.LoadAssetAtPath<GameObject>(SumoModelPath) is { } set && SumoPikapNode(set.transform);
            if (!inSet && !File.Exists(SumoPikapModelPath)) return false;
            if (!Directory.Exists(MapsFolder)) return true;
            string stamp = "m_Name: " + SumoPikapStampPrefix + SumoPikapStamp();
            return !Directory.GetFiles(MapsFolder, "Map_Sumo_*.unity").Any(p => File.ReadAllText(p).Contains(stamp));
        }
    }
}
