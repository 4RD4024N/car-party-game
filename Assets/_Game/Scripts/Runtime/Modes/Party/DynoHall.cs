using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.Modes
{
    /// <summary>
    /// One of the dyno run's halls, as wide as its players are many. The party map (ArtSource/Maps/_build/PartyDyno.py) brings what stands still
    /// and, as its hubs, one of each thing that repeats: two kinds of bay, the two ends, the dyno, its drums, its fan, the big screen. Here they are
    /// set side by side, what never moves is joined into a few meshes, and the lamps, the boards and the room's reflection are added.
    /// </summary>
    public sealed class DynoHall : MonoBehaviour
    {
        public const int MaxBays = 8;
        public const float BayWidth = 4.6f;
        // the drums as their recipe has them: this much over the roller group, this far before and behind it
        const float DrumUp = 0.153f, DrumOff = 0.29f;
        const float RollerRadius = 0.23f, RollerWide = 2.4f;
        const float BarWide = 2.7f;
        // bays joined into one mesh: fewer draws, and the far ones still go out of the picture
        const int Joined = 4;

        /// <summary>One player's dyno: what the mode moves, turns, writes and colours.</summary>
        public sealed class Station
        {
            public Transform Rear, Front, RearCradle, FrontCradle, Fan, Bar, Peak;
            public Transform[] Drums;
            public TextMesh Hp, Name;
            public Material Glow, PeakGlow;
        }

        enum On { Bay, Even, Odd, Left, Right, Hall }

        readonly struct Lamp
        {
            public readonly On on;
            public readonly Vector3 at, aim;
            public readonly Color colour;
            public readonly float power, range, angle;

            public Lamp(On on, Vector3 at, Vector3 aim, string colour, float power, float range, float angle = 0f)
            {
                (this.on, this.at, this.aim, this.power, this.range, this.angle) = (on, at, aim, power, range, angle);
                this.colour = ColorUtility.TryParseHtmlString("#" + colour, out var c) ? c : Color.white;
            }
        }

        sealed class Look
        {
            public string map;
            public Vector3 fan = new(0f, 1.2f, 4.25f);
            // the screen's middle and size; the board's middle, from the bay's
            public Vector3 screen = new(0f, 5f, 7.5f), board = new(0f, 2.74f, 5.6f);
            public float screenScale = 1f;
            public Vector3 seat = new(-2.05f, 2.35f, -6.1f), seatAt = new(0.25f, 2.7f, 4f), wide = new(3f, 2.3f, -7f), wideAt = new(0f, 1.9f, 2f);
            public float fov = 54f;
            public float high = 7.4f, back = -11f, front = 9f, mirror = 1f;
            public bool open;
            public Lamp[] lamps = Array.Empty<Lamp>();
        }

        static readonly Vector3 Down = new(90f, 0f, 0f);

        // by theme: tuning shop, brick workshop, wind tunnel, desert paddock
        static readonly Look[] Looks =
        {
            new()
            {
                map = "dyno_garage", mirror = 1.7f,
                lamps = new[]
                {
                    new Lamp(On.Bay, new(0f, 4.85f, -2.6f), Down, "EAF1FF", 30f, 12f, 132f),
                    new Lamp(On.Bay, new(0f, 4.7f, 0.6f), new(48f, 0f, 0f), "FFE9D2", 20f, 9f, 84f),
                    new Lamp(On.Odd, new(0f, 3.4f, 7.2f), new(35f, 0f, 0f), "E6F0FF", 9f, 5f, 130f),
                    new Lamp(On.Even, new(0f, 4.4f, 10.6f), Down, "FFB36A", 20f, 9f, 130f),
                    new Lamp(On.Left, new(-2.4f, 2.6f, 4.6f), Vector3.zero, "FFC27A", 8f, 8f),
                    new Lamp(On.Left, new(-2f, 3.6f, -2.4f), Vector3.zero, "FFA566", 11f, 10f),
                    new Lamp(On.Right, new(2.4f, 3.8f, 0f), Vector3.zero, "7FE0FF", 11f, 10f),
                },
            },
            new()
            {
                map = "dyno_brick", screen = new(0f, 4.47f, 6.3f), screenScale = 0.78f, board = new(0f, 2.62f, 5.6f), seatAt = new(0.25f, 2.45f, 4f), high = 7f, front = 9.3f,
                lamps = new[]
                {
                    new Lamp(On.Bay, new(0f, 4.2f, -4.2f), Down, "FFC98C", 9f, 8f, 130f),
                    new Lamp(On.Bay, new(0f, 4.6f, 1.2f), Down, "FFC98C", 7f, 8f, 130f),
                    new Lamp(On.Left, new(-2.4f, 2.2f, 6.4f), Vector3.zero, "FFB566", 6f, 6f),
                },
            },
            new()
            {
                map = "dyno_tunnel", fan = new(0f, 2.35f, 8.95f), screen = new(0f, 6.85f, 6.7f), screenScale = 0.88f, board = new(0f, 5.09f, 8.14f),
                seat = new(-1.95f, 2.3f, -6.6f), seatAt = new(0.25f, 2.95f, 4f), fov = 56f, high = 10.2f, front = 8.3f,
                lamps = new[]
                {
                    new Lamp(On.Bay, new(0f, 9.4f, -2.2f), Down, "F1F6FF", 62f, 16f, 110f),
                    new Lamp(On.Bay, new(0f, 8.6f, 2.6f), new(40f, 0f, 0f), "F1F6FF", 40f, 14f, 110f),
                    new Lamp(On.Bay, new(0f, 2.35f, 9.9f), Vector3.zero, "5FD4FF", 6f, 5f),
                    new Lamp(On.Left, new(-3.2f, 3f, 1.4f), Vector3.zero, "8FD0FF", 8f, 8f),
                },
            },
            new()
            {
                map = "dyno_desert", screen = new(0f, 4.9f, 8.5f), seat = new(-2.05f, 2.35f, -6.1f), high = 8f, back = -14f, front = 11.5f, open = true,
                lamps = new[]
                {
                    new Lamp(On.Bay, new(0f, 4.3f, 0.4f), Down, "FFC58A", 9f, 8f, 140f),
                },
            },
        };

        Look look;
        PartyMap map;
        Transform made, screen;
        ReflectionProbe mirror;
        Material glow;
        readonly List<Object> owned = new();
        readonly List<(Light light, int bay)> main = new();
        float mirrorDue = -1f;
        int facing = -1;

        public readonly List<Station> Stations = new();
        public int Count { get; private set; }
        /// <summary>The word on the big screen until the console is up.</summary>
        public TextMesh Ready { get; private set; }
        public Transform Screen => screen;
        public Vector2 ScreenSize => new Vector2(8.3f, 2.74f) * look.screenScale;
        public Vector3 ScreenCenter => screen ? screen.position : transform.position + look.screen;

        static readonly int RowId = Shader.PropertyToID("_HallRow"), FootId = Shader.PropertyToID("_HallFoot"),
            LightId = Shader.PropertyToID("_EmissionColor"), ColourId = Shader.PropertyToID("_BaseColor");

        public static DynoHall Build(int theme, Transform parent, Vector3 center)
        {
            var go = new GameObject("DynoHall");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.identity);
            var hall = go.AddComponent<DynoHall>();
            hall.look = Looks[Mathf.Clamp(theme, 0, Looks.Length - 1)];
            hall.map = PartyMap.Load(hall.look.map, go.transform, center);
            if (!hall.map)
            {
                Away(go);
                return null;
            }
            foreach (string name in new[] { "baya", "bayb", "left", "right", "rig", "cradle", "drum", "fan" }) hall.map.Moving(name).gameObject.SetActive(false);
            hall.screen = hall.map.Moving("screen");
            hall.screen.localScale = Vector3.one * hall.look.screenScale;
            hall.glow = hall.map.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.sharedMaterial).FirstOrDefault(m => m && m.name == "HallReady");
            hall.Ready = ArenaKit.Label(hall.screen, "Ready", hall.screen.TransformPoint(0f, 0f, -0.03f), Quaternion.identity, Loc.T("hud.dyno.ready"), 0.17f, Color.white);
            hall.Mirror();
            return hall;
        }

        /// <summary>A bay's middle on the floor; the cars face +z.</summary>
        public static float BayX(int bay, int count) => (bay - (count - 1) * 0.5f) * BayWidth;

        /// <summary>Sets up the hall for so many players.</summary>
        public void Arrange(int count)
        {
            Count = count = Mathf.Clamp(count, 1, MaxBays);
            Clear();
            made = new GameObject("Bays").transform;
            made.SetParent(transform, false);
            float side = count * BayWidth * 0.5f;
            var pieces = new List<(Transform from, Vector3 at, int chunk)>
            {
                (map.Moving("left"), new Vector3(-side, 0f, 0f), 0), (map.Moving("right"), new Vector3(side, 0f, 0f), (count - 1) / Joined),
            };
            for (int i = 0; i < count; i++)
            {
                var at = new Vector3(BayX(i, count), 0f, 0f);
                pieces.Add((map.Moving(i % 2 == 0 ? "baya" : "bayb"), at, i / Joined));
                pieces.Add((map.Moving("rig"), at, i / Joined));
                Stations.Add(MakeStation(i, at));
            }
            Join(pieces);
            Walls(side);
            Lamps(count, side);
            Shader.SetGlobalVector(RowId, new Vector4(transform.position.x + BayX(0, count), BayWidth, transform.position.z, count));
            Shader.SetGlobalFloat(FootId, transform.position.y);
            facing = -1;
            FaceBay(0);
            if (!mirror) return;
            mirror.size = look.open ? new Vector3(160f, 60f, 160f) : new Vector3(count * BayWidth + 9.2f, look.high, look.front - look.back);
            mirror.center = look.open ? Vector3.zero : new Vector3(0f, look.high * 0.5f - mirror.transform.localPosition.y, (look.front + look.back) * 0.5f - mirror.transform.localPosition.z);
            // once the lamps and the sky are up
            mirrorDue = 0.5f;
        }

        void Update()
        {
            if (mirrorDue < 0f) return;
            mirrorDue -= Time.deltaTime;
            if (mirrorDue < 0f && mirror) mirror.RenderProbe();
        }

        /// <summary>The big screen hangs before this bay (each machine its own player's), whose lamp throws the shadows.</summary>
        public void FaceBay(int bay)
        {
            bay = Mathf.Clamp(bay, 0, Count - 1);
            if (bay == facing || !screen) return;
            facing = bay;
            screen.localPosition = new Vector3(BayX(bay, Count), look.screen.y, look.screen.z);
            foreach (var (light, of) in main) light.shadows = of == bay ? LightShadows.Soft : LightShadows.None;
        }

        /// <summary>The player's seat behind the car, and the wide view from the far end that the round opens on.</summary>
        public void CameraPoses(int bay, int count, out Vector3 seat, out Vector3 seatAt, out Vector3 wide, out Vector3 wideAt, out float fov)
        {
            Vector3 o = transform.position, c = o + Vector3.right * BayX(bay, count);
            int end = bay < count / 2 ? count - 1 : 0;
            float side = end == 0 ? -1f : 1f;
            seat = c + look.seat;
            seatAt = c + look.seatAt;
            wide = o + Vector3.right * BayX(end, count) + Vector3.Scale(look.wide, new Vector3(side, 1f, 1f));
            wideAt = o + look.wideAt;
            fov = look.fov;
        }

        Station MakeStation(int i, Vector3 at)
        {
            var root = new GameObject("Station " + i).transform;
            root.SetParent(made, false);
            root.localPosition = at;
            var s = new Station { Drums = new Transform[4] };
            (s.Rear, s.RearCradle) = (Roller("Rear"), Copy("cradle", root));
            (s.Front, s.FrontCradle) = (Roller("Front"), Copy("cradle", root));
            for (int k = 0; k < 4; k++)
            {
                s.Drums[k] = Copy("drum", k < 2 ? s.Rear : s.Front);
                s.Drums[k].localPosition = new Vector3(0f, DrumUp, k % 2 == 0 ? -DrumOff : DrumOff);
            }
            s.Fan = Copy("fan", root);
            s.Fan.localPosition = look.fan;

            Vector3 board = at + look.board + transform.position;
            s.Name = ArenaKit.Label(root, "Name", board + new Vector3(0f, 0.34f, -0.02f), Quaternion.identity, "", 0.036f, Color.white);
            s.Hp = ArenaKit.Label(root, "Hp", board + new Vector3(0f, 0f, -0.02f), Quaternion.identity, "", 0.062f, Color.white);
            (s.Glow, s.PeakGlow) = (Own(new Material(glow)), Own(new Material(glow)));
            s.Bar = Plate(root, "Bar", s.Glow);
            s.Peak = Plate(root, "Peak", s.PeakGlow);
            s.Peak.localScale = new Vector3(0.035f, 0.24f, 0.016f);
            foreach (float x in new[] { -1.79f, 1.79f })
            {
                var strip = Plate(root, "Strip", s.Glow);
                strip.localPosition = new Vector3(x, 0.44f, 0f);
                strip.localScale = new Vector3(0.02f, 0.035f, 5.2f);
            }
            ShowPower(s, 0f, 0f);
            return s;

            Transform Roller(string name)
            {
                var roller = new GameObject(name + "Roller").transform;
                roller.SetParent(root, false);
                roller.localPosition = new Vector3(0f, 0.38f, name == "Rear" ? -1.25f : 1.25f);
                var hold = roller.gameObject.AddComponent<CapsuleCollider>();
                (hold.direction, hold.radius, hold.height) = (0, RollerRadius, RollerWide);
                return roller;
            }
        }

        /// <summary>The board's bar and the mark of the best so far, 0..1.</summary>
        public void ShowPower(Station s, float share, float best)
        {
            float wide = Mathf.Max(0.04f, Mathf.Clamp01(share) * BarWide);
            s.Bar.localPosition = look.board + new Vector3((wide - BarWide) * 0.5f, -0.36f, -0.01f);
            s.Bar.localScale = new Vector3(wide, 0.17f, 0.012f);
            s.Peak.localPosition = look.board + new Vector3((Mathf.Clamp01(best) - 0.5f) * BarWide, -0.36f, -0.016f);
        }

        public static void Shine(Material m, Color colour, float power)
        {
            m.SetColor(ColourId, colour);
            m.SetColor(LightId, colour.linear * power);
        }

        Transform Copy(string hub, Transform parent)
        {
            var copy = Instantiate(map.Moving(hub), parent, false);
            copy.name = hub;
            copy.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var r in copy.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            copy.gameObject.SetActive(true);
            return copy;
        }

        static Mesh cube;

        static Transform Plate(Transform parent, string name, Material material)
        {
            if (!cube) cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        // all pieces of one material in a stretch of bays as one mesh
        void Join(List<(Transform from, Vector3 at, int chunk)> pieces)
        {
            var groups = new Dictionary<(Material, int), List<CombineInstance>>();
            foreach (var (from, at, chunk) in pieces)
            {
                var place = Matrix4x4.Translate(at) * from.worldToLocalMatrix;
                foreach (var r in from.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    if (!groups.TryGetValue((r.sharedMaterial, chunk), out var list)) groups[(r.sharedMaterial, chunk)] = list = new List<CombineInstance>();
                    for (int i = 0; i < mesh.subMeshCount; i++)
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = place * r.transform.localToWorldMatrix });
                }
            }
            foreach (var pair in groups)
            {
                var (material, chunk) = pair.Key;
                string name = material ? material.name : "bare";
                var mesh = Own(new Mesh { name = name, indexFormat = IndexFormat.UInt32 });
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                mesh.UploadMeshData(Application.isPlaying);
                var go = new GameObject($"{name} {chunk}");
                go.transform.SetParent(made, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                // light comes out of these, or through them
                if (name.StartsWith("HallTube") || name.StartsWith("HallPane") || name.StartsWith("HallNeon") || name.StartsWith("HallBeam"))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // nobody is pushed out of the hall
        void Walls(float side)
        {
            float x = side + 4.4f, z = (look.front + look.back) * 0.5f, deep = look.front - look.back;
            Wall(new Vector3(-x - 0.5f, 3f, z), new Vector3(1f, 6f, deep + 2f));
            Wall(new Vector3(x + 0.5f, 3f, z), new Vector3(1f, 6f, deep + 2f));
            Wall(new Vector3(0f, 3f, look.back - 0.5f), new Vector3(x * 2f + 2f, 6f, 1f));
            Wall(new Vector3(0f, 3f, look.front + 0.5f), new Vector3(x * 2f + 2f, 6f, 1f));

            void Wall(Vector3 at, Vector3 size)
            {
                var box = new GameObject("Wall").AddComponent<BoxCollider>();
                box.transform.SetParent(made, false);
                box.transform.localPosition = at;
                box.size = size;
            }
        }

        void Lamps(int count, float side)
        {
            foreach (var lamp in look.lamps)
                switch (lamp.on)
                {
                    case On.Left: Put(lamp, new Vector3(-side, 0f, 0f)); break;
                    case On.Right: Put(lamp, new Vector3(side, 0f, 0f)); break;
                    case On.Hall: Put(lamp, Vector3.zero); break;
                    default:
                        for (int i = 0; i < count; i++)
                        {
                            if (lamp.on == On.Even && i % 2 != 0 || lamp.on == On.Odd && i % 2 == 0) continue;
                            var light = Put(lamp, new Vector3(BayX(i, count), 0f, 0f));
                            if (lamp.Equals(look.lamps[0])) main.Add((light, i));
                        }
                        break;
                }

            Light Put(Lamp lamp, Vector3 at)
            {
                var light = new GameObject("Lamp").AddComponent<Light>();
                light.transform.SetParent(made, false);
                light.transform.localPosition = at + lamp.at;
                light.transform.localRotation = Quaternion.Euler(lamp.aim);
                light.type = lamp.angle > 0f ? LightType.Spot : LightType.Point;
                if (lamp.angle > 0f) (light.spotAngle, light.innerSpotAngle) = (lamp.angle, lamp.angle * 0.45f);
                (light.color, light.intensity, light.range, light.shadows, light.shadowStrength) = (lamp.colour, lamp.power, lamp.range, LightShadows.None, 0.85f);
                return light;
            }
        }

        void Mirror()
        {
            mirror = new GameObject("HallReflections").AddComponent<ReflectionProbe>();
            mirror.transform.SetParent(transform, false);
            mirror.transform.localPosition = new Vector3(0f, look.open ? 3f : 2.6f, -3.4f);
            mirror.mode = ReflectionProbeMode.Realtime;
            mirror.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            mirror.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            (mirror.resolution, mirror.hdr, mirror.boxProjection) = (256, true, !look.open);
            (mirror.nearClipPlane, mirror.farClipPlane, mirror.shadowDistance, mirror.blendDistance) = (0.3f, 900f, 40f, 0f);
            (mirror.clearFlags, mirror.importance, mirror.intensity) = (ReflectionProbeClearFlags.Skybox, 2, look.mirror);
        }

#if UNITY_EDITOR
        /// <summary>The reflection as a round would have it, for stills taken without playing.</summary>
        public void PreviewMirror(float strength)
        {
            var eye = new GameObject("eye").AddComponent<Camera>();
            eye.transform.position = mirror.transform.position;
            (eye.nearClipPlane, eye.farClipPlane, eye.allowHDR, eye.clearFlags) = (0.3f, 900f, true, CameraClearFlags.Skybox);
            var picture = Own(new RenderTexture(256, 256, 24, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false });
            eye.RenderToCubemap(picture);
            picture.GenerateMips();
            DestroyImmediate(eye.gameObject);
            mirror.mode = ReflectionProbeMode.Custom;
            mirror.customBakedTexture = picture;
            mirror.intensity = look.mirror * strength;
        }
#endif

        void Clear()
        {
            Stations.Clear();
            main.Clear();
            if (made) Away(made.gameObject);
            made = null;
            foreach (var thing in owned) if (thing) Away(thing);
            owned.Clear();
        }

        static void Away(Object thing)
        {
            if (Application.isPlaying) Destroy(thing);
            else DestroyImmediate(thing);
        }

        void OnDestroy() => Clear();

        public static IEnumerable<string> MapIds => Looks.Select(l => l.map);
    }
}
