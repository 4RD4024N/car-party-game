using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.UI
{
    // moving props: drawers, TV LED, exit door, trophy shelf, car detail shots; missing nodes get a stand-in
    public sealed partial class MenuGarage
    {
        public const int DrawerCount = 4;

        sealed class Drawer
        {
            public Transform node;
            public Vector3 closed, axis; // parent space
            public float travel = 0.4f, open, target;
        }

        readonly List<Drawer> drawers = new();
        readonly Dictionary<Collider, int> drawerOf = new();
        int drawerOpen = -1;

        Renderer tvLed;
        Material tvLedMaterial;
        bool tvLedOn;
        float tvLedShown = -1f;

        Transform exitDoor;
        Quaternion exitClosed;
        float exitAngle = 100f, exitOpen, exitTarget;
        Light exitLight;
        Material exitGlow;
        Vector3 exitLocalCentre, exitLocalOut;

        // ---- stand-ins for what the set does not have (yet) ----

        Vector3 FacingTo(Bounds local, string cam)
        {
            var node = Node("Cam_" + cam);
            Vector3 to = node ? transform.InverseTransformPoint(node.position) - local.center : -local.center;
            to.y = 0f;
            return Mathf.Abs(to.x) > Mathf.Abs(to.z) ? new Vector3(Mathf.Sign(to.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(to.z));
        }

        void BuildStandIns()
        {
            var paint = MenuGarageGraybox.Mat(new Color(0.55f, 0.07f, 0.06f), 0.55f, 0.3f);
            var steel = MenuGarageGraybox.Mat(new Color(0.62f, 0.64f, 0.67f), 0.7f, 0.9f);
            var foam = MenuGarageGraybox.Mat(new Color(0.05f, 0.05f, 0.055f), 0.1f);

            var chest = Node("Hot_Settings");
            if (chest && !Node("Drawer_1"))
            {
                var b = LocalBounds(chest);
                var f = FacingTo(b, "Settings");
                var side = Vector3.Cross(Vector3.up, f);
                float width = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
                float depth = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(f.x), 0f, Mathf.Abs(f.z))));
                float top = b.max.y;
                var tablet = Node("Screen_Settings");
                if (tablet)
                {
                    var tb = LocalBounds(tablet);
                    if (tb.min.y > b.min.y + 0.5f) top = Mathf.Min(top, tb.min.y - 0.12f);
                }
                float bottom = b.min.y + 0.1f;
                float pitch = (top - 0.05f - bottom) / DrawerCount;
                Vector3 front = b.center + f * (depth * 0.5f + 0.006f);
                for (int n = 0; n < DrawerCount; n++)
                {
                    float y = top - 0.05f - pitch * (n + 0.5f);
                    var drawer = new GameObject("Drawer_" + (n + 1)).transform;
                    drawer.SetParent(set, false);
                    drawer.position = transform.TransformPoint(new Vector3(front.x, y, front.z));
                    drawer.rotation = transform.rotation * Quaternion.LookRotation(f);
                    float d = Mathf.Min(depth * 0.9f, 0.55f), w = width * 0.86f, h = pitch * 0.8f;
                    MenuGarageGraybox.Box("DrawerBox", drawer, new Vector3(0f, 0f, -d * 0.5f), new Vector3(w, h, d), paint);
                    MenuGarageGraybox.Box("DrawerFront", drawer, new Vector3(0f, 0f, 0f), new Vector3(width * 0.9f, pitch * 0.88f, 0.02f), paint);
                    MenuGarageGraybox.Box("DrawerHandle", drawer, new Vector3(0f, pitch * 0.18f, 0.025f), new Vector3(width * 0.5f, 0.018f, 0.02f), steel);
                    float trayW = w * 0.82f, trayH = trayW / 1.6f;
                    if (trayH > d * 0.85f) { trayH = d * 0.85f; trayW = trayH * 1.6f; }
                    MenuGarageGraybox.Box("Foam", drawer, new Vector3(0f, h * 0.5f - 0.035f, -d * 0.5f), new Vector3(w * 0.94f, 0.01f, d * 0.94f), foam);
                    var tray = MenuGarageGraybox.Quad("DrawerTray_" + (n + 1), drawer, new Vector3(0f, h * 0.5f - 0.028f, -d * 0.5f), Vector3.up, Vector3.back, trayW, trayH, foam);
                    AddNode("Drawer_" + (n + 1), drawer);
                    AddNode("DrawerTray_" + (n + 1), tray);
                    foreach (var r in drawer.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            var screen = Node("Screen_Online");
            if (screen && !Node("TV_PowerLed"))
            {
                var r = screen.GetComponentInChildren<Renderer>();
                if (r)
                {
                    var b = r.bounds;
                    var cam = Node("Cam_Online");
                    Vector3 face = cam ? Vector3.ProjectOnPlane(cam.position - b.center, Vector3.up).normalized : -screen.forward;
                    Vector3 right = Vector3.Cross(Vector3.up, face);
                    float half = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(right.x), 0f, Mathf.Abs(right.z))));
                    var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    MenuGarageGraybox.Discard(led.GetComponent<Collider>());
                    led.name = "TV_PowerLed";
                    led.transform.SetParent(set, true);
                    led.transform.position = b.center - right * (half - 0.04f) - Vector3.up * (b.extents.y + 0.03f) + face * 0.02f;
                    led.transform.localScale = Vector3.one * 0.014f;
                    AddNode("TV_PowerLed", led.transform);
                }
            }

            var quit = Node("Hot_Quit");
            if (quit && !Node("Door_Exit"))
            {
                var b = LocalBounds(quit);
                var f = FacingTo(b, "Exit");
                var side = Vector3.Cross(Vector3.up, f);
                float width = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
                float leafW = Mathf.Min(0.92f, width * 0.85f), leafH = Mathf.Min(2.05f, b.size.y * 0.85f);
                Vector3 face = b.center + f * (Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(f.x), 0f, Mathf.Abs(f.z)))) * 0.5f + 0.02f);
                var hinge = new GameObject("Door_Exit").transform;
                hinge.SetParent(set, false);
                hinge.localPosition = new Vector3(face.x, b.min.y, face.z) - side * (leafW * 0.5f);
                hinge.localRotation = Quaternion.LookRotation(f);
                MenuGarageGraybox.Box("DoorLeaf", hinge, new Vector3(leafW * 0.5f, leafH * 0.5f, 0f), new Vector3(leafW, leafH, 0.04f),
                    MenuGarageGraybox.Mat(new Color(0.2f, 0.3f, 0.27f), 0.35f, 0.3f));
                MenuGarageGraybox.Box("DoorHandle", hinge, new Vector3(leafW - 0.1f, 1.0f, 0.04f), new Vector3(0.12f, 0.025f, 0.04f), steel);
                AddNode("Door_Exit", hinge);
            }
            BuildExitStandIns();
        }

        void BuildExitStandIns()
        {
            var quit = Node("Hot_Quit");
            var hinge = Node("Door_Exit");
            if (!quit && !hinge) return;
            var b = LocalBounds(quit ? quit : hinge);
            var f = FacingTo(b, "Exit");
            exitLocalCentre = new Vector3(b.center.x, b.min.y + 1.05f, b.center.z);
            exitLocalOut = -f;
            if (!Node("ExitLight"))
            {
                var shader = Resources.Load<Shader>("Shaders/GarageSign");
                var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
                MenuGarageGraybox.Discard(card.GetComponent<Collider>());
                card.name = "ExitLight";
                card.transform.SetParent(set, false);
                card.transform.localPosition = exitLocalCentre + exitLocalOut * 1.4f + Vector3.up * 0.3f;
                card.transform.localRotation = Quaternion.LookRotation(exitLocalOut);
                card.transform.localScale = new Vector3(4f, 4f, 1f);
                if (shader)
                {
                    var m = new Material(shader) { name = "ExitLight" };
                    m.SetTexture(MainTexId, Texture2D.whiteTexture);
                    m.SetColor("_Tint", new Color(4f, 4f, 3.9f, 1f));
                    card.GetComponent<MeshRenderer>().sharedMaterial = m;
                }
                card.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                AddNode("ExitLight", card.transform);
            }
            if (!Node("Cam_ExitThrough"))
            {
                var cam = new GameObject("Cam_ExitThrough").transform;
                cam.SetParent(set, false);
                cam.localPosition = exitLocalCentre + exitLocalOut * 1.5f + Vector3.up * 0.55f;
                var aim = new GameObject("CamTarget_ExitThrough").transform;
                aim.SetParent(set, false);
                aim.localPosition = exitLocalCentre + exitLocalOut * 6f + Vector3.up * 0.4f;
                AddNode("Cam_ExitThrough", cam);
                AddNode("CamTarget_ExitThrough", aim);
            }
        }

        // ---- drawers ----

        void BuildDrawers()
        {
            for (int n = 1; n <= DrawerCount; n++)
            {
                var node = Node("Drawer_" + n);
                if (!node) continue;
                var parent = node.parent;
                // out along its own +Z (the art's report: 0.44 m into the room)
                Vector3 forward = node.forward;
                // a metre of world along it, in the parent's (maybe scaled) space
                var d = new Drawer { node = node, closed = node.localPosition, axis = parent ? parent.InverseTransformVector(forward) : forward, travel = FromArt ? 0.44f : 0.4f };
                drawers.Add(d);
                int index = n - 1;
                foreach (var filter in node.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.name.StartsWith("DrawerTray", StringComparison.Ordinal) || filter.name == "Rim") continue;
                    var collider = ColliderFor(filter);
                    if (collider) drawerOf[collider] = index;
                }
                if (displays.TryGetValue(Tray(index), out var tray))
                {
                    var drawer = d;
                    tray.settle = () => drawer.target > 0.5f
                        ? (drawer.node.parent ? drawer.node.parent.TransformVector(drawer.axis) : drawer.axis) * (drawer.travel * (1f - Smooth(drawer.open)))
                        : Vector3.zero;
                }
            }
        }

        static float Smooth(float k) => k * k * (3f - 2f * k);

        public int Drawers => drawers.Count;

        public int OpenDrawer => drawerOpen;

        /// <summary>Opens one drawer (the others shut), -1 for none.</summary>
        public void SetDrawer(int index)
        {
            if (index >= drawers.Count) index = -1;
            if (index == drawerOpen) return;
            for (int i = 0; i < drawers.Count; i++)
            {
                var d = drawers[i];
                float target = i == index ? 1f : 0f;
                if (Mathf.Approximately(d.target, target)) continue;
                if (target > 0.5f) SoundBank.PlayAt(SoundBank.DrawerOpen, d.node.position, 0.8f);
                else if (d.open > 0.05f) SoundBank.PlayAt(SoundBank.DrawerClose, d.node.position, 0.7f);
                d.target = target;
            }
            drawerOpen = index;
        }

        void UpdateDrawers(float dt)
        {
            foreach (var d in drawers)
            {
                if (Mathf.Approximately(d.open, d.target)) continue;
                d.open = Mathf.MoveTowards(d.open, d.target, dt / (d.target > d.open ? 0.38f : 0.3f));
                d.node.localPosition = d.closed + d.axis * (d.travel * Smooth(d.open));
            }
        }

        public bool DrawerSettled(int index) => index >= 0 && index < drawers.Count && Mathf.Approximately(drawers[index].open, drawers[index].target);

        /// <summary>The drawer under a ray (a front or its box), -1 for none.</summary>
        public int DrawerAt(Ray ray)
        {
            var hits = Physics.RaycastAll(ray, 20f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
                if (drawerOf.TryGetValue(hit.collider, out int index)) return index;
            return -1;
        }

        /// <summary>The chest seen whole, from in front: between drawers.</summary>
        public void ChestCamera(float fov, out Vector3 position, out Quaternion rotation)
        {
            if (CameraPair("Settings", out position, out var target) && drawers.Count == 0)
            {
                rotation = Quaternion.LookRotation(target - position);
                return;
            }
            var chest = Node("Hot_Settings");
            var b = chest ? LocalBounds(chest) : new Bounds(Vector3.zero, Vector3.one);
            var f = FacingTo(b, "Settings");
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float dist = Mathf.Max(b.size.y * 0.75f / tan, 1.2f);
            Vector3 c = transform.TransformPoint(b.center);
            position = c + transform.TransformDirection(f) * dist + Vector3.up * 0.5f;
            rotation = Quaternion.LookRotation(c - position);
        }

        /// <summary>The chest's four drawers from in front, near and a little above, fronts readable.</summary>
        public void ChestFrontCamera(float fov, float aspect, out Vector3 position, out Quaternion rotation)
        {
            if (drawers.Count == 0)
            {
                ChestCamera(fov, out position, out rotation);
                return;
            }
            var b = BoundsOf(drawers[0].node);
            foreach (var d in drawers) b.Encapsulate(BoundsOf(d.node));
            Vector3 f = Flat(drawers[0].node.forward, -transform.forward);
            Vector3 side = Vector3.Cross(Vector3.up, f);
            float width = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float dist = Mathf.Max(b.size.y / (2f * tan * 0.5f), width / (2f * tan * Mathf.Max(0.5f, aspect) * 0.55f), 0.8f);
            Vector3 c = b.center + f * Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(f.x), 0f, Mathf.Abs(f.z))));
            position = KeepInside(c + f * dist + Vector3.up * dist * 0.3f, 0.3f);
            rotation = Quaternion.LookRotation(c - position);
        }

        /// <summary>The middle of a drawer's front (closed or open), where its name goes.</summary>
        public Vector3 DrawerFront(int index)
        {
            if (index < 0 || index >= drawers.Count) return transform.position;
            var node = drawers[index].node;
            var b = BoundsOf(node);
            Vector3 f = Flat(node.forward, -transform.forward);
            return b.center + f * Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(f.x), 0f, Mathf.Abs(f.z))));
        }

        // ---- TV ----

        void BuildTv()
        {
            var node = Node("TV_PowerLed");
            tvLed = node ? node.GetComponentInChildren<Renderer>() : null;
            if (!tvLed) return;
            tvLedMaterial = MenuGarageGraybox.Mat(Color.black, 0.8f);
            tvLedMaterial.name = "TV_PowerLed";
            tvLedMaterial.EnableKeyword("_EMISSION");
            tvLedMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            var slots = tvLed.sharedMaterials;
            for (int i = 0; i < slots.Length; i++) slots[i] = tvLedMaterial;
            tvLed.sharedMaterials = slots;
            tvLed.shadowCastingMode = ShadowCastingMode.Off;
            SetTvLed(false, 1f);
        }

        static readonly Color LedRed = new(1f, 0.06f, 0.03f), LedGreen = new(0.12f, 1f, 0.25f);

        void SetTvLed(bool on, float k)
        {
            if (!tvLedMaterial) return;
            float shown = on ? k : 1f - k;
            if (on == tvLedOn && Mathf.Approximately(shown, tvLedShown)) return;
            tvLedOn = on;
            tvLedShown = shown;
            Color from = on ? LedRed : LedGreen, to = on ? LedGreen : LedRed;
            float dip = 1f - Mathf.Sin(Mathf.PI * k) * 0.8f;
            Color c = Color.Lerp(from, to, k) * dip;
            tvLedMaterial.SetColor(BaseColorId, c * 0.6f);
            tvLedMaterial.SetColor(EmissionId, c * 2.4f);
        }

        // ---- exit door ----

        void BuildExitDoor()
        {
            exitDoor = Node("Door_Exit");
            var glow = Node("ExitLight");
            if (glow)
            {
                var r = glow.GetComponentInChildren<Renderer>();
                exitGlow = !r ? null : Application.isPlaying ? r.material : r.sharedMaterial = new Material(r.sharedMaterial);
                exitLight = new GameObject("ExitSpill").AddComponent<Light>();
                exitLight.transform.SetParent(transform, false);
                exitLight.transform.localPosition = exitLocalCentre + exitLocalOut * 0.4f + Vector3.up * 0.6f;
                exitLight.type = LightType.Point;
                exitLight.range = 7f;
                exitLight.color = new Color(1f, 0.98f, 0.95f);
                exitLight.intensity = 0f;
                exitLight.shadows = LightShadows.None;
                glow.gameObject.SetActive(false);
            }
            if (!exitDoor) return;
            exitClosed = exitDoor.localRotation;
            // swings out of the room about its own up (the art: +90), whichever way moves the leaf's middle outwards
            var leaf = BoundsOf(exitDoor).center;
            Vector3 outward = transform.TransformDirection(exitLocalOut);
            Vector3 pivot = exitDoor.position;
            var turn = exitDoor.rotation * Quaternion.Euler(0f, 60f, 0f) * Quaternion.Inverse(exitDoor.rotation);
            exitAngle = Vector3.Dot(turn * (leaf - pivot) - (leaf - pivot), outward) >= 0f ? 90f : -90f;
        }

        /// <summary>0 shut, about 0.2 ajar, 1 wide open.</summary>
        public void SetExitDoor(float open)
        {
            if (Mathf.Approximately(open, exitTarget)) return;
            if (exitDoor && open > exitTarget) SoundBank.PlayAt(SoundBank.DoorCreak, exitDoor.position, 0.75f);
            exitTarget = open;
            var glow = Node("ExitLight");
            if (glow && open > 0f) glow.gameObject.SetActive(true);
        }

        public float ExitDoorOpen => exitOpen;

        /// <summary>Through the exit door's middle: a point before it and one just past it (world).</summary>
        public Vector3[] ExitVias()
        {
            Vector3 c = exitLocalCentre + Vector3.up * 0.5f;
            return new[] { transform.TransformPoint(c - exitLocalOut * 1.1f), transform.TransformPoint(c + exitLocalOut * 0.35f) };
        }

        void UpdateExitDoor(float dt)
        {
            if (Mathf.Approximately(exitOpen, exitTarget)) return;
            bool closing = exitTarget < exitOpen;
            exitOpen = Mathf.MoveTowards(exitOpen, exitTarget, dt / (exitTarget >= 0.99f ? 1.1f : 0.55f));
            float k = Smooth(exitOpen);
            if (exitDoor) exitDoor.localRotation = exitClosed * Quaternion.Euler(0f, exitAngle * k, 0f);
            if (exitLight) exitLight.intensity = 9f * k;
            if (closing && exitOpen <= 0f)
            {
                if (exitDoor) SoundBank.PlayAt(SoundBank.DoorShut, exitDoor.position, 0.7f);
                var glow = Node("ExitLight");
                if (glow) glow.gameObject.SetActive(false);
            }
        }

        // ---- trophies ----

        public sealed class TrophySlot
        {
            public Transform slot;
            public Achievements.Achievement achievement;
            public GameObject trophy, plinth;
            // the trophy's cut crystal (diamond tier), and how much it sparkles
            internal Renderer[] crystal;
            internal float sparkle;
        }

        readonly List<TrophySlot> trophySlots = new();
        GameObject trophyKit;
        readonly Dictionary<(TrophyKind, TrophyTier), GameObject> trophyModels = new();
        GameObject plinthModel;
        Light trophySpot;
        int spotSlot = -1, glintSlot = -1;
        float spotAmount, spotTarget, spotPeak = 14f;
        Vector3 shelfFacing = Vector3.back;
        bool showAllTrophies;
        MaterialPropertyBlock sparkleBlock;
        static readonly int SparkleId = Shader.PropertyToID("_Sparkle");

        public IReadOnlyList<TrophySlot> Trophies => trophySlots;

        void BuildTrophies(GameObject kit)
        {
            var shelf = Node("Hot_Stats");
            var shelfBounds = shelf ? LocalBounds(shelf) : new Bounds(Vector3.zero, Vector3.one);
            var f = FacingTo(shelfBounds, "Stats");
            shelfFacing = f;
            var slots = new Transform[24];
            int found = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = Node($"TrophySlot_{i + 1:00}");
                if (slots[i]) found++;
            }
            if (found == 0 && shelf)
            {
                var side = Vector3.Cross(Vector3.up, f);
                float width = Mathf.Abs(Vector3.Dot(shelfBounds.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
                float depth = Mathf.Abs(Vector3.Dot(shelfBounds.size, new Vector3(Mathf.Abs(f.x), 0f, Mathf.Abs(f.z))));
                float[] rows = { 0.08f, 0.36f, 0.8f };
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 8; col++)
                    {
                        var t = new GameObject($"TrophySlot_{row * 8 + col + 1:00}").transform;
                        t.SetParent(set, false);
                        float along = (col - 3.5f) / 8f * width * 0.92f;
                        t.localPosition = shelfBounds.center + side * along + f * (depth * 0.5f - Mathf.Min(0.2f, depth * 0.4f))
                                          + Vector3.up * (shelfBounds.min.y + rows[row] * shelfBounds.size.y - shelfBounds.center.y);
                        t.localRotation = Quaternion.LookRotation(f);
                        slots[row * 8 + col] = t;
                        AddNode(t.name, t);
                    }
            }

            if (kit)
            {
                trophyKit = Instantiate(kit, transform);
                trophyKit.name = "TrophyKit";
                trophyKit.SetActive(false);
                foreach (var t in trophyKit.GetComponentsInChildren<Transform>(true))
                {
                    string name = t.name;
                    int dot = name.IndexOf('.');
                    if (dot > 0) name = name.Substring(0, dot);
                    if (name == "Trophy_Plinth")
                    {
                        plinthModel = t.gameObject;
                        continue;
                    }
                    // Trophy_<Kind>_<Tier>
                    var parts = name.Split('_');
                    if (parts.Length == 3 && parts[0] == "Trophy" && Enum.TryParse(parts[1], out TrophyKind kind) && Enum.TryParse(parts[2], out TrophyTier tier))
                        trophyModels.TryAdd((kind, tier), t.gameObject);
                }
                foreach (var r in trophyKit.GetComponentsInChildren<Renderer>(true)) KitLook(r);
            }

            // the achievements come in tier order: bronze along the bottom row, the diamonds last on the top shelf
            var order = ShelfOrder(slots, f);
            for (int i = 0; i < Achievements.All.Length && i < order.Count; i++)
                trophySlots.Add(new TrophySlot { slot = order[i], achievement = Achievements.All[i] });
            trophySpot = new GameObject("TrophySpot").AddComponent<Light>();
            trophySpot.transform.SetParent(transform, false);
            trophySpot.type = LightType.Spot;
            trophySpot.spotAngle = 22f;
            trophySpot.innerSpotAngle = 8f;
            trophySpot.range = 4f;
            trophySpot.color = new Color(1f, 0.93f, 0.8f);
            trophySpot.intensity = 0f;
            trophySpot.shadows = LightShadows.None;
            trophySpot.enabled = false;
            RefreshTrophies();
        }

        // the slots as the wall reads: the lowest row first, each row left to right from where the shelf's camera stands
        List<Transform> ShelfOrder(Transform[] slots, Vector3 facing)
        {
            Vector3 right = Vector3.Cross(facing, Vector3.up);
            var all = new List<(Transform slot, Vector3 at)>();
            foreach (var s in slots)
                if (s) all.Add((s, transform.InverseTransformPoint(s.position)));
            all.Sort((a, b) => a.at.y.CompareTo(b.at.y));
            var ordered = new List<Transform>(all.Count);
            for (int i = 0; i < all.Count;)
            {
                int j = i + 1;
                while (j < all.Count && all[j].at.y - all[i].at.y < 0.12f) j++;
                var row = all.GetRange(i, j - i);
                row.Sort((a, b) => Vector3.Dot(a.at, right).CompareTo(Vector3.Dot(b.at, right)));
                foreach (var e in row) ordered.Add(e.slot);
                i = j;
            }
            return ordered;
        }

        // kit materials by name (Trophies.py MAT_SPECS); the FBX imports them at metallic 0, so each look is set here
        static readonly Dictionary<string, (Color colour, float metal, float smooth, Color flat)> KitMaterials = new()
        {
            ["M_Bronze"] = (new Color(0.72f, 0.45f, 0.25f), 1f, 0.7f, default),
            ["M_Silver"] = (new Color(0.95f, 0.94f, 0.92f), 1f, 0.85f, default),
            ["M_Gold"] = (new Color(1f, 0.77f, 0.33f), 1f, 0.8f, default),
            ["M_Platinum"] = (new Color(0.9f, 0.91f, 0.9f), 1f, 0.92f, default),
            ["M_Wood"] = (Color.white, 0f, 0.38f, new Color(0.45f, 0.28f, 0.16f)),
            ["M_WoodDark"] = (new Color(0.34f, 0.27f, 0.26f), 0f, 0.52f, new Color(0.13f, 0.08f, 0.06f)),
            ["M_BaseBlack"] = (new Color(0.03f, 0.03f, 0.035f), 0f, 0.86f, default),
            ["M_Marble"] = (Color.white, 0f, 0.8f, new Color(0.9f, 0.89f, 0.86f)),
            ["M_MarbleBlack"] = (Color.white, 0f, 0.88f, new Color(0.035f, 0.035f, 0.04f)),
            ["M_Rubber"] = (new Color(0.035f, 0.035f, 0.04f), 0f, 0.22f, default),
            ["M_Enamel_Black"] = (new Color(0.02f, 0.02f, 0.025f), 0f, 0.82f, default),
            ["M_Enamel_White"] = (new Color(0.93f, 0.93f, 0.9f), 0f, 0.82f, default),
            ["M_Visor"] = (new Color(0.03f, 0.04f, 0.06f), 0f, 0.94f, default),
            ["M_Velvet"] = (new Color(0.11f, 0.17f, 0.52f), 0f, 0.06f, default),
            ["M_Felt"] = (new Color(0.07f, 0.17f, 0.11f), 0f, 0.03f, default),
            ["M_Dust"] = (new Color(0.5f, 0.48f, 0.44f), 0f, 0.02f, default),
            ["M_Plinth_Plate"] = (new Color(0.4f, 0.39f, 0.37f), 1f, 0.4f, default),
        };

        static readonly Color[] PlinthPlates =
        {
            new(0.44f, 0.29f, 0.18f), new(0.56f, 0.57f, 0.58f), new(0.66f, 0.52f, 0.24f), new(0.6f, 0.72f, 0.82f),
        };

        const string PlinthPlateName = "M_Plinth_Plate", DiamondName = "M_Diamond", LitSuffix = "_Lit";

        static readonly Dictionary<Material, Material> kitLook = new();
        static readonly Material[] plinthPlate = new Material[4];
        static Material diamond;

        static string KitName(Material m)
        {
            string name = m.name.Replace(" (Instance)", "").Trim();
            int dot = name.IndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
        }

        static Material Diamond(Material from)
        {
            if (diamond) return diamond;
            var shader = Resources.Load<Shader>("Shaders/TrophyDiamond");
            if (shader && shader.isSupported) return diamond = new Material(shader) { name = DiamondName + LitSuffix };
            diamond = new Material(from) { name = DiamondName + LitSuffix };
            if (diamond.HasProperty("_BaseColor")) diamond.SetColor("_BaseColor", new Color(0.8f, 0.9f, 1f));
            if (diamond.HasProperty("_Metallic")) diamond.SetFloat("_Metallic", 0.6f);
            if (diamond.HasProperty("_Smoothness")) diamond.SetFloat("_Smoothness", 0.97f);
            return diamond;
        }

        static void KitLook(Renderer r)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (!m) continue;
                if (!kitLook.TryGetValue(m, out var made) || !made)
                {
                    string name = KitName(m);
                    made = m;
                    if (name == DiamondName) made = Diamond(m);
                    else if (KitMaterials.TryGetValue(name, out var look))
                    {
                        made = new Material(m) { name = name + LitSuffix };
                        bool textured = made.HasProperty("_BaseMap") && made.GetTexture("_BaseMap");
                        if (made.HasProperty("_BaseColor")) made.SetColor("_BaseColor", textured || look.flat == default ? look.colour : look.flat);
                        if (made.HasProperty("_Metallic")) made.SetFloat("_Metallic", look.metal);
                        if (made.HasProperty("_Smoothness")) made.SetFloat("_Smoothness", look.smooth);
                    }
                    kitLook[m] = made;
                }
                mats[i] = made;
            }
            r.sharedMaterials = mats;
        }

        /// <summary>Tests: every trophy on the shelf, earned or not.</summary>
        public void ShowAllTrophies(bool on)
        {
            showAllTrophies = on;
            RefreshTrophies();
        }

        /// <summary>Earned ones get their trophy, the rest a bare plinth.</summary>
        public void RefreshTrophies()
        {
            foreach (var s in trophySlots)
            {
                bool earned = showAllTrophies || Achievements.IsEarned(s.achievement);
                if (earned && !s.trophy)
                {
                    s.trophy = MakeTrophy(s.achievement, s.slot);
                    var crystal = new List<Renderer>();
                    if (diamond)
                        foreach (var r in s.trophy.GetComponentsInChildren<Renderer>(true))
                            if (Array.IndexOf(r.sharedMaterials, diamond) >= 0) crystal.Add(r);
                    s.crystal = crystal.ToArray();
                }
                if (!earned && !s.plinth) s.plinth = MakePlinth(s.achievement.Tier, s.slot);
                if (s.trophy) s.trophy.SetActive(earned);
                if (s.plinth) s.plinth.SetActive(!earned);
            }
        }

        GameObject Place(GameObject model, Transform slot)
        {
            var go = Instantiate(model, slot, false);
            go.SetActive(true);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        GameObject MakeTrophy(Achievements.Achievement a, Transform slot)
        {
            if (trophyModels.TryGetValue((a.Kind, a.Tier), out var model)) return Place(model, slot);
            return MenuGarageGraybox.Trophy(a.Kind, a.Tier, slot);
        }

        GameObject MakePlinth(TrophyTier tier, Transform slot)
        {
            if (!plinthModel) return MenuGarageGraybox.Plinth(slot);
            var go = Place(plinthModel, slot);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || mats[i].name != PlinthPlateName + LitSuffix) continue;
                    ref var plate = ref plinthPlate[(int)tier];
                    if (!plate)
                    {
                        plate = new Material(mats[i]) { name = PlinthPlateName + "_" + tier };
                        if (plate.HasProperty("_BaseColor")) plate.SetColor("_BaseColor", PlinthPlates[(int)tier]);
                    }
                    mats[i] = plate;
                }
                r.sharedMaterials = mats;
            }
            return go;
        }

        public Vector3 ShelfFacing => transform.TransformDirection(shelfFacing);

        bool TrophyBounds(int index, out Bounds bounds)
        {
            var s = trophySlots[index];
            var shown = s.trophy && s.trophy.activeSelf ? s.trophy : s.plinth;
            bounds = new Bounds(s.slot.position + Vector3.up * 0.1f, Vector3.zero);
            if (!shown) return false;
            var renderers = shown.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return true;
        }

        /// <summary>The middle of a trophy (or its plinth) on its slot.</summary>
        public Vector3 TrophyPoint(int index)
        {
            TrophyBounds(index, out var b);
            return b.center;
        }

        public void TrophyCamera(int index, out Vector3 position, out Quaternion rotation)
        {
            TrophyBounds(index, out var b);
            Vector3 p = b.center;
            Vector3 f = ShelfFacing;
            Vector3 side = Vector3.Cross(Vector3.up, f);
            // the tall ones from a step further back
            float back = 0.78f * Mathf.Clamp(b.size.y / 0.32f, 1f, 1.35f);
            position = p + f * back + Vector3.up * 0.1f + side * 0.12f;
            rotation = Quaternion.LookRotation(p - position);
        }

        /// <summary>The whole shelf in frame.</summary>
        public void ShelfCamera(float fov, float aspect, out Vector3 position, out Quaternion rotation)
        {
            if (CameraPair("StatsWall", out position, out var aim))
            {
                rotation = Quaternion.LookRotation(aim - position);
                return;
            }
            var shelf = Node("Hot_Stats");
            Bounds b;
            if (trophySlots.Count > 0)
            {
                b = new Bounds(trophySlots[0].slot.position, Vector3.zero);
                foreach (var s in trophySlots) b.Encapsulate(s.slot.position + Vector3.up * 0.3f);
                b.Encapsulate(b.min - Vector3.up * 0.05f);
            }
            else b = shelf ? BoundsOf(shelf) : new Bounds(transform.position, Vector3.one);
            Vector3 f = ShelfFacing;
            Vector3 side = Vector3.Cross(Vector3.up, f);
            float width = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float dist = Mathf.Max(b.size.y * 0.5f / (tan * 0.82f), width * 0.5f / (tan * Mathf.Max(0.5f, aspect) * 0.86f));
            Vector3 c = b.center;
            position = c + f * dist + Vector3.up * 0.2f;
            rotation = Quaternion.LookRotation(c - position);
        }

        /// <summary>A spotlight on one trophy (-1 none), amount 0..1. A diamond gets a whiter, wider, stronger one.</summary>
        public void SetTrophySpot(int index, float amount)
        {
            spotTarget = index >= 0 ? Mathf.Clamp01(amount) : 0f;
            if (index < 0 || index >= trophySlots.Count) return;
            spotSlot = index;
            bool top = trophySlots[index].achievement.Tier == TrophyTier.Diamond;
            Vector3 p = TrophyPoint(index);
            Vector3 from = p + ShelfFacing * 1.1f + Vector3.up * 1.4f;
            trophySpot.transform.SetPositionAndRotation(from, Quaternion.LookRotation(p - from));
            trophySpot.color = top ? new Color(0.92f, 0.96f, 1f) : new Color(1f, 0.93f, 0.8f);
            trophySpot.spotAngle = top ? 27f : 22f;
            spotPeak = top ? 20f : 14f;
        }

        /// <summary>The trophy being looked at (-1 none): cut crystal glints a little under the eye.</summary>
        public void SetTrophyGlint(int index) => glintSlot = index;

        void UpdateTrophySpot(float dt)
        {
            if (!trophySpot) return;
            spotAmount = Mathf.MoveTowards(spotAmount, spotTarget, dt / 0.35f);
            trophySpot.enabled = spotAmount > 0.001f;
            trophySpot.intensity = spotPeak * Smooth(spotAmount);
            for (int i = 0; i < trophySlots.Count; i++)
            {
                var s = trophySlots[i];
                if (s.crystal == null || s.crystal.Length == 0) continue;
                float want = Mathf.Max(i == spotSlot ? spotAmount : 0f, i == glintSlot ? 0.4f : 0f);
                if (s.sparkle == want) continue;
                s.sparkle = Mathf.MoveTowards(s.sparkle, want, dt / 0.5f);
                sparkleBlock ??= new MaterialPropertyBlock();
                sparkleBlock.SetFloat(SparkleId, s.sparkle);
                foreach (var r in s.crystal)
                    if (r) r.SetPropertyBlock(s.sparkle > 0f ? sparkleBlock : null);
            }
        }

        // ---- the car's detail shots ----

        /// <summary>A close car shot (CarFront, CarSide, CarRear, CarWheel, CarRoof): the art's camera, else one placed round the car.</summary>
        public void CarShot(string name, out Vector3 position, out Quaternion rotation)
        {
            if (CameraPair(name, out position, out var target))
            {
                rotation = Quaternion.LookRotation(target - position);
                return;
            }
            Vector3 lift = CarLift.position;
            Vector3 fwd = Flat(CarLift.forward, Vector3.forward);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 up = Vector3.up;
            switch (name)
            {
                case "CarFront":
                    position = lift + fwd * 4.4f + right * 1.5f + up * 1.2f;
                    target = lift + up * 0.6f + fwd * 0.5f;
                    break;
                case "CarEngine":
                    // down onto the bonnet
                    position = lift + fwd * 3.5f + right * 1.5f + up * 2.05f;
                    target = lift + fwd * 1.05f + up * 0.9f;
                    break;
                case "CarEngineRear":
                    position = lift - fwd * 3.5f - right * 1.7f + up * 2.05f;
                    target = lift - fwd * 1.1f + up * 0.85f;
                    break;
                case "CarSide":
                    position = lift + right * 4.6f + fwd * 0.6f + up * 1.35f;
                    target = lift + up * 0.55f;
                    break;
                case "CarRear":
                    // from behind, on the left: the trolley jack stands in the way on the right
                    position = lift - fwd * 4.1f - right * 2.3f + up * 1.45f;
                    target = lift - fwd * 0.9f + up * 0.62f;
                    break;
                case "CarWheel":
                {
                    Vector3 wheel = lift + fwd * 1.3f - right * 0.85f + up * 0.35f;
                    var car = parked ? parked.transform : null;
                    var w = car ? FindChild(car, "Wheel_FL", "wheel-front-left") : null;
                    if (w) wheel = w.position;
                    position = wheel - right * 1.55f + fwd * 0.55f + up * 0.3f;
                    target = wheel;
                    break;
                }
                case "CarWheelRight":
                {
                    // the editor's wheel shot, on the side its overview looks at
                    Vector3 wheel = lift + fwd * 1.3f + right * 0.85f + up * 0.35f;
                    var car = parked ? parked.transform : null;
                    var w = car ? FindChild(car, "Wheel_FR", "wheel-front-right") : null;
                    if (w) wheel = w.position;
                    position = wheel + right * 1.55f + fwd * 0.55f + up * 0.3f;
                    target = wheel;
                    break;
                }
                case "CarOverview":
                {
                    // the whole car from its front right, three quarters, a little above: room for a marker on every part
                    float reach = ParkedBounds(out var b) ? Mathf.Clamp(b.size.magnitude * 1.12f, 4.4f, 7f) : 5.2f;
                    target = lift + up * 0.55f - fwd * 0.1f;
                    position = target + (fwd * 0.72f + right * 0.62f + up * 0.3f).normalized * reach;
                    break;
                }
                default: // CarRoof
                    position = lift - fwd * 2.4f + right * 1.6f + up * 3.1f;
                    target = lift + up * 1.15f + fwd * 0.2f;
                    break;
            }
            rotation = Quaternion.LookRotation(target - position);
        }

        /// <summary>Hat shot: the art's roof camera raised until the car and hat fit the upper frame.</summary>
        public void HatShot(float fov, out Vector3 position, out Quaternion rotation)
        {
            CarShot("CarRoof", out position, out rotation);
            if (!ParkedBounds(out var b)) return;
            Vector3 fwd = rotation * Vector3.forward, up = rotation * Vector3.up;
            float k = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 0.78f;
            float u = up.y, w = fwd.y;
            float raise = 0f;
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, b.max.y + 0.05f, i < 2 ? b.min.z : b.max.z) - position;
                float y0 = Vector3.Dot(corner, up), z0 = Vector3.Dot(corner, fwd);
                // after a raise d: y = y0 - d u, z = z0 - d w; wanted y <= k z
                float denom = u - k * w;
                if (denom > 0.01f) raise = Mathf.Max(raise, (y0 - k * z0) / denom);
            }
            position += Vector3.up * Mathf.Clamp(raise, 0f, 1.5f);
        }

        /// <summary>The parked car as drawn, hat and all.</summary>
        public bool ParkedBounds(out Bounds b)
        {
            b = default;
            var car = parked ? parked.transform : null;
            if (!car) return false;
            bool any = false;
            foreach (var r in car.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is not (MeshRenderer or SkinnedMeshRenderer) || LampLight(r.transform, car)) continue;
                if (!any) b = r.bounds;
                else b.Encapsulate(r.bounds);
                any = true;
            }
            return any;
        }

        // the lamps' light shafts reach metres ahead of the car: never part of its size
        static bool LampLight(Transform t, Transform car)
        {
            for (; t && t != car; t = t.parent)
                if (t.name is "LampLight" or "LampFlare") return true;
            return false;
        }

        static Transform FindChild(Transform root, params string[] names)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                foreach (var n in names)
                    if (string.Equals(t.name, n, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }
    }
}
