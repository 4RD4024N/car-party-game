using CarParty.Modes;
using CarParty.Players;
using UnityEngine;

namespace CarParty.UI
{
    public partial class GameUI
    {
        float showroomAngle;
        // the open room's camera: round your own car wherever it stands, so the paint and parts you pick show on it
        bool roomOrbit;
        float roomOrbitAngle;
        Vector3 roomOrbitAt, roomOrbitLook;
        // turned by hand (the right button held) the car's own slow turn waits a while
        const float RoomTurnRest = 6f, RoomPitch = 18f;
        float roomPitch = RoomPitch, roomTurnedAt = float.NegativeInfinity;
        // how far the camera looks aside, in degrees, so the car stands in the middle of what the plates leave free
        float roomFrame;

        void HookShowroom()
        {
            LobbyShowroom.Entered += OnShowroomEntered;
            LobbyShowroom.Left += OnShowroomLeft;
        }

        void UnhookShowroom()
        {
            LobbyShowroom.Entered -= OnShowroomEntered;
            LobbyShowroom.Left -= OnShowroomLeft;
        }

        void OnShowroomEntered()
        {
            showroomAngle = 200f;
            menuOpen = true;
            if (!roomGarageOpen) ToggleRoomGarage();
        }

        void OnShowroomLeft()
        {
            if (roomGarageOpen) ToggleRoomGarage();
            menuOpen = false;
        }

        // a drag turns the camera round the car, all the way; left alone it goes round slowly by itself
        bool TurnRoomCar(ref float angle, float dt, float speed)
        {
            carTurn.Clear();
            if (ReadCarDrag(true, out var turn))
            {
                angle += turn.x;
                roomPitch = Mathf.Clamp(roomPitch + turn.y, CarTurn.Lowest, CarTurn.Highest);
                roomTurnedAt = Time.unscaledTime;
                return true;
            }
            if (Time.unscaledTime - roomTurnedAt < RoomTurnRest) return false;
            angle += dt * speed;
            roomPitch = Mathf.Lerp(roomPitch, RoomPitch, 1f - Mathf.Exp(-dt));
            return false;
        }

        static Vector3 InFrontOfWalls(Vector3 focus, Vector3 wanted, NetworkPlayer local, float radius, float nearest)
        {
            var toCamera = wanted - focus;
            float reach = toCamera.magnitude;
            foreach (var hit in Physics.SphereCastAll(focus, radius, toCamera.normalized, reach, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(local.transform) && hit.distance > 0f) reach = Mathf.Min(reach, hit.distance - 0.1f);
            return focus + toCamera.normalized * Mathf.Max(nearest, reach);
        }

        // where across the screen the car stands: the middle, moved clear of the right column; under another drawer
        // (the players' list out on the left) the middle of the gap between the two
        float RoomFrameAngle(Camera cam)
        {
            float width = roomPanel.layout.width, height = roomPanel.layout.height;
            if (editorInRoom)
            {
                // the car's editor: only its choices are up, down the right side
                float left = editorPlate.layout.xMin;
                if (!(width > 1f && height > 1f && left > 1f)) return roomFrame;
                return Mathf.Atan((width - left) * 0.5f / (height * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad))) * Mathf.Rad2Deg;
            }
            var right = roomDrawerOpen ? roomDrawer : roomSummary;
            float free = right.layout.xMin, taken = roomLeft.layout.xMax;
            if (!(width > 1f && height > 1f && right.layout.width > 1f && taken > 1f)) return roomFrame;
            float at = (taken + free) * 0.5f;
            return Mathf.Atan((width * 0.5f - at) / (height * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad))) * Mathf.Rad2Deg;
        }

        void FrameRoom(Transform cam, Quaternion look, float dt)
        {
            roomFrame = Mathf.Lerp(roomFrame, RoomFrameAngle(chaseCamera.GetComponent<Camera>()), 1f - Mathf.Exp(-dt / 0.25f));
            cam.rotation = Quaternion.LookRotation(look * Quaternion.AngleAxis(roomFrame, Vector3.up) * Vector3.forward, Vector3.up);
        }

        // the camera's rotation without the look aside
        Quaternion UnframedRotation(Transform cam) => Quaternion.LookRotation(cam.rotation * Quaternion.AngleAxis(-roomFrame, Vector3.up) * Vector3.forward, Vector3.up);

