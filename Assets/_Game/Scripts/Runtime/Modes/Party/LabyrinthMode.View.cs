using CarParty.Cameras;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The labyrinth's three views, cycled with the camera key: from above with north up, from above turning with the
    /// car, from behind the car (that one looks round with the mouse). Fair whichever is picked: all stay under the wall tops</summary>
    public partial class LabyrinthMode
    {
        public enum MazeView { Above, Turning, Behind }

        const int Views = 3;
        const string ViewKey = "maze.view";
        const float BehindBack = 5.2f, BehindUp = 2.5f, BehindFov = 66f;
        const float BehindFocus = 1.2f, BehindLowest = 2f, BehindHighest = 65f; // the lens over the floor at rest, and how far the mouse tilts it (degrees)

        MazeView view;
        bool viewRead;
        Transform viewOf;
        float viewYaw, viewYawSpeed, viewAt = -1f;

        public MazeView View
        {
            get
            {
                if (viewRead) return view;
                viewRead = true;
                return view = (MazeView)Mathf.Clamp(PlayerPrefs.GetInt(ViewKey, 0), 0, Views - 1);
            }
            set
            {
                view = value;
                viewRead = true;
                PlayerPrefs.SetInt(ViewKey, (int)value);
            }
        }

        public override bool NextCameraView()
        {
            View = (MazeView)(((int)View + 1) % Views);
            viewOf = null;
            return true;
        }

        public override string CameraViewName => Localization.Loc.T(ViewNameKey);

        string ViewNameKey => View switch
        {
            MazeView.Turning => "hud.maze.view.turning",
            MazeView.Behind => "hud.maze.view.behind",
            _ => "hud.maze.view.above",
        };

        public override bool CameraTurns => View == MazeView.Behind;

        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            if (!target || !InMazeArea(target.position)) return base.CameraPose(target, out position, out rotation, out fieldOfView);
            Vector3 ahead = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            float heading = ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ahead).eulerAngles.y : viewYaw;
            // another car, another view or a pause: no swing round from the old heading
            if (viewOf != target || Time.time - viewAt > 0.5f)
            {
                viewYaw = heading;
                viewYawSpeed = 0f;
            }
            else viewYaw = Mathf.SmoothDampAngle(viewYaw, heading, ref viewYawSpeed, View == MazeView.Behind ? 0.16f : 0.28f);
            viewOf = target;
            viewAt = Time.time;

            if (View != MazeView.Behind)
            {
                // right over the car: moved back it would end up inside a wall
                position = new Vector3(target.position.x, center.y + cameraHeight, target.position.z);
                rotation = Quaternion.Euler(cameraPitch, View == MazeView.Turning ? viewYaw : 0f, 0f);
                fieldOfView = cameraFieldOfView;
                return true;
            }
            // the mouse swings the lens round the car
            float rest = Mathf.Atan2(BehindUp - BehindFocus, BehindBack) * Mathf.Rad2Deg;
            float tilt = Mathf.Clamp(rest + CameraLook.x, BehindLowest, BehindHighest);
            var facing = Quaternion.Euler(0f, viewYaw + CameraLook.y, 0f);
            Vector3 focus = target.position + Vector3.up * BehindFocus;
            Vector3 back = facing * Quaternion.Euler(tilt, 0f, 0f) * Vector3.back;
            float wanted = new Vector2(BehindUp - BehindFocus, BehindBack).magnitude;
            position = focus + back * CameraOcclusion.ClearDistance(focus, back, wanted);
            position.y = Mathf.Min(position.y, center.y + wallHeight - 0.5f);
            // looks past the car down the way; from higher up, at the car
            float past = 5f * (1f - Mathf.InverseLerp(rest, BehindHighest, tilt));
            rotation = Quaternion.LookRotation(target.position + facing * Vector3.forward * past + Vector3.up * 0.7f - position);
            fieldOfView = BehindFov;
            return true;
        }
    }
}
