using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The climb's road and mountain: each leg is its road and the flank under it down to the road a lap below (<see cref="LavaClimbShape"/>);
    /// over the topmost stands the summit.</summary>
    public sealed class LavaClimbRoad : LavaRoad
    {
        /// <summary>Legs kept standing over the highest car.</summary>
        public const int LegsAhead = 9;
        /// <summary>However far apart the cars are.</summary>
        public const int MostLegs = 48;
        const float SummitClimbs = 8f;

        static readonly Color RoadStone = new(0.4f, 0.39f, 0.42f);

        readonly Transform summit, smoke, fountain;

        public LavaClimbRoad(Transform parent, Vector3 centre) : base(parent, centre, "ClimbRoad")
        {
            rock = Themed("CarParty/Lava Climb Rock", LavaClimbShape.Dark);
            rock.SetVector(AxisId, centre);
            rock.SetColor(TintId, new Color(0.76f, 0.73f, 0.8f));
            stream = Themed("CarParty/Lava Flow", LavaHot);
            stream.SetFloat(WidthId, LavaClimbShape.StreamHalf);
            stream.SetFloat("_FallWidth", LavaClimbShape.StreamHalf);
            stream.SetFloat("_Scale", 1.8f);
            stream.SetFloat("_Flow", 2f);
            // down a slope, not through the air
            stream.SetFloat("_FallFlow", 4f);
            stream.SetFloat("_Torn", 0.12f);
            var look = LavaLook.Instance;
            var paved = look && look.road ? new Material(look.road) : Painted(RoadStone, Fx.MapPaint.Kind.Asphalt);
            materials = new[] { paved, rock, Painted(EdgeLine), Painted(OpenLine), stream, Painted(RailRed) };

            Scenery("Peaks");
            summit = Scenery("Summit");
            var column = Application.isPlaying ? Fx.FxEmitters.SmokeColumn(root, centre, 14f) : null;
            if (column) smoke = column.transform;
            var spout = Application.isPlaying ? Fx.FxEmitters.LavaFountain(root, 16f) : null;
            if (spout) fountain = spout.transform;
        }

        /// <summary>The legs that have to stand with the lava and the highest car at these heights (over the start).</summary>
        public static (int first, int last) Needed(float lava, float highest)
        {
            // a leg goes once its upper end, lean, rail and all, is under
            int first = Mathf.Max(-1, LavaClimbPath.LegAt((lava - 4f) / LavaClimbPath.Grade));
            int last = LavaClimbPath.LegAt(Mathf.Max(lava, highest) / LavaClimbPath.Grade) + LegsAhead;
            return (first, Mathf.Min(last, first + MostLegs - 1));
        }

        protected override (int first, int last) Wanted(float lava, float highest) => Needed(lava, highest);

        protected override int LegAt(float height) => LavaClimbPath.LegAt(height / LavaClimbPath.Grade);

        protected override int AtOnce => 2;

        protected override List<Pose> Fill(int n, Mesh look, Mesh solid)
        {
            bool openStart = LavaClimbPath.OpenEdge(seed, n), openEnd = LavaClimbPath.OpenEdge(seed, n + 1);
            LavaClimbShape.Leg(seed, n, openStart, openEnd, look, solid);
            return LavaClimbShape.RailPoses(seed, n, openStart, openEnd);
        }

        // the summit stands inside the topmost lap, and climbs as the road does
        protected override void After(float lava, float highest, bool atOnce)
        {
            stream.SetFloat(LavaYId, baseY + lava);
            int top = -1;
            foreach (int n in standing.Keys) top = n;
            float foot = LavaClimbPath.Start(top - 2) * LavaClimbPath.Grade, wide = LavaClimbPath.Apart(top + 1) - 8f;
            var at = Vector3.up * foot;
            var size = new Vector3(wide, wide, wide);
            float step = atOnce ? float.MaxValue : SummitClimbs * Time.deltaTime;
            summit.localPosition = Vector3.MoveTowards(summit.localPosition, at, step);
            summit.localScale = Vector3.MoveTowards(summit.localScale, size, step);
            var mouth = summit.TransformPoint(Vector3.up * LavaClimbShape.SummitTall);
            if (smoke) smoke.position = mouth;
            if (fountain) fountain.position = mouth;
        }
    }
}
