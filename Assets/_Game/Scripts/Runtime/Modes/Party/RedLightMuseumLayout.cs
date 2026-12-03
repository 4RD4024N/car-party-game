using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Gece Müzesi's route in numbers only: foyer, four galleries of three corridors (north, east, north, west), checkpoint halls between, atrium past the finish. Progress is along one spine, so a car's place is the same in any corridor</summary>
    public sealed class RedLightMuseumLayout
    {
        public const float InnerHalf = 20.7f;      // from the spine to an outer wall's inner face
        public const float CorridorAxis = 14.1f;   // a side corridor's middle from the spine (corridors 13 m, walls 1.2 m)
        public const float DividerAxis = 7.05f;    // a dividing wall's middle from the spine
        public const float CorridorHalf = 6.5f;
        public const float GalleryLength = 60f;
        public const float HallSide = 41.4f;
        public const float FoyerLength = 30f;
        public const float AtriumLength = 80.7f;
        public const int Galleries = 4;

        public const float Length = Galleries * GalleryLength + (Galleries - 1) * HallSide;

        const float Leg = GalleryLength + HallSide;

        static readonly Vector2[] Spine =
        {
            new(0f, -FoyerLength), new(0f, 80.7f), new(101.4f, 80.7f), new(101.4f, 182.1f), new(101.4f - HallSide * 0.5f - GalleryLength - AtriumLength, 182.1f),
        };
        static readonly float[] SpineArc = { -FoyerLength, 80.7f, 182.1f, 283.5f, Length + AtriumLength };

        static readonly Vector2[] GalleryStart = { new(0f, 0f), new(20.7f, 80.7f), new(101.4f, 101.4f), new(80.7f, 182.1f) };
        static readonly Vector2[] GalleryHeading = { new(0f, 1f), new(1f, 0f), new(0f, 1f), new(-1f, 0f) };
        static readonly float[] GalleryYaw = { 0f, 90f, 0f, -90f };

        static readonly Vector2[] HallMiddle = { default, new(0f, 80.7f), new(101.4f, 80.7f), new(101.4f, 182.1f) };
        // hall's two walled sides; the corner between is outermost on the turn: its guard stands there
        static readonly Vector2[] HallCorner = { default, new(-1f, 1f), new(1f, -1f), new(1f, 1f) };

        public static readonly Vector2[] Outline =
        {
            new(-20.7f, -30f), new(-20.7f, 101.4f), new(80.7f, 101.4f), new(80.7f, 161.4f), new(-60f, 161.4f), new(-60f, 202.8f),
            new(122.1f, 202.8f), new(122.1f, 60f), new(20.7f, 60f), new(20.7f, -30f),
        };

        // starts: three, two, three cars across the corridors so nobody faces a divider end
        static readonly float[] SpawnX = { -18f, -14f, -10f, -2.5f, 2.5f, 10f, 14f, 18f };

        public readonly Vector3 Origin;

        public RedLightMuseumLayout(Vector3 center)
        {
            // middle of the plan (x -60..122.1, z -30..202.8) on the mode's centre
            Origin = center + new Vector3(-31.05f, 0f, -86.4f);
        }

        public Vector3 Middle => Origin + new Vector3(31.05f, 0f, 86.4f);

        public Bounds BotArea => new(Middle, new Vector3(200f, 24f, 250f));

        public Vector3 FinishPoint => At(Galleries - 1, GalleryLength + 8f, 0f);


        public Vector3 Plan(Vector2 p, float y = 0f) => Origin + new Vector3(p.x, y, p.y);

        /// <summary>A point of a gallery: along from its start (past 0..60: foyer, atrium), side to its right</summary>
        public Vector3 At(int gallery, float along, float side, float y = 0f)
        {
            Vector2 d = GalleryHeading[gallery];
            Vector2 p = GalleryStart[gallery] + d * along + new Vector2(d.y, -d.x) * side;
            return Plan(p, y);
        }

        public Quaternion Facing(int gallery) => Quaternion.Euler(0f, GalleryYaw[gallery], 0f);
        public float Yaw(int gallery) => GalleryYaw[gallery];
        public Vector3 Heading(int gallery) => new(GalleryHeading[gallery].x, 0f, GalleryHeading[gallery].y);
        public Vector3 Right(int gallery) => new(GalleryHeading[gallery].y, 0f, -GalleryHeading[gallery].x);

        public Vector3 Hall(int hall, float y = 0f) => Plan(HallMiddle[hall], y);

        public Vector3 HallOuter(int hall) => new(HallCorner[hall].x, 0f, HallCorner[hall].y);

        public static float CorridorSide(int corridor) => (corridor - 1) * CorridorAxis;


        /// <summary>Metres along the route from the start line: nearest point of the spine</summary>
        public float Arc(Vector3 world)
        {
            Vector2 p = new(world.x - Origin.x, world.z - Origin.z);
            float best = float.MaxValue, arc = 0f;
            for (int i = 0; i < Spine.Length - 1; i++)
            {
                Vector2 a = Spine[i], ab = Spine[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                float distance = (a + ab * t - p).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                arc = Mathf.Lerp(SpineArc[i], SpineArc[i + 1], t);
            }
            return arc;
        }

        public bool PastFinish(Vector3 world) => Arc(world) > Length;

        public int Percent(Vector3 world) => Mathf.Clamp(Mathf.FloorToInt(Arc(world) * 100f / Length), 0, 99);

        /// <summary>Last checkpoint hall a point has reached (0: none)</summary>
        public int Checkpoint(Vector3 world)
        {
            float arc = Arc(world);
            for (int hall = Galleries - 1; hall >= 1; hall--)
                if (arc >= HallEntry(hall)) return hall;
            return 0;
        }

        public static float HallEntry(int hall) => hall * GalleryLength + (hall - 1) * HallSide;

        public static int CheckpointPercent(int hall) => hall <= 0 ? 0 : Mathf.FloorToInt(HallEntry(hall) * 100f / Length);


        public Pose SpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            int row = i / SpawnX.Length;
            return new Pose(Origin + new Vector3(SpawnX[i % SpawnX.Length], 0.6f, -6f - row * 7f), Facing(0));
        }

        public Pose CheckpointPose(int hall, int slot)
        {
            int i = Mathf.Abs(slot) % 8;
            Vector3 place = Hall(hall, 0.6f) + Heading(hall) * (i / 4 * 6f) + Right(hall) * ((i % 4 - 1.5f) * 5f);
            return new Pose(place, Facing(hall));
        }


        /// <summary>Where a bot drives to: up its corridor; from a hall or foyer into its slot's corridor of the next gallery; in the last, over the finish</summary>
        public Vector3 BotAhead(Vector3 position, int slot)
        {
            const float Look = 25f;
            float arc = Arc(position);
            for (int g = 0; g < Galleries; g++)
            {
                float start = g * Leg;
                if (arc < start) return At(g, 8f, CorridorSide((Mathf.Abs(slot) + g) % 3));
                if (arc >= start + GalleryLength) continue;
                float along = arc - start;
                Vector3 local = position - At(g, 0f, 0f);
                float side = Vector3.Dot(local, Right(g));
                int corridor = Mathf.Clamp(Mathf.RoundToInt(side / CorridorAxis) + 1, 0, 2);
                if (g == Galleries - 1) return At(g, Mathf.Min(along + Look, GalleryLength + 20f), CorridorSide(corridor));
                if (along + Look < GalleryLength) return At(g, along + Look, CorridorSide(corridor));
                return At(g + 1, 8f, CorridorSide((Mathf.Abs(slot) + g + 1) % 3));
            }
            return At(Galleries - 1, GalleryLength + 20f, 0f);
        }
    }
}
