using CarParty.Fx;
using UnityEngine;

namespace CarParty.Cities.Game
{
    // in a file of its own, as every component a prefab keeps must be

    /// <summary>Lamps that flash by turns: a patrol car's bar, a road works sign.</summary>
    [DisallowMultipleComponent]
    public class CityBlink : MonoBehaviour
    {
        [SerializeField] GameObject one, two;
        [SerializeField] float period = 1f;
        int shown = -1;

        public void Set(GameObject first, GameObject second, float seconds) => (one, two, period) = (first, second, seconds);

        void Update()
        {
            float t = Mathf.Repeat(PortClock.Now / Mathf.Max(0.1f, period), 1f);
            int now = t < 0.5f ? 0 : 1;
            if (now == shown) return;
            shown = now;
            if (one) one.SetActive(now == 0);
            if (two) two.SetActive(now == 1);
        }
    }
}
