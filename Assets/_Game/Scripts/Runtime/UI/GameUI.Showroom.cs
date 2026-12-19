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
            Quaternion turnedBefore = cam.rotation;
            showroomAngle += dt * 12f;
            Vector3 focus = local.transform.position + Vector3.up * 0.75f;
            var wanted = focus + Quaternion.Euler(0f, showroomAngle, 0f) * new Vector3(0f, 1.9f, -5.2f);
            cam.position = wanted;
            cam.LookAt(focus);
            var turned = cam.rotation;
            wanted += cam.right * 1.4f;
            // keep inside the showroom, pulled in front of a wall (its glass has an unseen one)
            var toCamera = wanted - focus;
            float reach = toCamera.magnitude;
            foreach (var hit in Physics.SphereCastAll(focus, 0.3f, toCamera.normalized, reach, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(local.transform) && hit.distance > 0f) reach = Mathf.Min(reach, hit.distance - 0.1f);
            wanted = focus + toCamera.normalized * Mathf.Max(1.5f, reach);
            // eased, so coming back from a part's shot doesn't snap
            float k = 1f - Mathf.Exp(-dt / 0.25f);
            cam.position = Vector3.Lerp(before, wanted, k);
            cam.rotation = Quaternion.Slerp(turnedBefore, turned, k);
            Fx.ModeGrading.FocusOn(focus);
            return true;
        }

        // a garage part just changed: the camera goes to it (the main menu garage's shots, put round your own car) for a while
        const float RoomShotHold = 8f;
        string roomShot;
        float roomShotUntil;
        Vector3 roomShotAt, roomShotLook;
        bool roomShotOn;

        /// <summary>CarFront, CarSide, CarRear, CarWheel, CarRoof or CarLow (the ground under the sill, for the neon).</summary>
        void FocusRoomShot(string shot)
        {
            roomShot = shot;
            roomShotUntil = Time.unscaledTime + RoomShotHold;
        }

        bool RoomShotActive => roomShot != null && Time.unscaledTime < roomShotUntil && roomDrawerOpen && roomTab == RoomTab.Garage;

        // the shot round the car, in world space; the side is the one the camera is already on
        static void RoomShotPose(string shot, NetworkPlayer local, Vector3 camera, out Vector3 position, out Vector3 target)
        {
            var t = local.Car ? local.Car.transform : local.transform;
            var b = local.Car ? local.Car.BodyBounds : new Bounds(Vector3.up * 0.7f, new Vector3(1.9f, 1.4f, 4.4f));
            float halfW = b.extents.x, halfL = b.extents.z, ground = b.min.y - 0.2f, z = b.center.z;
            float side = Vector3.Dot(camera - t.position, t.right) >= 0f ? 1f : -1f;
            Vector3 p, aim;
            switch (shot)
            {
                case "CarFront":
                    p = new Vector3(side * (halfW + 0.6f), ground + 1.2f, z + halfL + 2.2f);
                    aim = new Vector3(0f, ground + 0.6f, z + halfL * 0.25f);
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

        // eases to the part's shot; the drawer takes the right of the screen, so the frame slides right and the car sits left
        void UpdateRoomShot(NetworkPlayer local, Transform cam, float dt)
        {
            RoomShotPose(roomShot, local, roomShotOn ? roomShotAt : cam.position, out var wanted, out var target);
            if (!roomShotOn)
            {
                roomShotOn = true;
                roomShotAt = cam.position;
                roomShotLook = cam.position + cam.forward * Vector3.Distance(cam.position, target);
            }
            var look = Quaternion.LookRotation(target - wanted, Vector3.up);
            Vector3 shift = look * Vector3.right * (Vector3.Distance(wanted, target) * 0.28f);
            wanted += shift;
            target += shift;
            // pulled in front of walls, as the orbit is
            var toCamera = wanted - target;
            float reach = toCamera.magnitude;
            foreach (var hit in Physics.SphereCastAll(target, 0.25f, toCamera.normalized, reach, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(local.transform) && hit.distance > 0f) reach = Mathf.Min(reach, hit.distance - 0.1f);
            wanted = target + toCamera.normalized * Mathf.Max(1.2f, reach);
            float k = 1f - Mathf.Exp(-dt / 0.3f);
            roomShotAt = Vector3.Lerp(roomShotAt, wanted, k);
            roomShotLook = Vector3.Lerp(roomShotLook, target, k);
            cam.position = roomShotAt;
            cam.rotation = Quaternion.LookRotation(roomShotLook - roomShotAt, Vector3.up);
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
                roomOrbitLook = cam.position + cam.forward * Vector3.Distance(cam.position, focus);
            }
            chaseCamera.enabled = false;
            roomOrbitAngle += dt * 9f;
            var wanted = focus + Quaternion.Euler(0f, roomOrbitAngle, 0f) * new Vector3(0f, 2.1f, -6.4f);
            var look = Quaternion.LookRotation(focus - wanted, Vector3.up);
            // the drawer takes the right of the screen: the car sits left of it
            if (roomDrawerOpen) wanted += look * Vector3.right * 1.8f;
            // pulled in front of walls (the pit's bay walls, the showroom's glass)
            var toCamera = wanted - focus;
            float reach = toCamera.magnitude;
            foreach (var hit in Physics.SphereCastAll(focus, 0.3f, toCamera.normalized, reach, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(local.transform) && hit.distance > 0f) reach = Mathf.Min(reach, hit.distance - 0.1f);
            wanted = focus + toCamera.normalized * Mathf.Max(1.5f, reach);
            Vector3 targetLook = focus + look * Vector3.right * (roomDrawerOpen ? 1.8f : 0f);
            if (snapOrbit)
            {
                roomOrbitAt = wanted;
                roomOrbitLook = targetLook;
            }
            else
            {
                roomOrbitAt = Vector3.Lerp(roomOrbitAt, wanted, 1f - Mathf.Exp(-dt / 0.2f));
                // eased too, so coming back from a part's shot doesn't snap the view
                roomOrbitLook = Vector3.Lerp(roomOrbitLook, targetLook, 1f - Mathf.Exp(-dt / 0.25f));
            }
            cam.position = roomOrbitAt;
            cam.rotation = Quaternion.LookRotation(roomOrbitLook - roomOrbitAt, Vector3.up);
            Fx.ModeGrading.FocusOn(focus);
            return true;
        }
    }
}
