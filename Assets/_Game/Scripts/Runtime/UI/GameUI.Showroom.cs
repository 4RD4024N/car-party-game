using CarParty.Modes;
using CarParty.Players;
using UnityEngine;

namespace CarParty.UI
{
    public partial class GameUI
    {
        // ================= The lobby's showroom =================
        // Driving onto its pad takes the car in (LobbyShowroom): the room panel opens on the garage and the camera
        // circles the car on its platform. Closing the garage, another tab, hiding the panel or a match starting takes
        // it back out.

        float showroomAngle;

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

        /// <summary>
        /// Each frame while the local car is in the showroom: out again once the garage isn't what the panel shows;
        /// otherwise the camera circles the car (it sits left of the panel). True while it does.
        /// </summary>
        bool UpdateShowroomCamera()
        {
            if (!LobbyShowroom.LocalInside) return false;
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
            // Kept inside the showroom: pulled in front of a wall (its glass has an unseen one) when the circle meets it.
            var toCamera = wanted - focus;
            float reach = toCamera.magnitude;
            foreach (var hit in Physics.SphereCastAll(focus, 0.3f, toCamera.normalized, reach, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(local.transform) && hit.distance > 0f) reach = Mathf.Min(reach, hit.distance - 0.1f);
            wanted = focus + toCamera.normalized * Mathf.Max(1.5f, reach);
            cam.position = wanted;
            return true;
        }
    }
}
