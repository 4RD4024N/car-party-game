using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Gantry crane over the drift course: carries a container across and back, in its own space (span along x, course along z).</summary>
    public class PortCraneHoist : MonoBehaviour
    {
        public const float Side = 14.3f, High = 18f, Low = 2.85f, CableTop = 22.4f, ContainerHeight = 2.59f;
        const float Lower = 4f, Grab = 1f, Raise = 4f, Travel = 7f, Rest = 7f;
        public static float Half => Lower + Grab + Raise + Travel + Lower + Grab + Raise + Rest;

        [SerializeField] Transform trolley, spreader, container;
        [SerializeField] Transform[] cables = System.Array.Empty<Transform>();
        [SerializeField] float offset;

        public void Configure(Transform trolley, Transform spreader, Transform container, Transform[] cables, float offset)
        {
            this.trolley = trolley;
            this.spreader = spreader;
            this.container = container;
            this.cables = cables;
            this.offset = offset;
        }

        void Update() => Show(PortClock.Now + offset);

        public void Show(float time)
        {
            if (!trolley || !spreader || !container) return;
            int round = Mathf.FloorToInt(time / Half);
            float u = time - round * Half;
            float from = round % 2 == 0 ? Side : -Side, to = -from;

            float x = from, y = High;
            bool carried = false;
            float k = u;
            if ((k -= Lower) < 0f) y = Mathf.Lerp(High, Low, Ease(1f + k / Lower));
            else if ((k -= Grab) < 0f) y = Low;
            else if ((k -= Raise) < 0f) { y = Mathf.Lerp(Low, High, Ease(1f + k / Raise)); carried = true; }
            else if ((k -= Travel) < 0f) { x = Mathf.Lerp(from, to, Ease(1f + k / Travel)); carried = true; }
            else if ((k -= Lower) < 0f) { x = to; y = Mathf.Lerp(High, Low, Ease(1f + k / Lower)); carried = true; }
            else if ((k -= Grab) < 0f) { x = to; y = Low; }
            else if ((k -= Raise) < 0f) { x = to; y = Mathf.Lerp(Low, High, Ease(1f + k / Raise)); }
            else x = to;

            trolley.localPosition = new Vector3(x, CableTop, 0f);
            spreader.localPosition = new Vector3(x, y, 0f);
            foreach (var cable in cables)
                if (cable) cable.localScale = new Vector3(1f, CableTop - y, 1f);
            // on the ground where set down (or picked up), else under the spreader
            bool landed = !carried && u > Lower + Grab;
            container.localPosition = carried ? new Vector3(x, y - ContainerHeight * 0.5f, 0f)
                : new Vector3(landed ? to : from, ContainerHeight * 0.5f, 0f);
        }

        static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
    }
}
