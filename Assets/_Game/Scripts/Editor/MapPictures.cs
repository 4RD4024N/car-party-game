using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Players;
using CarParty.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The loading screen's picture of each map: the map itself with cars in it, taken without playing. A map that changes is taken
    /// again from the same place (Car Party/Loading Pictures). Where the camera and the cars stand is <see cref="All"/>.
    /// </summary>
    public static class MapPictures
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const string Playground = "Assets/_Game/Scenes/Playground.unity", Folder = "Assets/_Game/UI/Resources/" + MapPicture.Folder,
            CarPath = "Assets/_Game/Prefabs/Cars/Car.prefab";
        const int Width = 1920, Height = 1080;

        /// <summary>Metres from the anchor (right, up, ahead); a car: right, ahead, degrees turned, model, colour.</summary>
        readonly struct Picture
        {
            /// <summary>The map's name key; a mode that builds it in code and which of its maps, or neither for a map scene.</summary>
            public readonly string key, mode;
            public readonly int map;
            /// <summary>"path:0.3" (share of the lap), "middle", "spawn:0" or "patrol:1".</summary>
            public readonly string anchor, view, cars;

            public Picture(string key, string mode, int map, string anchor, string view, string cars) =>
                (this.key, this.mode, this.map, this.anchor, this.view, this.cars) = (key, mode, map, anchor, view, cars);
        }

        // view: camera x,y,z / looked at x,y,z / field of view, stops brighter
        static readonly Picture[] All =
        {
            new("map.Map_Race_Valley", null, 0, "path:0.35", "-3.2,1.2,8.5/3.6,1.5,-6/52", "2,0,-4,18,0;0.4,-8,-4,14,1;4,-15,-2,16,2;1.5,-23,0,19,5"),
            new("map.Map_Sumo_Tower", null, 0, "middle", "14,2.6,-17/3,3.4,0/58", "7,-10,75,13,5;11.3,-9.4,-84,14,1;1,-7.5,50,18,0"),
            new("map.night.1", "NightHuntMode", 1, "patrol:4", "3,1.2,-7/-0.6,1.7,4/54,1", "1.9,0.5,190,18,0;-2.2,3.2,165,9,5"),
        };

        [MenuItem("Car Party/Loading Pictures/Take All Again")]
        static void TakeAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var picture in All) Take(picture.key);
        }

        /// <summary>Takes one map's picture into the game's resources.</summary>
        public static string Take(string key)
        {
            Directory.CreateDirectory(Folder);
            string file = $"{Folder}{MapPicture.FileFor(key)}.jpg";
            var picture = All.First(p => p.key == key);
            string said = Shoot(picture, new[] { (picture.view, picture.cars, picture.anchor, file) });
            AssetDatabase.ImportAsset(file);
            if (AssetImporter.GetAtPath(file) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                // night skies band in the smaller format
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return said;
        }

        /// <summary>Looks for a place: several views of one map to a folder of one's own, each "anchor|view|cars".</summary>
        public static string Try(string key, string folder, params string[] looks)
        {
            Directory.CreateDirectory(folder);
            var picture = All.First(p => p.key == key);
            return Shoot(picture, looks.Select((look, i) =>
            {
                var part = look.Split('|');
                return (part[1], part.Length > 2 ? part[2] : "", part[0], Path.Combine(folder, $"{MapPicture.FileFor(key)}_{i}.jpg"));
            }).ToArray());
        }

        static string Shoot(Picture picture, (string view, string cars, string anchor, string file)[] shots)
        {
            string openBefore = EditorSceneManager.GetActiveScene().path;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) return "The open scene has unsaved changes: nothing taken.";
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                GameMode mode = null;
                DriftAtmosphere air = null;
                bool night = false;
                string scene = picture.key.StartsWith("map.Map_") ? picture.key.Substring(4) : null;
                if (scene != null)
                {
                    EditorSceneManager.OpenScene($"Assets/_Game/Scenes/Maps/{scene}.unity", OpenSceneMode.Single);
                    // a generated track stands only once it is asked for
                    foreach (var maker in InScene<MonoBehaviour>().Where(m => m && m.GetType().Name is "TrackGenerator" or "CombatTrackGenerator"))
                        if (maker.GetType().GetMethod("Generate", new[] { typeof(bool) }) is { } whole) whole.Invoke(maker, new object[] { true });
                        else maker.GetType().GetMethod("Generate", Type.EmptyTypes)?.Invoke(maker, null);
                    air = InScene<DriftAtmosphere>().FirstOrDefault();
                }
                else
                {
                    var objects = EditorSceneManager.OpenScene(Playground, OpenSceneMode.Single).GetRootGameObjects();
                    ArenaKit.EditorArt = objects.SelectMany(g => g.GetComponentsInChildren<PartyArt>(true)).FirstOrDefault();
                    mode = objects.SelectMany(g => g.GetComponentsInChildren<GameMode>(true)).First(m => m.GetType().Name == picture.mode);
                    mode.SetMapChoice(picture.map);
                    mode.ShowMap();
                    night = mode is NightHuntMode;
                    if (!night) air = InScene<DriftAtmosphere>().FirstOrDefault();
                }
                Physics.SyncTransforms();
                MapStill.Set(air, scene ?? picture.mode.Replace("Mode", ""));
                if (night) ArenaStills.Night(mode, picture.map);
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>())
                    if (!ps.transform.parent || !ps.transform.parent.GetComponentInParent<ParticleSystem>()) ps.Simulate(6f, true, true, true);

                var said = new List<string>();
                foreach (var (view, cars, anchor, file) in shots)
                {
                    var made = new List<GameObject>();
                    var place = Anchor(anchor, mode);
                    foreach (string car in cars.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) made.Add(Park(Numbers(car), place, night));
                    var parts = view.Split('/');
                    Vector3 from = Point(Numbers(parts[0]), place), at = Point(Numbers(parts[1]), place);
                    var lens = Numbers(parts[2]);
                    float stops = lens.Length > 1 ? lens[1] : 0f;
                    Brighten(stops);
                    MapStill.Shoot(file, from, at, lens[0], Width, Height);
                    Brighten(-stops);
                    said.Add($"{Path.GetFileName(file)}: {place(0f).position:0.0} facing {place(0f).rotation.eulerAngles.y:0}");
                    foreach (var go in made) Object.DestroyImmediate(go);
                    foreach (var beam in Object.FindObjectsByType<Light>().Where(l => l.name == "MapStill beam").ToList()) Object.DestroyImmediate(beam.gameObject);
                }
                return string.Join("\n", said);
            }
            finally
            {
                ArenaKit.EditorArt = null;
                ShaderUtil.allowAsyncCompilation = async;
                EditorSceneManager.OpenScene(string.IsNullOrEmpty(openBefore) ? Playground : openBefore, OpenSceneMode.Single);
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
        }

        // the pose so many metres on from the anchor: along the road where it is on one, else straight ahead
        static Func<float, Pose> Anchor(string anchor, GameMode mode)
        {
            var part = anchor.Split(':');
            float number = part.Length > 1 ? float.Parse(part[1], CultureInfo.InvariantCulture) : 0f;
            float turn = part.Length > 2 ? float.Parse(part[2], CultureInfo.InvariantCulture) : 0f;
            Pose at;
            switch (part[0])
            {
                case "path":
                    var set = InScene<RaceTrackSet>().First();
                    var tracks = (RaceTrackSet.Track[])typeof(RaceTrackSet).GetFields(Any).First(f => f.FieldType == typeof(RaceTrackSet.Track[])).GetValue(set);
                    var road = tracks[0].path;
                    float step = tracks[0].PathStep;
                    return along =>
                    {
                        float index = Mathf.Repeat(number * road.Length + along / step, road.Length);
                        int i = (int)index, next = (i + 1) % road.Length;
                        var on = road[(i + 3) % road.Length] - road[(i - 2 + road.Length) % road.Length];
                        return new Pose(Vector3.Lerp(road[i], road[next], index - i), Quaternion.LookRotation(Vector3.ProjectOnPlane(on, Vector3.up)));
                    };
                case "spawn":
                    at = mode.GetSpawnPose((int)number);
                    break;
                case "patrol":
                    at = new Pose(((List<Vector3>)mode.GetType().GetField("patrol", Any).GetValue(mode))[(int)number], Quaternion.identity);
                    break;
                default:
                    var arena = InScene<SumoArenaSet>().FirstOrDefault();
                    at = new Pose(arena ? arena.Arenas[0].center.position
                        : mode && mode.GetType().GetField("center", Any)?.GetValue(mode) is Vector3 middle ? middle : Vector3.zero, Quaternion.identity);
                    break;
            }
            at.rotation *= Quaternion.Euler(0f, turn, 0f);
            return along => new Pose(at.position + at.rotation * Vector3.forward * along, at.rotation);
        }

        // the camera's points are straight from the anchor, or a bend would swing them about
        static Vector3 Point(float[] n, Func<float, Pose> place)
        {
            var at = place(0f);
            return at.position + at.rotation * new Vector3(n[0], n[1], n[2]);
        }

        static GameObject Park(float[] n, Func<float, Pose> place, bool lamps)
        {
            var at = place(n[1]);
            Vector3 spot = at.position + at.rotation * Vector3.right * n[0];
            var turned = at.rotation * Quaternion.Euler(0f, n[2], 0f);
            var up = Vector3.up;
            if (Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore)) (spot, up) = (hit.point, hit.normal);

            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CarPath));
            car.name = "MapPicture car";
            var looks = car.GetComponent<CarVisuals>();
            looks.DressInEditor = true;
            looks.SetLook(new CarVisuals.Look
            {
                model = (int)n[3], color = NetworkPlayer.SlotColors[(int)n[4] % NetworkPlayer.SlotColors.Length], rimColor = -1, hat = -1,
            });
            car.transform.SetPositionAndRotation(spot, turned);
            Physics.SyncTransforms();
            // by its tyres: a skirt or a lens mesh can reach lower and would leave it hovering
            var nodes = looks.Library[looks.Model].wheelNodes;
            var tyres = car.GetComponentsInChildren<Transform>().Where(x => nodes.Contains(x.name)).SelectMany(x => x.GetComponentsInChildren<MeshFilter>()).ToList();
            float low = tyres.Count > 0 ? tyres.Min(f => f.sharedMesh.vertices.Min(v => f.transform.TransformPoint(v).y))
                : car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Min(r => r.bounds.min.y);
            car.transform.rotation = Quaternion.FromToRotation(Vector3.up, up) * turned;
            car.transform.position += up * (spot.y - low);
            // CarDirt gives the car's shaders its own space while playing: shade under the sills and the drawn reflection stand in it
            var frame = Matrix4x4.Translate(Vector3.down * car.transform.InverseTransformPoint(spot).y) * car.transform.worldToLocalMatrix;
            foreach (var m in looks.GrimedMaterials.Append(looks.PaintMaterial)) if (m) m.SetMatrix("_DirtFrame", frame);
            Shade(car, up);
            if (lamps) Light(car);
            else                                        // unlit lamp shells are hidden in play; shown, they cover the lenses with a beige plate
                foreach (var shell in car.GetComponentsInChildren<Transform>().Where(t => t.parent && t.parent.name == "LampRig"))
                    if (shell.TryGetComponent(out Renderer drawn)) drawn.enabled = false;
            return car;
        }

        static Material shade;

        // the soft dark patch the game draws under a car (CarContactShadow draws only while playing): without it a car seems to float
        static void Shade(GameObject car, Vector3 up)
        {
            if (!shade)
            {
                const int size = 64;
                var soft = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = Mathf.Abs((x + 0.5f) / size * 2f - 1f), v = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                        float edge = Mathf.SmoothStep(0f, 1f, (1f - u) / 0.45f) * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.3f);
                        soft.SetPixel(x, y, new Color(0.02f, 0.02f, 0.03f, 0.78f * edge));
                    }
                soft.Apply();
                shade = new Material(Shader.Find("Sprites/Default")) { mainTexture = soft, hideFlags = HideFlags.HideAndDontSave };
            }
            var size3 = car.GetComponent<CarController>().BodyBounds.size;
            var patch = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(patch.GetComponent<Collider>());
            patch.name = "MapPicture shade";
            patch.transform.SetParent(car.transform, false);
            patch.transform.localScale = new Vector3(size3.x * 1.25f, size3.z * 1.12f, 1f);
            patch.transform.rotation = Quaternion.LookRotation(-up, car.transform.forward);
            var tyres = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.gameObject != patch).Min(r => r.bounds.min.y);
            patch.transform.position = new Vector3(car.transform.position.x, 0f, car.transform.position.z) + Vector3.up * tyres + up * 0.025f;
            var draw = patch.GetComponent<MeshRenderer>();
            draw.sharedMaterial = shade;
            draw.shadowCastingMode = ShadowCastingMode.Off;
        }

        // the lenses lit and beams on the ground, as in the dark of a round
        static void Light(GameObject car)
        {
            ArenaStills.Beams(car.transform.position, car.transform.forward);
            var lights = car.AddComponent<CarLights>();
            T Get<T>(string field) => (T)typeof(CarLights).GetField(field, Any | BindingFlags.Static).GetValue(lights);
            typeof(CarLights).GetMethod("Bind", Any).Invoke(lights, new object[] { car.transform.Find("Body/LampRig") });
            var set = typeof(CarLights).GetMethod("Set", Any);
            foreach (var lamp in Get<Renderer[]>("headlights") ?? new Renderer[0]) set.Invoke(lights, new object[] { lamp, Get<Color>("White"), true, 14f });
            foreach (var lamp in Get<Renderer[]>("rearBrake") ?? new Renderer[0]) set.Invoke(lights, new object[] { lamp, Get<Color>("Red"), true, 3f });
        }

        // a night dark enough to play in is too dark for a picture read in a second or two
        static void Brighten(float stops)
        {
            foreach (var volume in Object.FindObjectsByType<Volume>())
                if (volume.name == "MapStill grading" && volume.sharedProfile.TryGet(out ColorAdjustments colour))
                    colour.postExposure.Override(colour.postExposure.value + stops);
        }

        // what a generator makes is not saved with its scene, and Unity's own search passes over such objects
        static List<T> InScene<T>() where T : Component =>
            EditorSceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>()).ToList();

        static float[] Numbers(string text) => text.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
    }
}
