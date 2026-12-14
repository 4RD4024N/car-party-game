using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The room seen as the lobby's pit: while the room menu is open the camera stands on the pit lane looking at the
    /// workshop, every player's chosen car waits in its own box in their paint, a plate over it with the name that goes
    /// green on ready. Client-side only: the show cars are plain bodies, the real cars are hidden meanwhile.
    /// </summary>
    public class LobbyPitShow
    {
        const string InfieldName = "LobbyInfield", WorkshopName = "Workshop";
        // boxes along the pit lane in front of the workshop (its local frame: x along the row, -z towards the lane;
        // the workshop's front is at z -8)
        const float BoxSpacing = 3.6f, BoxZ = -12f, BoxAngle = 12f;
        // the pit shot: out on the lane, square on to the row, every box the same size
        const float CameraHeight = 5.2f, CameraBack = 23f, LookHeight = 0.9f;
        const float CameraFov = 42f, CameraEase = 0.35f;
        // with the drawer open (the right ~40% of the screen) the camera steps back and to the right, so the row
        // sits in the free left part
        const float DrawerBack = 6f, DrawerSide = 0.4f;

        class Box
        {
            public Transform root;
            public Material material;
            public int model = -1;
            public Color paint;
            public VisualElement plate;
            public Label slot, name, tag;
            public Vector3 plateAt;
        }

        readonly VisualElement layer;
        readonly List<Box> boxes = new();
        readonly List<Renderer> hidden = new();
        Transform workshop;
        Camera cam;
        Vector3 shotPosition;
        Quaternion shotRotation;
        float shotFov, drawer;
        bool active;
        float rescan;

        public LobbyPitShow(VisualElement uiRoot)
        {
            layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.AddToClassList("pit-plates");
            uiRoot.Add(layer);
        }

        public bool Active => active;

        /// <summary>Every frame: on while the room menu is open in a lobby that has the pit.</summary>
        public void Tick(bool want, IReadOnlyList<NetworkPlayer> players, int maxPlayers, CarModelLibrary library, bool drawerOpen, float dt)
        {
            if (want && !workshop) workshop = FindWorkshop();
            want &= workshop && library && Camera.main;
            if (want != active)
            {
                if (want) Begin();
                else End();
            }
            if (!active) return;

            FillBoxes(players, Mathf.Max(maxPlayers, players.Count), library);
            HideRealCars(players, dt);
            PlaceCamera(drawerOpen, dt);
            PlacePlates();
        }

        static Transform FindWorkshop()
        {
            var infield = GameObject.Find(InfieldName);
            return infield ? infield.transform.Find(WorkshopName) ?? FindDeep(infield.transform, WorkshopName) : null;
        }

        static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found) return found;
            }
            return null;
        }

        void Begin()
        {
            active = true;
            cam = Camera.main;
            // eased from where the camera is; the first frame jumps if that is far off
            shotPosition = cam.transform.position;
            shotRotation = cam.transform.rotation;
            shotFov = cam.fieldOfView;
            drawer = 0f;
            Show(layer, true);
            rescan = 0f;
        }

        void End()
        {
            active = false;
            foreach (var box in boxes) Clear(box, true);
            boxes.Clear();
            foreach (var r in hidden)
                if (r) r.enabled = true;
            hidden.Clear();
            // CameraDirector lets go by itself a frame after the last Set: the chase camera picks the car up again
            Show(layer, false);
        }

        public void Dispose()
        {
            if (active) End();
            layer.RemoveFromHierarchy();
        }

        Vector3 BoxPosition(int index, int count)
        {
            float x = (index - (count - 1) * 0.5f) * BoxSpacing;
            return workshop.TransformPoint(new Vector3(x, 0f, BoxZ));
        }

        void FillBoxes(IReadOnlyList<NetworkPlayer> players, int count, CarModelLibrary library)
        {
            count = Mathf.Clamp(count, 1, 16);
            while (boxes.Count > count)
            {
                Clear(boxes[^1], true);
                boxes.RemoveAt(boxes.Count - 1);
            }
            while (boxes.Count < count) boxes.Add(NewBox());

            for (int i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];
                var player = i < players.Count ? players[i] : null;
                if (!player)
                {
                    Clear(box, false);
                    SetPlate(box, i, Loc.T("room.pit.free"), null, false, false, Color.clear);
                    box.plateAt = BoxPosition(i, count) + Vector3.up * 1.2f;
                    continue;
                }
                int model = Mathf.Clamp(player.CarModel, 0, library.Count - 1);
                var paint = player.Color;
                if (box.model != model || box.paint != paint || !box.root) Spawn(box, library, model, paint, BoxPosition(i, count), i);
                bool you = player == NetworkPlayer.Local;
                SetPlate(box, i, player.DisplayName, player.IsReady ? Loc.T("room.pit.ready") : null, player.IsReady, you, paint);
            }
        }

        Box NewBox()
        {
            var box = new Box { plate = new VisualElement { pickingMode = PickingMode.Ignore } };
            box.plate.AddToClassList("pit-plate");
            box.slot = new Label { pickingMode = PickingMode.Ignore };
            box.slot.AddToClassList("pit-plate-slot");
            box.name = new Label { pickingMode = PickingMode.Ignore };
            box.name.AddToClassList("pit-plate-name");
            box.tag = new Label { pickingMode = PickingMode.Ignore };
            box.tag.AddToClassList("pit-plate-tag");
            box.plate.Add(box.slot);
            box.plate.Add(box.name);
            box.plate.Add(box.tag);
            layer.Add(box.plate);
            return box;
        }

        static void SetPlate(Box box, int index, string name, string tag, bool ready, bool you, Color paint)
        {
            string slot = (index + 1).ToString();
            if (box.slot.text != slot) box.slot.text = slot;
            if (box.name.text != name) box.name.text = name;
            box.tag.text = tag ?? string.Empty;
            Show(box.tag, tag != null);
            box.plate.EnableInClassList("pit-plate--ready", ready);
            box.plate.EnableInClassList("pit-plate--you", you);
            box.plate.EnableInClassList("pit-plate--free", paint.a <= 0f);
            box.slot.style.backgroundColor = paint.a > 0f ? paint : new StyleColor(StyleKeyword.Null);
        }

        void Spawn(Box box, CarModelLibrary library, int model, Color paint, Vector3 at, int index)
        {
            Clear(box, false);
            var ground = Ground(at);
            // alternate a little left and right, the way cars are left in a pit
            float angle = (index % 2 == 0 ? 1f : -1f) * BoxAngle;
            var facing = Quaternion.LookRotation(-workshop.forward, Vector3.up) * Quaternion.Euler(0f, angle, 0f);
            var root = new GameObject("PitShowCar").transform;
            root.SetPositionAndRotation(ground, facing);
            CarVisuals.SpawnShowBody(library, model, paint, root, out _, out var material);
            // stand the body on the ground whatever its pivot
            var bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (any) root.position += Vector3.up * (ground.y - bounds.min.y);
            box.root = root;
            box.material = material;
            box.model = model;
            box.paint = paint;
            box.plateAt = ground + Vector3.up * ((any ? bounds.size.y : 1.4f) + 0.7f);
        }

        Vector3 Ground(Vector3 at)
        {
            // the pit's own slab, not a car that is standing there
            // from just over a car's roof: the workshop's canopy may reach out over the box
            // RaycastAll is unordered: the highest hit that is not a car
            var best = at;
            float top = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * 2.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.point.y > top && !hit.collider.GetComponentInParent<CarController>())
                {
                    top = hit.point.y;
                    best = hit.point;
                }
            return best;
        }

        static void Clear(Box box, bool plate)
        {
            if (box.root) Object.Destroy(box.root.gameObject);
            if (box.material) Object.Destroy(box.material);
            box.root = null;
            box.material = null;
            box.model = -1;
            if (plate) box.plate.RemoveFromHierarchy();
        }

        // the players' real cars stand in for nothing here: hidden while the show is on, rechecked as cars come and go
        void HideRealCars(IReadOnlyList<NetworkPlayer> players, float dt)
        {
            rescan -= dt;
            if (rescan > 0f) return;
            rescan = 0.5f;
            foreach (var player in players)
            {
                if (!player) continue;
                foreach (var r in player.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    r.enabled = false;
                    hidden.Add(r);
                }
            }
        }

        // The chase camera keeps the camera (GameUI turns it back on every frame); CameraDirector is how a staged shot
        // borrows it. The pose is also put on the camera now so the plates project with the frame that is drawn.
        void PlaceCamera(bool drawerOpen, float dt)
        {
            float k = 1f - Mathf.Exp(-dt / CameraEase);
            drawer = Mathf.Lerp(drawer, drawerOpen ? 1f : 0f, k);
            float back = CameraBack + DrawerBack * drawer;
            // the row's middle lands DrawerSide (of the half width) left of centre when the drawer is open
            float halfWidth = back * Mathf.Tan(CameraFov * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            float side = DrawerSide * halfWidth * drawer;
            var position = workshop.TransformPoint(new Vector3(side, CameraHeight, BoxZ - back));
            var look = workshop.TransformPoint(new Vector3(side, LookHeight, BoxZ));
            var rotation = Quaternion.LookRotation(look - position, Vector3.up);
            // first frame straight there: the chase view gives no useful path to ease along
            if (Vector3.Distance(shotPosition, position) > 60f) k = 1f;
            shotPosition = Vector3.Lerp(shotPosition, position, k);
            shotRotation = Quaternion.Slerp(shotRotation, rotation, k);
            shotFov = Mathf.Lerp(shotFov, CameraFov, k);
            CameraDirector.Set(shotPosition, shotRotation, shotFov);
            cam.transform.SetPositionAndRotation(shotPosition, shotRotation);
            cam.fieldOfView = shotFov;
        }

        void PlacePlates()
        {
            var panel = layer.panel;
            if (panel == null) return;
            foreach (var box in boxes)
            {
                var screen = cam.WorldToScreenPoint(box.plateAt);
                bool visible = screen.z > 0f;
                Show(box.plate, visible);
                if (!visible) continue;
                var p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, box.plateAt, cam);
                box.plate.style.left = p.x;
                box.plate.style.top = p.y;
            }
        }

        static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
