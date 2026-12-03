using CarParty.Modes;
using CarParty.Players;
using UnityEngine;

namespace CarParty.UI
{
    public partial class GameUI
    {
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
            // keep inside the showroom, pulled in front of a wall (its glass has an unseen one)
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
