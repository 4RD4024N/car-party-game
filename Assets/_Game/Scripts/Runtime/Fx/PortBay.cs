using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A loading bay in the drift port's yards, played over and over on its own clock (scenery, nothing networked): a
    /// flatbed truck drives out of its shed's front door and round to the loading spot beside the shed; a forklift
    /// brings the loads out of the shed's side door one by one, lifts each over the bed and sets it down; loaded, the
    /// truck drives on round and back into the shed by its back door, where it is unloaded out of sight - and out it
    /// comes again empty. Built by the editor (DriftPortBuilder), which lays the shed and the vehicles out in this bay's
    /// own space to match the numbers here.
    /// </summary>
    public class PortBay : MonoBehaviour
    {
        // The truck's round, in the bay's own metres: out of the shed northward, a right-hand U-turn, south past the
        // loading spot, another U-turn and back into the shed from the south.
        public const float Lane = 16f, Turn = 8f, North = 20f, South = -20f, InShed = -4f;
        public static readonly float RoundLength = (North - InShed) + Mathf.PI * Turn + (North - South) + Mathf.PI * Turn + (InShed - South);
        /// <summary>Where along the round the truck stops to be loaded: on the lane, level with the shed's middle.</summary>
        public static readonly float StopAt = (North - InShed) + Mathf.PI * Turn + North;

        /// <summary>
        /// The loads on the truck's bed, in the truck's own metres (its middle the round's point): along the side the
        /// forklift comes to (the truck stops heading south, so its left), where its forks reach.
        /// </summary>
        public static readonly Vector3[] Slots = { new(SlotSide, BedTop, -3.3f), new(SlotSide, BedTop, -1.1f), new(SlotSide, BedTop, 1.1f) };
        const float SlotSide = 0.55f;
        public const float BedTop = 1.3f;
        /// <summary>The forklift's load sits this far ahead of its middle.</summary>
        public const float Reach = 1.45f;

        const float DriveIn = 16f, Trip = 13f, DriveOut = 14f;
        public static float Cycle => DriveIn + Slots.Length * Trip + DriveOut;

        [SerializeField] Transform truck, forklift, carriage;
        [SerializeField] Transform[] loads = System.Array.Empty<Transform>();
        [Tooltip("Seconds into the round at the start, so the bays don't all move together.")]
        [SerializeField] float offset;

        void Update() => Show(PortClock.Now + offset);

        /// <summary>Everything where it is <paramref name="time"/> seconds into the bay's rounds.</summary>
        public void Show(float time)
        {
            if (!truck || !forklift) return;
            float c = Mathf.Repeat(time, Cycle);
            float loading = c - DriveIn;

            float s = c < DriveIn ? Ease(c / DriveIn) * StopAt
                : loading < Slots.Length * Trip ? StopAt
                : StopAt + Ease((loading - Slots.Length * Trip) / DriveOut) * (RoundLength - StopAt);
            Along(s, out Vector3 at, out Vector3 heading);
            truck.SetLocalPositionAndRotation(at, Quaternion.LookRotation(heading));

            // The forklift: on a trip for one load, or waiting inside the side door with the next.
            int trip = loading >= 0f ? Mathf.FloorToInt(loading / Trip) : -1;
            float u = trip >= 0 && trip < Slots.Length ? loading - trip * Trip : -1f;
            int slot = Mathf.Clamp(trip < 0 ? 0 : trip, 0, Slots.Length - 1);
            float laneZ = SlotZ(slot);
            ForkliftAt(u, out float loadX, out float lift);
            forklift.localPosition = new Vector3(loadX - Reach, 0f, laneZ);
            forklift.localRotation = Quaternion.LookRotation(Vector3.right);
            if (carriage) carriage.localPosition = new Vector3(carriage.localPosition.x, lift, carriage.localPosition.z);

            for (int k = 0; k < loads.Length && k < Slots.Length; k++)
            {
                var load = loads[k];
                if (!load) continue;
                // In the shed (unloaded there, or not brought out yet), on the forks, or on the bed.
                bool onForks = trip == k && u >= 0f && u < 9f;
                bool onBed = trip > k || (trip == k && u >= 9f);
                bool shown = onForks || onBed;
                if (load.gameObject.activeSelf != shown) load.gameObject.SetActive(shown);
                if (onForks) load.SetLocalPositionAndRotation(new Vector3(loadX, lift, laneZ), Quaternion.identity);
                else if (onBed) load.SetLocalPositionAndRotation(at + Quaternion.LookRotation(heading) * Slots[k], Quaternion.LookRotation(heading));
            }
        }

        // Where a slot of the truck stopped at the loading spot is, across the lane.
        static float SlotZ(int k)
        {
            Along(StopAt, out Vector3 at, out Vector3 heading);
            return (at + Quaternion.LookRotation(heading) * Slots[k]).z;
        }

        // One trip (u seconds in; before or after: waiting in the shed): out with the load low, up over the bed, in,
        // down onto it, back out, forks down, back into the shed.
        static void ForkliftAt(float u, out float loadX, out float lift)
        {
            const float inside = 2.5f, near = Lane - 2.2f, over = Lane - SlotSide, clear = Lane - 3.4f;
            const float low = 0.3f, high = BedTop + 0.15f, rest = 0.05f;
            if (u < 0f) { loadX = inside; lift = rest; }
            else if (u < 1.5f) { loadX = inside; lift = Mathf.Lerp(rest, low, Ease(u / 1.5f)); }
            else if (u < 5f) { loadX = Mathf.Lerp(inside, near, Ease((u - 1.5f) / 3.5f)); lift = low; }
            else if (u < 6.5f) { loadX = near; lift = Mathf.Lerp(low, high, Ease((u - 5f) / 1.5f)); }
            else if (u < 8f) { loadX = Mathf.Lerp(near, over, Ease((u - 6.5f) / 1.5f)); lift = high; }
            else if (u < 9f) { loadX = over; lift = Mathf.Lerp(high, BedTop, Ease(u - 8f)); }
            else if (u < 10.5f) { loadX = Mathf.Lerp(over, clear, Ease((u - 9f) / 1.5f)); lift = BedTop; }
            else if (u < 11.5f) { loadX = clear; lift = Mathf.Lerp(BedTop, rest, Ease(u - 10.5f)); }
            else { loadX = Mathf.Lerp(clear, inside, Ease((u - 11.5f) / 1.5f)); lift = rest; }
        }

        /// <summary>The point <paramref name="s"/> metres round the truck's way, and which way it is going.</summary>
        public static void Along(float s, out Vector3 at, out Vector3 heading)
        {
            s = Mathf.Repeat(s, RoundLength);
            float up = North - InShed, arc = Mathf.PI * Turn, down = North - South;
            if (s < up)
            {
                at = new Vector3(0f, 0f, InShed + s);
                heading = Vector3.forward;
                return;
            }
            s -= up;
            if (s < arc)
            {
                float a = Mathf.PI - s / Turn; // over the top, clockwise
                at = new Vector3(Turn + Mathf.Cos(a) * Turn, 0f, North + Mathf.Sin(a) * Turn);
                heading = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                return;
            }
            s -= arc;
            if (s < down)
            {
                at = new Vector3(Lane, 0f, North - s);
                heading = Vector3.back;
                return;
            }
            s -= down;
            if (s < arc)
            {
                float a = -s / Turn; // round the bottom
                at = new Vector3(Turn + Mathf.Cos(a) * Turn, 0f, South + Mathf.Sin(a) * Turn);
                heading = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                return;
            }
            s -= arc;
            at = new Vector3(0f, 0f, South + s);
            heading = Vector3.forward;
        }

        static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
    }
}
