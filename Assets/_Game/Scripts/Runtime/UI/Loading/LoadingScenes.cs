using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Loading.LoadingArt;
using Token = CarParty.UI.Loading.LoadingStage.Token;

namespace CarParty.UI.Loading
{
    /// <summary>One mode's loading picture: where each car is for how far it has loaded, and what is drawn round them.</summary>
    public abstract class LoadingScene
    {
        public Color Accent = new(1f, 0.78f, 0.17f, 1f);

        public virtual void Restart(int token) { }
        public virtual void Tick(Rect box, float now, float dt, List<Token> tokens, int count) { }
        public abstract void Place(Rect box, float now, int index, int count, Token t);
        public abstract void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count);
        public virtual void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count) { }

        public virtual void DrawCar(Painter2D p, Rect box, float now, Token t)
        {
            float length = CarLength(box) * t.size;
            var at = t.at - new Vector2(0f, t.lift);
            if (t.lift > 0.5f) Disc(p, t.at + new Vector2(0f, length * 0.15f), length * 0.45f, new Color(0f, 0f, 0f, 0.25f));
            Car(p, at, t.angle, length, t.color, t.ready, t.local, t.shown >= 1f ? 1f : 0f);
        }

        /// <summary>Lanes spread down the middle of the stage, one per car.</summary>
        protected static float Lane(int index, int count, float top = 0.2f, float bottom = 0.84f) =>
            count <= 1 ? (top + bottom) * 0.5f : Mathf.Lerp(top, bottom, index / (float)(count - 1));

        protected static float Slowest(IReadOnlyList<Token> tokens, int count)
        {
            float least = 1f;
            for (int i = 0; i < count; i++) least = Mathf.Min(least, tokens[i].shown);
            return count > 0 ? least : 0f;
        }

        protected static float Ease(float x) => x * x * (3f - 2f * x);

        /// <summary>Spoke from the edge of a round arena toward its middle: in at full progress.</summary>
        protected static void Spoke(Rect box, Vector2 centre, float radiusOut, float radiusIn, int index, int count, Token t, float spin = 0f)
        {
            float a = (index / (float)Mathf.Max(1, count)) * Mathf.PI * 2f - Mathf.PI * 0.5f + spin;
            float r = Mathf.Lerp(radiusOut, radiusIn, Ease(t.shown));
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f);
            t.at = centre + dir * r;
            t.angle = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }
    }

    public static class LoadingScenes
    {
        public static LoadingScene For(string mode) => mode switch
        {
            "SumoMode" => new SumoScene(),
            "KingOfTheHillMode" => new HillScene(),
            "KingCarMode" => new CrownScene(),
            "DerbyMode" => new DerbyScene(),
            "SpleefMode" => new SpleefScene(),
            "CurlingMode" => new CurlingScene(),
            "BombMode" => new BombScene(),
            "RaceMode" => new RoadScene(RoadScene.Kind.Race),
            "StuntRaceMode" => new RoadScene(RoadScene.Kind.Stunt),
            "CombatRaceMode" => new RoadScene(RoadScene.Kind.Combat),
            "MineRaceMode" => new RoadScene(RoadScene.Kind.Mines),
            "RedLightMode" => new RoadScene(RoadScene.Kind.RedLight),
            "TrafficHuntMode" => new RoadScene(RoadScene.Kind.Traffic),
            "DriftMode" => new DriftScene(),
            "NightHuntMode" => new ChaseScene(true),
            "CopsAndRobbersMode" => new ChaseScene(false),
            "LabyrinthMode" => new MazeScene(),
            "TronMode" => new TronScene(),
            "PaintMode" => new PaintScene(),
            "FootballMode" => new FootballScene(),
            "NumberFloorMode" => new TileScene(),
            "DynoMode" => new DynoScene(),
            "CaptureTheFlagMode" => new FlagScene(),
            "ParkingMode" => new ParkingScene(false),
            "ValetMode" => new ParkingScene(true),
            "BowlingMode" => new BowlingScene(),
            "LavaMode" => new LavaScene(),
            _ => new RoadScene(RoadScene.Kind.Race),
        };
    }

    // ---------- arenas: cars come in from the rim toward the middle ----------

    sealed class SumoScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            Spoke(box, At(box, 0.5f, 0.54f), box.height * 0.62f, box.height * 0.17f, index, count, t);
            // ready ones rock on the spot, squaring up
            if (t.ready && t.shown >= 1f) t.at.x += Mathf.Sin(now * 9f + index) * 1.5f;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.12f, 0.08f, 0.12f), new Color(0.2f, 0.1f, 0.14f));
            var c = At(box, 0.5f, 0.54f);
            float r = box.height * 0.44f;
            // the platform: clay, a rope ring, the two start lines
            Squash(p, c, r * 1.12f, new Color(0.32f, 0.2f, 0.14f));
            Squash(p, c, r, new Color(0.78f, 0.6f, 0.4f));
            Squash(p, c, r * 0.96f, new Color(0.86f, 0.7f, 0.5f));
            SquashRing(p, c, r * 0.9f, 7f, new Color(0.95f, 0.92f, 0.82f));
            Line(p, c + new Vector2(-r * 0.12f, -r * 0.08f), c + new Vector2(-r * 0.12f, r * 0.08f), 5f, Color.white, LineCap.Butt);
            Line(p, c + new Vector2(r * 0.12f, -r * 0.08f), c + new Vector2(r * 0.12f, r * 0.08f), 5f, Color.white, LineCap.Butt);
            // the crowd's lamps round the edge
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f) * r * 1.28f;
                Glow(p, at, 10f + 3f * Mathf.Sin(now * 2f + i), Alpha(Accent, 0.8f), 3);
            }
        }

        static void Squash(Painter2D p, Vector2 c, float r, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            const int Steps = 48;
            for (int i = 0; i <= Steps; i++)
            {
                float a = i / (float)Steps * Mathf.PI * 2f;
                var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f) * r;
                if (i == 0) p.MoveTo(at); else p.LineTo(at);
            }
            p.ClosePath();
            p.Fill();
        }

        static void SquashRing(Painter2D p, Vector2 c, float r, float width, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            const int Steps = 48;
            for (int i = 0; i <= Steps; i++)
            {
                float a = i / (float)Steps * Mathf.PI * 2f;
                var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f) * r;
                if (i == 0) p.MoveTo(at); else p.LineTo(at);
            }
            p.ClosePath();
            p.Stroke();
        }

        public static void Oval(Painter2D p, Vector2 c, float r, Color color) => Squash(p, c, r, color);
        public static void OvalRing(Painter2D p, Vector2 c, float r, float width, Color color) => SquashRing(p, c, r, width, color);
    }

    sealed class HillScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            // up a spiral road to the top
            var c = At(box, 0.5f, 0.56f);
            float k = Ease(t.shown);
            float a = index / (float)Mathf.Max(1, count) * Mathf.PI * 2f + k * Mathf.PI * 1.1f;
            float r = Mathf.Lerp(box.height * 0.6f, box.height * 0.1f, k);
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f);
            t.at = c + dir * r;
            var tangent = new Vector2(-Mathf.Sin(a), Mathf.Cos(a) * 0.6f) - dir * 0.6f;
            t.angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
            t.size = Mathf.Lerp(1f, 0.85f, k);
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.45f, 0.68f, 0.88f), new Color(0.68f, 0.82f, 0.9f));
            var c = At(box, 0.5f, 0.56f);
            // contour bands, green at the foot to bare rock at the top
            for (int i = 0; i < 7; i++)
            {
                float k = i / 6f;
                SumoScene.Oval(p, c + new Vector2(0f, -k * box.height * 0.04f), Mathf.Lerp(box.height * 0.72f, box.height * 0.12f, k),
                    Color.Lerp(new Color(0.3f, 0.55f, 0.25f), new Color(0.62f, 0.56f, 0.46f), k));
            }
            // the zone on top, and its flag
            var top = c + new Vector2(0f, -box.height * 0.24f);
            SumoScene.OvalRing(p, c + new Vector2(0f, -box.height * 0.04f), box.height * 0.12f, 4f, Alpha(Accent, 0.6f + 0.4f * Mathf.Sin(now * 4f)));
            Line(p, c + new Vector2(0f, -box.height * 0.05f), top, 4f, Ink);
            float wave = Mathf.Sin(now * 6f) * 4f;
            Poly(p, Accent, top, top + new Vector2(42f, 10f + wave), top + new Vector2(0f, 22f));
        }
    }

    sealed class CrownScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t) =>
            Spoke(box, At(box, 0.5f, 0.55f), box.height * 0.62f, box.height * 0.2f, index, count, t, now * 0.05f);

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.16f, 0.06f, 0.2f), new Color(0.3f, 0.1f, 0.3f));
            var c = At(box, 0.5f, 0.55f);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f + now * 0.2f;
                Line(p, c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * box.height, 18f, new Color(1f, 0.85f, 0.4f, 0.05f), LineCap.Butt);
            }
            SumoScene.Oval(p, c, box.height * 0.5f, new Color(0.24f, 0.1f, 0.26f));
            SumoScene.OvalRing(p, c, box.height * 0.5f, 4f, Alpha(Accent, 0.7f));
            // the crown, bobbing in its glow
            var k = c + new Vector2(0f, -box.height * 0.04f + Mathf.Sin(now * 2.5f) * 4f);
            Glow(p, k, box.height * 0.16f, new Color(1f, 0.82f, 0.3f, 0.7f));
            float w = box.height * 0.1f;
            var gold = new Color(1f, 0.8f, 0.2f);
            Poly(p, gold, k + new Vector2(-w, w * 0.4f), k + new Vector2(-w, -w * 0.4f), k + new Vector2(-w * 0.5f, 0f), k + new Vector2(0f, -w * 0.6f),
                k + new Vector2(w * 0.5f, 0f), k + new Vector2(w, -w * 0.4f), k + new Vector2(w, w * 0.4f));
            Disc(p, k + new Vector2(0f, -w * 0.6f), w * 0.12f, new Color(0.9f, 0.2f, 0.3f));
            Disc(p, k + new Vector2(-w, -w * 0.4f), w * 0.1f, new Color(0.3f, 0.6f, 1f));
            Disc(p, k + new Vector2(w, -w * 0.4f), w * 0.1f, new Color(0.3f, 0.6f, 1f));
        }
    }

    sealed class DerbyScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            Spoke(box, At(box, 0.5f, 0.55f), box.height * 0.6f, box.height * 0.16f, index, count, t);
            // a little shake as they square up for the hit
            t.angle += Mathf.Sin(now * 7f + index * 2f) * 6f * (1f - t.shown);
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.2f, 0.14f, 0.1f), new Color(0.32f, 0.22f, 0.14f));
            var c = At(box, 0.5f, 0.55f);
            SumoScene.Oval(p, c, box.height * 0.74f, new Color(0.45f, 0.32f, 0.2f));
            // a wall of stacked tyres round the bowl
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f;
                var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f) * box.height * 0.74f;
                Disc(p, at, 9f, new Color(0.08f, 0.08f, 0.08f));
                Disc(p, at, 4f, new Color(0.28f, 0.26f, 0.24f));
            }
            // old skid circles in the dirt
            for (int i = 0; i < 5; i++)
                SumoScene.OvalRing(p, c + new Vector2((i - 2) * 40f, (i % 2) * 20f - 10f), 40f + i * 18f, 3f, new Color(0.25f, 0.17f, 0.1f, 0.6f));
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            // dust kicked up behind each car still coming
            for (int i = 0; i < count; i++)
            {
                var t = tokens[i];
                if (t.shown >= 1f) continue;
                float a = (t.angle + 180f) * Mathf.Deg2Rad;
                for (int k = 1; k <= 3; k++)
                {
                    float phase = Mathf.Repeat(now * 1.6f + k * 0.33f + i * 0.2f, 1f);
                    var at = t.at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * CarLength(box) * (0.6f + phase);
                    Disc(p, at, 6f + phase * 10f, new Color(0.6f, 0.48f, 0.34f, 0.35f * (1f - phase)));
                }
            }
        }
    }

    sealed class SpleefScene : LoadingScene
    {
        const int Rings = 4;

        public override void Place(Rect box, float now, int index, int count, Token t) =>
            Spoke(box, At(box, 0.5f, 0.55f), box.height * 0.6f, box.height * 0.13f, index, count, t);

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.03f, 0.08f, 0.16f), new Color(0.02f, 0.03f, 0.06f));
            var c = At(box, 0.5f, 0.55f);
            float size = box.height * 0.085f;
            // hex ice; the outer rings drop away as the slowest loads
            float gone = Slowest(tokens, count);
            for (int q = -Rings; q <= Rings; q++)
            for (int r = -Rings; r <= Rings; r++)
            {
                int s = -q - r;
                int ring = Mathf.Max(Mathf.Abs(q), Mathf.Max(Mathf.Abs(r), Mathf.Abs(s)));
                if (ring > Rings) continue;
                float fall = Mathf.Clamp01((gone - (1f - ring / (float)Rings) * 0.9f) * 4f) * (ring == 0 ? 0f : 1f);
                var at = c + new Vector2(size * 1.5f * q * 1.15f, size * 1.73f * (r + q * 0.5f) * 0.62f * 1.15f);
                at.y += fall * 40f;
                var ice = Color.Lerp(new Color(0.7f, 0.9f, 1f), new Color(0.5f, 0.75f, 0.95f), (ring % 2) * 0.5f);
                Hex(p, at, size * (1f - 0.4f * fall), Alpha(ice, 1f - fall));
                Hex(p, at + new Vector2(0f, -2f), size * 0.8f * (1f - 0.4f * fall), Alpha(Color.white, 0.25f * (1f - fall)));
            }
        }

        static void Hex(Painter2D p, Vector2 c, float r, Color color)
        {
            var pts = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                pts[i] = c + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.62f);
            }
            Poly(p, color, pts);
        }
    }

    sealed class CurlingScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            // slide down the sheet into the house, spinning a little as a stone does
            float k = Ease(t.shown);
            float lane = Lane(index, count, 0.24f, 0.8f);
            var house = At(box, 0.82f, 0.52f);
            var start = At(box, 0.1f, lane);
            float a = index / (float)Mathf.Max(1, count) * Mathf.PI * 2f;
            var rest = house + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * box.height * (0.05f + 0.06f * (index % 3));
            t.at = Vector2.Lerp(start, rest, k) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * 18f * (index % 2 == 0 ? 1f : -1f));
            t.angle = k * 160f * (index % 2 == 0 ? 1f : -1f);
            t.size = 0.95f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.86f, 0.92f, 0.97f), new Color(0.76f, 0.85f, 0.93f));
            var house = At(box, 0.82f, 0.52f);
            float r = box.height * 0.3f;
            SumoScene.Oval(p, house, r, new Color(0.2f, 0.4f, 0.85f));
            SumoScene.Oval(p, house, r * 0.74f, new Color(0.92f, 0.96f, 1f));
            SumoScene.Oval(p, house, r * 0.5f, Accent);
            SumoScene.Oval(p, house, r * 0.2f, new Color(0.92f, 0.96f, 1f));
            Line(p, At(box, 0.04f, 0.52f), At(box, 0.98f, 0.52f), 2f, new Color(0.3f, 0.3f, 0.4f, 0.4f));
            Line(p, At(box, 0.3f, 0.1f), At(box, 0.3f, 0.94f), 3f, new Color(0.85f, 0.2f, 0.2f, 0.5f));
            // brushed ice streaks
            for (int i = 0; i < 9; i++)
            {
                float y = 0.15f + i * 0.09f;
                Line(p, At(box, 0.06f, y), At(box, 0.6f, y + 0.01f), 1.5f, new Color(1f, 1f, 1f, 0.35f));
            }
        }
    }

    sealed class BombScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            // from right by the bomb out to the edge: run!
            var c = At(box, 0.5f, 0.55f);
            float a = index / (float)Mathf.Max(1, count) * Mathf.PI * 2f - Mathf.PI * 0.5f;
            float r = Mathf.Lerp(box.height * 0.2f, box.height * 0.62f, Ease(t.shown));
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f);
            t.at = c + dir * r + (t.shown < 1f ? new Vector2(Mathf.Sin(now * 20f + index) * 1.2f, 0f) : Vector2.zero);
            t.angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.12f, 0.08f, 0.2f), new Color(0.06f, 0.04f, 0.1f));
            var c = At(box, 0.5f, 0.55f);
            SumoScene.Oval(p, c, box.height * 0.72f, new Color(0.18f, 0.14f, 0.26f));
            // warning stripes round the middle
            SumoScene.OvalRing(p, c, box.height * 0.3f, 6f, new Color(1f, 0.8f, 0.1f, 0.5f));
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            var c = At(box, 0.5f, 0.5f);
            float r = box.height * 0.1f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (6f + 10f * (1f - Slowest(tokens, count))));
            Glow(p, c, r * 2.2f, new Color(1f, 0.2f, 0.1f, 0.35f + 0.4f * pulse));
            Disc(p, c, r, new Color(0.1f, 0.1f, 0.12f));
            Disc(p, c + new Vector2(-r * 0.3f, -r * 0.3f), r * 0.25f, new Color(1f, 1f, 1f, 0.3f));
            // the fuse burns shorter as the slowest loads
            float fuse = 1f - Slowest(tokens, count) * 0.85f;
            var root = c + new Vector2(r * 0.6f, -r * 0.7f);
            var tip = root + new Vector2(r * 0.9f * fuse, -r * 1.1f * fuse);
            Line(p, root, tip, 4f, new Color(0.75f, 0.6f, 0.4f));
            Glow(p, tip, 14f + 4f * pulse, new Color(1f, 0.8f, 0.3f, 0.9f), 3);
            for (int k = 0; k < 5; k++)
            {
                float a = now * 9f + k * 1.3f;
                Disc(p, tip + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (6f + 6f * Mathf.Repeat(now * 3f + k * 0.2f, 1f)), 2f, new Color(1f, 0.9f, 0.4f, 0.9f));
            }
        }
    }

    // ---------- roads: start on the left, the line on the right ----------

    sealed class RoadScene : LoadingScene
    {
        public enum Kind { Race, Stunt, Combat, Mines, RedLight, Traffic }
        readonly Kind kind;
        public RoadScene(Kind kind) => this.kind = kind;

        const float From = 0.1f, To = 0.88f;

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float lane = Lane(index, count, 0.26f, 0.82f);
            float k = t.shown;
            float x = Mathf.Lerp(From, To, k);
            float y = lane;
            t.lift = 0f;
            if (kind == Kind.Mines) y += Mathf.Sin(k * 30f + index) * 0.025f * (1f - k);
            if (kind == Kind.Stunt)
                foreach (float ramp in Ramps)
                {
                    float d = (x - ramp) / 0.12f;
                    if (d > 0f && d < 1f) t.lift = Mathf.Sin(d * Mathf.PI) * CarLength(box) * 1.1f;
                }
            t.at = At(box, x, y);
            t.at.y += k < 1f ? Mathf.Sin(now * 14f + index * 1.7f) * 0.8f : 0f;
            t.angle = kind == Kind.Mines ? Mathf.Cos(k * 30f + index) * 18f * (1f - k) : 0f;
            t.size = 1f;
            t.hidden = false;
        }

        static readonly float[] Ramps = { 0.32f, 0.6f };

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            var grass = kind == Kind.Traffic ? new Color(0.2f, 0.22f, 0.26f) : new Color(0.24f, 0.45f, 0.22f);
            Sky(p, box, Shade(grass, 0.1f), Shade(grass, -0.2f));
            var road = new Rect(box.x, box.y + box.height * 0.14f, box.width, box.height * 0.8f);
            Rect(p, road, new Color(0.17f, 0.18f, 0.2f));
            // kerbs top and bottom
            float stripe = 26f;
            for (float x = road.x - Mathf.Repeat(now * 30f, stripe * 2f); x < road.xMax; x += stripe * 2f)
            {
                Rect(p, new Rect(x, road.y - 8f, stripe, 8f), new Color(0.85f, 0.15f, 0.15f));
                Rect(p, new Rect(x, road.yMax, stripe, 8f), new Color(0.85f, 0.15f, 0.15f));
            }
            // lane dashes running past
            int lanes = Mathf.Max(1, count);
            for (int i = 0; i < lanes - 1; i++)
            {
                float y = Mathf.Lerp(Lane(i, lanes, 0.26f, 0.82f), Lane(i + 1, lanes, 0.26f, 0.82f), 0.5f);
                for (float x = box.x - Mathf.Repeat(now * 60f, 60f); x < box.xMax; x += 60f)
                    Rect(p, new Rect(x, box.y + y * box.height - 1.5f, 30f, 3f), new Color(1f, 1f, 1f, 0.35f));
            }
            // the start grid and the finish
            Line(p, At(box, From - 0.02f, 0.16f), At(box, From - 0.02f, 0.92f), 4f, new Color(1f, 1f, 1f, 0.7f), LineCap.Butt);
            float fx = box.x + (To + 0.05f) * box.width;
            for (int row = 0; row < 18; row++)
            for (int col = 0; col < 2; col++)
            {
                float h = road.height / 18f;
                var cell = new Rect(fx + col * h, road.y + row * h, h, h);
                Rect(p, cell, (row + col) % 2 == 0 ? Color.white : Ink);
            }
            switch (kind)
            {
                case Kind.Stunt:
                    foreach (float ramp in Ramps)
                    {
                        var a = At(box, ramp, 0.18f);
                        Poly(p, new Color(0.9f, 0.55f, 0.15f), a, a + new Vector2(box.width * 0.06f, 0f), a + new Vector2(box.width * 0.06f, road.height * 0.96f), a + new Vector2(0f, road.height * 0.96f));
                        for (int s = 0; s < 6; s++)
                            Rect(p, new Rect(a.x + s * box.width * 0.01f, a.y, box.width * 0.005f, road.height * 0.96f), new Color(1f, 0.85f, 0.3f, 0.6f));
                    }
                    break;
                case Kind.Mines:
                    for (int i = 0; i < 14; i++)
                    {
                        var at = At(box, 0.2f + (i * 0.137f) % 0.62f, 0.22f + (i * 0.29f) % 0.64f);
                        Disc(p, at, 9f, new Color(0.15f, 0.15f, 0.15f));
                        Disc(p, at, 3.5f, Mathf.Repeat(now * 2f + i * 0.3f, 1f) < 0.5f ? new Color(1f, 0.2f, 0.15f) : new Color(0.4f, 0.1f, 0.1f));
                    }
                    break;
                case Kind.Traffic:
                    for (int i = 0; i < 7; i++)
                    {
                        float x = Mathf.Repeat(i * 0.19f - now * 0.05f, 1.1f) - 0.05f;
                        float y = 0.22f + (i * 0.37f) % 0.62f;
                        Car(p, At(box, x, y), 180f, CarLength(box) * 0.9f, new Color(0.55f, 0.58f, 0.62f), false, false);
                    }
                    break;
            }
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            if (kind == Kind.Combat)
                for (int i = 0; i < 6; i++)
                {
                    float life = Mathf.Repeat(now * 0.8f + i * 0.17f, 1f);
                    var at = At(box, 0.15f + (i * 0.23f + Mathf.Floor(now * 0.8f + i * 0.17f) * 0.31f) % 0.7f, 0.2f + (i * 0.41f) % 0.65f);
                    Glow(p, at, 10f + life * 40f, new Color(1f, 0.55f, 0.15f, 0.7f * (1f - life)), 3);
                }
            if (kind == Kind.RedLight)
            {
                // the light over the line, green and red by turns
                var pole = At(box, To + 0.03f, 0.08f);
                bool green = Mathf.Repeat(now, 3f) < 1.8f;
                Rect(p, new Rect(pole.x - 18f, pole.y - 30f, 36f, 64f), Ink, 6f);
                Disc(p, pole + new Vector2(0f, -14f), 11f, green ? new Color(0.3f, 0.1f, 0.1f) : new Color(1f, 0.2f, 0.15f));
                Disc(p, pole + new Vector2(0f, 16f), 11f, green ? new Color(0.3f, 1f, 0.4f) : new Color(0.1f, 0.25f, 0.12f));
                Glow(p, pole + new Vector2(0f, green ? 16f : -14f), 30f, green ? new Color(0.3f, 1f, 0.4f, 0.5f) : new Color(1f, 0.2f, 0.15f, 0.5f), 3);
            }
        }
    }

    sealed class DriftScene : LoadingScene
    {
        // a figure of eight, slid round
        static Vector2 Eight(Rect box, float t)
        {
            float s = Mathf.Sin(t), c = Mathf.Cos(t);
            float d = 1f + s * s;
            return At(box, 0.5f + 0.4f * c / d, 0.55f + 0.62f * s * c / d);
        }

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float start = index / (float)Mathf.Max(1, count) * 0.6f;
            float a = (start + Ease(t.shown) * 1.6f) * Mathf.PI * 2f + (t.shown >= 1f ? now * 0.6f : 0f);
            t.at = Eight(box, a);
            var ahead = Eight(box, a + 0.02f) - t.at;
            float heading = Mathf.Atan2(ahead.y, ahead.x) * Mathf.Rad2Deg;
            // the slide: nose into the turn
            float turn = Mathf.Sin(a) * Mathf.Cos(a) >= 0f ? 1f : -1f;
            t.angle = heading + 32f * turn;
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.1f, 0.05f, 0.14f), new Color(0.2f, 0.08f, 0.22f));
            var pts = new List<Vector2>();
            for (int i = 0; i <= 96; i++) pts.Add(Eight(box, i / 96f * Mathf.PI * 2f));
            Path(p, pts, 1f, box.height * 0.16f, new Color(0.2f, 0.2f, 0.24f));
            Path(p, pts, 1f, 3f, Alpha(Accent, 0.5f));
            // old rubber
            for (int i = 0; i < 6; i++)
            {
                var off = new List<Vector2>();
                for (int k = 0; k <= 96; k++) off.Add(Eight(box, k / 96f * Mathf.PI * 2f) + new Vector2(0f, (i - 2.5f) * 5f));
                Path(p, off, 1f, 2f, new Color(0f, 0f, 0f, 0.25f));
            }
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            // tyre smoke behind each
            for (int i = 0; i < count; i++)
            {
                var t = tokens[i];
                float a = (t.angle + 180f) * Mathf.Deg2Rad;
                for (int k = 0; k < 4; k++)
                {
                    float phase = Mathf.Repeat(now * 1.3f + k * 0.25f + i * 0.13f, 1f);
                    var at = t.at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * CarLength(box) * (0.5f + phase * 1.4f) + new Vector2(0f, -phase * 10f);
                    Disc(p, at, 6f + phase * 16f, new Color(1f, 0.85f, 0.95f, 0.22f * (1f - phase)));
                }
            }
        }
    }

    // ---------- chased: the cars flee right as they load, something comes after the slowest ----------

    sealed class ChaseScene : LoadingScene
    {
        readonly bool night;
        public ChaseScene(bool night) => this.night = night;

        const float From = 0.22f, To = 0.86f;

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float lane = Lane(index, count, 0.3f, 0.8f);
            t.at = At(box, Mathf.Lerp(From, To, Ease(t.shown)), lane);
            if (t.shown < 1f) t.at.y += Mathf.Sin(now * 16f + index * 2.1f) * 1.4f;
            t.angle = 0f;
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }

        float Hunter(IReadOnlyList<Token> tokens, int count, float now) =>
            Mathf.Max(0.04f, Mathf.Lerp(From, To, Ease(Slowest(tokens, count))) - 0.13f + Mathf.Sin(now * 1.7f) * 0.01f);

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            if (night)
            {
                Sky(p, box, new Color(0.02f, 0.03f, 0.08f), new Color(0.05f, 0.07f, 0.12f));
                Glow(p, At(box, 0.84f, 0.14f), box.height * 0.16f, new Color(0.85f, 0.9f, 1f, 0.4f));
                Disc(p, At(box, 0.84f, 0.14f), box.height * 0.06f, new Color(0.92f, 0.94f, 1f));
                // the safe light far right
                Glow(p, At(box, 0.95f, 0.56f), box.height * 0.35f, new Color(1f, 0.75f, 0.35f, 0.45f));
                // pines along the back and front
                for (int i = 0; i < 22; i++)
                {
                    float x = i / 21f;
                    float h = 0.16f + (i * 37 % 10) * 0.012f;
                    var b = At(box, x, 0.24f);
                    Poly(p, new Color(0.03f, 0.06f, 0.07f), b + new Vector2(-box.height * 0.05f, 0f), b + new Vector2(0f, -box.height * h), b + new Vector2(box.height * 0.05f, 0f));
                }
                Rect(p, new Rect(box.x, box.y + box.height * 0.24f, box.width, box.height * 0.7f), new Color(0.06f, 0.08f, 0.1f));
            }
            else
            {
                Sky(p, box, new Color(0.14f, 0.16f, 0.24f), new Color(0.08f, 0.09f, 0.14f));
                // city blocks behind, lit windows
                for (int i = 0; i < 14; i++)
                {
                    float x = i / 14f, h = 0.08f + (i * 53 % 7) * 0.02f;
                    var r = new Rect(box.x + x * box.width, box.y + box.height * (0.22f - h), box.width / 14f - 6f, box.height * h);
                    Rect(p, r, new Color(0.1f, 0.12f, 0.18f));
                    for (int w = 0; w < 4; w++)
                        Rect(p, new Rect(r.x + 6f + w * (r.width - 12f) / 4f, r.y + 8f, 6f, 6f), (i + w) % 3 == 0 ? new Color(1f, 0.85f, 0.5f, 0.8f) : new Color(0.2f, 0.24f, 0.32f));
                }
                Rect(p, new Rect(box.x, box.y + box.height * 0.22f, box.width, box.height * 0.72f), new Color(0.16f, 0.17f, 0.2f));
                for (float x = box.x - Mathf.Repeat(now * 80f, 70f); x < box.xMax; x += 70f)
                    Rect(p, new Rect(x, box.y + box.height * 0.55f - 2f, 36f, 4f), new Color(1f, 0.85f, 0.3f, 0.6f));
            }
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            float x = Hunter(tokens, count, now);
            var at = At(box, x, 0.55f);
            if (night)
            {
                // the creature: a ragged black shape over the ground, long arms reaching, two lamps for eyes
                float h = box.height * 0.42f;
                float sway = Mathf.Sin(now * 3f) * 6f;
                Glow(p, at, h * 0.9f, new Color(0f, 0f, 0f, 0.7f), 4);
                var body = new[]
                {
                    at + new Vector2(-h * 0.45f, h * 0.5f), at + new Vector2(-h * 0.4f, -h * 0.1f), at + new Vector2(-h * 0.25f, -h * 0.45f + sway),
                    at + new Vector2(0f, -h * 0.55f + sway), at + new Vector2(h * 0.2f, -h * 0.42f + sway), at + new Vector2(h * 0.32f, -h * 0.05f),
                    at + new Vector2(h * 0.58f, h * 0.05f + sway * 0.5f), at + new Vector2(h * 0.3f, h * 0.15f), at + new Vector2(h * 0.25f, h * 0.5f),
                };
                Poly(p, new Color(0.01f, 0.01f, 0.02f, 0.96f), body);
                // claws on the reaching arm
                for (int k = 0; k < 3; k++)
                    Line(p, at + new Vector2(h * 0.55f, h * 0.05f + sway * 0.5f), at + new Vector2(h * 0.7f, h * (-0.05f + k * 0.07f) + sway * 0.5f), 3f, new Color(0.02f, 0.02f, 0.03f));
                float blink = Mathf.Repeat(now, 3.2f) < 0.12f ? 0.1f : 1f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var eye = at + new Vector2(h * 0.05f + s * h * 0.09f, -h * 0.32f + sway);
                    Glow(p, eye, 22f, new Color(1f, 0.15f, 0.1f, 0.8f), 3);
                    Box(p, eye, 13f, 6f * blink, s * 10f, 2f, new Color(1f, 0.85f, 0.6f));
                }
            }
            else
            {
                // the police car: black and white, lights flashing red and blue
                Car(p, at, 0f, CarLength(box) * 1.1f, new Color(0.95f, 0.95f, 0.97f), false, false);
                bool red = Mathf.Repeat(now * 3f, 1f) < 0.5f;
                Glow(p, at + new Vector2(-4f, -6f), 40f, red ? new Color(1f, 0.15f, 0.15f, 0.6f) : new Color(0.2f, 0.4f, 1f, 0.6f), 3);
                Box(p, at + new Vector2(-4f, -4f), 6f, 6f, 0f, 1f, new Color(1f, 0.2f, 0.2f));
                Box(p, at + new Vector2(-4f, 4f), 6f, 6f, 0f, 1f, new Color(0.25f, 0.45f, 1f));
            }
        }
    }

    // ---------- the maze: each from its own door to the one way out ----------

    sealed class MazeScene : LoadingScene
    {
        const int W = 13, H = 7;
        // walls: right of each cell, below each cell
        bool[,] right, down;
        readonly Dictionary<int, List<Vector2Int>> paths = new();
        int seed = -1;

        public override void Restart(int token) => Build(token);

        void Build(int token)
        {
            if (seed == token && right != null) return;
            seed = token;
            right = new bool[W, H];
            down = new bool[W, H];
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) right[x, y] = down[x, y] = true;
            var random = new System.Random(4242 + token);
            var seen = new bool[W, H];
            var stack = new Stack<Vector2Int>();
            stack.Push(new Vector2Int(W - 1, H / 2));
            seen[W - 1, H / 2] = true;
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                var options = new List<Vector2Int>();
                foreach (var d in dirs)
                {
                    var n = c + d;
                    if (n.x >= 0 && n.x < W && n.y >= 0 && n.y < H && !seen[n.x, n.y]) options.Add(n);
                }
                if (options.Count == 0) { stack.Pop(); continue; }
                var next = options[random.Next(options.Count)];
                if (next.x != c.x) right[Mathf.Min(next.x, c.x), c.y] = false;
                else down[c.x, Mathf.Min(next.y, c.y)] = false;
                seen[next.x, next.y] = true;
                stack.Push(next);
            }
            paths.Clear();
        }

        List<Vector2Int> PathFrom(int row)
        {
            if (paths.TryGetValue(row, out var known)) return known;
            var goal = new Vector2Int(W - 1, H / 2);
            var from = new Dictionary<Vector2Int, Vector2Int>();
            var queue = new Queue<Vector2Int>();
            var start = new Vector2Int(0, row);
            queue.Enqueue(start);
            from[start] = start;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == goal) break;
                foreach (var n in Open(c))
                    if (!from.ContainsKey(n)) { from[n] = c; queue.Enqueue(n); }
            }
            var path = new List<Vector2Int>();
            for (var c = goal; ; c = from[c])
            {
                path.Add(c);
                if (c == start || !from.ContainsKey(c)) break;
            }
            path.Reverse();
            paths[row] = path;
            return path;
        }

        IEnumerable<Vector2Int> Open(Vector2Int c)
        {
            if (c.x < W - 1 && !right[c.x, c.y]) yield return new Vector2Int(c.x + 1, c.y);
            if (c.x > 0 && !right[c.x - 1, c.y]) yield return new Vector2Int(c.x - 1, c.y);
            if (c.y < H - 1 && !down[c.x, c.y]) yield return new Vector2Int(c.x, c.y + 1);
            if (c.y > 0 && !down[c.x, c.y - 1]) yield return new Vector2Int(c.x, c.y - 1);
        }

        Rect Grid(Rect box)
        {
            float cell = Mathf.Min(box.width * 0.86f / W, box.height * 0.86f / H);
            return new Rect(box.center.x - cell * W * 0.5f, box.center.y - cell * H * 0.5f + box.height * 0.03f, cell * W, cell * H);
        }

        Vector2 Cell(Rect g, Vector2Int c) => new(g.x + (c.x + 0.5f) * g.width / W, g.y + (c.y + 0.5f) * g.height / H);

        readonly List<Vector2> scratch = new();

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            if (right == null) Build(0);
            var g = Grid(box);
            int row = count <= 1 ? 0 : Mathf.RoundToInt(index * (H - 1f) / Mathf.Max(1, count - 1));
            var path = PathFrom(row);
            scratch.Clear();
            scratch.Add(new Vector2(g.x - g.width / W * 0.6f, Cell(g, path[0]).y));
            foreach (var c in path) scratch.Add(Cell(g, c));
            scratch.Add(new Vector2(g.xMax + g.width / W * 0.9f, Cell(g, path[path.Count - 1]).y));
            t.at = Along(scratch, t.shown, out t.angle);
            // a few side by side share a door: nudged apart
            t.at.y += (index % 2 == 0 ? -1f : 1f) * (count > H ? 5f : 0f);
            t.size = Mathf.Min(1f, g.height / H / CarLength(box) * 1.25f);
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            if (right == null) Build(0);
            Sky(p, box, new Color(0.2f, 0.17f, 0.12f), new Color(0.12f, 0.1f, 0.07f));
            var g = Grid(box);
            float cw = g.width / W, ch = g.height / H;
            Rect(p, new Rect(g.x - 6f, g.y - 6f, g.width + 12f, g.height + 12f), new Color(0.55f, 0.46f, 0.35f), 6f);
            // each player's way out traced faintly in their colour
            for (int i = 0; i < count; i++)
            {
                int row = count <= 1 ? 0 : Mathf.RoundToInt(i * (H - 1f) / Mathf.Max(1, count - 1));
                var path = PathFrom(row);
                scratch.Clear();
                foreach (var c in path) scratch.Add(Cell(g, c));
                Path(p, scratch, tokens[i].shown, cw * 0.22f, Alpha(tokens[i].color, 0.45f));
            }
            var wall = new Color(0.3f, 0.22f, 0.14f);
            float thick = Mathf.Max(3f, cw * 0.12f);
            Line(p, new Vector2(g.x, g.y), new Vector2(g.xMax, g.y), thick, wall);
            Line(p, new Vector2(g.x, g.yMax), new Vector2(g.xMax, g.yMax), thick, wall);
            for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
            {
                float x0 = g.x + x * cw, y0 = g.y + y * ch;
                if (right[x, y] && !(x == W - 1 && y == H / 2)) Line(p, new Vector2(x0 + cw, y0), new Vector2(x0 + cw, y0 + ch), thick, wall);
                if (down[x, y] && y < H - 1) Line(p, new Vector2(x0, y0 + ch), new Vector2(x0 + cw, y0 + ch), thick, wall);
            }
            // the way out: a green light
            var exit = new Vector2(g.xMax, g.y + (H / 2 + 0.5f) * ch);
            Glow(p, exit + new Vector2(cw * 0.5f, 0f), ch * 1.4f, new Color(0.3f, 1f, 0.5f, 0.5f + 0.2f * Mathf.Sin(now * 4f)));
        }
    }

    // ---------- light trails ----------

    sealed class TronScene : LoadingScene
    {
        readonly Dictionary<int, List<Vector2>> trails = new();
        int seed;

        public override void Restart(int token)
        {
            seed = token;
            trails.Clear();
        }

        List<Vector2> Trail(Rect box, int index, int count)
        {
            if (trails.TryGetValue(index, out var known) && known.Count > 0 && Mathf.Abs(known[0].x - (box.x + box.width * 0.06f)) < 0.5f) return known;
            var random = new System.Random(seed * 31 + index * 977);
            var list = new List<Vector2>();
            float y = Lane(index, count, 0.2f, 0.86f);
            float x = 0.06f;
            list.Add(At(box, x, y));
            while (x < 0.9f)
            {
                x = Mathf.Min(0.92f, x + 0.08f + (float)random.NextDouble() * 0.12f);
                list.Add(At(box, x, y));
                if (x >= 0.92f) break;
                float turn = ((float)random.NextDouble() - 0.5f) * 0.18f;
                y = Mathf.Clamp(y + turn, 0.14f, 0.9f);
                list.Add(At(box, x, y));
            }
            trails[index] = list;
            return list;
        }

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            t.at = Along(Trail(box, index, count), t.shown, out t.angle);
            t.size = 0.9f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.01f, 0.02f, 0.05f), new Color(0.02f, 0.05f, 0.1f));
            for (int i = 0; i <= 24; i++)
                Line(p, At(box, i / 24f, 0f), At(box, i / 24f, 1f), 1f, new Color(0f, 0.9f, 1f, 0.12f), LineCap.Butt);
            for (int i = 0; i <= 12; i++)
                Line(p, At(box, 0f, i / 12f), At(box, 1f, i / 12f), 1f, new Color(0f, 0.9f, 1f, 0.12f), LineCap.Butt);
            for (int i = 0; i < count; i++)
            {
                var trail = Trail(box, i, count);
                var c = tokens[i].color;
                Path(p, trail, tokens[i].shown, 12f, Alpha(c, 0.18f));
                Path(p, trail, tokens[i].shown, 5f, Alpha(Shade(c, 0.3f), 0.9f));
                Path(p, trail, tokens[i].shown, 1.5f, Color.white);
            }
        }
    }

    sealed class PaintScene : LoadingScene
    {
        readonly List<Vector2> scratch = new();

        void Stroke(Rect box, int index, int count)
        {
            scratch.Clear();
            float lane = Lane(index, count, 0.2f, 0.84f);
            for (int k = 0; k <= 40; k++)
            {
                float u = k / 40f;
                scratch.Add(At(box, 0.06f + u * 0.86f, lane + Mathf.Sin(u * 9f + index * 1.7f) * 0.06f));
            }
        }

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            Stroke(box, index, count);
            t.at = Along(scratch, t.shown, out t.angle);
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.95f, 0.93f, 0.88f), new Color(0.88f, 0.86f, 0.8f));
            // old splats
            for (int i = 0; i < 18; i++)
                Disc(p, At(box, (i * 0.137f) % 1f, (i * 0.311f) % 1f), 10f + (i % 5) * 8f, Alpha(Color.HSVToRGB((i * 0.17f) % 1f, 0.5f, 0.95f), 0.25f));
            for (int i = 0; i < count; i++)
            {
                Stroke(box, i, count);
                Path(p, scratch, tokens[i].shown, CarLength(box) * 0.7f, tokens[i].color);
                Path(p, scratch, tokens[i].shown, CarLength(box) * 0.25f, Shade(tokens[i].color, 0.25f));
            }
        }
    }

    // ---------- the rest ----------

    sealed class FootballScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float lane = Lane(index, count, 0.2f, 0.86f);
            t.at = At(box, Mathf.Lerp(0.1f, 0.8f, Ease(t.shown)), Mathf.Lerp(lane, 0.53f, Ease(t.shown) * 0.5f));
            t.angle = Mathf.Lerp(0f, (0.53f - lane) * 50f, Ease(t.shown));
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            for (int i = 0; i < 12; i++)
                Rect(p, new Rect(box.x + box.width * i / 12f, box.y, box.width / 12f + 1f, box.height), i % 2 == 0 ? new Color(0.22f, 0.56f, 0.26f) : new Color(0.25f, 0.62f, 0.29f));
            var line = new Color(1f, 1f, 1f, 0.75f);
            Line(p, At(box, 0.5f, 0.04f), At(box, 0.5f, 0.96f), 3f, line, LineCap.Butt);
            Ring(p, At(box, 0.5f, 0.5f), box.height * 0.16f, 3f, line);
            Line(p, At(box, 0.86f, 0.28f), At(box, 0.86f, 0.78f), 3f, line, LineCap.Butt);
            Line(p, At(box, 0.86f, 0.28f), At(box, 0.98f, 0.28f), 3f, line, LineCap.Butt);
            Line(p, At(box, 0.86f, 0.78f), At(box, 0.98f, 0.78f), 3f, line, LineCap.Butt);
            // the goal and its net
            var goal = new Rect(box.x + box.width * 0.955f, box.y + box.height * 0.4f, box.width * 0.04f, box.height * 0.26f);
            Rect(p, goal, new Color(1f, 1f, 1f, 0.2f));
            for (int i = 0; i < 6; i++) Line(p, new Vector2(goal.x, goal.y + goal.height * i / 5f), new Vector2(goal.xMax, goal.y + goal.height * i / 5f), 1f, new Color(1f, 1f, 1f, 0.5f));
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            // the ball, just ahead of whoever leads
            float lead = 0f;
            Vector2 at = At(box, 0.5f, 0.53f);
            for (int i = 0; i < count; i++)
                if (tokens[i].shown >= lead) { lead = tokens[i].shown; at = tokens[i].at; }
            var ball = at + new Vector2(CarLength(box) * 0.85f, 0f);
            Disc(p, ball + new Vector2(2f, 3f), 11f, new Color(0f, 0f, 0f, 0.3f));
            Disc(p, ball, 11f, Color.white);
            float spin = now * 6f;
            for (int k = 0; k < 3; k++)
                Disc(p, ball + new Vector2(Mathf.Cos(spin + k * 2.1f), Mathf.Sin(spin + k * 2.1f)) * 5f, 3f, Ink);
        }
    }

    sealed class TileScene : LoadingScene
    {
        const int Cols = 9;

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float lane = Lane(index, count, 0.22f, 0.84f);
            float step = t.shown * (Cols - 1);
            int from = Mathf.FloorToInt(step);
            float hop = step - from;
            float x = Mathf.Lerp(0.1f, 0.9f, (from + Ease(hop)) / (Cols - 1f));
            t.at = At(box, x, lane);
            t.lift = t.shown < 1f ? Mathf.Sin(hop * Mathf.PI) * CarLength(box) * 0.5f : 0f;
            t.angle = 0f;
            t.size = 0.9f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.18f, 0.12f, 0.16f), new Color(0.1f, 0.07f, 0.1f));
            int rows = Mathf.Max(1, count);
            float cw = box.width * 0.8f / (Cols - 1) * 0.92f;
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                var at = At(box, Mathf.Lerp(0.1f, 0.9f, c / (Cols - 1f)), Lane(r, rows, 0.22f, 0.84f));
                float h = Mathf.Min(box.height * 0.64f / rows, box.height * 0.12f);
                var tile = Color.HSVToRGB(((c * 0.11f) + r * 0.05f) % 1f, 0.35f, 0.95f);
                bool lit = tokens.Count > r && tokens[r].shown * (Cols - 1) >= c - 0.01f;
                Rect(p, new Rect(at.x - cw * 0.5f, at.y - h * 0.4f, cw, h * 0.8f), lit ? tile : Shade(tile, -0.55f), 5f);
                // pips: the tile's number
                for (int k = 0; k <= c % 4; k++)
                    Disc(p, at + new Vector2((k - (c % 4) * 0.5f) * 8f, h * 0.22f), 2.5f, new Color(0f, 0f, 0f, 0.4f));
            }
        }
    }

    sealed class DynoScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float u = count <= 1 ? 0.5f : Mathf.Lerp(0.12f, 0.88f, index / (float)(count - 1));
            t.at = At(box, u, 0.72f);
            t.angle = -90f;
            // rocking on the rollers, harder with the revs
            t.at.x += Mathf.Sin(now * 30f + index) * 1.2f * t.shown;
            t.size = 1.1f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.16f, 0.17f, 0.2f), new Color(0.1f, 0.11f, 0.13f));
            Rect(p, new Rect(box.x, box.y + box.height * 0.58f, box.width, box.height * 0.42f), new Color(0.22f, 0.23f, 0.26f));
            for (int i = 0; i < count; i++)
            {
                float u = count <= 1 ? 0.5f : Mathf.Lerp(0.12f, 0.88f, i / (float)(count - 1));
                var bay = At(box, u, 0.72f);
                float len = CarLength(box) * 1.1f;
                // yellow bay lines and the rollers under the drive wheels
                Rect(p, new Rect(bay.x - len * 0.6f, bay.y - len * 0.75f, len * 1.2f, len * 1.5f), new Color(1f, 0.8f, 0.2f, 0.25f), 4f);
                for (int s = -1; s <= 1; s += 2)
                    Rect(p, new Rect(bay.x - len * 0.45f, bay.y + len * 0.28f + s * 3f, len * 0.9f, 5f), new Color(0.6f, 0.62f, 0.66f), 2f);
                // the gauge over the bay: the needle climbs with the load
                var g = At(box, u, 0.3f);
                float r = Mathf.Min(box.height * 0.18f, box.width / Mathf.Max(2, count) * 0.38f);
                Disc(p, g, r, new Color(0.06f, 0.07f, 0.09f));
                Ring(p, g, r, 3f, new Color(1f, 1f, 1f, 0.3f));
                p.strokeColor = new Color(1f, 0.3f, 0.25f);
                p.lineWidth = 4f;
                p.BeginPath();
                p.Arc(g, r * 0.82f, new Angle(-20f, AngleUnit.Degree), new Angle(30f, AngleUnit.Degree));
                p.Stroke();
                float k = tokens[i].shown + (tokens[i].shown >= 1f ? Mathf.Sin(now * 25f) * 0.015f : 0f);
                float a = Mathf.Lerp(150f, 390f, Mathf.Clamp01(k)) * Mathf.Deg2Rad;
                Line(p, g, g + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.85f, 3f, tokens[i].color);
                Disc(p, g, 5f, Color.white);
            }
        }
    }

    sealed class FlagScene : LoadingScene
    {
        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float lane = Lane(index, count, 0.25f, 0.82f);
            float k = Ease(t.shown);
            t.at = At(box, Mathf.Lerp(0.16f, 0.82f, k), Mathf.Lerp(lane, 0.53f, Mathf.Pow(k, 3f) * 0.6f));
            t.angle = 0f;
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.3f, 0.5f, 0.3f), new Color(0.2f, 0.36f, 0.2f));
            Base(p, At(box, 0.08f, 0.53f), box.height * 0.2f, new Color(0.25f, 0.5f, 1f), now);
            Base(p, At(box, 0.92f, 0.53f), box.height * 0.2f, new Color(1f, 0.3f, 0.25f), now);
        }

        static void Base(Painter2D p, Vector2 c, float r, Color color, float now)
        {
            Disc(p, c, r, Alpha(color, 0.3f));
            Ring(p, c, r, 4f, color);
            var top = c + new Vector2(0f, -r * 0.9f);
            Line(p, c, top, 4f, Ink);
            Poly(p, color, top, top + new Vector2(r * 0.55f, r * 0.12f + Mathf.Sin(now * 5f) * 3f), top + new Vector2(0f, r * 0.3f));
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            // each carries a flag on its back
            for (int i = 0; i < count; i++)
            {
                var t = tokens[i];
                var pole = t.at + new Vector2(-CarLength(box) * 0.35f, 0f);
                var top = pole + new Vector2(0f, -CarLength(box) * 0.7f);
                Line(p, pole, top, 2.5f, Ink);
                Poly(p, new Color(1f, 0.3f, 0.25f), top, top + new Vector2(-18f, 5f + Mathf.Sin(now * 9f + i) * 3f), top + new Vector2(0f, 12f));
            }
        }
    }

    sealed class ParkingScene : LoadingScene
    {
        readonly bool valet;
        public ParkingScene(bool valet) => this.valet = valet;

        Vector2 Bay(Rect box, int index, int count, out bool top)
        {
            int perRow = Mathf.Max(1, (count + 1) / 2);
            top = index % 2 == 0;
            int col = index / 2;
            float u = perRow <= 1 ? 0.5f : Mathf.Lerp(0.2f, 0.85f, col / (float)(perRow - 1));
            return At(box, u, top ? 0.26f : 0.8f);
        }

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            var bay = Bay(box, index, count, out bool top);
            var aisleY = At(box, 0f, 0.53f).y;
            var start = new Vector2(box.x - CarLength(box), aisleY);
            var turn = new Vector2(bay.x, aisleY);
            float k = t.shown;
            const float Split = 0.75f;
            if (k < Split)
            {
                t.at = Vector2.Lerp(start, turn, Ease(k / Split));
                t.angle = 0f;
            }
            else
            {
                float j = Ease((k - Split) / (1f - Split));
                t.at = Vector2.Lerp(turn, bay, j);
                t.angle = Mathf.Lerp(0f, top ? -90f : 90f, Mathf.Clamp01(j * 1.6f));
            }
            t.size = 1f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.24f, 0.25f, 0.28f), new Color(0.2f, 0.21f, 0.24f));
            if (valet)
            {
                // the hotel's awning and the valet's stand on the right
                Rect(p, new Rect(box.x + box.width * 0.9f, box.y, box.width * 0.1f, box.height), new Color(0.16f, 0.2f, 0.36f));
                for (int i = 0; i < 6; i++)
                    Rect(p, new Rect(box.x + box.width * 0.9f, box.y + box.height * (0.08f + i * 0.15f), box.width * 0.1f, box.height * 0.07f), i % 2 == 0 ? new Color(0.9f, 0.75f, 0.35f) : new Color(0.2f, 0.25f, 0.45f));
            }
            Line(p, At(box, 0.02f, 0.53f), At(box, 0.98f, 0.53f), 3f, new Color(1f, 0.85f, 0.3f, 0.5f), LineCap.Butt);
            for (int i = 0; i < count; i++)
            {
                var bay = Bay(box, i, count, out bool top);
                float len = CarLength(box);
                var color = tokens[i].shown >= 1f ? LoadingArt.ReadyGreen : new Color(1f, 1f, 1f, 0.8f);
                // the bay's three white lines (open toward the aisle), green once its car is in
                float w = len * 0.9f, h = len * 1.4f;
                float yEnd = top ? bay.y - h * 0.5f : bay.y + h * 0.5f;
                Line(p, new Vector2(bay.x - w * 0.5f, bay.y - h * 0.5f), new Vector2(bay.x - w * 0.5f, bay.y + h * 0.5f), 3f, color, LineCap.Butt);
                Line(p, new Vector2(bay.x + w * 0.5f, bay.y - h * 0.5f), new Vector2(bay.x + w * 0.5f, bay.y + h * 0.5f), 3f, color, LineCap.Butt);
                Line(p, new Vector2(bay.x - w * 0.5f, yEnd), new Vector2(bay.x + w * 0.5f, yEnd), 3f, color, LineCap.Butt);
            }
        }
    }

    // ---------- car bowling: down the lanes into the pins ----------

    sealed class BowlingScene : LoadingScene
    {
        static readonly Color Wood = new(0.86f, 0.62f, 0.36f), WoodDark = new(0.62f, 0.4f, 0.2f), Pin = new(0.97f, 0.96f, 0.92f), PinRed = new(0.86f, 0.12f, 0.16f);

        static float LaneY(int index, int count) => Lane(index, count, 0.2f, 0.84f);

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            // roll down the lane, the last stretch with the throttle cut (a touch slower)
            float k = Ease(t.shown);
            float y = LaneY(index, count);
            t.at = Vector2.Lerp(At(box, 0.08f, y), At(box, 0.74f, y), k);
            t.angle = 0f;
            t.size = 0.9f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.16f, 0.1f, 0.3f), new Color(0.08f, 0.05f, 0.16f));
            int n = Mathf.Max(1, count);
            float band = Mathf.Min(box.height * 0.11f, box.height * 0.7f / n);
            for (int i = 0; i < n; i++)
            {
                float y = LaneY(i, n);
                var middle = At(box, 0.5f, y);
                Rect(p, new Rect(box.x + box.width * 0.04f, middle.y - band * 0.42f, box.width * 0.9f, band * 0.84f), Wood, 4f);
                // the arrows a third of the way down
                for (int j = -1; j <= 1; j++)
                    Disc(p, At(box, 0.4f + Mathf.Abs(j) * 0.015f, y) + new Vector2(0f, j * band * 0.18f), 2.2f, WoodDark);
                // the pins: standing till that lane's car gets there, then flung about
                var token = i < tokens.Count ? tokens[i] : null;
                bool hit = token != null && token.shown >= 0.97f;
                var head = At(box, 0.8f, y);
                float step = band * 0.16f;
                int pin = 0;
                for (int row = 0; row < 4; row++)
                    for (int k = 0; k <= row; k++, pin++)
                    {
                        var at = head + new Vector2(row * step * 1.3f, (k - row * 0.5f) * step * 1.4f);
                        if (hit)
                        {
                            float a = (pin * 2.39f + i) % (Mathf.PI * 2f);
                            at += new Vector2(Mathf.Abs(Mathf.Cos(a)) * step * 2.2f, Mathf.Sin(a) * step * 1.6f);
                        }
                        Disc(p, at, step * 0.48f, hit ? Alpha(Pin, 0.75f) : Pin);
                        Disc(p, at, step * 0.2f, hit ? Alpha(PinRed, 0.6f) : PinRed);
                    }
            }
            Line(p, At(box, 0.3f, 0.08f), At(box, 0.3f, 0.95f), 3f, new Color(1f, 0.8f, 0.1f, 0.7f), LineCap.Butt);
        }
    }

    // ---------- rising lava: up the steps ahead of the slowest loader's lava ----------

    sealed class LavaScene : LoadingScene
    {
        static readonly Color Stone = new(0.55f, 0.46f, 0.4f), StoneTop = new(0.86f, 0.8f, 0.7f), Basalt = new(0.18f, 0.15f, 0.17f);
        static readonly Color Hot = new(1f, 0.5f, 0.1f), Crust = new(0.55f, 0.12f, 0.04f);

        // the mound's top at a distance from the middle (box share), the steps joined by short ramps
        static float Surface(float d)
        {
            float[] edge = { 0.07f, 0.17f, 0.28f };
            float[] top = { 0.44f, 0.58f, 0.72f, 0.86f };
            const float ramp = 0.035f;
            for (int i = 0; i < edge.Length; i++)
            {
                if (d < edge[i] - ramp) return top[i];
                if (d < edge[i] + ramp) return Mathf.Lerp(top[i], top[i + 1], Mathf.InverseLerp(edge[i] - ramp, edge[i] + ramp, d));
            }
            return top[^1];
        }

        static float PathD(int index, int count, float k)
        {
            float start = 0.44f - (index / 2 % 3) * 0.02f;
            float end = 0.012f + (index / 2) % 4 * 0.012f;
            return Mathf.Lerp(start, end, k);
        }

        public override void Place(Rect box, float now, int index, int count, Token t)
        {
            float side = index % 2 == 0 ? -1f : 1f;
            float k = Ease(t.shown);
            float d = PathD(index, count, k);
            float carHalf = CarLength(box) * 0.22f / box.height;
            t.at = At(box, 0.5f + side * d, Surface(d) - carHalf);
            float ahead = Mathf.Max(0f, d - 0.01f);
            float rise = (Surface(d) - Surface(ahead)) * box.height;
            float run = (d - ahead) * box.width;
            float slope = Mathf.Atan2(rise, Mathf.Max(0.01f, run)) * Mathf.Rad2Deg;
            t.angle = side < 0f ? -slope : 180f + slope;
            t.size = 0.85f;
            t.lift = 0f;
            t.hidden = false;
        }

        public override void DrawBack(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            Sky(p, box, new Color(0.24f, 0.07f, 0.06f), new Color(0.5f, 0.15f, 0.06f));
            // the crater's far wall
            Poly(p, Basalt, At(box, 0f, 0.5f), At(box, 0.2f, 0.36f), At(box, 0.8f, 0.36f), At(box, 1f, 0.5f), At(box, 1f, 1f), At(box, 0f, 1f));
            // the mound, step by step
            float[] edge = { 0.07f, 0.17f, 0.28f, 0.47f };
            float[] top = { 0.44f, 0.58f, 0.72f, 0.86f };
            for (int i = edge.Length - 1; i >= 0; i--)
            {
                var r = new Rect(box.x + box.width * (0.5f - edge[i]), box.y + box.height * top[i], box.width * edge[i] * 2f, box.height * (1f - top[i]));
                Rect(p, r, Shade(Stone, -0.08f * i));
                Rect(p, new Rect(r.x, r.y, r.width, 3f), StoneTop);
            }
            // the ramps between them
            for (int i = 0; i < 3; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    float a = edge[i] - 0.035f, b = edge[i] + 0.035f;
                    Poly(p, Shade(Stone, 0.1f), At(box, 0.5f + side * a, top[i]), At(box, 0.5f + side * b, top[i + 1]),
                        At(box, 0.5f + side * b, 1f), At(box, 0.5f + side * a, 1f));
                }
            // the flag on top
            var foot = At(box, 0.5f, 0.44f);
            Line(p, foot, foot - new Vector2(0f, box.height * 0.12f), 3f, StoneTop, LineCap.Butt);
            Poly(p, ReadyGreen, foot - new Vector2(0f, box.height * 0.12f), foot - new Vector2(-box.height * 0.07f, box.height * 0.095f), foot - new Vector2(0f, box.height * 0.07f));
        }

        public override void DrawFront(Painter2D p, Rect box, float now, IReadOnlyList<Token> tokens, int count)
        {
            // the lava follows the slowest loader up, never quite over it
            float slowest = Slowest(tokens, count);
            float level = Mathf.Lerp(0.95f, 0.5f, slowest * slowest);
            float wave = Mathf.Sin(now * 1.7f) * 0.004f;
            var r = new Rect(box.x, box.y + box.height * (level + wave), box.width, box.height * (1f - level - wave));
            Rect(p, r, Crust);
            Rect(p, new Rect(r.x, r.y, r.width, Mathf.Min(r.height, box.height * 0.025f)), Hot);
            for (int i = 0; i < 9; i++)
            {
                float u = (i * 0.137f + now * 0.02f * (i % 2 == 0 ? 1f : -1f)) % 1f;
                if (u < 0f) u += 1f;
                float pop = Mathf.Repeat(now * 0.6f + i * 0.31f, 1f);
                Glow(p, new Vector2(box.x + box.width * u, r.y + box.height * 0.035f), box.height * 0.012f * (0.6f + pop), Alpha(Hot, 0.5f * (1f - pop)), 3);
            }
        }
    }
}
