using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Controls
{
    /// <summary>
    /// Gamepad buttons with a tap and a hold action: Select (tap resets, hold shows the match table) and D-pad up
    /// (tap toggles headlights, hold opens the emote wheel). Worked out once a frame.
    /// </summary>
    public static class PadInput
    {
        public const float HoldSeconds = 0.3f;
        const float StickPick = 0.5f;

        static int frame = -1;
        static float selectDownAt = -1f, upDownAt = -1f;
        static bool selectTap, selectLong, upTap, upLong, upLetGoLong;

        public static bool Active => Gamepad.current != null && InputDeviceWatcher.Current != InputScheme.Keyboard;

        public static bool SelectTapped
        {
            get
            {
                Refresh();
                return selectTap;
            }
        }

        public static bool SelectHeld
        {
            get
            {
                Refresh();
                return selectLong;
            }
        }

        public static bool UpTapped
        {
            get
            {
                Refresh();
                return upTap;
            }
        }

        public static bool UpHeld
        {
            get
            {
                Refresh();
                return upLong;
            }
        }

        public static bool UpLetGoAfterHold
        {
            get
            {
                Refresh();
                return upLetGoLong;
            }
        }

        /// <summary>Where the right stick points: 0 up, 1 right, 2 down, 3 left; -1 not pushed far enough.</summary>
        public static int RightStickQuarter
        {
            get
            {
                var pad = Gamepad.current;
                if (pad == null) return -1;
                Vector2 stick = pad.rightStick.ReadValue();
                if (stick.magnitude < StickPick) return -1;
                if (Mathf.Abs(stick.y) >= Mathf.Abs(stick.x)) return stick.y > 0f ? 0 : 2;
                return stick.x > 0f ? 1 : 3;
            }
        }

        static void Refresh()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            selectTap = upTap = upLetGoLong = false;
            var pad = Gamepad.current;
            if (pad == null)
            {
                selectDownAt = upDownAt = -1f;
                selectLong = upLong = false;
                return;
            }
            float now = Time.unscaledTime;

            var select = pad.selectButton;
            if (select.wasPressedThisFrame) selectDownAt = now;
            selectLong = select.isPressed && selectDownAt >= 0f && now - selectDownAt >= HoldSeconds;
            if (select.wasReleasedThisFrame)
            {
                selectTap = selectDownAt >= 0f && now - selectDownAt < HoldSeconds;
                selectDownAt = -1f;
            }

            var up = pad.dpad.up;
            if (up.wasPressedThisFrame) upDownAt = now;
            bool wasLong = upLong;
            upLong = up.isPressed && upDownAt >= 0f && (now - upDownAt >= HoldSeconds || RightStickQuarter >= 0);
            if (up.wasReleasedThisFrame)
            {
                upLetGoLong = wasLong;
                upTap = !wasLong && upDownAt >= 0f;
                upDownAt = -1f;
                upLong = false;
            }
        }
    }
}
