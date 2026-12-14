using System;
using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CarParty.UI
{
    public enum GarageSpot { Solo, Online, FreeDrive, Garage, Stats, Settings, Quit }

    public enum GarageDisplay { Online, Settings, Stats, Tray1, Tray2, Tray3, Tray4 }

    /// <summary>The garage the title menu lives in: MenuGarage.fbx (or a graybox with the same node names), standing at the
    /// edge of the free-roam ground (Map_Ground) and of the room lobby (Map_Lobby) as a building of its own, walls solid to
    /// cars. While the menu is up it lights itself (the sun and sky dimmed inside, a local reflection probe, warm lamps),
    /// parks the player's car on its lift and runs its props: the roller and exit doors, the tool chest's drawers, the TV,
    /// the trophy shelf, the screens the menu pages are drawn on. GameUI drives it (GameUI.MenuGarage.cs).</summary>
    public sealed partial class MenuGarage : MonoBehaviour
    {
        /// <summary>Nowhere to stand (no ground scene loaded): high above and away from everything.</summary>
        public static readonly Vector3 Origin = new(-2400f, 320f, -2400f);

        // where it stands, in the scene's world: the free-roam ground's south side (door north, onto the open asphalt and
        // the spawn), and the room lobby's north field behind the service tents (door south, onto the paddock)
        static readonly (string scene, Vector3 position, float yaw)[] Sites =
        {
            ("Map_Ground", new Vector3(18f, 0f, -62f), 0f),
            ("Map_Lobby", new Vector3(0f, 0f, -554f), 180f),
        };

        public sealed class Hotspot
        {
            public GarageSpot spot;
            public Transform node, label;
            public Bounds localBounds;
            public Material rim;
            public readonly List<Renderer> rims = new();
            public float glow, target;
        }

        public sealed class Display
        {
            public Renderer renderer;
            public Material material;
            // in the renderer's space
            public Vector3 corner, right, up, normal;
            public Transform hint;
            public float lean = 0.2f;
            public Func<Vector3> settle; // trays: what is left of the drawer's slide
            public float power, powerTarget, powerStart = -10f;
            public bool tv;

            public Vector3 Corner => renderer.transform.TransformPoint(corner);
            public Vector3 Right => renderer.transform.TransformVector(right);
            public Vector3 Up => renderer.transform.TransformVector(up);
            public Vector3 Normal => renderer.transform.TransformDirection(normal).normalized;
            public Vector3 Centre => Corner + (Right + Up) * 0.5f;
            public float Aspect => Right.magnitude / Mathf.Max(0.001f, Up.magnitude);
        }

        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int OnId = Shader.PropertyToID("_On");
        static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        readonly Dictionary<string, Transform> nodes = new();
        readonly Dictionary<GarageSpot, Hotspot> hotspots = new();
        readonly Dictionary<Collider, GarageSpot> spotOf = new();
        readonly Dictionary<GarageDisplay, Display> displays = new();
        readonly List<Light> lights = new();
        readonly List<Collider> walls = new();
        Transform set;
        Light keyLight, rimLight, wallLight;
        float keyIntensity, rimIntensity, wallIntensity;
        ReflectionProbe probe;
        Material signMaterial;
        Renderer signRenderer;
        int signSlot = -1;
        Transform door;
        int doorAxis = 1;
        Vector3 doorScale;
        float doorOpen, doorTarget;
        Vector3 doorLocalCentre;
        Bounds roomLocal;

        CarController parked;
        Pose returnPose;
        float probeAt = -1f, probeAgainAt = -1f;

        public bool FromArt { get; private set; }
        public Transform CarLift { get; private set; }
        public IReadOnlyDictionary<GarageSpot, Hotspot> Hotspots => hotspots;
        public Vector3 CarFocus => CarLift.position + Vector3.up * 0.75f;
        public Vector3 DoorCentre => transform.TransformPoint(doorLocalCentre);
        /// <summary>Out through the roller door, flat.</summary>
        public Vector3 Outward => Flat(DoorCentre - CarLift.position, CarLift.forward);
        public bool HasLogo => signMaterial && signMaterial.GetTexture(MainTexId);
        public float DoorOpen => doorOpen;
        /// <summary>Standing on a map (else far away at <see cref="Origin"/>).</summary>
        public bool Sited => siteScene != null;
        /// <summary>On the free-roam ground, where the car can drive out of it.</summary>
        public bool OnFreeRoam => siteScene == "Map_Ground";
        public Bounds RoomBounds => new(transform.TransformPoint(roomLocal.center), Abs(transform.rotation * roomLocal.size));

        /// <summary>The point held inside the room's walls, floor and roof, this far in from them (the camera never leaves
        /// the garage on a move between stations).</summary>
        public Vector3 KeepInside(Vector3 world, float margin)
        {
            var p = transform.InverseTransformPoint(world);
            var min = roomLocal.min + Vector3.one * margin;
            var max = roomLocal.max - Vector3.one * margin;
            p = new Vector3(Mathf.Clamp(p.x, min.x, Mathf.Max(min.x, max.x)), Mathf.Clamp(p.y, min.y, Mathf.Max(min.y, max.y)),
                Mathf.Clamp(p.z, min.z, Mathf.Max(min.z, max.z)));
            return transform.TransformPoint(p);
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v = Vector3.ProjectOnPlane(v, Vector3.up);
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.ProjectOnPlane(fallback, Vector3.up).normalized;
        }

        public static MenuGarage Create()
        {
            var go = new GameObject("MenuGarage");
            go.transform.position = Origin;
            var garage = go.AddComponent<MenuGarage>();
            garage.Build();
            garage.RefreshSite();
            return garage;
        }

        void Build()
        {
            var art = MenuGarageArt.Load();
            var model = art ? art.model : null;
            var logo = art ? art.logo : null;
            var kit = art ? art.trophies : null;
#if UNITY_EDITOR
            if (!model) model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/MenuGarage/MenuGarage.fbx");
            if (!logo) logo = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/UI/Textures/logo.png");
            if (!kit) kit = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/MenuGarage/Trophies.fbx");
#endif
            if (model)
            {
                set = Instantiate(model, transform).transform;
                set.localPosition = Vector3.zero;
                set.localRotation = Quaternion.identity;
                Index(set);
                if (Node("Car_Lift") && Node("Cam_Title") && Node("CamTarget_Title")) FromArt = true;
                else
                {
                    Debug.LogWarning("[CarParty] MenuGarage.fbx lacks Car_Lift or the title camera; using the graybox");
                    DestroyImmediate(set.gameObject);
                    set = null;
                    nodes.Clear();
                }
            }
            if (!set)
            {
                set = MenuGarageGraybox.Build(transform);
                Index(set);
            }
            set.name = "Set";

            // imported cameras and lights stay out: the game camera visits, the rig below lights it
            foreach (var c in set.GetComponentsInChildren<Camera>(true)) Destroy(c);
            foreach (var l in set.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var a in set.GetComponentsInChildren<AudioListener>(true)) Destroy(a);

            CarLift = Node("Car_Lift");
            if (!CarLift)
            {
                CarLift = new GameObject("Car_Lift").transform;
                CarLift.SetParent(set, false);
            }
            var shell = Node("Set_Shell");
            roomLocal = LocalBounds(shell ? shell : set);
            if (FromArt) roomLocal = new Bounds(new Vector3(0f, 2.25f, 0.5f), new Vector3(14f, 4.5f, 11f));

            BuildStandIns();
            BuildHotspots();
            BuildDisplays();
            BuildSign(logo);
            BuildDoor();
            BuildExitDoor();
            BuildDrawers();
            BuildTv();
            BuildLights(set);
            BuildLiftFloor();
            BuildWalls(shell);
            BuildTrophies(kit);
        }

        void Index(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string name = t.name;
                // Blender's duplicates (".001") and importer suffixes still count
                int dot = name.IndexOf('.');
                if (dot > 0) name = name.Substring(0, dot);
                nodes.TryAdd(name.Trim(), t);
            }
        }

        public Transform Node(string name) => nodes.TryGetValue(name, out var t) ? t : null;

        void AddNode(string name, Transform t) => nodes[name] = t;

        static Bounds BoundsOf(Transform node)
        {
            var renderers = node.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(node.position, Vector3.one * 0.5f);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        // in the garage's own space (it may stand turned on a map)
        Bounds LocalBounds(Transform node)
        {
            var world = BoundsOf(node);
            var b = new Bounds(transform.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = world.center + Vector3.Scale(world.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                b.Encapsulate(transform.InverseTransformPoint(corner));
            }
            return b;
        }

        public Bounds HotspotBounds(Hotspot hot) => new(transform.TransformPoint(hot.localBounds.center), Abs(transform.rotation * hot.localBounds.size));

        void BuildHotspots()
        {
            var rimShader = Resources.Load<Shader>("Shaders/GarageHotspot");
            foreach (GarageSpot spot in Enum.GetValues(typeof(GarageSpot)))
            {
                var node = Node("Hot_" + spot);
                if (!node && spot != GarageSpot.Garage) continue;
                var hot = new Hotspot { spot = spot, node = node, label = Node("Label_" + spot) };
                hot.localBounds = node ? LocalBounds(node) : new Bounds(transform.InverseTransformPoint(CarFocus), new Vector3(3f, 1.5f, 5f));
                if (!hot.label)
                {
                    hot.label = new GameObject("Label_" + spot).transform;
                    hot.label.SetParent(transform, false);
                    hot.label.localPosition = new Vector3(hot.localBounds.center.x, hot.localBounds.max.y + 0.35f, hot.localBounds.center.z);
                }
                hotspots[spot] = hot;
                if (!node) continue;
                if (spot == GarageSpot.Garage)
                {
                    // the lift area is only something to click: the floor box below and the car stand in for it
                    foreach (var r in node.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    continue;
                }
                if (rimShader) hot.rim = new Material(rimShader) { name = "GarageHotspot_" + spot };
                // the roller door is its own object beside the frame (Hot_FreeDrive): it lights up and clicks with it
                var filters = new List<MeshFilter>(node.GetComponentsInChildren<MeshFilter>());
                // and the chest's drawers are top-level nodes in front of Hot_Settings
                if (spot == GarageSpot.Settings)
                    for (int n = 1; n <= 4; n++)
                    {
                        var drawer = Node("Drawer_" + n);
                        if (!drawer || drawer.IsChildOf(node)) continue;
                        foreach (var f in drawer.GetComponentsInChildren<MeshFilter>())
                            if (!f.name.StartsWith("DrawerTray", StringComparison.Ordinal)) filters.Add(f);
                        hot.localBounds.Encapsulate(LocalBounds(drawer));
                    }
                var roller = spot == GarageSpot.FreeDrive ? Node("Door_Roller") : null;
                if (roller && !roller.IsChildOf(node))
                {
                    filters.AddRange(roller.GetComponentsInChildren<MeshFilter>());
                    hot.localBounds.Encapsulate(LocalBounds(roller));
                }
                // the exit door too
                var exit = spot == GarageSpot.Quit ? Node("Door_Exit") : null;
                if (exit && !exit.IsChildOf(node)) filters.AddRange(exit.GetComponentsInChildren<MeshFilter>());
                foreach (var filter in filters)
                {
                    var mesh = filter.sharedMesh;
                    if (!mesh || !filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;
                    var collider = ColliderFor(filter);
                    if (collider) spotOf[collider] = spot;
                    if (!hot.rim) continue;
                    var rim = new GameObject("Rim");
                    rim.transform.SetParent(filter.transform, false);
                    rim.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var rimRenderer = rim.AddComponent<MeshRenderer>();
                    var slots = new Material[Mathf.Max(1, mesh.subMeshCount)];
                    for (int i = 0; i < slots.Length; i++) slots[i] = hot.rim;
                    rimRenderer.sharedMaterials = slots;
                    rimRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    rimRenderer.receiveShadows = false;
                    rimRenderer.lightProbeUsage = LightProbeUsage.Off;
                    rimRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    rimRenderer.enabled = false;
                    hot.rims.Add(rimRenderer);
                }
            }
        }

        static Collider ColliderFor(MeshFilter filter)
        {
            if (filter.TryGetComponent(out Collider existing)) return existing;
            var mesh = filter.sharedMesh;
            if (!mesh) return null;
            if (mesh.isReadable) return filter.gameObject.AddComponent<MeshCollider>();
            var box = filter.gameObject.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
            return box;
        }

        void BuildDisplays()
        {
            var shader = Resources.Load<Shader>("Shaders/GarageScreen");
            foreach (GarageDisplay which in Enum.GetValues(typeof(GarageDisplay)))
            {
                int tray = TrayIndex(which);
                var node = tray >= 0 ? Node("DrawerTray_" + (tray + 1)) : Node("Screen_" + which);
                var renderer = node ? node.GetComponentInChildren<Renderer>() : null;
                if (!renderer || !shader) continue;
                var display = new Display { renderer = renderer, hint = tray >= 0 ? Node("Cam_Drawer_" + (tray + 1)) : Node("Cam_" + which), tv = which == GarageDisplay.Online };
                display.material = new Material(shader) { name = "GarageScreen_" + which };
                // the screen's own slot (M_Screen* / M_DrawerTray*), else all of them
                var slots = renderer.sharedMaterials;
                bool any = false;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] && (slots[i].name.IndexOf("Screen", StringComparison.OrdinalIgnoreCase) >= 0
                                     || slots[i].name.IndexOf("Tray", StringComparison.OrdinalIgnoreCase) >= 0)) { slots[i] = display.material; any = true; }
                if (!any) for (int i = 0; i < slots.Length; i++) slots[i] = display.material;
                renderer.sharedMaterials = slots;
                if (tray >= 0)
                {
                    // a foam-lined tray: the page sits on dark foam, not a glowing glass
                    display.material.SetColor("_Standby", new Color(0.05f, 0.05f, 0.055f, 1f));
                    display.material.SetFloat("_Glass", 0.02f);
                    display.material.SetFloat("_Vignette", 0.45f);
                    display.lean = 0.35f;
                }
                Frame(display, renderer);
                displays[which] = display;
            }
        }

        public static int TrayIndex(GarageDisplay which) => which >= GarageDisplay.Tray1 ? which - GarageDisplay.Tray1 : -1;

        public static GarageDisplay Tray(int index) => GarageDisplay.Tray1 + Mathf.Clamp(index, 0, 3);

        // the UV square's corners in the renderer's space, read off the mesh: (0,0), +u and +v edges
        static void Frame(Display display, Renderer renderer)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = filter ? filter.sharedMesh : null;
            var t = renderer.transform;
            if (mesh && mesh.isReadable && mesh.uv.Length == mesh.vertexCount && mesh.vertexCount >= 3)
            {
                var v = mesh.vertices;
                var uv = mesh.uv;
                int c00 = 0, c10 = 0, c01 = 0;
                for (int i = 1; i < v.Length; i++)
                {
                    if (uv[i].x + uv[i].y < uv[c00].x + uv[c00].y) c00 = i;
                    if (uv[i].x - uv[i].y > uv[c10].x - uv[c10].y) c10 = i;
                    if (uv[i].y - uv[i].x > uv[c01].y - uv[c01].x) c01 = i;
                }
                // stretch to the full 0..1 square if the corners sit inside it
                Vector2 u00 = uv[c00];
                float du = Mathf.Max(0.001f, uv[c10].x - u00.x), dv = Mathf.Max(0.001f, uv[c01].y - u00.y);
                Vector3 right = (v[c10] - v[c00]) / du, up = (v[c01] - v[c00]) / dv;
                display.right = right;
                display.up = up;
                display.corner = v[c00] - right * u00.x - up * u00.y;
                Vector3 normal = Vector3.zero;
                var normals = mesh.normals;
                if (normals.Length == v.Length) foreach (var n in normals) normal += n;
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Cross(up, right);
                display.normal = normal.normalized;
                return;
            }
            // unreadable mesh: its bounds, facing its camera
            var b = renderer.bounds;
            var face = display.hint ? (display.hint.position - b.center) : -t.forward;
            face = Vector3.ProjectOnPlane(face, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, face).normalized * -1f;
            float width = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
            display.right = t.InverseTransformVector(side * width);
            display.up = t.InverseTransformVector(Vector3.up * b.size.y);
            display.normal = t.InverseTransformDirection(face);
            display.corner = t.InverseTransformPoint(b.center - (side * width + Vector3.up * b.size.y) * 0.5f);
        }

        void BuildSign(Texture2D logo)
        {
            var node = Node("Logo_Sign");
            if (!node) return;
            var shader = Resources.Load<Shader>("Shaders/GarageSign");
            if (!shader) return;
            foreach (var r in node.GetComponentsInChildren<Renderer>())
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] && slots[i].name.IndexOf("Logo", StringComparison.OrdinalIgnoreCase) >= 0) { signRenderer = r; signSlot = i; break; }
                if (signRenderer) break;
            }
            if (!signRenderer)
            {
                signRenderer = node.GetComponent<Renderer>();
                signSlot = 0;
            }
            if (!signRenderer) return;
            signMaterial = new Material(shader) { name = "GarageSign" };
            var materials = signRenderer.sharedMaterials;
            materials[signSlot] = signMaterial;
            signRenderer.sharedMaterials = materials;
            signRenderer.shadowCastingMode = ShadowCastingMode.Off;
            if (logo) signMaterial.SetTexture(MainTexId, logo);
        }

        public void SetLogo(Texture logo)
        {
            if (signMaterial && logo) signMaterial.SetTexture(MainTexId, logo);
        }

        void BuildDoor()
        {
            door = Node("Door_Roller");
            Bounds bounds = door ? LocalBounds(door)
                : hotspots.TryGetValue(GarageSpot.FreeDrive, out var hot) ? hot.localBounds
                : new Bounds(transform.InverseTransformPoint(CarLift.position + CarLift.forward * 4.5f + Vector3.up * 1.8f), new Vector3(4f, 3.6f, 0.1f));
            doorLocalCentre = bounds.center;
            if (door)
            {
                doorScale = door.localScale;
                // roll up along whichever local axis points up in the world
                float best = -1f;
                for (int i = 0; i < 3; i++)
                {
                    var axis = Vector3.zero;
                    axis[i] = 1f;
                    float d = Mathf.Abs(Vector3.Dot(door.TransformDirection(axis).normalized, Vector3.up));
                    if (d > best) { best = d; doorAxis = i; }
                }
            }
        }

        void BuildLights(Transform root)
        {
            var lamps = new List<Transform>();
            foreach (var pair in nodes)
                if (pair.Key.StartsWith("Lamp_", StringComparison.Ordinal) && pair.Value.gameObject.activeInHierarchy && !InOutside(pair.Value))
                    lamps.Add(pair.Value);
            if (lamps.Count == 0)
                foreach (var at in new[] { new Vector3(-4f, 4.2f, -2.5f), new Vector3(4f, 4.2f, -2.5f), new Vector3(-4f, 4.2f, 2f), new Vector3(4f, 4.2f, 2f) })
                {
                    var t = new GameObject("Lamp").transform;
                    t.SetParent(root, false);
                    t.localPosition = at;
                    lamps.Add(t);
                }
            var room = RoomBounds;
            int ceiling = 0;
            foreach (var lamp in lamps)
                if (lamp.position.y > room.min.y + 3f) ceiling++;
            float share = Mathf.Clamp(6f / Mathf.Max(1, ceiling), 0.45f, 1.2f);
            foreach (var lamp in lamps)
            {
                // low ones are practicals (a desk lamp, the exit sign) and the ones outside light the street: small warm points
                bool inside = room.Contains(lamp.position);
                if (!inside || lamp.position.y <= room.min.y + 3f)
                {
                    var bulb = new GameObject("LampLight").AddComponent<Light>();
                    bulb.transform.SetParent(lamp, false);
                    bulb.type = LightType.Point;
                    bulb.range = inside ? 2.5f : 9f;
                    bulb.intensity = inside ? 0.8f : 4f;
                    bulb.color = inside ? new Color(1f, 0.8f, 0.55f) : new Color(1f, 0.78f, 0.5f);
                    bulb.shadows = LightShadows.None;
                    lights.Add(bulb);
                    continue;
                }
                var light = new GameObject("LampLight").AddComponent<Light>();
                light.transform.SetParent(lamp, false);
                light.transform.rotation = Quaternion.LookRotation(Vector3.down, transform.forward);
                light.type = LightType.Spot;
                light.spotAngle = 150f;
                light.innerSpotAngle = 70f;
                light.range = 11f;
                light.intensity = 9f * share;
                light.color = new Color(1f, 0.86f, 0.7f);
                light.shadows = LightShadows.None;
                lights.Add(light);
            }

            Vector3 focus = CarFocus;
            keyLight = Spot("KeyLight", focus + Vector3.up * 3.6f + CarLift.forward * 1.4f, focus, 80f, 28f, new Color(1f, 0.95f, 0.88f), LightShadows.Soft);
            keyIntensity = keyLight.intensity;
            rimLight = Spot("RimLight", focus + Vector3.up * 2.6f - CarLift.forward * 3.4f + CarLift.right * 1.5f, focus, 60f, 12f, new Color(0.72f, 0.84f, 1f), LightShadows.None);
            rimIntensity = rimLight.intensity;
            // the trophy wall gets a neutral wash: under the warm lamps the marble and metals read tan
            if (nodes.TryGetValue("Cam_StatsWall", out var wallCam) && nodes.TryGetValue("CamTarget_StatsWall", out var wallAim))
            {
                wallLight = Spot("TrophyLight", wallCam.position + Vector3.up * 1.2f, wallAim.position, 70f, 6f, new Color(0.96f, 0.97f, 1f), LightShadows.None);
                wallIntensity = wallLight.intensity;
            }

            probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(transform, false);
            probe.transform.position = room.center;
            probe.size = room.size + Vector3.one * 0.2f;
            probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 256;
            probe.hdr = true;
            probe.importance = 100;
            probe.blendDistance = 0.5f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.nearClipPlane = 0.1f;
            probe.farClipPlane = 80f;
        }

        Light Spot(string name, Vector3 at, Vector3 aim, float angle, float intensity, Color colour, LightShadows shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(transform, true);
            light.transform.position = at;
            light.transform.rotation = Quaternion.LookRotation(aim - at);
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.45f;
            light.range = 12f;
            light.intensity = intensity;
            light.color = colour;
            light.shadows = shadows;
            light.shadowStrength = 0.8f;
            lights.Add(light);
            return light;
        }

        void BuildLiftFloor()
        {
            var floor = new GameObject("LiftFloor").AddComponent<BoxCollider>();
            floor.transform.SetParent(transform, true);
            floor.transform.SetPositionAndRotation(CarLift.position - Vector3.up * 0.1f, Quaternion.LookRotation(Flat(CarLift.forward, Vector3.forward)));
            floor.size = new Vector3(4f, 0.2f, 6.5f);
            spotOf[floor] = GarageSpot.Garage;
        }

        // walls, floor and roof solid to cars (the doors close the gaps: the roller door's mesh, Door_Exit's leaf)
        void BuildWalls(Transform shell)
        {
            var parts = new List<Transform>();
            if (shell) parts.Add(shell);
            foreach (var pair in nodes)
                if ((pair.Key.StartsWith("Building", StringComparison.Ordinal) || pair.Key.StartsWith("Set_Building", StringComparison.Ordinal)
                     || pair.Key == "Exterior_Shell") && !InOutside(pair.Value))
                    parts.Add(pair.Value);
            foreach (var part in parts)
                foreach (var filter in part.GetComponentsInChildren<MeshFilter>(true))
                {
                    var c = ColliderFor(filter);
                    if (c) walls.Add(c);
                }
            if (!shell) Debug.LogWarning("[CarParty] Menu garage has no Set_Shell: its walls are not solid");
        }

        bool InOutside(Transform t)
        {
            var outside = Node("Outside_Set");
            return outside && t.IsChildOf(outside);
        }

        // ---- standing on a map ----

        string siteScene;
        float yawNow;

        /// <summary>Moves it onto the loaded map it belongs to (the free-roam ground first), or away when none is.</summary>
        public void RefreshSite()
        {
            string scene = null;
            Vector3 at = Origin;
            float yaw = 0f;
            foreach (var site in Sites)
            {
                var s = SceneManager.GetSceneByName(site.scene);
                if (!s.IsValid() || !s.isLoaded) continue;
                scene = site.scene;
                at = site.position;
                yaw = site.yaw;
                break;
            }
            bool wanted = scene != null || entered;
            if (gameObject.activeSelf != wanted) gameObject.SetActive(wanted);
            if (scene == siteScene && (scene != null || transform.position == Origin)) return;
            siteScene = scene;
            if (scene != null) at.y = GroundUnder(at) + 0.03f;
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            yawNow = yaw;
            Physics.SyncTransforms();
            // the art's fake street (and the graybox's daylight card) only belong to the far-away set
            var outside = Node("Outside_Set") ? Node("Outside_Set") : Node("Set_Exterior");
            if (outside) outside.gameObject.SetActive(scene == null);
            var daylight = Node("Daylight");
            if (daylight) daylight.gameObject.SetActive(scene == null);
            if (scene != null) CheckFootprint();
            if (parked) ParkOnLift(parked);
            probeAt = Time.unscaledTime;
            probeAgainAt = Time.unscaledTime + 0.6f;
        }

        float GroundUnder(Vector3 at)
        {
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * 40f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody && !hit.collider.attachedRigidbody.isKinematic) continue;
                best = Mathf.Max(best, hit.point.y);
            }
            return float.IsNegativeInfinity(best) ? at.y : best;
        }

        // anything of the map inside the walls (above the ground) is logged: a site to move
        void CheckFootprint()
        {
            var room = RoomBounds;
            var centre = room.center + Vector3.up * 0.25f;
            var half = new Vector3(roomLocal.extents.x, roomLocal.extents.y - 0.3f, roomLocal.extents.z);
            var clash = new List<string>();
            foreach (var c in Physics.OverlapBox(centre, half, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform) || c.attachedRigidbody && !c.attachedRigidbody.isKinematic) continue;
                // the ground itself reaches up to the floor
                if (c.bounds.max.y <= room.min.y + 0.1f) continue;
                clash.Add(c.name);
            }
            FootprintClashes = clash;
            if (clash.Count > 0) Debug.LogWarning($"[CarParty] Menu garage on {siteScene} overlaps: {string.Join(", ", clash)}");
        }

        /// <summary>Map colliders found inside its walls when it was placed (empty is right).</summary>
        public List<string> FootprintClashes { get; private set; } = new();

        // ---- the menu's light inside ----

        static readonly Color GarageSky = new(0.36f, 0.31f, 0.26f), GarageEquator = new(0.27f, 0.22f, 0.18f), GarageGround = new(0.11f, 0.09f, 0.075f);

        bool entered;
        float interior, interiorTarget;
        Light sun;
        float sunIntensity, sunWritten = -1f;
        Color lobbySky, lobbyEquator, lobbyGround, writtenSky = Color.clear;
        AmbientMode lobbyMode;
        float lobbyAmbientIntensity, lobbyReflection;
        float savedNear;

        /// <summary>The menu comes up: the car's camera here, the room lit for it (eased in, or at once from black).</summary>
        public void Enter(Camera cam, bool snap)
        {
            gameObject.SetActive(true);
            if (!entered)
            {
                entered = true;
                SaveLobby();
                if (cam)
                {
                    savedNear = cam.nearClipPlane;
                    cam.nearClipPlane = 0.05f;
                }
            }
            interiorTarget = 1f;
            if (snap) interior = 1f;
            ApplyInterior();
            probeAt = Time.unscaledTime;
            probeAgainAt = Time.unscaledTime + 0.8f;
        }

        /// <summary>How much the room's own light holds (0 the lobby's daylight, 1 the menu's warm garage), eased.</summary>
        public void SetInterior(float amount) => interiorTarget = Mathf.Clamp01(amount);

        void SaveLobby()
        {
            sun = null;
            foreach (var light in FindObjectsByType<Light>())
                if (light.type == LightType.Directional && light.enabled && !light.transform.IsChildOf(transform)) { sun = light; break; }
            sunIntensity = sun ? sun.intensity : 0f;
            lobbyMode = RenderSettings.ambientMode;
            if (lobbyMode == AmbientMode.Trilight || lobbyMode == AmbientMode.Flat)
            {
                lobbySky = RenderSettings.ambientSkyColor;
                lobbyEquator = lobbyMode == AmbientMode.Flat ? lobbySky : RenderSettings.ambientEquatorColor;
                lobbyGround = lobbyMode == AmbientMode.Flat ? lobbySky : RenderSettings.ambientGroundColor;
            }
            else
            {
                // a sky-lit map: its light probe read at the top, the side and the bottom
                var sh = RenderSettings.ambientProbe;
                var dirs = new[] { Vector3.up, Vector3.forward, Vector3.down };
                var outs = new Color[3];
                sh.Evaluate(dirs, outs);
                lobbySky = outs[0];
                lobbyEquator = outs[1];
                lobbyGround = outs[2];
            }
            lobbyAmbientIntensity = RenderSettings.ambientIntensity;
            lobbyReflection = RenderSettings.reflectionIntensity;
            writtenSky = Color.clear;
            sunWritten = -1f;
        }

        void ApplyInterior()
        {
            // a map relit under the menu (PartyAtmosphere on a scene load) becomes the daylight it blends to
            if (writtenSky != Color.clear && RenderSettings.ambientSkyColor != writtenSky) SaveLobby();
            else if (sun && sunWritten >= 0f && !Mathf.Approximately(sun.intensity, sunWritten)) sunIntensity = sun.intensity;
            float k = interior * interior * (3f - 2f * interior);
            if (k <= 0.0001f)
            {
                RestoreLobby();
                return;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = writtenSky = Color.Lerp(lobbySky, GarageSky, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(lobbyEquator, GarageEquator, k);
            RenderSettings.ambientGroundColor = Color.Lerp(lobbyGround, GarageGround, k);
            RenderSettings.ambientIntensity = Mathf.Lerp(lobbyAmbientIntensity, 1f, k);
            RenderSettings.reflectionIntensity = Mathf.Lerp(lobbyReflection, 1f, k);
            // the roof keeps the sun off what the menu looks at; outside it comes back as the door goes up
            if (sun) sun.intensity = sunWritten = sunIntensity * (1f - 0.88f * k);
            if (keyLight) keyLight.enabled = rimLight.enabled = true;
            if (wallLight) wallLight.enabled = true;
        }

        void RestoreLobby()
        {
            if (writtenSky == Color.clear && sunWritten < 0f) return;
            RenderSettings.ambientMode = lobbyMode;
            if (lobbyMode is AmbientMode.Trilight or AmbientMode.Flat)
            {
                RenderSettings.ambientSkyColor = lobbySky;
                RenderSettings.ambientEquatorColor = lobbyEquator;
                RenderSettings.ambientGroundColor = lobbyGround;
            }
            RenderSettings.ambientIntensity = lobbyAmbientIntensity;
            RenderSettings.reflectionIntensity = lobbyReflection;
            if (sun) sun.intensity = sunIntensity;
            writtenSky = Color.clear;
            sunWritten = -1f;
        }

        /// <summary>The menu is gone: the lobby's light back (at once), the camera as it was, the doors shut.</summary>
        public void Exit(Camera cam, bool keepCar = false)
        {
            if (!keepCar) Unpark();
            else parked = null;
            if (entered)
            {
                entered = false;
                interior = interiorTarget = 0f;
                RestoreLobby();
                if (cam) cam.nearClipPlane = savedNear;
            }
            ShowOn(null, null);
            SetDrawer(-1);
            SetExitDoor(0f);
            SetTrophySpot(-1, 0f);
            foreach (var hot in hotspots.Values) hot.glow = hot.target = 0f;
            if (keyLight) keyLight.enabled = rimLight.enabled = false;
            if (wallLight) wallLight.enabled = false;
        }

        /// <summary>Lets the menu's light go with the car leaving (the door up): eases back to the lobby's, then lets go.</summary>
        public void Release(Camera cam)
        {
            parked = null;
            interiorTarget = 0f;
            releasing = true;
            releaseCam = cam;
        }

        bool releasing;
        Camera releaseCam;
        Transform leaving;

        /// <summary>Rolls the roller door down once the car is well clear of it.</summary>
        public void CloseDoorWhenClear(CarController car) => leaving = car ? car.transform : null;

        void WatchLeaving()
        {
            if (!leaving || doorTarget < 0.5f)
            {
                leaving = null;
                return;
            }
            var room = RoomBounds;
            room.Expand(1f);
            if (room.Contains(leaving.position) || (leaving.position - DoorCentre).sqrMagnitude < 64f) return;
            leaving = null;
            SetDoor(false);
        }

        void OnDestroy()
        {
            // scene going away with the menu up: leave the lights as the lobby had them
            RestoreLobby();
        }

        // ---- the car on the lift ----

        public void Park(CarController car)
        {
            if (!car || parked == car) return;
            parked = car;
            returnPose = new Pose(car.transform.position, car.transform.rotation);
            ParkOnLift(car);
        }

        void ParkOnLift(CarController car)
        {
            car.Teleport(CarLift.position + Vector3.up * 0.3f, Quaternion.LookRotation(Flat(CarLift.forward, Vector3.forward)), freshStart: true);
            probeAgainAt = Time.unscaledTime + 0.8f;
        }

        /// <summary>Back where it was before the menu (unless something else has moved it off the lift since).</summary>
        public void Unpark()
        {
            var car = parked;
            parked = null;
            if (!car || !car.isActiveAndEnabled) return;
            // standing on the free-roam ground, the car simply stays in the garage; far away it goes back to the map
            if (Sited) return;
            if ((car.transform.position - CarLift.position).sqrMagnitude < 64f)
                car.Teleport(returnPose.position, returnPose.rotation, freshStart: true);
        }

        public bool IsParked(CarController car) => car && parked == car;

        public CarController ParkedCar => parked;

        public void SetFocus(GarageSpot? spot)
        {
            foreach (var hot in hotspots.Values) hot.target = spot == hot.spot ? 1f : 0f;
        }

        // ---- roller door ----

        public void SetDoor(bool open, bool snap = false)
        {
            if (open != doorTarget > 0.5f && !snap && door)
                Audio.SoundBank.PlayAt(Audio.SoundBank.RollerDoor, DoorCentre, 0.9f);
            doorTarget = open ? 1f : 0f;
            if (snap) doorOpen = doorTarget;
            ApplyDoor();
        }

        void ApplyDoor()
        {
            if (!door) return;
            float k = doorOpen * doorOpen * (3f - 2f * doorOpen);
            var scale = doorScale;
            scale[doorAxis] = Mathf.Lerp(doorScale[doorAxis], doorScale[doorAxis] * 0.04f, k);
            door.localScale = scale;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            foreach (var hot in hotspots.Values)
            {
                hot.glow = Mathf.MoveTowards(hot.glow, hot.target, dt * (hot.target > hot.glow ? 6f : 4f));
                float shown = hot.glow * hot.glow * (3f - 2f * hot.glow);
                if (hot.rim) hot.rim.SetFloat(GlowId, shown);
                foreach (var r in hot.rims)
                    if (r) r.enabled = shown > 0.004f;
            }
            if (keyLight && hotspots.TryGetValue(GarageSpot.Garage, out var lift))
                keyLight.intensity = keyIntensity * (1f + 0.25f * lift.glow) * Mathf.Clamp01(interior * 1.5f);
            if (rimLight) rimLight.intensity = rimIntensity * Mathf.Clamp01(interior * 1.5f);
            if (wallLight) wallLight.intensity = wallIntensity * Mathf.Clamp01(interior * 1.5f);
            if (!Mathf.Approximately(doorOpen, doorTarget))
            {
                doorOpen = Mathf.MoveTowards(doorOpen, doorTarget, dt / 1.5f);
                ApplyDoor();
                if (Mathf.Approximately(doorOpen, doorTarget)) probeAt = now;
            }
            if (!Mathf.Approximately(interior, interiorTarget))
                interior = Mathf.MoveTowards(interior, interiorTarget, dt / (interiorTarget > interior ? 0.6f : 1.6f));
            if (entered || releasing)
            {
                ApplyInterior();
                if (releasing && interior <= 0f)
                {
                    releasing = false;
                    Exit(releaseCam, keepCar: true);
                }
            }
            WatchLeaving();
            UpdateDrawers(dt);
            UpdateExitDoor(dt);
            UpdateScreens(now);
            UpdateTrophySpot(dt);
            if (probe && probeAt >= 0f && now >= probeAt)
            {
                probeAt = -1f;
                probe.RenderProbe();
            }
            if (probe && probeAgainAt >= 0f && now >= probeAgainAt)
            {
                probeAgainAt = -1f;
                probe.RenderProbe();
            }
        }

        /// <summary>The hotspot under a ray: a hotspot mesh, or the car / the lift floor for the garage.</summary>
        public GarageSpot? SpotAt(Ray ray)
        {
            var hits = Physics.RaycastAll(ray, 60f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (spotOf.TryGetValue(hit.collider, out var spot)) return hotspots.ContainsKey(spot) ? spot : null;
                if (parked && hit.collider.attachedRigidbody && hit.collider.attachedRigidbody.transform == parked.transform) return GarageSpot.Garage;
            }
            return null;
        }

        public Vector3 LabelPoint(GarageSpot spot) => hotspots.TryGetValue(spot, out var hot) ? hot.label.position : transform.position;

        public bool HasSpot(GarageSpot spot) => hotspots.ContainsKey(spot);

        public bool HasDisplay(GarageDisplay which) => displays.ContainsKey(which);

        public float DisplayAspect(GarageDisplay which) => displays.TryGetValue(which, out var d) ? d.Aspect : 1.6f;

        // ---- screens ----

        /// <summary>Puts the page texture on one screen and powers it up (the TV with its LED and a short warm-up), the
        /// others off (null: all off).</summary>
        public void ShowOn(GarageDisplay? which, Texture page)
        {
            foreach (var pair in displays)
            {
                var d = pair.Value;
                bool on = which == pair.Key && page;
                if (on) d.material.SetTexture(MainTexId, page);
                float target = on ? 1f : 0f;
                if (Mathf.Approximately(d.powerTarget, target)) continue;
                d.powerTarget = target;
                d.powerStart = Time.unscaledTime;
                if (d.tv) Audio.SoundBank.PlayUi(on ? Audio.SoundBank.TvOn : Audio.SoundBank.TvOff, 0.5f);
            }
        }

        public bool DisplayPowered(GarageDisplay which) => displays.TryGetValue(which, out var d) && d.power >= 0.999f;

        const float TvWarmUp = 0.4f;

        void UpdateScreens(float now)
        {
            foreach (var pair in displays)
            {
                var d = pair.Value;
                float since = now - d.powerStart;
                float brightness = 1f;
                if (d.powerTarget > 0.5f)
                {
                    // a TV's backlight fading up with a short bloom past full; the others just come on
                    float warm = d.tv ? TvWarmUp : 0.15f;
                    float k = Mathf.Clamp01(since / warm);
                    d.power = 1f - (1f - k) * (1f - k);
                    if (d.tv) brightness = 1f + 0.55f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((since - 0.12f) / (warm + 0.1f)));
                }
                else
                {
                    float k = Mathf.Clamp01(since / (d.tv ? 0.22f : 0.12f));
                    d.power = Mathf.Min(d.power, 1f - k);
                    if (d.power <= 0f) d.material.SetTexture(MainTexId, null);
                }
                d.material.SetFloat(OnId, d.power);
                d.material.SetFloat(BrightnessId, brightness);
                if (d.tv) SetTvLed(d.powerTarget > 0.5f, Mathf.Clamp01(since / 0.15f));
            }
        }

        /// <summary>Where a ray meets a screen, in its UV square (0..1 both ways); false off the screen or from behind.</summary>
        public bool DisplayUv(GarageDisplay which, Ray ray, out Vector2 uv)
        {
            uv = default;
            if (!displays.TryGetValue(which, out var d)) return false;
            Vector3 corner = d.Corner, right = d.Right, up = d.Up, normal = d.Normal;
            var plane = new Plane(normal, corner);
            if (Vector3.Dot(ray.direction, normal) >= 0f || !plane.Raycast(ray, out float distance)) return false;
            Vector3 p = ray.GetPoint(distance) - corner;
            uv = new Vector2(Vector3.Dot(p, right) / right.sqrMagnitude, Vector3.Dot(p, up) / up.sqrMagnitude);
            return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
        }

        public Vector3 DisplayPoint(GarageDisplay which, Vector2 uv) =>
            displays.TryGetValue(which, out var d) ? d.Corner + d.Right * uv.x + d.Up * uv.y : transform.position;

        /// <summary>A camera square on to the screen (leaning a little the way its art camera looks), near enough that it fills
        /// most of the frame: the page reads at about one texel per pixel. A tray is framed where its drawer comes to rest.</summary>
        public void DisplayCamera(GarageDisplay which, float fov, float aspect, out Vector3 position, out Quaternion rotation)
        {
            var d = displays[which];
            Vector3 shift = d.settle != null ? d.settle() : Vector3.zero;
            Vector3 centre = d.Centre + shift, normal = d.Normal, up = d.Up, right = d.Right;
            // a normal read off a closed screen mesh can point into the wall: the camera stands on the room's side
            if (Vector3.Dot(normal, RoomBounds.center - centre) < 0f) normal = -normal;
            Vector3 dir = normal;
            if (d.hint)
            {
                // the art's drawer cameras stand where the open drawer will be
                var toHint = (d.hint.position - centre).normalized;
                if (Vector3.Dot(toHint, normal) > 0.3f) dir = Vector3.Slerp(normal, toHint, d.lean).normalized;
            }
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float byHeight = up.magnitude / (2f * 0.86f * tan);
            float byWidth = right.magnitude / (2f * 0.9f * tan * Mathf.Max(0.5f, aspect));
            position = KeepInside(centre + dir * Mathf.Max(byHeight, byWidth), 0.15f);
            rotation = Quaternion.LookRotation(centre - position, up.normalized);
        }

        public bool CameraPair(string name, out Vector3 position, out Vector3 target)
        {
            var cam = Node("Cam_" + name);
            var aim = Node("CamTarget_" + name);
            position = cam ? cam.position : transform.position;
            target = aim ? aim.position : cam ? cam.position + cam.forward * 5f : CarFocus;
            return cam;
        }

        /// <summary>Via points (world) for a camera move from one point to another inside the room: round the lift and its
        /// car rather than through them, and a gentle arc rather than a straight line; around the car, an orbit.</summary>
        public List<Vector3> PathVias(Vector3 from, Vector3 to, bool arc = true)
        {
            var vias = RawVias(from, to, arc);
            if (FromArt) DodgeColumn(vias, from, to);
            return vias;
        }

        // the lift's control column (part of Set_Lift, no node of its own): x -2.58..-2.25, z -0.2..0.25, room space
        static readonly Vector2 ColumnLocal = new(-2.415f, 0.025f);
        const float ColumnClear = 0.85f, ColumnTop = 1.7f;

        void DodgeColumn(List<Vector3> vias, Vector3 from, Vector3 to)
        {
            for (int i = 0; i < vias.Count; i++)
            {
                var p = transform.InverseTransformPoint(vias[i]);
                var d = new Vector2(p.x, p.z) - ColumnLocal;
                if (p.y > ColumnTop || d.magnitude >= ColumnClear) continue;
                d = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.right;
                vias[i] = transform.TransformPoint(new Vector3(ColumnLocal.x + d.x * ColumnClear, p.y, ColumnLocal.y + d.y * ColumnClear));
            }
            if (vias.Count > 0) return;
            // a straight move low past the column: a single via beside it
            Vector3 a = transform.InverseTransformPoint(from), b = transform.InverseTransformPoint(to);
            Vector2 a2 = new(a.x, a.z), b2 = new(b.x, b.z), ab = b2 - a2;
            float len = ab.magnitude;
            if (len < 0.5f) return;
            Vector2 dir = ab / len;
            float along = Vector2.Dot(ColumnLocal - a2, dir);
            if (along < 0.3f || along > len - 0.3f) return;
            Vector2 closest = a2 + dir * along;
            float y = Mathf.Lerp(a.y, b.y, along / len);
            if (y > ColumnTop || Vector2.Distance(closest, ColumnLocal) >= ColumnClear) return;
            Vector2 away = (closest - ColumnLocal).sqrMagnitude > 1e-4f ? (closest - ColumnLocal).normalized : new Vector2(-dir.y, dir.x);
            Vector2 side = ColumnLocal + away * (ColumnClear + 0.2f);
            vias.Add(transform.TransformPoint(new Vector3(side.x, y, side.y)));
        }

        List<Vector3> RawVias(Vector3 from, Vector3 to, bool arc)
        {
            var vias = new List<Vector3>();
            Vector3 a = transform.InverseTransformPoint(from), b = transform.InverseTransformPoint(to);
            Vector3 lift = transform.InverseTransformPoint(CarLift.position);
            Vector2 c = new(lift.x, lift.z);
            Vector2 a2 = new(a.x, a.z), b2 = new(b.x, b.z);
            const float clear = 3.3f;
            var room = roomLocal;
            // every via well inside the walls: a curve through them stays in the room
            Vector3 Inside(Vector3 p) => new(Mathf.Clamp(p.x, room.min.x + 0.8f, room.max.x - 0.8f), Mathf.Clamp(p.y, room.min.y + 0.5f, room.max.y - 0.5f),
                Mathf.Clamp(p.z, room.min.z + 0.8f, room.max.z - 0.8f));
            float ra = Vector2.Distance(a2, c), rb = Vector2.Distance(b2, c);
            // a short step within one station (shelf to trophy, chest to drawer, round the car's parts): straight, no swing
            if (Vector2.Distance(a2, b2) < 3f) return vias;
            if (ra < 6f && rb < 6f && ra > 0.5f && rb > 0.5f)
            {
                // both by the car: swing round it
                float angA = Mathf.Atan2(a2.y - c.y, a2.x - c.x), angB = Mathf.Atan2(b2.y - c.y, b2.x - c.x);
                float delta = Mathf.DeltaAngle(angA * Mathf.Rad2Deg, angB * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                if (Mathf.Abs(delta) > 0.5f)
                    for (int i = 1; i <= 2; i++)
                    {
                        float t = i / 3f;
                        float ang = angA + delta * t;
                        float r = Mathf.Lerp(ra, rb, t) + Mathf.Sin(Mathf.PI * t) * 0.6f;
                        float y = Mathf.Lerp(a.y, b.y, t) + Mathf.Sin(Mathf.PI * t) * 0.25f;
                        vias.Add(transform.TransformPoint(Inside(new Vector3(c.x + Mathf.Cos(ang) * r, y, c.y + Mathf.Sin(ang) * r))));
                    }
                return vias;
            }
            Vector2 ab = b2 - a2;
            float len = ab.magnitude;
            if (len < 0.3f) return vias;
            Vector2 dir = ab / len;
            float along = Mathf.Clamp(Vector2.Dot(c - a2, dir), 0f, len);
            Vector2 closest = a2 + dir * along;
            float miss = Vector2.Distance(closest, c);
            if (miss < clear && ra > clear * 0.8f && rb > clear * 0.8f && along > 0.5f && along < len - 0.5f)
            {
                // round the lift on the side the line already passes
                Vector2 away = miss > 0.05f ? (closest - c).normalized : new Vector2(-dir.y, dir.x);
                Vector2 round = c + away * (clear + 0.4f);
                float y = Mathf.Max(Mathf.Lerp(a.y, b.y, along / len), 1.5f);
                vias.Add(Inside(new Vector3(round.x, y, round.y)));
                return vias;
            }
            if (!arc || len < 1.5f) return vias;
            // a swing: the middle bowed towards the room's middle, a little up
            Vector2 side = new(-dir.y, dir.x);
            Vector2 mid = (a2 + b2) * 0.5f;
            Vector2 middle = new(room.center.x, room.center.z);
            if (Vector2.Dot(middle - mid, side) < 0f) side = -side;
            Vector2 bowed = mid + side * Mathf.Min(len * 0.14f, 1.4f);
            vias.Add(Inside(new Vector3(bowed.x, Mathf.Lerp(a.y, b.y, 0.5f) + Mathf.Min(len * 0.03f, 0.35f), bowed.y)));
            return vias;
        }
    }
}
