using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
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
        // the whole row stays in frame: the lens widens up to this, then the camera steps back
        const float MaxFov = 62f, CarHalfLength = 2.6f;
        // left alone this long, the camera wanders round the pit in slow shots, cut to cut; any input brings it back
        const float IdleDelay = 10f, ShotTime = 7f, CinemaFov = 38f;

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
        readonly List<int> centreOut = new();
        readonly List<NetworkPlayer> seated = new();
        readonly List<Renderer> hidden = new();
        Transform workshop;
        Camera cam;
        Vector3 shotPosition;
        Quaternion shotRotation;
        float shotFov, drawer;
        bool active;
        float rescan;
        float idleTime, shotTime;
        int shotKind = -1, shotCar, shotSeed;
        bool cinema, cut;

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
            StepIdle(dt);
            if (cinema) PlaceCinema(dt);
            else PlaceCamera(drawerOpen, dt);
            Show(layer, !cinema);
            if (!cinema) PlacePlates();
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
            idleTime = 0f;
            cinema = false;
            shotKind = -1;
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

            // your car in the middle box, the others from there outwards (left one first), free boxes at the ends
            centreOut.Clear();
            for (int i = 0; i < count; i++) centreOut.Add(i);
            float middle = (count - 1) * 0.5f;
            centreOut.Sort((a, b) =>
            {
                float da = Mathf.Abs(a - middle), db = Mathf.Abs(b - middle);
                return da != db ? da.CompareTo(db) : b.CompareTo(a);
            });
            seated.Clear();
            for (int i = 0; i < count; i++) seated.Add(null);
            int next = 0;
            foreach (var p in players)
                if (p && p == NetworkPlayer.Local && next < count) seated[centreOut[next++]] = p;
            foreach (var p in players)
                if (p && p != NetworkPlayer.Local && next < count) seated[centreOut[next++]] = p;

            for (int i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];
                var player = seated[i];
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

        static bool AnyInput()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.anyKey.isPressed) return true;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 1f || mouse.scroll.ReadValue().sqrMagnitude > 0f
                || mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)) return true;
            var pad = Gamepad.current;
            if (pad == null) return false;
            if (pad.leftStick.ReadValue().sqrMagnitude > 0.04f || pad.rightStick.ReadValue().sqrMagnitude > 0.04f
                || pad.leftTrigger.ReadValue() > 0.2f || pad.rightTrigger.ReadValue() > 0.2f) return true;
            return pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonNorth.isPressed || pad.buttonWest.isPressed
                || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || pad.startButton.isPressed || pad.selectButton.isPressed
                || pad.dpad.ReadValue().sqrMagnitude > 0.1f || pad.leftStickButton.isPressed || pad.rightStickButton.isPressed;
        }

        void StepIdle(float dt)
        {
            if (AnyInput())
            {
                idleTime = 0f;
                if (cinema)
                {
                    // straight back to the row, no glide through the cars
                    cinema = false;
                    cut = true;
                }
                return;
            }
            idleTime += dt;
            if (!cinema && idleTime >= IdleDelay)
            {
                cinema = true;
                shotKind = -1;
            }
        }

        int Occupied(int pick)
        {
            int n = 0;
            for (int i = 0; i < boxes.Count; i++) if (boxes[i].root) n++;
            if (n == 0) return boxes.Count / 2;
            pick = ((pick % n) + n) % n;
            for (int i = 0; i < boxes.Count; i++)
                if (boxes[i].root && pick-- == 0) return i;
            return 0;
        }

        // slow shots round the pit, a hard cut between them: along the row, round one car, low in from the lane, high and wide
        void PlaceCinema(float dt)
        {
            int count = Mathf.Max(1, boxes.Count);
            shotTime += dt;
            if (shotKind < 0 || shotTime >= ShotTime)
            {
                shotKind = (shotKind + 1) % 5;
                shotTime = 0f;
                shotSeed++;
                shotCar = Occupied(shotSeed * 7 + 3);
                cut = true;
            }
            float t = Mathf.SmoothStep(0f, 1f, shotTime / ShotTime);
            float halfRow = (count - 1) * 0.5f * BoxSpacing;
            Vector3 car = workshop.InverseTransformPoint(BoxPosition(shotCar, count));
            float dir = shotSeed % 2 == 0 ? 1f : -1f;
            Vector3 at, look;
            switch (shotKind)
            {
                case 0: // along the row at bumper height
                {
                    float x = Mathf.Lerp(-halfRow - 3f, halfRow + 3f, dir > 0f ? t : 1f - t);
                    at = new Vector3(x, 1.2f, BoxZ - 7.5f);
                    look = new Vector3(x + dir * 2.5f, 0.7f, BoxZ);
                    break;
                }
                case 1:
                case 3: // round one car, the lane side
                {
                    float a = Mathf.Lerp(-55f, 15f, t) * dir * Mathf.Deg2Rad;
                    at = car + new Vector3(Mathf.Sin(a) * 6f, 1.5f, -Mathf.Cos(a) * 6f);
                    look = car + Vector3.up * 0.6f;
                    break;
                }
                case 2: // low, in from the lane towards one car
                {
                    at = car + new Vector3(dir * 1.2f, 0.55f, Mathf.Lerp(-15f, -8.5f, t));
                    look = car + Vector3.up * 0.7f;
                    break;
                }
                default: // high and wide, drifting across
                {
                    float x = Mathf.Lerp(-6f, 6f, dir > 0f ? t : 1f - t);
                    at = new Vector3(x, 9f, BoxZ - 25f);
                    look = new Vector3(x * 0.3f, 0.5f, BoxZ);
                    break;
                }
            }
            var position = workshop.TransformPoint(at);
            var rotation = Quaternion.LookRotation(workshop.TransformPoint(look) - position, Vector3.up);
            float k = cut ? 1f : 1f - Mathf.Exp(-dt / 0.25f);
            cut = false;
            shotPosition = Vector3.Lerp(shotPosition, position, k);
            shotRotation = Quaternion.Slerp(shotRotation, rotation, k);
            shotFov = Mathf.Lerp(shotFov, CinemaFov, k);
            CameraDirector.Set(shotPosition, shotRotation, shotFov);
            cam.transform.SetPositionAndRotation(shotPosition, shotRotation);
            cam.fieldOfView = shotFov;
        }

        // The chase camera keeps the camera (GameUI turns it back on every frame); CameraDirector is how a staged shot
        // borrows it. The pose is also put on the camera now so the plates project with the frame that is drawn.
        void PlaceCamera(bool drawerOpen, float dt)
        {
            float k = 1f - Mathf.Exp(-dt / CameraEase);
            drawer = Mathf.Lerp(drawer, drawerOpen ? 1f : 0f, k);
            float back = CameraBack + DrawerBack * drawer;
            // every box in frame: the row's half length over the share of the half width that is free (the drawer
            // takes the right ~40%); the lens widens first, then the camera steps back
            float halfRow = (Mathf.Max(1, boxes.Count) - 1) * 0.5f * BoxSpacing + CarHalfLength;
            float free = Mathf.Lerp(0.9f, 0.55f, drawer);
            float aspect = Mathf.Max(0.5f, cam.aspect);
            float tanWanted = halfRow / (free * back);
            float fov = Mathf.Clamp(2f * Mathf.Atan(tanWanted / aspect) * Mathf.Rad2Deg, CameraFov, MaxFov);
            float tanH = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspect;
            back = Mathf.Max(back, halfRow / (free * tanH));
            float height = CameraHeight * back / CameraBack;
            // the row's middle lands DrawerSide (of the half width) left of centre when the drawer is open
            float halfWidth = back * tanH;
            float side = DrawerSide * halfWidth * drawer;
            var position = workshop.TransformPoint(new Vector3(side, height, BoxZ - back));
            var look = workshop.TransformPoint(new Vector3(side, LookHeight, BoxZ));
            var rotation = Quaternion.LookRotation(look - position, Vector3.up);
            // first frame straight there: the chase view gives no useful path to ease along
            if (cut || Vector3.Distance(shotPosition, position) > 60f) k = 1f;
            cut = false;
            shotPosition = Vector3.Lerp(shotPosition, position, k);
            shotRotation = Quaternion.Slerp(shotRotation, rotation, k);
            shotFov = Mathf.Lerp(shotFov, fov, k);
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
