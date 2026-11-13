using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Controls
{
    /// <summary>
    /// The gamepad's buttons that do two things (task G-02; UI_HUD_PLAN 12): a short tap one, held the other.
    /// <list type="bullet">
    /// <item>Select: a tap (let go within <see cref="HoldSeconds"/>) puts the car back (reset); held, the match table
    /// shows, and letting go then does not reset.</item>
    /// <item>D-pad up: a tap switches the headlights; held (or with the right stick pushed while it is down), the
    /// emote wheel opens and letting go picks the emote the right stick points at.</item>
    /// </list>
    /// Read by anyone any number of times a frame; worked out once a frame.
    /// </summary>
    public static class PadInput
    {
        public const float HoldSeconds = 0.3f;
        const float StickPick = 0.5f;

        static int frame = -1;
        static float selectDownAt = -1f, upDownAt = -1f;
        static bool selectTap, selectLong, upTap, upLong, upLetGoLong;

        /// <summary>The pad is what the player uses now (its glyphs are drawn, its menus navigated).</summary>
        public static bool Active => Gamepad.current != null && InputDeviceWatcher.Current != InputScheme.Keyboard;

        /// <summary>Select let go after a short press, this frame: reset.</summary>
        public static bool SelectTapped
        {
            get
            {
                Refresh();
                return selectTap;
            }
        }

        /// <summary>Select held past a tap: the match table.</summary>
        public static bool SelectHeld
        {
            get
            {
                Refresh();
                return selectLong;
            }
        }

        /// <summary>D-pad up let go after a short press, this frame: the headlights.</summary>
        public static bool UpTapped
        {
            get
            {
                Refresh();
                return upTap;
            }
        }

        /// <summary>D-pad up held past a tap (or with the right stick pushed): the emote wheel is open.</summary>
        public static bool UpHeld
        {
            get
            {
                Refresh();
                return upLong;
            }
        }

        /// <summary>D-pad up let go after the wheel was open, this frame: pick what the stick points at.</summary>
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