        bool UpdateShowroomCamera()
        {
            if (!LobbyShowroom.LocalInside) return UpdateRoomCamera();
            roomOrbit = false;
            if (view != View.Room || !menuOpen || !roomGarageOpen)
            {
                LobbyShowroom.Current.Leave();
                return false;
            }
            var local = NetworkPlayer.Local;
            if (!local || !chaseCamera) return false;
            chaseCamera.enabled = false;
            var cam = chaseCamera.transform;
            float dt = Time.unscaledDeltaTime;
            if (RoomShotActive)
            {
                UpdateRoomShot(local, cam, dt);
                return true;
            }
            roomShotOn = false;
            roomShot = null;
            Vector3 before = cam.position;
            Quaternion turnedBefore = UnframedRotation(cam);
            bool dragged = TurnRoomCar(ref showroomAngle, dt, 12f);
            Vector3 focus = local.transform.position + Vector3.up * 0.75f;
            // keep inside the showroom, pulled in front of a wall (its glass has an unseen one)
            var wanted = InFrontOfWalls(focus, focus + Quaternion.Euler(roomPitch, showroomAngle, 0f) * new Vector3(0f, 0f, -5.5f), local, 0.3f, 1.5f);
            // eased, so coming back from a part's shot doesn't snap
            float k = 1f - Mathf.Exp(-dt / (dragged ? 0.05f : 0.25f));
            cam.position = Vector3.Lerp(before, wanted, k);
            var turned = Quaternion.LookRotation(focus - (dragged ? cam.position : wanted), Vector3.up);
            FrameRoom(cam, Quaternion.Slerp(turnedBefore, turned, dragged ? 1f - Mathf.Exp(-dt / 0.03f) : k), dt);
            Fx.ModeGrading.FocusOn(focus);
            return true;
        }

        // a garage part just changed: the camera goes to it (the main menu garage's shots, put round your own car) for a while
        const float RoomShotHold = 8f;
        string roomShot;
        float roomShotUntil;
        Vector3 roomShotAt, roomShotLook;
        bool roomShotOn;
        // the side of the car the shot is on, kept while it lasts (turned by hand the camera may cross to the other)
        float roomShotSide;
        string roomShotSideOf;

        /// <summary>CarFront, CarSide, CarRear, CarWheel, CarRoof or CarLow (the ground under the sill, for the neon).</summary>
        void FocusRoomShot(string shot)
        {
            if (shot != roomShot) carTurn.Return();
            roomShot = shot;
            roomShotUntil = Time.unscaledTime + RoomShotHold;
        }

        bool RoomShotActive => roomShot != null && Time.unscaledTime < roomShotUntil && roomDrawerOpen && roomTab == RoomTab.Garage;

        // the shot round the car, in world space
        static void RoomShotPose(string shot, NetworkPlayer local, float side, out Vector3 position, out Vector3 target)
        {
            var t = local.Car ? local.Car.transform : local.transform;
            var b = local.Car ? local.Car.BodyBounds : new Bounds(Vector3.up * 0.7f, new Vector3(1.9f, 1.4f, 4.4f));
            float halfW = b.extents.x, halfL = b.extents.z, ground = b.min.y - 0.2f, z = b.center.z;
            Vector3 p, aim;
            switch (shot)
            {
                case "CarFront":
                    p = new Vector3(side * (halfW + 0.6f), ground + 1.2f, z + halfL + 2.2f);
                    aim = new Vector3(0f, ground + 0.6f, z + halfL * 0.25f);
                    break;
                case "CarEngine":
                    p = new Vector3(side * (halfW + 0.3f), ground + 2.1f, z + halfL + 1.3f);
                    aim = new Vector3(0f, ground + 0.95f, z + halfL * 0.45f);
                    break;
                case "CarEngineRear":
                    p = new Vector3(side * (halfW + 0.3f), ground + 2.1f, z - halfL - 1.3f);
                    aim = new Vector3(0f, ground + 0.9f, z - halfL * 0.5f);
                    break;
                case "CarSide":
                    p = new Vector3(side * (halfW + 3.6f), ground + 1.35f, z + 0.6f);
                    aim = new Vector3(0f, ground + 0.55f, z);
                    break;
                case "CarRear":
                    p = new Vector3(side * (halfW + 1f), ground + 1.4f, z - halfL - 2.1f);
                    aim = new Vector3(0f, ground + 0.6f, z - halfL * 0.3f);
                    break;
                case "CarLow":
                    p = new Vector3(side * (halfW + 3.2f), ground + 0.55f, z + 0.9f);
                    aim = new Vector3(side * 0.3f, ground + 0.15f, z);
                    break;
                case "CarWheel":
                {
                    var wheel = new Vector3(side * halfW * 0.92f, ground + 0.35f, z + halfL * 0.62f);
                    p = wheel + new Vector3(side * 1.55f, 0.3f, 0.55f);
                    aim = wheel;
                    break;
                }
                default: // CarRoof
                    p = new Vector3(side * 1.6f, ground + b.size.y + 1.9f, z - halfL - 0.4f);
                    aim = new Vector3(0f, b.max.y - 0.3f, z + 0.2f);
                    break;
            }
            position = t.TransformPoint(p);
            target = t.TransformPoint(aim);
        }

