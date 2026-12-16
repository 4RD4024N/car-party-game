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
        Vector3 roomOrbitAt;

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
            showroomAngle += Time.unscaledDeltaTime * 12f;
            Vector3 focus = local.transform.position + Vector3.up * 0.75f;
            var cam = chaseCamera.transform;
            var wanted = focus + Quaternion.Euler(0f, showroomAngle, 0f) * new Vector3(0f, 1.9f, -5.2f);
            cam.position = wanted;
            cam.LookAt(focus);
            wanted += cam.right * 1.4f;
            // keep inside the showroom, pulled in front of a wall (its glass has an unseen one)
            var toCamera = wanted - focus;
            float reach = toCamera.magnitude;
            foreach (var hit in Physics.SphereCastAll(focus, 0.3f, toCamera.normalized, reach, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(local.transform) && hit.distance > 0f) reach = Mathf.Min(reach, hit.distance - 0.1f);
            wanted = focus + toCamera.normalized * Mathf.Max(1.5f, reach);
            cam.position = wanted;
            Fx.ModeGrading.FocusOn(focus);
            return true;
        }

        bool UpdateRoomCamera()
        {
            var local = NetworkPlayer.Local;
            if (view != View.Room || !menuOpen || !local || !chaseCamera)
            {
                roomOrbit = false;
                return false;
            }
            var cam = chaseCamera.transform;
            Vector3 focus = local.transform.position + Vector3.up * 0.8f;
            float dt = Time.unscaledDeltaTime;
            if (!roomOrbit)
            {
                // picked up from where the chase camera was, behind the car
                roomOrbit = true;
                var from = cam.position - focus;
                roomOrbitAngle = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg + 180f;
                roomOrbitAt = cam.position;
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
            roomOrbitAt = Vector3.Lerp(roomOrbitAt, wanted, 1f - Mathf.Exp(-dt / 0.2f));
            cam.position = roomOrbitAt;
            cam.rotation = Quaternion.LookRotation(focus + look * Vector3.right * (roomDrawerOpen ? 1.8f : 0f) - roomOrbitAt, Vector3.up);
            Fx.ModeGrading.FocusOn(focus);
            return true;
        }
    }
}
