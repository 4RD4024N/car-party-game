using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Forklift shuttling a load between the ends of its run (along z, 0 to length), there and back forever.</summary>
    public class PortShuttle : MonoBehaviour
    {
        public const float Reach = 1.45f;
        const float Lift = 1.5f, Back = 2f, Turn = 2.5f, Lower = 1.5f, Wait = 2.5f, BackOff = 3f, Speed = 3f, Carry = 0.35f;

        [SerializeField] Transform forklift, carriage, load;
        [SerializeField] float length = 24f, offset;

        float Drive => (length - Reach * 2f - BackOff) / Speed;
        float Half => Lift + Back + Turn + Drive + Lower + Wait;

        public void Configure(Transform forklift, Transform carriage, Transform load, float length, float offset)
        {
            this.forklift = forklift;
            this.carriage = carriage;
            this.load = load;
            this.length = length;
            this.offset = offset;
        }

        void Update() => Show(PortClock.Now + offset);

        public void Show(float time)
        {
            if (!forklift || !load) return;
            int round = Mathf.FloorToInt(time / Half);
            float u = time - round * Half;
            // every other round from the far end back: d direction of the load, p start, q end
            bool back = round % 2 == 1;
            float d = back ? -1f : 1f, p = back ? length : 0f, q = back ? 0f : length;

            // starts facing the load at p (heading -d), middle Reach short of it
            float centre = p + d * Reach, lift = 0.05f;
            bool carried = true;
            float k = u;
            if ((k -= Lift) < 0f) lift = Mathf.Lerp(0.05f, Carry, Ease(1f + k / Lift));
            else if ((k -= Back) < 0f) { lift = Carry; centre += d * BackOff * Ease(1f + k / Back); }
            else if ((k -= Turn) < 0f) { lift = Carry; centre += d * BackOff; }
            else if ((k -= Drive) < 0f) { lift = Carry; centre = Mathf.Lerp(p + d * (Reach + BackOff), q - d * Reach, Ease(1f + k / Drive)); }
            else if ((k -= Lower) < 0f) { centre = q - d * Reach; lift = Mathf.Lerp(Carry, 0.05f, Ease(1f + k / Lower)); }
            else { centre = q - d * Reach; carried = false; }

            // faces the load first, turns about on the spot after backing off
            float facingLoad = d > 0f ? 180f : 0f;
            float yaw = facingLoad - 180f * Ease((u - Lift - Back) / Turn);
            forklift.SetLocalPositionAndRotation(new Vector3(0f, 0f, centre), Quaternion.Euler(0f, yaw, 0f));
            if (carriage) carriage.localPosition = new Vector3(carriage.localPosition.x, lift, carriage.localPosition.z);
            Vector3 forks = forklift.localPosition + forklift.localRotation * Vector3.forward * Reach;
            load.SetLocalPositionAndRotation(carried ? new Vector3(forks.x, lift, forks.z) : new Vector3(0f, 0f, q), forklift.localRotation);
        }

        static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
    }
}