        // eases to the part's shot, turned round the car by hand from there
        void UpdateRoomShot(NetworkPlayer local, Transform cam, float dt)
        {
            var car = local.Car ? local.Car.transform : local.transform;
            if (!roomShotOn || roomShotSideOf != roomShot)
            {
                roomShotSide = Vector3.Dot(cam.position - car.position, car.right) >= 0f ? 1f : -1f;
                roomShotSideOf = roomShot;
            }
            RoomShotPose(roomShot, local, roomShotSide, out var wanted, out var target);
            Vector3 middle = car.position + Vector3.up * 0.7f;
            bool dragged = ReadCarDrag(true, out var turn);
            if (dragged)
            {
                carTurn.Add(turn, wanted, middle);
                roomShotUntil = Mathf.Max(roomShotUntil, Time.unscaledTime + RoomShotHold);
            }
            carTurn.Ease(dt);
            carTurn.Apply(middle, ref wanted, ref target);
            if (!roomShotOn)
            {
                roomShotOn = true;
                roomShotAt = cam.position;
                roomShotLook = cam.position + UnframedRotation(cam) * Vector3.forward * Vector3.Distance(cam.position, target);
            }
            // pulled in front of walls, as the orbit is
            wanted = InFrontOfWalls(target, wanted, local, 0.25f, 1.2f);
            float k = 1f - Mathf.Exp(-dt / (dragged ? 0.05f : 0.3f));
            roomShotAt = Vector3.Lerp(roomShotAt, wanted, k);
            roomShotLook = Vector3.Lerp(roomShotLook, target, k);
            cam.position = roomShotAt;
            FrameRoom(cam, Quaternion.LookRotation(roomShotLook - roomShotAt, Vector3.up), dt);
            Fx.ModeGrading.FocusOn(target);
        }

        bool UpdateRoomCamera()
        {
            var local = NetworkPlayer.Local;
            if (view != View.Room || !menuOpen || !local || !chaseCamera)
            {
                roomOrbit = false;
                roomShotOn = false;
                roomShot = null;
                roomFrame = 0f;
                roomTurnedAt = float.NegativeInfinity;
                return false;
            }
            var cam = chaseCamera.transform;
            Vector3 focus = local.transform.position + Vector3.up * 0.8f;
            float dt = Time.unscaledDeltaTime;
            if (RoomShotActive)
            {
                chaseCamera.enabled = false;
                UpdateRoomShot(local, cam, dt);
                // the orbit picks up from here when the shot ends
                roomOrbit = false;
                return true;
            }
            roomShotOn = false;
            roomShot = null;
            bool snapOrbit = false;
            if (!roomOrbit)
            {
                // picked up from where the camera was if already near the car; if coming from afar (entering lobby / another map), snap right beside the car
                roomOrbit = true;
                var from = cam.position - focus;
                snapOrbit = from.sqrMagnitude > 22f * 22f;
                roomOrbitAngle = snapOrbit ? local.transform.eulerAngles.y + 35f : Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg + 180f;
                roomOrbitAt = cam.position;
                roomPitch = snapOrbit ? RoomPitch : Mathf.Clamp(Mathf.Asin(from.normalized.y) * Mathf.Rad2Deg, CarTurn.Lowest, CarTurn.Highest);
                roomOrbitLook = cam.position + UnframedRotation(cam) * Vector3.forward * Vector3.Distance(cam.position, focus);
            }
            chaseCamera.enabled = false;
            bool dragged = TurnRoomCar(ref roomOrbitAngle, dt, 9f);
            // pulled in front of walls (the pit's bay walls, the showroom's glass)
            var wanted = InFrontOfWalls(focus, focus + Quaternion.Euler(roomPitch, roomOrbitAngle, 0f) * new Vector3(0f, 0f, -6.7f), local, 0.3f, 1.5f);
            if (snapOrbit)
            {
                roomOrbitAt = wanted;
                roomOrbitLook = focus;
            }
            else
            {
                roomOrbitAt = Vector3.Lerp(roomOrbitAt, wanted, 1f - Mathf.Exp(-dt / (dragged ? 0.05f : 0.2f)));
                // eased too, so coming back from a part's shot doesn't snap the view
                roomOrbitLook = Vector3.Lerp(roomOrbitLook, focus, 1f - Mathf.Exp(-dt / 0.25f));
            }
            cam.position = roomOrbitAt;
            FrameRoom(cam, Quaternion.LookRotation(roomOrbitLook - roomOrbitAt, Vector3.up), dt);
            Fx.ModeGrading.FocusOn(focus);
            return true;
        }
    }
}
