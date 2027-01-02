using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// The trackside kit: its materials, the grandstands' four styles and which venue takes which, the modelled props the generator
    /// places (Resources/TrackKit.asset), and prefabs of everything for maps built by hand (Art/TrackKit/Prefabs). Run it again
    /// after a change here; materials that exist keep what was set on them.
    /// </summary>
    public static class TrackKitBuilder
    {
        const string Root = "Assets/_Game/Art/TrackKit", Materials = Root + "/Materials", Prefabs = Root + "/Prefabs", Models = Root + "/Models";
        const string Biomes = "Assets/_Game/TrackGen/Biomes/", Tracks = "Assets/_Game/TrackGen/Tracks/";

        // which venue builds its stands how
        static readonly (string biome, StandStyle style)[] Styles =
        {
            ("Biome_GulfNight", StandStyle.Stadium), ("Biome_CircuitKit", StandStyle.Timber), ("Biome_LobbyKit", StandStyle.Timber),
            ("Biome_DriftStands", StandStyle.Timber), ("Biome_DesertStands", StandStyle.Desert), ("Biome_DesertCircuit", StandStyle.Desert), ("Biome_Port", StandStyle.Scaffold),
            ("Biome_Airport", StandStyle.Scaffold),
        };

        [MenuItem("Car Party/Maps/Apply Track Kit")]
        public static void Apply()
        {
            foreach (string folder in new[] { Materials, Prefabs }) Directory.CreateDirectory(folder);
            Import();
            var desert = AssetDatabase.LoadAssetAtPath<TrackDefinition>(Tracks + "Drift_Desert.asset");
            if (desert)
            {
                desert.circuit = DesertStands();
                EditorUtility.SetDirty(desert);
            }
            foreach (var (name, style) in Styles)
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>($"{Biomes}{name}.asset");
                if (!biome) continue;
                DressVenue(biome.venue, style);
                EditorUtility.SetDirty(biome);
            }
            // plain metal on the tracks that never had the barrier's own look
            var armco = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Armco.mat");
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/Race/M_Race_ArmcoSteel.mat");
            if (armco && steel && armco.shader != steel.shader)
            {
                armco.shader = steel.shader;
                armco.CopyPropertiesFromMaterial(steel);
                EditorUtility.SetDirty(armco);
            }
            Props();
            Modules();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The desert drift's own copy of the drift tracks' stands.</summary>
        public static TrackBiome DesertStands()
        {
            const string path = Biomes + "Biome_DesertStands.asset";
            if (!AssetDatabase.LoadAssetAtPath<TrackBiome>(path))
            {
                AssetDatabase.CopyAsset(Biomes + "Biome_DriftStands.asset", path);
                DressVenue(AssetDatabase.LoadAssetAtPath<TrackBiome>(path).venue, StandStyle.Desert);
            }
            return AssetDatabase.LoadAssetAtPath<TrackBiome>(path);
        }

        /// <summary>The desert stands with the race's catch fences (the drift tracks go without them).</summary>
        public static TrackBiome DesertCircuit()
        {
            const string path = Biomes + "Biome_DesertCircuit.asset";
            if (!AssetDatabase.LoadAssetAtPath<TrackBiome>(path))
            {
                DesertStands();
                AssetDatabase.CopyAsset(Biomes + "Biome_DesertStands.asset", path);
                var venue = AssetDatabase.LoadAssetAtPath<TrackBiome>(path).venue;
                DressVenue(venue, StandStyle.Desert);
                venue.fences.enabled = true;
                EditorUtility.SetDirty(AssetDatabase.LoadAssetAtPath<TrackBiome>(path));
            }
            return AssetDatabase.LoadAssetAtPath<TrackBiome>(path);
        }

        static void Import()
        {
            var sheet = (TextureImporter)AssetImporter.GetAtPath(Root + "/T_Crowd.png");
            if (sheet.sRGBTexture || !sheet.mipMapsPreserveCoverage)
            {
                sheet.sRGBTexture = false;
                sheet.alphaIsTransparency = false;
                sheet.mipmapEnabled = true;
                sheet.mipMapsPreserveCoverage = true;
                sheet.alphaTestReferenceValue = 0.45f;
                sheet.wrapMode = TextureWrapMode.Clamp;
                sheet.anisoLevel = 2;
                sheet.maxTextureSize = 2048;
                sheet.SaveAndReimport();
            }
            foreach (string path in Directory.GetFiles(Models, "*.fbx"))
            {
                var model = (ModelImporter)AssetImporter.GetAtPath(path);
                if (model.isReadable && !model.importAnimation) continue;
                model.isReadable = true;
                model.importAnimation = false;
                model.importNormals = ModelImporterNormals.Calculate;
                model.normalSmoothingAngle = 40f;
                model.SaveAndReimport();
            }
        }

        // ---- materials

        static Material Make(string name, string shader, Action<Material> set)
        {
            string path = $"{Materials}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find(shader)) { name = name, enableInstancing = true };
            set(m);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Color C(float r, float g, float b, float a = 1f) => new(r, g, b, a);

        static Material Surface(string name, float kind, Color colour, Color second, float size, float length, float vary, float smooth = 0.15f, float metal = 0f, float glow = 0f, bool scallop = false)
            => Make(name, "CarParty/Kit Surface", m =>
            {
                m.SetFloat("_Kind", kind);
                m.SetColor("_BaseColor", colour);
                m.SetColor("_Second", second);
                m.SetFloat("_Size", size);
                m.SetFloat("_Length", length);
                m.SetFloat("_Vary", vary);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Glow", glow);
                m.SetFloat("_Scallop", scallop ? 1f : 0f);
                if (scallop) m.EnableKeyword("_SCALLOP");
            });

        const float Boards = 0f, Sheet = 1f, Stone = 2f, Cloth = 3f;

        static Material Seats(string name, Color colour, Color second, float mix) => Make(name, "CarParty/Race Seat", m =>
        {
            m.SetColor("_BaseColor", colour);
            m.SetColor("_Second", second);
            m.SetFloat("_Mix", mix);
        });

        static Material Steel() => Make("M_Kit_Steel", "CarParty/Race Barrier", m =>
        {
            m.SetFloat("_Metal", 1f);
            m.SetColor("_Color", C(0.6f, 0.63f, 0.66f));
            m.SetColor("_Dark", C(0.42f, 0.44f, 0.46f));
            m.SetFloat("_Smoothness", 0.45f);
            m.SetFloat("_Streaks", 0.15f);
            m.SetFloat("_Rust", 0f);
        });

        static Material Concrete() => Make("M_Kit_StandConcrete", "CarParty/Race Barrier", m =>
        {
            m.SetFloat("_Metal", 0f);
            m.SetColor("_Color", C(0.72f, 0.71f, 0.68f));
            m.SetColor("_Dark", C(0.55f, 0.55f, 0.53f));
            m.SetFloat("_Smoothness", 0.16f);
            m.SetFloat("_Streaks", 0.25f);
            m.SetFloat("_Moss", 0f);
        });

        static Material Fence() => Make("M_Kit_Fence", "CarParty/Race Fence", m =>
        {
            m.SetColor("_BaseColor", C(0.6f, 0.63f, 0.66f));
            m.SetFloat("_Cell", 0.17f);
            m.SetFloat("_Wire", 0.0045f);
        });

        internal static Material Crowd() => Make("M_Kit_Crowd", "CarParty/Race Crowd", m =>
        {
            m.SetTexture("_People", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/T_Crowd.png"));
            m.SetColor("_ColorA", C(0.86f, 0.16f, 0.12f));
            m.SetColor("_ColorB", C(0.95f, 0.72f, 0.12f));
            m.SetColor("_ColorC", C(0.13f, 0.38f, 0.78f));
            m.SetColor("_ColorD", C(0.92f, 0.91f, 0.87f));
            m.SetColor("_ColorE", C(0.1f, 0.6f, 0.5f));
            m.SetColor("_Skin", C(0.86f, 0.62f, 0.47f));
        });

        /// <summary>A venue's stands in a style, and the kit's fence.</summary>
        public static void DressVenue(TrackVenue venue, StandStyle style)
        {
            Directory.CreateDirectory(Materials);
            Dress(venue.stands, style);
            venue.fences.mesh = Fence();
            venue.fences.posts = Steel();
        }

        /// <summary>The stands' materials for a style.</summary>
        public static void Dress(VenueStands st, StandStyle style)
        {
            st.style = style;
            st.crowdCards = Crowd();
            // the cards bring their own colours; the generator only needs to know how many there are
            Color wood = C(0.68f, 0.46f, 0.27f), woodDark = C(0.54f, 0.35f, 0.2f);
            switch (style)
            {
                case StandStyle.Stadium:
                    st.structure = Concrete();
                    st.walls = Surface("M_Kit_StepEdge", Cloth, C(0.95f, 0.76f, 0.16f), C(0.95f, 0.76f, 0.16f), 1f, 1f, 0f);
                    st.seat = Seats("M_Kit_SeatBlue", C(0.06f, 0.36f, 0.62f), C(0.88f, 0.9f, 0.9f), 0.25f);
                    st.steel = Steel();
                    st.membrane = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("GV_Membrane t:Material")[0]));
                    break;
                case StandStyle.Timber:
                    st.structure = Surface("M_Kit_Deck", Boards, C(0.62f, 0.49f, 0.34f), C(0.5f, 0.38f, 0.26f), 0.17f, 3.1f, 0.7f);
                    st.walls = Surface("M_Kit_Planks", Boards, wood, woodDark, 0.19f, 2.6f, 0.6f);
                    st.seat = Surface("M_Kit_Bench", Boards, C(0.74f, 0.53f, 0.31f), C(0.62f, 0.42f, 0.23f), 0.19f, 3.6f, 0.6f, 0.25f);
                    st.membrane = Surface("M_Kit_RoofSheet", Sheet, C(0.62f, 0.13f, 0.1f), C(0.52f, 0.1f, 0.08f), 0.22f, 2.2f, 0.4f, 0.4f);
                    st.steel = Surface("M_Kit_Beam", Boards, C(0.44f, 0.29f, 0.17f), C(0.38f, 0.24f, 0.14f), 0.6f, 6f, 0.4f);
                    st.fascia = Surface("M_Kit_Awning", Cloth, C(0.95f, 0.93f, 0.87f), C(0.8f, 0.13f, 0.1f), 0.42f, 1f, 1f, 0.1f, 0f, 0.4f, true);
                    st.bayWidth = 6f;
                    break;
                case StandStyle.Desert:
                    st.structure = Surface("M_Kit_Sandstone", Stone, C(0.83f, 0.66f, 0.45f), C(0.6f, 0.45f, 0.29f), 0.42f, 0.95f, 0.7f, 0.08f);
                    st.walls = Surface("M_Kit_StepTurquoise", Cloth, C(0.1f, 0.56f, 0.55f), C(0.1f, 0.56f, 0.55f), 1f, 1f, 0f);
                    st.seat = Seats("M_Kit_SeatDesert", C(0.08f, 0.5f, 0.5f), C(0.93f, 0.83f, 0.64f), 0.35f);
                    st.membrane = Surface("M_Kit_SailCream", Cloth, C(0.95f, 0.88f, 0.74f), C(0.95f, 0.88f, 0.74f), 1f, 1f, 0f, 0.1f, 0f, 0.8f);
                    st.fascia = Surface("M_Kit_SailTerracotta", Cloth, C(0.8f, 0.33f, 0.16f), C(0.8f, 0.33f, 0.16f), 1f, 1f, 0f, 0.1f, 0f, 0.8f);
                    st.steel = Surface("M_Kit_Mast", Boards, C(0.42f, 0.27f, 0.16f), C(0.34f, 0.21f, 0.12f), 0.6f, 6f, 0.4f);
                    st.bayWidth = 7f;
                    break;
                case StandStyle.Scaffold:
                    st.structure = Surface("M_Kit_DeckGrey", Boards, C(0.5f, 0.52f, 0.53f), C(0.4f, 0.42f, 0.43f), 0.28f, 2.6f, 0.5f, 0.3f);
                    st.walls = Surface("M_Kit_StepEdge", Cloth, C(0.95f, 0.76f, 0.16f), C(0.95f, 0.76f, 0.16f), 1f, 1f, 0f);
                    st.seat = Seats("M_Kit_SeatOrange", C(0.9f, 0.4f, 0.08f), C(0.16f, 0.2f, 0.26f), 0.3f);
                    st.membrane = Surface("M_Kit_RoofGalvanised", Sheet, C(0.66f, 0.69f, 0.71f), C(0.56f, 0.59f, 0.61f), 0.2f, 1.1f, 0.5f, 0.45f, 0.4f);
                    st.steel = Steel();
                    st.fascia = Surface("M_Kit_Scrim", Cloth, C(0.1f, 0.22f, 0.36f), C(0.13f, 0.28f, 0.45f), 2.6f, 1f, 1f, 0.12f, 0f, 0.3f);
                    st.bayWidth = 5.2f;
                    break;
            }
        }

        // ---- props

        static void Props()
        {
            const string at = "Assets/_Game/Resources/TrackKit.asset";
            var kit = AssetDatabase.LoadAssetAtPath<TrackKit>(at);
            if (!kit)
            {
                kit = ScriptableObject.CreateInstance<TrackKit>();
                AssetDatabase.CreateAsset(kit, at);
            }
            kit.marshalPost = Prop("MarshalPost");
            kit.brakeBoards = new[] { Prop("BrakeBoard1"), Prop("BrakeBoard2"), Prop("BrakeBoard3") };
            EditorUtility.SetDirty(kit);
        }

        /// <summary>A model's near and far parts, one coat of paint each, as a prefab.</summary>
        static GameObject Prop(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{name}.fbx");
            if (!model) return null;
            var coat = CoatBaker.Coat();
            var root = new GameObject(name);
            var parts = new List<Renderer>();
            foreach (string level in new[] { "Near", "Far" })
            {
                var filter = model.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == level);
                var single = new GameObject(level);
                single.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                single.AddComponent<MeshRenderer>().sharedMaterials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                single.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                single.transform.localScale = filter.transform.lossyScale;
                var holder = new GameObject("Holder");
                single.transform.SetParent(holder.transform, true);
                var (whole, materials) = CoatBaker.Whole(holder);
                Object.DestroyImmediate(holder);
                // the signal on the roof is a lamp
                var (mesh, painted) = CoatBaker.Bake(whole, materials, coat, null, m => m.name.StartsWith("Green") ? 1.6f : 0f);
                mesh.name = $"{name}_{level}";
                parts.Add(Renderer(root.transform, level, CoatBaker.Store(mesh, $"{Root}/Kit_Meshes.asset"), painted, level == "Near"));
            }
            Levels(root, parts, 45f);
            return Save(root);
        }

        static MeshRenderer Renderer(Transform parent, string name, Mesh mesh, Material[] materials, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        static void Levels(GameObject root, List<Renderer> parts, float metres)
        {
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.5f, new[] { parts[0] }), new LOD(0.006f, new[] { parts[1] }) });
            group.RecalculateBounds();
            var lods = group.GetLODs();
            lods[0].screenRelativeTransitionHeight = Mathf.Max(0.02f, FarLook.At(group.size, group.size * 0.5f + metres));
            group.SetLODs(lods);
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
        }

        static GameObject Save(GameObject root)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ---- pieces for maps built by hand: the road face runs along +x at z 0, the back towards -z

        static void Modules()
        {
            var settings = new TrackBarrierSettings();
            var looks = new[]
            {
                (BarrierType.Armco, "Armco", "Race/M_Race_ArmcoSteel"), (BarrierType.Concrete, "Wall", "Race/M_Race_Concrete"),
            };
            foreach (var (type, name, path) in looks)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/TrackGen/Materials/{path}.mat");
                foreach (var (shape, line) in new[] { ("Straight4", Straight(4f)), ("Straight12", Straight(12f)), ("CornerOut", Arc(6f, true)), ("CornerIn", Arc(6f, false)) })
                {
                    var (feet, outward) = line;
                    foreach (bool fenced in new[] { false, true })
                    {
                        var root = new GameObject($"{name}{(fenced ? "Fence" : "")}_{shape}");
                        var (visual, collider) = BarrierMeshBuilder.Module(type, feet, outward, settings, $"{name}_{shape}", true, true);
                        var solid = CoatBaker.Store(collider, $"{Root}/Kit_Meshes.asset");
                        Renderer(root.transform, "Barrier", CoatBaker.Store(visual, $"{Root}/Kit_Meshes.asset"), new[] { material }, true);
                        root.AddComponent<MeshCollider>().sharedMesh = solid;
                        if (fenced)
                        {
                            var fence = VenueMeshBuilder.Fence(feet, outward, type == BarrierType.Concrete ? settings.concreteHeight : settings.armcoHeight, 3.2f, 4f,
                                type == BarrierType.Concrete, $"{name}Fence_{shape}");
                            Renderer(root.transform, "Fence", CoatBaker.Store(fence, $"{Root}/Kit_Meshes.asset"), new[] { Steel(), Fence() }, false);
                        }
                        Save(root);
                    }
                }
            }
            foreach (StandStyle style in Enum.GetValues(typeof(StandStyle)))
            {
                var st = new VenueStands { rows = 7, crowd = 0.6f };
                Dress(st, style);
                if (!st.fascia) st.fascia = AssetDatabase.LoadAssetAtPath<TrackBiome>(Biomes + "Biome_GulfNight.asset").venue.stands.fascia;
                var (front, outward) = Straight(24f, 1.5f);
                var stand = new CurvedStand();
                stand.front.AddRange(front);
                stand.outward.AddRange(outward);
                var root = new GameObject($"Stand_{style}");
                var materials = new[] { st.structure, st.seat, st.walls, st.membrane, st.steel, st.fascia };
                var parts = new List<Renderer>();
                foreach (bool near in new[] { true, false })
                {
                    var mesh = CurvedStandBuilder.Build(stand, st, $"Stand_{style}_{(near ? "Near" : "Far")}", detail: near);
                    mesh = CoatBaker.Store(mesh, $"{Root}/Kit_Stands.asset");
                    parts.Add(Renderer(root.transform, near ? "Near" : "Far", mesh, materials.Take(mesh.subMeshCount).ToArray(), near));
                }
                Levels(root, parts, 45f);
                Renderer(root.transform, "Fans", CoatBaker.Store(CurvedStandBuilder.Fans(stand, st, 5, 11, $"Stand_{style}_Fans"), $"{Root}/Kit_Stands.asset"), new[] { st.crowdCards }, false);
                // a car that gets here meets a wall, not the seats
                var box = root.AddComponent<BoxCollider>();
                float depth = st.rows * st.rowDepth;
                box.center = new Vector3(0f, 2f, -depth * 0.5f);
                box.size = new Vector3(24f, 6f, depth);
                Save(root);
            }
        }

        static (Vector3[] feet, Vector3[] outward) Straight(float length, float step = 1f)
        {
            int n = Mathf.RoundToInt(length / step);
            return (Enumerable.Range(0, n + 1).Select(i => new Vector3(-length * 0.5f + length * i / n, 0f, 0f)).ToArray(),
                Enumerable.Repeat(Vector3.back, n + 1).ToArray());
        }

        // a quarter turn; round the outside of a bend the back lies away from its middle
        static (Vector3[] feet, Vector3[] outward) Arc(float radius, bool outside)
        {
            const int Steps = 12;
            var way = Enumerable.Range(0, Steps + 1).Select(i => Quaternion.Euler(0f, 90f * i / Steps, 0f) * Vector3.back).ToArray();
            return (way.Select(w => w * radius).ToArray(), way.Select(w => outside ? w : -w).ToArray());
        }
    }
}
