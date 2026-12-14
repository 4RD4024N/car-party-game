using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Any machine: follows one car along a track's centre line and tells when it has driven past the gate it was due at without going
    /// through. Reads only what every machine has: the track, the gates passed (ModeValue) and where the car is.
    /// </summary>
    public class RaceGateWatch
    {
        const float PastBy = 14f;         // metres beyond the gate before it counts as missed
        const float PastFor = 0.6f;       // seconds there: the host's word that it was passed takes a moment to arrive
        const float Lost = 30f;           // further than this from the line: look for the car anew

        RaceTrackSet.Track track;
        int passed = -1, cursor;
        Vector3 last;
        float past;

        /// <summary>The due gate lies behind the car; holds until the car is back before it, or the gate counts.</summary>
        public bool Missed { get; private set; }

        public void Clear()
        {
            track = null;
            passed = -1;
            past = 0f;
            Missed = false;
        }

        public bool Update(RaceTrackSet.Track on, int gatesPassed, Vector3 position, float deltaTime)
        {
            if (on == null || on.path.Length < 8 || on.gates.Length < 2 || on.gatePathIndex.Length < on.gates.Length)
            {
                Clear();
                return false;
            }
            int n = on.path.Length;
            // another gate due, or put back on the road: start from the leg the car should be on
            if (on != track || gatesPassed != passed || Flat(position - last).sqrMagnitude > 40f * 40f)
            {
                track = on;
                passed = gatesPassed;
                cursor = on.ClosestOnLeg(gatesPassed, position);
                past = 0f;
                Missed = false;
            }
            last = position;

            float Away(int i) => Flat(on.path[i] - position).sqrMagnitude;
            for (int i = 0; i < 16 && Away((cursor + 1) % n) < Away(cursor); i++) cursor = (cursor + 1) % n;
            for (int i = 0; i < 16 && Away((cursor - 1 + n) % n) < Away(cursor); i++) cursor = (cursor - 1 + n) % n;
            if (Away(cursor) > Lost * Lost)
            {
                // cut across the land: wherever it comes back to the road
                int best = cursor;
                for (int i = 0; i < n; i++)
                    if (Away(i) < Away(best)) best = i;
                if (Away(best) < Lost * Lost * 0.5f) cursor = best;
            }

            int gates = on.gates.Length;
            int from = on.gatePathIndex[(gatesPassed - 1 + gates) % gates];
            int leg = (on.gatePathIndex[gatesPassed % gates] - from + n) % n;
            if (leg == 0) leg = n;
            int since = (cursor - from + n) % n;
            // more than halfway round the rest of the lap means just short of the last gate, not far past the next
            if (since > leg + (n - leg) / 2) since -= n;
            float beyond = (since - leg) * on.PathStep;

            if (beyond > PastBy) past += deltaTime;
            else if (beyond < -2f)
            {
                past = 0f;
                Missed = false;
            }
            if (past > PastFor) Missed = true;
            return Missed;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
