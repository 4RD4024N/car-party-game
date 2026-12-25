using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The aerial's flag as a small cloth: points held together by their distances, one edge on the rod, the rest left to weight,
    /// wind and the car's pushes. Simulated in world directions about the hoist's top, which carries it along.
    /// </summary>
    public class FlagCloth
    {
        public const int Across = 9, Down = 5, Count = Across * Down;
        public const float Width = 0.23f, Height = 0.14f;

        // cloth is light: it falls slowly, and the air takes it (1/s, per m/s of air through it)
        const float Weight = 5.5f, Catch = 5f, Drag = 1.1f, MaxPush = 130f, MaxInertia = 45f, Step = 1f / 120f;
        const int Tightening = 4;

        readonly Vector3[] now = new Vector3[Count], before = new Vector3[Count];
        Vector3 hoistBottom;
        float clock, time;
        bool hung;

        public Vector3[] Points => now;

        /// <summary>Hung out straight along a direction, at rest.</summary>
        public void Hang(Vector3 bottom, Vector3 along)
        {
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                    now[j * Across + i] = before[j * Across + i] = bottom * (j / (Down - 1f)) + along * (Width * i / (Across - 1f));
            hoistBottom = bottom;
            hung = true;
            clock = 0f;
        }

        /// <summary>bottom: the hoist's lower end from its top, in world directions; wind: the air passing the car.</summary>
        public void Advance(float dt, Vector3 bottom, Vector3 wind, Vector3 accel)
        {
            if (!hung) Hang(bottom, Vector3.Cross(bottom, Vector3.right).normalized);
            clock = Mathf.Min(clock + dt, 0.07f);
            int steps = Mathf.FloorToInt(clock / Step);
            clock -= steps * Step;
            Vector3 from = hoistBottom;
            Vector3 pull = Vector3.down * Weight - Vector3.ClampMagnitude(accel, MaxInertia);
            for (int s = 1; s <= steps; s++) Substep(Vector3.Lerp(from, bottom, s / (float)steps), wind, pull);
            foreach (var p in now)
                if (!RideFeel.Finite(p) || p.sqrMagnitude > 1f)
                {
                    Hang(bottom, wind.sqrMagnitude > 0.01f ? wind.normalized : Vector3.forward);
                    break;
                }
        }

        void Substep(Vector3 bottom, Vector3 wind, Vector3 pull)
        {
            time += Step;
            float speed = wind.magnitude;
            // the air rolls along the flag in waves: quicker and shorter ones the faster it goes
            Vector3 aside = Vector3.Cross(bottom, wind);
            aside = aside.sqrMagnitude > 1e-6f ? aside.normalized : Vector3.right;
            float pace = Mathf.Min(1.1f + speed * 0.22f, 7f), waves = Mathf.Min(0.7f + speed * 0.03f, 1.5f), roll = Mathf.Min(speed * 0.42f, 9f);
            for (int j = 0; j < Down; j++)
                for (int i = 1; i < Across; i++)
                {
                    int k = j * Across + i;
                    float u = i / (Across - 1f), v = j / (Down - 1f);
                    float wave = Mathf.Sin(2f * Mathf.PI * (time * pace - u * waves + v * 0.13f)) + 0.45f * Mathf.Sin(2f * Mathf.PI * (time * pace * 1.63f - u * waves * 1.9f - v * 0.3f));
                    Vector3 velocity = (now[k] - before[k]) / Step;
                    Vector3 through = wind + aside * (wave * roll * (0.35f + 0.65f * u)) - velocity;
                    Vector3 normal = Normal(i, j);
                    Vector3 push = normal * (Vector3.Dot(normal, through) * Catch) + through * Drag;
                    Vector3 step = velocity * Step + (Vector3.ClampMagnitude(push, MaxPush) + pull) * (Step * Step);
                    before[k] = now[k];
                    now[k] += Vector3.ClampMagnitude(step, 0.05f);
                }
            for (int j = 0; j < Down; j++) now[j * Across] = before[j * Across] = bottom * (j / (Down - 1f));
            hoistBottom = bottom;
            const float W = Width / (Across - 1f), H = Height / (Down - 1f);
            float cross = Mathf.Sqrt(W * W + H * H);
            for (int n = 0; n < Tightening; n++)
                for (int j = 0; j < Down; j++)
                    for (int i = 0; i < Across; i++)
                    {
                        int k = j * Across + i;
                        if (i + 1 < Across) Hold(k, k + 1, W, 1f, i == 0);
                        if (j + 1 < Down && i > 0) Hold(k, k + Across, H, 1f, false);
                        if (i + 1 < Across && j + 1 < Down)
                        {
                            Hold(k, k + Across + 1, cross, 0.4f, i == 0);
                            Hold(k + Across, k + 1, cross, 0.4f, i == 0);
                        }
                        // stiff enough not to fold over itself
                        if (i + 2 < Across) Hold(k, k + 2, 2f * W, 0.06f, i == 0);
                    }
            // never further out than its row reaches
            for (int j = 0; j < Down; j++)
                for (int i = 1; i < Across; i++)
                {
                    int k = j * Across + i;
                    now[k] = now[j * Across] + Vector3.ClampMagnitude(now[k] - now[j * Across], W * i * 1.02f);
                }
        }

        void Hold(int a, int b, float length, float share, bool fixedA)
        {
            Vector3 d = now[b] - now[a];
            float far = d.magnitude;
            if (far < 1e-6f) return;
            d *= (far - length) / far * share;
            if (fixedA) now[b] -= d;
            else
            {
                now[a] += d * 0.5f;
                now[b] -= d * 0.5f;
            }
        }

        public Vector3 Normal(int i, int j)
        {
            int k = j * Across;
            Vector3 along = now[k + Mathf.Min(i + 1, Across - 1)] - now[k + Mathf.Max(i - 1, 0)];
            Vector3 down = now[Mathf.Min(j + 1, Down - 1) * Across + i] - now[Mathf.Max(j - 1, 0) * Across + i];
            return Vector3.Cross(along, down).normalized;
        }
    }
}
