using CarParty.Fx;
using UnityEngine;

namespace CarParty.Cities.Game
{
    // moving things of the city's streets. Nothing is sent: lights go by the clock everybody shares (PortClock), gates by the cars every machine sees.

    /// <summary>Traffic lights over one arm of a crossing. Arms with the same turn go together; every crossing starts its round at another time.</summary>
    [DisallowMultipleComponent]
    public class CitySignal : MonoBehaviour
    {
        const float Green = 9f, Amber = 2f, Clear = 1.5f, Turn = Green + Amber + Clear;

        [SerializeField] GameObject red, amber, green;
        [SerializeField] int turn;
        [SerializeField] float offset;
        int shown = -1;

        public void Lenses(GameObject r, GameObject a, GameObject g) => (red, amber, green) = (r, a, g);

        /// <summary>The plan's number: its turn in the lowest bit, the crossing above it.</summary>
        public void Setup(int variant)
        {
            turn = variant % 2;
            offset = variant / 2 * 7.3f;
            Show(turn == 0 ? 2 : 0);
        }

        /// <summary>0 red, 1 amber, 2 green, 3 red and amber.</summary>
        public static int At(float time, int turn, float offset)
        {
            float t = Mathf.Repeat(time + offset - turn * Turn, Turn * 2f);
            return t < Green ? 2 : t < Green + Amber ? 1 : t > Turn * 2f - 1f ? 3 : 0;
        }

        /// <summary>Run down: no light at all until it stands again.</summary>
        public void Out(bool down)
        {
            enabled = !down;
            Show(down ? Dark : At(PortClock.Now, turn, offset));
        }

        const int Dark = 4;

        void Update() => Show(At(PortClock.Now, turn, offset));

        void Show(int phase)
        {
            if (phase == shown) return;
            shown = phase;
            if (red) red.SetActive(phase is 0 or 3);
            if (amber) amber.SetActive(phase is 1 or 3);
            if (green) green.SetActive(phase == 2);
        }
    }
}
