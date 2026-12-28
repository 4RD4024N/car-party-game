namespace CarParty.Modes
{
    /// <summary>One key, two uses: a tap swaps the power-ups, holding it throws away the one in hand.</summary>
    public class ItemKey
    {
        public enum Does { Nothing, Swap, Discard }

        /// <summary>A press shorter than the first is a tap; held for the second (seconds), the power-up goes.</summary>
        public const float Tap = 0.3f, Hold = 0.8f;

        bool down, spoiled;
        float time;
        WeaponType item;

        /// <summary>How near the power-up is to being thrown away, 0 .. 1 (0 while it may still be a tap).</summary>
        public float Progress => down && !spoiled && time > Tap ? (time - Tap) / (Hold - Tap) : 0f;

        /// <summary>Forgets the press under way; the key has to be let go first.</summary>
        public void Cancel() => down = false;

        /// <param name="pressed">Went down this frame.</param>
        /// <param name="held">Is down.</param>
        /// <param name="inHand">The power-up in hand now: only the one there when the key went down is thrown away.</param>
        public Does Update(bool pressed, bool held, WeaponType inHand, float dt)
        {
            if (pressed)
            {
                (down, spoiled, time, item) = (true, inHand == WeaponType.None, 0f, inHand);
                if (held) return Does.Nothing;
            }
            if (!down) return Does.Nothing;
            if (!held)
            {
                down = false;
                return time < Tap ? Does.Swap : Does.Nothing;
            }
            time += dt;
            if (inHand != item) spoiled = true;
            if (spoiled || time < Hold) return Does.Nothing;
            down = false;
            return Does.Discard;
        }
    }
}
