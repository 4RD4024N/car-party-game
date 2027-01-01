using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.EditorTools;
using CarParty.Fx;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using static CarParty.PitchGen.EditorTools.PitchPlace;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.FlagGen.EditorTools
{
    // the station: lander, greenhouse, domes, machines, and what lies out on the plain
    public static partial class FlagMars
    {
        static readonly Color32 Hull = new(236, 236, 232, 255), HullShade = new(204, 208, 210, 255), Panel = new(172, 180, 186, 255), Steel = new(138, 146, 154, 255), Dark = new(62, 68, 76, 255), Black = new(30, 33, 38, 255),
            Foil = new(226, 170, 62, 255), FoilDark = new(196, 138, 44, 255), Orange = new(236, 122, 36, 255), Hazard = new(244, 196, 48, 255), Lit = new(255, 226, 168, 255), Cool = new(150, 220, 246, 255), Solar = new(38, 62, 112, 255), Leaf = new(82, 160, 66, 255), LeafDark = new(50, 122, 58, 255), Teal = new(58, 142, 138, 255);
        static Material Glass => Copy(Folder + "/M_Mars_Glass.mat", "Assets/_Game/PitchGen/Kit/M_Pitch_Glass.mat", new (string, string)[0], ("_Smoothness", 0.35f));

        static Vector3 AtField(int k, float x, float y) => On(k, x, y, FieldAt(-k * x, -y));

        static void Seen(Transform root, string name, Shape s, bool shadow = true)
        {
            var mesh = Keep(s.Loose(name.Replace(" ", "")), Assets);
            if (mesh.subMeshCount > 1) Show(root, name, mesh, shadow, CoatBaker.Coat(), Glass);
            else Show(root, name, mesh, shadow, CoatBaker.Coat());
        }

        /// <summary>A lamp that blinks, a thing of its own.</summary>
        static void Beacon(Transform root, Vector3 at, float size, float phase)
        {
            var s = new Shape();
            s.Turned(Vector3.zero, Quaternion.identity, 8, 0.4f, 3f, (0.35f, 0f, new Color32(255, 70, 50, 255)), (0.5f, 0.4f, new Color32(255, 70, 50, 255)), (0.3f, 0.9f, new Color32(255, 70, 50, 255)), (0f, 1f, new Color32(255, 70, 50, 255)));
            var go = Show(root, "Beacon", Keep(s.Loose("Beacon"), Assets), false, CoatBaker.Coat());
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            go.transform.localPosition = at;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<SumoRoofBlink>().Configure(1.8f, 0.5f, phase, null);
        }

        // ---------- the middle ----------

        static void Middle(Transform root)
        {
            var solid = new GameObject("Middle solids").transform;
            solid.SetParent(root, false);
            var metal = Surface("Metal");
            var s = new Shape();
            const float floor = -2.4f, lo = 0.55f, hi = 2.9f;
            // the descent stage: eight sides in foil, bays in every other
            for (int i = 0; i < 8; i++)
            {
                var q = Quaternion.Euler(0f, i * 45f, 0f);
                Vector3 P(float x, float y, float z) => q * new Vector3(x, y, z);
                float w = 3.5f * Mathf.Tan(Mathf.PI / 8f);
                Facing(s, i % 2 == 0 ? Foil : FoilDark, 0.6f, 0f, q * Vector3.forward, P(-w, lo, 3.5f), P(w, lo, 3.5f), P(w, hi, 3.5f), P(-w, hi, 3.5f));
                if (i % 2 == 0)
                {
                    s.Box(P(0f, (lo + hi) * 0.5f, 3.55f), new Vector3(1.9f, 1.5f, 0.22f), Hull, q, 0.35f);
                    s.Box(P(0f, (lo + hi) * 0.5f, 3.66f), new Vector3(1.5f, 1.1f, 0.06f), HullShade, q, 0.35f);
                }
                else foreach (float x in new[] { -0.7f, 0f, 0.7f }) s.Box(P(x, (lo + hi) * 0.5f, 3.52f), new Vector3(0.12f, 2.2f, 0.12f), FoilDark, q, 0.6f);
                foreach (float y in new[] { lo, hi }) s.Box(P(0f, y, 3.46f), new Vector3(w * 2f + 0.1f, 0.16f, 0.2f), Dark, q, 0.4f);
            }
            s.Turned(Vector3.up * lo, Quaternion.Euler(0f, 22.5f, 0f), 8, 0.4f, (0f, 0f, Dark), (3.7f, 0f, Dark));
            s.Turned(Vector3.up * hi, Quaternion.Euler(0f, 22.5f, 0f), 8, 0.4f, (3.75f, 0f, Steel), (0f, 0.05f, Steel));
            s.Turned(Vector3.up * -1.25f, Quaternion.identity, 16, 0.5f, (1.3f, 0f, Dark), (0.95f, 0.75f, Dark), (0.55f, 1.8f, Steel), (0.5f, 1.8f, Black), (0.9f, 0.75f, new Color32(150, 80, 40, 255)), (1.22f, 0.02f, Black));
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, i * 90f, 0f);
                Vector3 P(float x, float y, float z) => q * new Vector3(x, y, z);
                s.Bar(P(0f, 2.5f, 3.3f), P(0f, floor + 0.45f, 6.3f), 0.2f, 0.17f, Hull, 10, 0.4f);
                s.Bar(P(0f, 1.75f, 4.33f), P(0f, 0.6f, 5.14f), 0.27f, 0.27f, Foil, 10, 0.6f);
                foreach (int e in new[] { 1, -1 }) s.Bar(P(e * 1.3f, 0.8f, 3.3f), P(0f, floor + 1.5f, 5.2f), 0.1f, 0.09f, Steel, 7, 0.4f);
                s.Turned(P(0f, floor - 0.2f, 6.3f), q, 14, 0.45f, (0.85f, 0f, FoilDark), (1.02f, 0.4f, Foil), (0.95f, 0.5f, Foil), (0.3f, 0.55f, Steel), (0.26f, 0.8f, Steel), (0f, 0.85f, Steel));
                FlagKit.Round(solid, "Lander foot", P(0f, floor - 0.5f, 6.3f), 1.02f, 1.2f, "Metal");
                // tanks between the legs
                var d = Quaternion.Euler(0f, 45f, 0f) * q;
                Ball(s, d * new Vector3(0f, 3.62f, 2.65f), 0.8f, i % 2 == 0 ? Hull : Orange, 12);
            }
            // the cabin on it
            s.Turned(Vector3.up * hi, Quaternion.identity, 20, 0.4f, (2.45f, 0f, HullShade), (2.75f, 0.5f, Hull), (2.75f, 1.45f, Orange), (2.75f, 1.8f, Hull), (2.75f, 2.35f, HullShade), (2.15f, 3.3f, Hull), (1.15f, 4.15f, Steel), (1.15f, 4.6f, Dark), (0.8f, 4.62f, Dark), (0.8f, 4.95f, Steel), (0f, 5f, Steel));
            foreach (float a in new[] { -31f, 31f })
            {
                var q = Quaternion.Euler(0f, a, 0f);
                s.Box(q * new Vector3(0f, hi + 1.15f, 2.68f), new Vector3(1.3f, 0.8f, 0.24f), Dark, q, 0.3f);
                s.Box(q * new Vector3(0f, hi + 1.15f, 2.76f), new Vector3(1.05f, 0.56f, 0.14f), Cool, q, 0.6f, 1f);
            }
            s.Box(new Vector3(0f, hi + 0.98f, 2.76f), new Vector3(0.95f, 1.45f, 0.2f), Dark, null, 0.4f);
            s.Box(new Vector3(0f, hi + 0.1f, 3.4f), new Vector3(1.5f, 0.14f, 1.3f), Steel, null, 0.35f);
            foreach (int e in new[] { 1, -1 }) s.Bar(new Vector3(e * 0.45f, hi + 0.1f, 3.95f), new Vector3(e * 0.45f, floor + 0.7f, 6.1f), 0.08f, 0.08f, Hull, 6);
            for (int i = 0; i < 9; i++)
            {
                var p = Vector3.Lerp(new Vector3(0f, hi + 0.1f, 3.95f), new Vector3(0f, floor + 0.7f, 6.1f), (i + 0.5f) / 9f);
                s.Bar(p - Vector3.right * 0.45f, p + Vector3.right * 0.45f, 0.05f, 0.05f, Steel, 5);
            }
            Dish(s, new Vector3(-1.5f, hi + 3.4f, -1.2f), new Vector3(-2.4f, hi + 5.1f, -2f), new Vector3(-0.5f, 1f, -0.3f), 1.15f);
            s.Bar(new Vector3(0.5f, hi + 4.9f, 0f), new Vector3(0.5f, hi + 8.4f, 0f), 0.08f, 0.06f, Steel, 6);
            Beacon(root, new Vector3(0.5f, hi + 8.4f, 0f), 0.4f, 0f);
            Solid(solid, "Lander", new Vector3(0f, 4.3f, 0f), new Vector3(7f, 7.4f, 3f), metal);
            Solid(solid, "Lander", new Vector3(0f, 4.3f, 0f), new Vector3(3f, 7.4f, 7f), metal);
            foreach (float a in new[] { 45f, 135f }) Solid(solid, "Lander", new Vector3(0f, 4.3f, 0f), new Vector3(3f, 7.4f, 7f), metal, Quaternion.Euler(0f, a, 0f));
            FlagKit.Round(solid, "Lander engine", new Vector3(0f, floor - 0.5f, 0f), 1.35f, 3.4f, "Metal");
            Seen(root, "Lander", s);
            PrototypeBuilder.FlagPuffs(root, "Vapour", root.position + new Vector3(0f, floor + 0.3f, 0f), "FlagMarsVapour", new Color(0.97f, 0.95f, 0.92f, 0.22f), false, 26, 4f, new(3f, 5f), new(0.3f, 0.7f), new(0.7f, 1.3f), 40f, 1f, 2f);

            // the arch on the far side
            var rocks = new FlagRock();
            var foot = new Vector3(0f, -0.3f, 32.4f);
            rocks.Arch(foot, 2.8f, new Vector2(4.1f, 5.7f), x => new Vector2(6.9f - 0.1f * x * x, 8.6f - 0.12f * x * x), 1.7f, 9, 10, 18);
            Show(root, "Arch", Keep(rocks.Loose("Arch"), Assets), true, Rock);
            foreach (int e in new[] { 1, -1 }) FlagKit.Prism(solid, Assets, "Arch leg", new[] { new Vector2(-2.7f, 32.4f + e * 4.1f), new Vector2(2.7f, 32.4f + e * 4.1f), new Vector2(2.2f, 32.4f + e * 6.7f), new Vector2(-2.2f, 32.4f + e * 6.7f) }, -1f, 6f, "Stone");
            Solid(solid, "Arch top", foot + Vector3.up * 7.4f, new Vector3(5f, 2.8f, 12f), Surface("Stone"));
        }

        static void Ball(Shape s, Vector3 at, float r, Color32 c, int sides) => s.Turned(at, Quaternion.identity, sides, 0.45f, Enumerable.Range(0, 8).Select(i => (r * Mathf.Sin(Mathf.PI * i / 7f), -r * Mathf.Cos(Mathf.PI * i / 7f), i == 3 ? HullShade : c)).ToArray());

        static void Dish(Shape s, Vector3 from, Vector3 at, Vector3 way, float r)
        {
            var q = Quaternion.FromToRotation(Vector3.up, way.normalized);
            s.Bar(from, at, 0.1f, 0.1f, Steel, 6, 0.4f);
            s.Turned(at, q, 16, 0.35f, (0.1f, 0f, Steel), (r * 0.6f, r * 0.12f, HullShade), (r, r * 0.38f, Hull), (r * 0.97f, r * 0.4f, Hull), (r * 0.58f, r * 0.17f, Hull), (0f, r * 0.06f, Hull));
            s.Bar(at, at + q * Vector3.up * r * 0.75f, 0.05f, 0.04f, Steel, 5);
            s.Box(at + q * Vector3.up * r * 0.75f, Vector3.one * r * 0.16f, Orange, q);
        }

        // ---------- the greenhouse ----------

        static void Greenhouse(Transform root)
        {
            var solid = new GameObject("Greenhouse solids").transform;
            solid.SetParent(root, false);
            var s = new Shape();
            const float mid = 32.55f, half = 4.35f, spring = 1.3f, rise = 4.6f;
            const int bays = 10, steps = 10;
            // a point on the hoop: 0 at the field's side, 1 at the wall's; beyond, metres out from it
            Vector3 H(float x, float t, float beyond = 0f)
            {
                float a = Mathf.PI * t;
                return new Vector3(x, spring + (rise + beyond) * Mathf.Sin(a), -(mid - (half + beyond) * Mathf.Cos(a)));
            }
            Vector3 way = Vector3.right;
            for (int b = 0; b <= bays; b++)
            {
                float x = Mathf.Lerp(-HouseX, HouseX, b / (float)bays), w = b == 0 || b == bays ? 0.55f : 0.24f, deep = b == 0 || b == bays ? 0.34f : 0.2f;
                var c = b == 0 || b == bays ? Hull : HullShade;
                for (int i = 0; i < steps; i++)
                {
                    Vector3 a0 = H(x, i / (float)steps, -deep * 0.5f), a1 = H(x, (i + 1f) / steps, -deep * 0.5f), b0 = H(x, i / (float)steps, deep), b1 = H(x, (i + 1f) / steps, deep), o = way * w * 0.5f, up = (b0 + b1 - a0 - a1).normalized;
                    Facing(s, c, 0.35f, 0f, up, b0 - o, b1 - o, b1 + o, b0 + o);
                    Facing(s, HullShade, 0.35f, 0f, -up, a0 - o, a1 - o, a1 + o, a0 + o);
                    foreach (int e in new[] { 1, -1 }) Facing(s, c, 0.35f, 0f, way * e, a0 + o * e, a1 + o * e, b1 + o * e, b0 + o * e);
                }
                foreach (int e in new[] { 0, 1 }) s.Box(new Vector3(x, spring * 0.5f - 0.1f, H(x, e).z), new Vector3(w, spring + 0.2f, deep * 1.5f), c, null, 0.35f);
                if (b == bays) break;
                float x1 = Mathf.Lerp(-HouseX, HouseX, (b + 1f) / bays), from = x + 0.12f, to = x1 - 0.12f;
                // glass on the hoops, the crown left open, a solid foot
                for (int i = 0; i < steps; i++)
                {
                    if (i is 4 or 5) continue;
                    s.Pane(H(from, i / (float)steps), H(from, (i + 1f) / steps), H(to, (i + 1f) / steps), H(to, i / (float)steps));
                }
                foreach (int e in new[] { 0, 1 })
                {
                    float z = H(0f, e).z;
                    s.Box(new Vector3((x + x1) * 0.5f, spring * 0.5f - 0.1f, z), new Vector3(x1 - x, spring + 0.2f, 0.14f), Panel, null, 0.3f);
                    s.Box(new Vector3((x + x1) * 0.5f, spring + 0.05f, z), new Vector3(x1 - x, 0.12f, 0.24f), HullShade, null, 0.35f);
                }
                foreach (float t in new[] { 0.2f, 0.4f, 0.6f, 0.8f }) s.Bar(H(from, t, 0.06f), H(to, t, 0.06f), 0.06f, 0.06f, HullShade, 5);
                // beds of plants down the wall's side, grow lamps over them
                float m = (x + x1) * 0.5f, len = x1 - x - 0.5f;
                foreach (var (y, h) in new[] { (35.75f, 0.75f), (36.35f, 1.75f) })
                {
                    s.Box(new Vector3(m, h * 0.5f, -y), new Vector3(len, h, 0.56f), y < 36f ? Hull : HullShade, null, 0.3f);
                    s.Box(new Vector3(m, h + 0.01f, -y), new Vector3(len - 0.16f, 0.04f, 0.42f), new Color32(84, 58, 42, 255), null, 0f);
                    for (int i = 0; i < 6; i++)
                    {
                        var at = new Vector3(m + (i - 2.5f) * len / 6.4f, h, -y);
                        float r = 0.24f + 0.1f * FlagStone.Hash(i + b * 7, (int)(y * 10f));
                        var q = Quaternion.Euler(0f, 60f * FlagStone.Hash(i, b), 0f);
                        s.Turned(at, q, 6, 0.1f, (r * 0.4f, 0f, LeafDark), (r, r * 0.7f, Leaf), (r * 0.65f, r * 1.5f, Color32.Lerp(Leaf, Hazard, 0.25f)), (0f, r * 1.9f, Leaf));
                        if (y < 36f && (i + b) % 2 == 0) s.Turned(at + new Vector3(0.1f, r * 0.9f, 0.2f), Quaternion.identity, 6, 0.4f, (0f, 0f, new Color32(214, 52, 38, 255)), (0.09f, 0.08f, new Color32(214, 52, 38, 255)), (0f, 0.17f, new Color32(214, 52, 38, 255)));
                    }
                }
                s.Box(new Vector3(m, 3.35f, -35.7f), new Vector3(len, 0.09f, 0.34f), HullShade, null, 0.3f);
                s.Box(new Vector3(m, 3.29f, -35.7f), new Vector3(len - 0.2f, 0.05f, 0.24f), new Color32(255, 150, 214, 255), null, 0.4f, 1.6f);
                if (b % 2 == 1) s.Box(new Vector3(m, H(0f, 0.5f).y - 0.32f, -mid), new Vector3(len, 0.1f, 0.26f), Lit, null, 0.4f, 1.6f);
            }
            s.Bar(H(-HouseX, 0.5f, 0.08f), H(HouseX, 0.5f, 0.08f), 0.12f, 0.12f, HullShade, 6);
            // its ends: a hazard mark at bumper height, the side's own lamps
            foreach (int k in new[] { 1, -1 })
            {
                foreach (int e in new[] { 0, 1 })
                {
                    float z = H(0f, e).z;
                    for (int i = 0; i < 5; i++) s.Box(new Vector3(-k * (HouseX + 0.02f), 0.13f + i * 0.26f, z), new Vector3(0.62f, 0.26f, 0.56f), i % 2 == 0 ? Hazard : Black, null, 0.3f);
                    s.Box(new Vector3(-k * (HouseX + 0.3f), 2.5f, z + (e == 0 ? -0.35f : 0.35f)), new Vector3(0.12f, 1.5f, 0.16f), FlagKit.Team(-k), null, 0.4f, 1.8f);
                }
                s.Box(new Vector3(-k * (HouseX + 0.32f), spring + rise + 0.1f, -mid), new Vector3(0.12f, 0.16f, 2.4f), FlagKit.Team(-k), null, 0.4f, 1.8f);
            }
            // a pipe along the field's side
            s.Bar(new Vector3(-HouseX + 1f, 0.5f, -(HouseNear - 0.45f)), new Vector3(HouseX - 1f, 0.5f, -(HouseNear - 0.45f)), 0.17f, 0.17f, Orange, 8, 0.4f);
            for (float x = -12.4f; x < 13f; x += 6.2f) s.Box(new Vector3(x, 0.2f, -(HouseNear - 0.45f)), new Vector3(0.3f, 0.5f, 0.42f), Dark);
            Solid(solid, "Greenhouse side", new Vector3(0f, 2.6f, -(HouseNear + 0.05f)), new Vector3(HouseX * 2f + 0.5f, 7.2f, 0.7f), Surface("Metal"));
            Solid(solid, "Greenhouse beds", new Vector3(0f, 2.6f, -(HouseFar + 2.3f)), new Vector3(HouseX * 2f + 0.5f, 7.2f, 4.6f), Surface("Metal"));
            Seen(root, "Greenhouse", s);
        }

        // ---------- a side's station ----------

        static void Station(Transform root, int k)
        {
            Color32 team = FlagKit.Team(-k), pale = Color32.Lerp(team, Hull, 0.35f);
            string side = k > 0 ? "Red" : "Blue";
            var solid = new GameObject(side + " solids").transform;
            solid.SetParent(root, false);
            var metal = Surface("Metal");
            var s = new Shape();

            // the hangar in the rock behind the pad
            {
                float x0 = Edge(-k, 0f) - 0.75f;
                Vector3 P(float x, float y, float z) => On(k, x0 + x, z, Table + y);
                void Box(float x, float y, float z, float w, float h, float d, Color32 c, float smooth = 0.3f, float lamp = 0f) => s.Box(P(x, y, z), new Vector3(w, h, d), c, null, smooth, lamp);
                foreach (int e in new[] { 1, -1 })
                {
                    Box(2.4f, 3.8f, e * 8.25f, 4.8f, 8.6f, 1.3f, HullShade);
                    Box(-0.06f, 3.4f, e * 8.25f, 0.14f, 6f, 0.4f, pale, 0.4f, 1.6f);
                    Box(-0.18f, 0.3f, e * 8.25f, 0.4f, 0.7f, 1f, Hazard);
                }
                Box(2.4f, 7.35f, 0f, 4.8f, 1.5f, 17.8f, HullShade);
                Box(2.3f, 8.2f, 0f, 5.2f, 0.2f, 18.2f, Steel);
                for (int i = 0; i < 12; i++) Box(0.64f - 0.05f * (i % 2), 0.275f + i * 0.55f, 0f, 0.2f, 0.55f, 15.2f, i is 5 or 6 ? team : i % 2 == 0 ? Panel : HullShade);
                foreach (float z in new[] { -3.8f, 0f, 3.8f }) Box(0.5f, 3.3f, z, 0.24f, 6.6f, 0.26f, Steel);
                for (int i = 0; i < 12; i++) Box(-0.03f, 7.85f, -8.2f + 16.4f * i / 11f, 0.1f, 0.4f, 1.49f, i % 2 == 0 ? Hazard : Black);
                for (int i = 0; i < 5; i++) Box(-0.08f, 7.15f, -6f + 3f * i, 0.18f, 0.28f, 1.1f, Lit, 0.4f, 2f);
                Solid(solid, "Hangar", P(2.35f, 3.6f, 0f), new Vector3(5.2f, 9.4f, 18f), metal);
            }
            // the dome by the crater
            {
                var at = AtField(k, 33.5f, -3f);
                var turn = Turn(k, 90f);
                Dome(s, at, turn, 4.2f, team, 16);
                FlagKit.Round(solid, "Dome", at - Vector3.up, 4.45f, 6.7f, "Metal");
                Solid(solid, "Airlock", at + turn * new Vector3(0f, 0.9f, 4.85f), new Vector3(2.8f, 3.8f, 3.3f), metal, turn);
            }
            // two tanks lying side by side
            foreach (float x in new[] { 34.4f, 37.5f })
            {
                Vector3 T(float y, float up) => On(k, x, 15.5f + y, LowAt(-k * x, -15.5f) + up);
                s.Turned(T(-3.1f, 1.45f), Quaternion.LookRotation(Vector3.up, T(1f, 0f) - T(0f, 0f)), 18, 0.42f, (0f, -0.35f, HullShade), (0.65f, -0.24f, HullShade), (1.05f, 0.1f, Hull), (1.15f, 0.5f, Hull), (1.15f, 1.7f, team), (1.15f, 2.3f, Hull), (1.15f, 5.7f, Hull), (1.05f, 6.1f, HullShade), (0.65f, 6.44f, HullShade), (0f, 6.55f, HullShade));
                foreach (float y in new[] { -2f, 2f }) { s.Box(T(y, 0.3f), new Vector3(2f, 0.8f, 0.4f), Dark, null, 0.3f); s.Bar(T(y, 2.55f), T(y, 2.85f), 0.2f, 0.2f, Steel, 8); }
                s.Bar(T(3.2f, 1.9f), T(3.9f, 1.9f), 0.13f, 0.13f, Orange, 7);
                s.Bar(T(3.85f, 1.95f), T(3.85f, 0f), 0.13f, 0.13f, Orange, 7);
            }
            Solid(solid, "Tanks", AtField(k, 35.95f, 15.5f) + Vector3.up * 1.1f, new Vector3(5.7f, 4.2f, 6.8f), metal);
            // containers, one on two
            {
                var turn = Turn(k, 15f);
                var at = AtField(k, 29.5f, -16f);
                Container(s, at + turn * new Vector3(-1.33f, 0f, 0f), turn, Orange);
                Container(s, at + turn * new Vector3(1.33f, 0f, 0f), turn, Hull);
                Container(s, at + turn * new Vector3(0.1f, 2.62f, 0.4f), turn * Quaternion.Euler(0f, 7f, 0f), team);
                Solid(solid, "Containers", at + Vector3.up * 2.2f, new Vector3(5.3f, 6.4f, 6.3f), metal, turn);
            }
            // rovers: one out in the field, one by the pad
            foreach (var (x, y, a) in new[] { (26f, -22f, 30f), (66f, 12.5f, 85f) })
            {
                var at = AtField(k, x, y);
                var turn = Turn(k, a);
                Rover(s, at, turn, team);
                Solid(solid, "Rover", at + Vector3.up * 1.2f, new Vector3(3f, 4.2f, 4.7f), metal, turn);
            }
            // cargo by the pad
            {
                var turn = Turn(k, 20f);
                var at = On(k, 65.5f, -12f, Table);
                foreach (var (x, y, z, c) in new[] { (-0.62f, 0f, -0.75f, Orange), (0.72f, 0f, -0.7f, Hull), (-0.5f, 0f, 0.72f, Teal), (0.05f, 1.2f, -0.6f, team) }) Crate(s, at + turn * new Vector3(x, y, z), turn * Quaternion.Euler(0f, x * 9f, 0f), 1.2f, c, team);
                Solid(solid, "Cargo", at + turn * new Vector3(0.05f, 1f, 0f), new Vector3(2.9f, 3f, 2.9f), metal, turn);
            }
            // light masts at the table's back corners
            foreach (int e in new[] { 1, -1 })
            {
                var at = On(k, 65f, e * 23f, Table);
                foreach (int a in new[] { 1, -1 }) foreach (int b in new[] { 1, -1 }) s.Bar(at + new Vector3(a * 0.62f, -0.3f, b * 0.62f), at + new Vector3(a * 0.36f, 9f, b * 0.36f), 0.11f, 0.09f, Steel, 6);
                for (int i = 0; i < 5; i++)
                {
                    float y0 = i * 1.8f, y1 = y0 + 1.8f, w0 = Mathf.Lerp(0.62f, 0.36f, y0 / 9f), w1 = Mathf.Lerp(0.62f, 0.36f, y1 / 9f);
                    for (int f = 0; f < 4; f++)
                    {
                        var q = Quaternion.Euler(0f, f * 90f, 0f);
                        s.Bar(at + q * new Vector3((i % 2 == 0 ? -1 : 1) * w0, y0, w0), at + q * new Vector3((i % 2 == 0 ? 1 : -1) * w1, y1, w1), 0.05f, 0.05f, Steel, 4);
                    }
                }
                s.Box(at + new Vector3(k * 0.55f, 6.2f, 0f), new Vector3(0.12f, 3.6f, 0.85f), team, null, 0.4f, 1.2f);
                var head = Quaternion.LookRotation(On(k, -1f, -e * 0.6f)) * Quaternion.Euler(28f, 0f, 0f);
                s.Box(at + Vector3.up * 9.3f, new Vector3(3f, 1f, 0.4f), Dark, head, 0.3f);
                foreach (float x in new[] { -1f, 0f, 1f }) s.Box(at + Vector3.up * 9.3f + head * new Vector3(x, 0f, 0.22f), new Vector3(0.8f, 0.7f, 0.06f), Lit, head, 0.5f, 2.4f);
                Solid(solid, "Light mast", at + Vector3.up * 2.5f, new Vector3(1.5f, 6f, 1.5f), metal);
            }
            // lamps let into the ground round the pad and along the table's edge; posts beside the ramps
            for (int i = 0; i < 16; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 8f;
                Stud(s, On(k, BaseX + 8.15f * Mathf.Cos(a), 8.15f * Mathf.Sin(a), Table), pale);
            }
            for (int i = 1; i < 18; i++)
            {
                float y = Mathf.Lerp(-RampAt, RampAt, i / 18f);
                Stud(s, On(k, Front(y) + 0.95f, y, Table + 0.02f), pale);
            }
            foreach (int e in new[] { 1, -1 })
                for (float a = RampFrom + 1.8f; a < Front(e * RampAt) - 0.6f; a += 2.6f)
                {
                    var foot = AtField(k, a, e * (RampSide(a, e) + 0.35f));
                    s.Turned(foot - Vector3.up * 0.2f, Quaternion.identity, 8, 0.35f, (0.13f, 0f, Hull), (0.12f, 0.75f, team), (0.12f, 0.95f, Hull), (0.11f, 1.1f, Hull));
                    s.Turned(foot + Vector3.up * 0.9f, Quaternion.identity, 8, 0.4f, 1.6f, (0.14f, 0f, pale), (0.14f, 0.16f, pale), (0f, 0.22f, pale));
                }
            // the plated ramp: beams under its joints, a hazard band at its foot
            for (int i = 0; i <= 7; i++)
            {
                float a = Mathf.Lerp(RampFrom + 0.25f, Front(RampAt), i / 7f), from = RampSide(a, 1f), to = 36.9f;
                float lean = Mathf.Atan2(RampTop(a + 0.2f) - RampTop(a - 0.2f), 0.4f) * Mathf.Rad2Deg;
                if (i > 0) s.Box(On(k, a, (from + to) * 0.5f, HighAt(-k * a, -32f) + 0.005f), new Vector3(0.16f, 0.03f, to - from), Dark, Quaternion.Euler(0f, 0f, -k * lean), 0.35f);
                else
                    for (int q = 0; q < 10; q++) s.Box(On(k, a + 0.1f, Mathf.Lerp(from, to, (q + 0.5f) / 10f), HighAt(-k * a, -32f) + 0.01f), new Vector3(0.5f, 0.03f, (to - from) / 10f), q % 2 == 0 ? Hazard : Black, Quaternion.Euler(0f, 0f, -k * lean), 0.2f);
            }
            Seen(root, side + " station", s);

            var rocks = new FlagRock();
            foreach (var (x, y, r, seed) in new[] { (15.5f, -34.3f, 1.7f, 3), (24.3f, 34.3f, 1.5f, 8) })
            {
                var at = AtField(k, x, y);
                FlagKit.Prism(solid, Assets, "Boulder", rocks.Add(at, new Vector3(r * 1.05f, r * 1.3f, r), k * 40f, seed, 0.5f, 0.07f, 16, 9), at.y - 0.6f, at.y + r * 1.2f, "Stone");
            }
            // stones a hand high, off the ways
            for (int i = 0, stood = 0; i < 400 && stood < 34; i++)
            {
                float x = Mathf.Lerp(3f, 66f, FlagStone.Hash(i, 3)), y = Mathf.Lerp(-35f, 35f, FlagStone.Hash(i, 4)), px = -k * x, pz = -y;
                if (Off(px, pz) > -2f || Mathf.Abs(High(px, pz)) < 1.6f || Trail(px, pz) < 0.5f || Round(px, pz) < 10f || new Vector2(x - BaseX, y).magnitude < PadR + 2f || y > 24f) continue;
                float r = Mathf.Lerp(0.12f, 0.3f, FlagStone.Hash(i, 5));
                rocks.Add(AtField(k, x, y), new Vector3(r * 1.2f, r * 0.8f, r), i * 50f, i, 0.4f, 0.09f, 7, 4, 0.1f);
                stood++;
            }
            Show(root, side + " stones", Keep(rocks.Loose(side + "Stones"), Assets), true, Rock);
        }

        static void Stud(Shape s, Vector3 at, Color32 c)
        {
            s.Turned(at - Vector3.up * 0.05f, Quaternion.identity, 8, 0.35f, (0.24f, 0f, Dark), (0.2f, 0.08f, Dark), (0.15f, 0.08f, Dark));
            s.Turned(at, Quaternion.identity, 8, 0.4f, 1.6f, (0.15f, 0.02f, c), (0.1f, 0.07f, c), (0f, 0.08f, c));
        }

        /// <summary>A living dome on its footing, the airlock along its forward.</summary>
        static void Dome(Shape s, Vector3 at, Quaternion turn, float r, Color32 band, int sides)
        {
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            s.Turned(at, turn, sides, 0.3f, (r + 0.25f, -1.2f, Dark), (r + 0.25f, 0.5f, Steel), (r, 0.55f, Steel));
            float[] lat = { 0f, 11f, 26f, 44f, 62f, 78f };
            Vector2 L(float degrees) => new(r * Mathf.Cos(degrees * Mathf.Deg2Rad), 0.55f + r * 0.84f * Mathf.Sin(degrees * Mathf.Deg2Rad));
            s.Turned(at, turn, sides, 0.4f, lat.Select((a, i) => (L(a).x, L(a).y, i == 0 ? band : i % 2 == 1 ? Hull : HullShade)).Append((0f, L(90f).y, Panel)).ToArray());
            s.Turned(P(0f, L(78f).y, 0f), turn, 10, 0.35f, (r * 0.16f, 0f, Steel), (r * 0.14f, 0.35f + r * 0.05f, Dark), (0f, 0.4f + r * 0.05f, Dark));
            for (int i = 0; i < sides / 2; i++)
            {
                // ribs, and a window between every other pair
                var q = turn * Quaternion.Euler(0f, (i + 0.5f) * 720f / sides, 0f);
                for (int j = 0; j < lat.Length - 1; j++) s.Bar(at + q * new Vector3(0f, L(lat[j]).y, L(lat[j]).x), at + q * new Vector3(0f, L(lat[j + 1]).y, L(lat[j + 1]).x), 0.07f, 0.07f, Panel, 4);
                if (i % 2 == 0 && i != 0 || i == 0) continue;
                var w = turn * Quaternion.Euler(0f, i * 720f / sides, 0f);
                var mid = L(33f);
                var face = w * Quaternion.Euler(-36f, 0f, 0f);
                s.Box(at + w * new Vector3(0f, mid.y, mid.x), new Vector3(r * 0.42f, r * 0.27f, 0.16f), Dark, face, 0.35f);
                s.Box(at + w * new Vector3(0f, mid.y, mid.x) + face * Vector3.forward * 0.07f, new Vector3(r * 0.35f, r * 0.2f, 0.08f), Lit, face, 0.5f, 1f);
            }
            s.Box(P(0f, 1f, r + 0.6f), new Vector3(2.7f, 3.2f, 3f), Hull, turn, 0.35f);
            s.Box(P(0f, 2.66f, r + 0.6f), new Vector3(2.9f, 0.18f, 3.2f), Panel, turn, 0.35f);
            s.Box(P(0f, 1.1f, r + 2.1f), new Vector3(2f, 2.3f, 0.12f), Dark, turn, 0.35f);
            s.Box(P(0f, 1.05f, r + 2.15f), new Vector3(1.6f, 2f, 0.12f), band, turn, 0.35f);
            s.Box(P(0f, 1.45f, r + 2.21f), new Vector3(0.6f, 0.5f, 0.06f), Cool, turn, 0.6f, 0.8f);
            s.Box(P(0f, 2.4f, r + 2.16f), new Vector3(1.1f, 0.16f, 0.16f), Lit, turn, 0.4f, 2f);
        }

        static void Container(Shape s, Vector3 at, Quaternion turn, Color32 c)
        {
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            Color32 low = Color32.Lerp(c, Black, 0.22f);
            s.Box(P(0f, 1.3f, 0f), new Vector3(2.34f, 2.4f, 5.9f), c, turn, 0.25f);
            foreach (int e in new[] { 1, -1 })
            {
                for (int i = 0; i < 9; i++) s.Box(P(e * 1.18f, 1.3f, (i - 4) * 0.62f), new Vector3(0.1f, 2.1f, 0.3f), i % 2 == 0 ? c : low, turn, 0.25f);
                foreach (int f in new[] { 1, -1 }) s.Box(P(e * 1.17f, 1.3f, f * 2.95f), new Vector3(0.18f, 2.6f, 0.18f), low, turn, 0.25f);
                foreach (float y in new[] { 0.1f, 2.52f }) { s.Box(P(e * 1.17f, y, 0f), new Vector3(0.18f, 0.18f, 6f), low, turn, 0.25f); s.Box(P(0f, y, e * 2.95f), new Vector3(2.4f, 0.18f, 0.18f), low, turn, 0.25f); }
                foreach (float x in new[] { -0.85f, -0.3f, 0.3f, 0.85f }) s.Bar(P(x, 0.2f, e * 3f), P(x, 2.45f, e * 3f), 0.04f, 0.04f, Panel, 5);
            }
        }

        static void Rover(Shape s, Vector3 at, Quaternion turn, Color32 team)
        {
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            var across = turn * Quaternion.Euler(0f, 0f, 90f);
            foreach (float z in new[] { -1.65f, 0f, 1.65f })
                foreach (int e in new[] { 1, -1 })
                {
                    s.Turned(P(e * 1.2f, 0.55f, z), across, 14, 0.15f, (0f, -0.24f, Panel), (0.28f, -0.24f, Panel), (0.32f, -0.2f, Black), (0.5f, -0.24f, Black), (0.56f, -0.14f, Dark), (0.56f, 0.14f, Black), (0.5f, 0.24f, Black), (0.32f, 0.2f, Panel), (0.28f, 0.24f, Panel), (0f, 0.24f, Panel));
                    s.Bar(P(e * 1f, 0.6f, z), P(e * 0.6f, 1.05f, z * 0.8f), 0.09f, 0.09f, Steel, 6);
                }
            s.Box(P(0f, 1.12f, 0f), new Vector3(1.9f, 0.4f, 4.4f), Dark, turn, 0.3f);
            // the cabin: a rounded pressure hull, glass across its nose
            s.Turned(P(0f, 1.95f, 2.1f), turn * Quaternion.Euler(-90f, 0f, 0f), 14, 0.4f, (0.7f, -0.12f, HullShade), (1f, 0.12f, Hull), (1.06f, 0.4f, Hull), (1.06f, 1.5f, team), (1.06f, 1.8f, Hull), (1.06f, 2.3f, HullShade), (0.85f, 2.5f, HullShade), (0f, 2.55f, HullShade));
            s.Box(P(0f, 2.2f, 2.16f), new Vector3(1.4f, 0.72f, 0.24f), Black, turn * Quaternion.Euler(-14f, 0f, 0f), 0.85f);
            foreach (int e in new[] { 1, -1 })
            {
                s.Box(P(e * 1.02f, 2.15f, 1.15f), new Vector3(0.12f, 0.55f, 0.8f), Black, turn, 0.85f);
                s.Box(P(e * 0.72f, 1.42f, 2.24f), new Vector3(0.32f, 0.2f, 0.12f), Lit, turn, 0.5f, 1.6f);
                s.Box(P(e * 0.8f, 1.35f, -2.24f), new Vector3(0.26f, 0.16f, 0.08f), new Color32(210, 40, 30, 255), turn, 0.5f, 1f);
            }
            // the bed behind it
            s.Box(P(0f, 1.5f, -1.35f), new Vector3(1.9f, 0.4f, 1.7f), Panel, turn, 0.3f);
            s.Box(P(-0.35f, 1.95f, -1.3f), new Vector3(1f, 0.5f, 1.2f), Orange, turn, 0.3f);
            s.Turned(P(0.62f, 1.7f, -1.2f), turn, 10, 0.4f, (0.24f, 0f, Hull), (0.24f, 0.7f, HullShade), (0.1f, 0.85f, Steel), (0f, 0.95f, Steel));
            s.Bar(P(0.7f, 2.9f, 0.3f), P(0.7f, 3.9f, 0.3f), 0.05f, 0.04f, Steel, 5);
            s.Turned(P(-0.4f, 3.02f, 0.5f), turn, 10, 0.4f, 1.6f, (0.14f, 0f, Hazard), (0.12f, 0.16f, Hazard), (0f, 0.2f, Hazard));
        }

        static void Crate(Shape s, Vector3 foot, Quaternion turn, float size, Color32 c, Color32 band)
        {
            Vector3 P(float x, float y, float z) => foot + turn * (new Vector3(x, y, z) * size);
            Color32 low = Color32.Lerp(c, Black, 0.25f);
            s.Box(P(0f, 0.5f, 0f), Vector3.one * size * 0.94f, c, turn, 0.3f);
            s.Box(P(0f, 0.5f, 0f), new Vector3(0.97f, 0.16f, 0.97f) * size, band, turn, 0.3f);
            foreach (int a in new[] { 1, -1 })
            {
                foreach (int b in new[] { 1, -1 }) s.Box(P(a * 0.45f, 0.5f, b * 0.45f), new Vector3(0.12f, 1f, 0.12f) * size, low, turn, 0.3f);
                s.Box(P(0f, 0.8f, a * 0.475f), new Vector3(0.3f, 0.07f, 0.05f) * size, Dark, turn, 0.4f);
            }
        }

        // ---------- out on the plain ----------

        static void Around(Transform root)
        {
            var s = new Shape();
            Vector3 Plain(float x, float z, float up = 0f) => new(x, PlainAt(x, z) + up, z);
            // the living quarters over the greenhouse, joined up
            var homes = new[] { (x: 30f, z: -62f, r: 10f), (x: 8f, z: -70f, r: 6.5f), (x: -15f, z: -61f, r: 8.5f) };
            foreach (var (x, z, r) in homes) Dome(s, Plain(x, z, -0.4f), Quaternion.LookRotation(new Vector3(-x * 0.3f, 0f, -z)), r, Teal, 20);
            for (int i = 0; i < homes.Length - 1; i++)
            {
                Vector3 a = Plain(homes[i].x, homes[i].z, 1.4f), b = Plain(homes[i + 1].x, homes[i + 1].z, 1.4f), d = (b - a).normalized;
                s.Bar(a + d * homes[i].r * 0.9f, b - d * homes[i + 1].r * 0.9f, 1.7f, 1.7f, Hull, 14, 0.4f);
                for (int q = 1; q < 4; q++) { var p = Vector3.Lerp(a, b, q / 4f); s.Bar(p - d * 0.2f, p + d * 0.2f, 1.85f, 1.85f, Panel, 14, 0.4f); }
            }
            // the water tower and the mast beside them
            {
                var o = Plain(52f, -58f);
                foreach (int a in new[] { 1, -1 }) foreach (int b in new[] { 1, -1 }) s.Bar(o + new Vector3(a * 2.2f, -1f, b * 2.2f), o + new Vector3(a * 1.5f, 8f, b * 1.5f), 0.22f, 0.2f, Steel, 7);
                foreach (float y in new[] { 3f, 6f }) for (int f = 0; f < 4; f++) { var q = Quaternion.Euler(0f, f * 90f, 0f); float w = Mathf.Lerp(2.2f, 1.5f, (y + 1f) / 9f); s.Bar(o + q * new Vector3(-w, y, w), o + q * new Vector3(w, y, w), 0.12f, 0.12f, Steel, 5); }
                s.Turned(o + Vector3.up * 10.6f, Quaternion.identity, 18, 0.4f, Enumerable.Range(0, 9).Select(i => (3.7f * Mathf.Sin(Mathf.PI * i / 8f), -3.3f * Mathf.Cos(Mathf.PI * i / 8f), i == 3 || i == 4 ? Teal : Hull)).ToArray());
            }
            {
                var o = Plain(-42f, -58f);
                Lattice(s, o, 28f, 1.1f, 0.35f, 9, Orange, Hull);
                Dish(s, o + new Vector3(0f, 19f, 0f), o + new Vector3(0.6f, 19f, 1.6f), new Vector3(0.4f, 0.2f, 1f), 1.7f);
                Dish(s, o + new Vector3(0f, 23f, 0f), o + new Vector3(-1.6f, 23f, 0.4f), new Vector3(-1f, 0.2f, 0.3f), 1.5f);
                Beacon(root, o + Vector3.up * 28f, 0.9f, 0.5f);
            }
            // a field of solar tables on the arch's side, tipped to the sun
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4; i++)
                {
                    float x = 27f - 18f * i - (row % 2) * 5f, z = 54f + 7.5f * row;
                    var o = Plain(x, z, 1.9f);
                    var tip = Quaternion.Euler(-32f, 0f, 0f);
                    s.Box(o, new Vector3(13f, 0.14f, 3.4f), Panel, tip, 0.4f);
                    for (int q = 0; q < 6; q++) s.Box(o + tip * new Vector3((q - 2.5f) * 2.14f, 0.09f, 0f), new Vector3(2f, 0.05f, 3.2f), Solar, tip, 0.75f);
                    foreach (float u in new[] { -4.5f, 0f, 4.5f }) s.Bar(new Vector3(x + u, PlainAt(x + u, z) - 0.6f, z), o + new Vector3(u, 0f, 0f), 0.15f, 0.13f, Steel, 6);
                }
            // each side's own dome over its hangar, dishes that turn either side of it
            foreach (int k in new[] { 1, -1 })
            {
                Dome(s, Plain(-k * 91f, 4f, -0.4f), Quaternion.LookRotation(new Vector3(k, 0f, 0f)), 6f, FlagKit.Team(-k), 16);
                foreach (int e in new[] { 1, -1 })
                {
                    var o = Plain(-k * 80f, e * 19f);
                    s.Turned(o, Quaternion.identity, 10, 0.3f, (1.3f, -1f, Panel), (1.1f, 0.6f, Panel), (0.45f, 0.7f, Hull), (0.32f, 5.6f, Hull), (0f, 5.7f, Hull));
                    var dish = new Shape();
                    Dish(dish, new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.9f, 0.5f), new Vector3(0f, 0.65f, 1f), 2.6f);
                    dish.Turned(Vector3.zero, Quaternion.identity, 10, 0.35f, (0.55f, -0.2f, Dark), (0.55f, 0.3f, Dark), (0f, 0.35f, Dark));
                    var go = Show(root, "Radar", Keep(dish.Loose("RadarDish"), Assets), true, CoatBaker.Coat());
                    GameObjectUtility.SetStaticEditorFlags(go, 0);
                    go.transform.localPosition = o + Vector3.up * 5.8f;
                    go.AddComponent<DriftSpin>().Configure(Vector3.up, 16f + 4f * e, k * 50f);
                }
            }
            Rocket(root, s, Plain(-96f, -118f));
            Seen(root, "Outer station", s);

            // tables and needles of rock out to the skyline
            var rocks = new FlagRock();
            int seed = 60;
            foreach (var (x, z, r, h) in new[] { (150f, -170f, 34f, 46f), (-205f, -60f, 26f, 38f), (-140f, 190f, 40f, 52f), (235f, 95f, 30f, 42f), (-30f, -265f, 48f, 60f), (70f, 235f, 34f, 50f), (-310f, -215f, 60f, 80f), (330f, -170f, 55f, 74f), (-270f, 270f, 50f, 68f), (190f, 310f, 58f, 82f), (-430f, 20f, 64f, 72f), (440f, 60f, 60f, 66f),
                (118f, -70f, 5.5f, 15f), (-122f, 64f, 6.5f, 17f), (112f, 66f, 5f, 13f), (134f, 12f, 7f, 19f) })
                rocks.Add(new Vector3(x, PlainAt(x, z), z), new Vector3(r, h, r * (0.7f + 0.4f * FlagStone.Hash(seed, 1))), x * 3f, seed++, 0.97f, 0.045f, r > 20f ? 22 : 14, 12, 6f);
            Show(root, "Buttes", Keep(rocks.Loose("Buttes"), Lands), false, far);
            // dust going by, low
            foreach (var (x, z) in new[] { (-30f, 8f), (30f, -6f) })
            {
                var dust = PrototypeBuilder.FlagPuffs(root, "Dust", root.position + new Vector3(x, 0.8f, z), "FlagMarsDust", new Color(0.86f, 0.7f, 0.56f, 0.09f), false, 16, 1.2f, new(9f, 13f), new(0.02f, 0.1f), new(6f, 10f), 5f, 14f, 1.4f, 0.3f, 0.6f);
                var drift = dust.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                (drift.x, drift.y, drift.z) = (new ParticleSystem.MinMaxCurve(0.7f, 1.6f), new ParticleSystem.MinMaxCurve(0.02f, 0.12f), new ParticleSystem.MinMaxCurve(-0.4f, 0.1f));
            }
        }

        // ---------- the neighbours ----------

        static readonly Color32 Skin = new(104, 204, 62, 255), SkinDark = new(66, 152, 48, 255), Eye = new(12, 14, 18, 255), Glint = new(236, 250, 240, 255);

        /// <summary>Three green ones up on the rim, watching the match: one waves, one sits with its legs over the edge, one looks out from behind a rock.</summary>
        static void Visitors(Transform root)
        {
            // where the ground is as it was drawn: near the lip it lies lower than its formula
            var drawn = root.GetComponentsInChildren<MeshFilter>().Where(f => f.GetComponent<MeshRenderer>() && !f.GetComponent<Collider>()).Select(f => f.gameObject.AddComponent<MeshCollider>()).ToList();
            Physics.SyncTransforms();
            Vector3 Lip(float x, float z, float beyond)
            {
                var d = new Vector2(x, z).normalized;
                var p = d * (Edge(d.x, d.y) + beyond);
                float y = PlainAt(p.x, p.y);
                if (Physics.Raycast(root.TransformPoint(new Vector3(p.x, y + 4f, p.y)), Vector3.down, out var hit, 12f)) y = root.InverseTransformPoint(hit.point).y;
                return new Vector3(p.x, y, p.y);
            }
            var stand = Lip(17f, 38f, 1.9f);
            Visitor(root, "Waver", stand, Vector3.zero, 1.35f, false, 9f, 0f);
            Visitor(root, "Sitter", Lip(23.5f, 38f, 0.7f), Vector3.zero, 1.15f, true, 0f, 3f);
            var hide = Lip(-24f, -38f, 8.2f);
            Visitor(root, "Peeker", hide, new Vector3(0f, 0f, -10f), 1.3f, false, 23f, 7f);
            var rock = new FlagRock();
            rock.Add(Lip(-23f, -38f, 7f) + Vector3.down * 0.9f, new Vector3(1.5f, 2.3f, 0.9f), 8f, 61, 0.9f, 0.06f, 14, 9, 0.5f);
            Show(root, "Peeker's rock", Keep(rock.Loose("PeekerRock"), Assets), true, Rock);
            foreach (var c in drawn) UnityEngine.Object.DestroyImmediate(c);
        }

        static void Visitor(Transform root, string name, Vector3 at, Vector3 lean, float size, bool sits, float waveEvery, float phase)
        {
            GameObject Part(Transform under, string part, Shape s, Vector3 place)
            {
                var go = Show(under, part, Keep(s.Loose(name + part), Assets), true, CoatBaker.Coat());
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                go.transform.localPosition = place;
                return go;
            }
            (float, float, Color32)[] Egg(float r, float tall, Color32 c, float point) => Enumerable.Range(0, 11).Select(i =>
            {
                float a = Mathf.PI * i / 10f, y = -Mathf.Cos(a);
                return (r * Mathf.Sin(a) * (1f + point * y), tall * y, c);
            }).ToArray();

            var body = new Shape();
            float hip = sits ? 0.16f : 0.78f;
            // a pear of a body, long thin arms, big feet
            body.Turned(new Vector3(0f, hip, 0f), Quaternion.identity, 14, 0.4f, (0f, -0.14f, Skin), (0.22f, -0.1f, Skin), (0.33f, 0.08f, Skin), (0.34f, 0.24f, Skin), (0.27f, 0.5f, Skin), (0.17f, 0.74f, Skin), (0.11f, 0.84f, Skin), (0.1f, 1f, Skin));
            foreach (int e in new[] { 1, -1 })
            {
                Vector3 top = new(e * 0.17f, hip, 0.02f);
                Vector3 knee = sits ? new(e * 0.2f, hip + 0.05f, 0.62f) : new(e * 0.21f, hip * 0.52f, 0.07f), heel = sits ? new(e * 0.19f, hip - 0.6f, 0.72f) : new(e * 0.22f, 0.08f, 0f);
                body.Tube(new[] { top, Vector3.Lerp(top, knee, 0.6f), knee, Vector3.Lerp(knee, heel, 0.4f), heel }, 0.12f, 0.085f, Skin, 10);
                body.Turned(heel + new Vector3(0f, -0.01f, 0.12f), Quaternion.Euler(sits ? 30f : 0f, 0f, 0f), 12, 0.35f, (0.2f, -0.07f, SkinDark), (0.2f, 0.01f, SkinDark), (0.13f, 0.1f, SkinDark), (0f, 0.13f, SkinDark));
            }
            // the left arm rests; the right one is its own and waves
            Vector3 shoulder = new(0.17f, hip + 0.68f, 0f);
            void Arm(Shape s, Vector3 o, int e)
            {
                Vector3 elbow = o + new Vector3(e * 0.28f, -0.32f, 0.04f), hand = o + new Vector3(e * 0.33f, -0.74f, 0.12f);
                s.Tube(new[] { o, Vector3.Lerp(o, elbow, 0.55f), elbow, Vector3.Lerp(elbow, hand, 0.5f), hand }, 0.085f, 0.06f, Skin, 9);
                for (int f = -1; f <= 1; f++) s.Bar(hand, hand + new Vector3(f * 0.1f, -0.2f, 0.03f), 0.05f, 0.035f, SkinDark, 7);
            }
            Arm(body, new Vector3(-shoulder.x, shoulder.y, 0f), -1);

            var turn = Quaternion.LookRotation(new Vector3(-at.x * 0.25f, 0f, -at.z));
            var whole = Part(root, "", body, at + Vector3.down * 0.05f);
            whole.name = "Visitor " + name;
            whole.transform.localRotation = turn * Quaternion.Euler(lean);
            whole.transform.localScale = Vector3.one * size;

            var arm = new Shape();
            Arm(arm, Vector3.zero, 1);
            var armPart = Part(whole.transform, "Arm", arm, shoulder);

            // a big head, two black eyes aslant, two feelers
            var head = new Shape();
            head.Turned(new Vector3(0f, 0.42f, 0f), Quaternion.identity, 18, 0.45f, Egg(0.47f, 0.47f, Skin, 0.2f));
            foreach (int e in new[] { 1, -1 })
            {
                var q = Quaternion.Euler(0f, e * 27f, e * 24f);
                Vector3 eye = new Vector3(0f, 0.43f, 0f) + Quaternion.Euler(4f, e * 27f, 0f) * new Vector3(0f, 0f, 0.37f);
                head.Turned(eye, q, 14, 0.9f, Egg(0.14f, 0.2f, Eye, 0f));
                head.Turned(eye + new Vector3(e * 0.01f + 0.03f, 0.09f, 0.125f), Quaternion.identity, 8, 0.5f, 1.2f, Egg(0.03f, 0.03f, Glint, 0f));
                Vector3 root0 = new(e * 0.16f, 0.82f, 0f), tip = new(e * 0.32f, 1.2f, 0.06f);
                head.Tube(new[] { root0, Vector3.Lerp(root0, tip, 0.5f) + new Vector3(-e * 0.03f, 0.03f, 0f), tip }, 0.04f, 0.03f, SkinDark, 7);
                head.Turned(tip, Quaternion.identity, 10, 0.5f, 0.6f, Egg(0.08f, 0.08f, new Color32(190, 250, 96, 255), 0f));
            }
            head.Bar(new Vector3(-0.1f, 0.15f, 0.34f), new Vector3(0.1f, 0.15f, 0.34f), 0.022f, 0.022f, SkinDark, 6);
            var headPart = Part(whole.transform, "Head", head, new Vector3(0f, hip + 0.94f, 0f));
            whole.AddComponent<RimVisitor>().Configure(headPart.transform, armPart.transform, waveEvery, phase);
        }

        static void Lattice(Shape s, Vector3 o, float high, float low, float top, int parts, Color32 a, Color32 b)
        {
            for (int i = 0; i < parts; i++)
            {
                float y0 = high * i / parts, y1 = high * (i + 1f) / parts, w0 = Mathf.Lerp(low, top, y0 / high), w1 = Mathf.Lerp(low, top, y1 / high);
                var c = i % 2 == 0 ? a : b;
                for (int f = 0; f < 4; f++)
                {
                    var q = Quaternion.Euler(0f, f * 90f, 0f);
                    s.Bar(o + q * new Vector3(w0, y0 - (i == 0 ? 1f : 0f), w0), o + q * new Vector3(w1, y1, w1), 0.13f, 0.12f, c, 5);
                    s.Bar(o + q * new Vector3((i % 2 == 0 ? -1 : 1) * w0, y0, w0), o + q * new Vector3((i % 2 == 0 ? 1 : -1) * w1, y1, w1), 0.08f, 0.08f, c, 4);
                }
            }
        }

        static void Rocket(Transform root, Shape s, Vector3 o)
        {
            s.Box(o + Vector3.up * -2f, new Vector3(24f, 6.4f, 24f), Panel, Quaternion.Euler(0f, 20f, 0f), 0.1f, 0f, 0.06f);
            s.Turned(o + Vector3.up * 1.2f, Quaternion.identity, 20, 0.45f, (2.3f, 0f, Dark), (2.9f, 1.8f, Hull), (2.9f, 12.6f, Orange), (2.9f, 13.4f, Hull), (2.9f, 26.6f, Orange), (2.9f, 27.4f, HullShade), (2.7f, 31f, Hull), (2f, 35f, Hull), (1f, 38.6f, Orange), (0f, 41f, Orange));
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, 45f + i * 90f, 0f);
                s.Turned(o + q * new Vector3(0f, 1.2f, 4.1f), Quaternion.identity, 14, 0.45f, (1f, 0f, Dark), (1.3f, 1.2f, Hull), (1.3f, 14f, Orange), (1.3f, 14.6f, Hull), (0.8f, 17f, HullShade), (0f, 18.6f, HullShade));
                var p = o + Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 0f, 14.5f);
                s.Bar(p - Vector3.up * 5f, p + Vector3.up * 11f, 0.3f, 0.22f, Steel, 7);
                s.Box(p + Vector3.up * 11.2f, new Vector3(1.6f, 0.7f, 1.6f), Lit, null, 0.4f, 1.8f);
            }
            var t = o + new Vector3(8.6f, 1.2f, 0f);
            Lattice(s, t, 40f, 1.7f, 1.2f, 10, Orange, Hull);
            foreach (float y in new[] { 12f, 24f, 34f }) s.Box(t + new Vector3(-3.1f, y, 0f), new Vector3(5.6f, 0.7f, 1f), Hull);
            Beacon(root, t + Vector3.up * 40.2f, 1.2f, 1.1f);
        }

        // ---------- things a car knocks about ----------

        static void Knocked(Transform root)
        {
            var cone = new Shape();
            cone.Box(new Vector3(0f, 0.035f, 0f), new Vector3(0.5f, 0.07f, 0.5f), Black, null, 0.15f);
            cone.Turned(Vector3.up * 0.07f, Quaternion.identity, 12, 0.2f, (0.19f, 0f, Orange), (0.145f, 0.2f, Hull), (0.1f, 0.38f, Orange), (0.05f, 0.64f, Orange), (0f, 0.65f, Black));
            var box = new Shape();
            box.Box(new Vector3(0f, 0.2f, 0f), new Vector3(0.94f, 0.36f, 0.6f), Hazard, null, 0.35f);
            foreach (float x in new[] { -0.3f, 0.3f }) box.Box(new Vector3(x, 0.2f, 0f), new Vector3(0.09f, 0.39f, 0.64f), Black, null, 0.35f);
            box.Box(new Vector3(0f, 0.41f, 0f), new Vector3(0.34f, 0.07f, 0.09f), Black, null, 0.35f);

            foreach (int k in new[] { 1, -1 })
            {
                Color32 team = FlagKit.Team(-k);
                string own = k > 0 ? "" : "Blue";
                (float, float, float)[] Put(params (float x, float y, float turn)[] at) => at.Select(p => (-k * p.x, -p.y, k * p.turn)).ToArray();
                var crate = new Shape();
                Crate(crate, Vector3.zero, Quaternion.identity, 1.05f, Hull, team);
                var barrel = new Shape();
                barrel.Turned(Vector3.zero, Quaternion.identity, 14, 0.35f, (0.32f, 0f, Dark), (0.36f, 0.05f, Teal), (0.36f, 0.3f, Dark), (0.38f, 0.33f, Dark), (0.36f, 0.37f, Hull), (0.36f, 0.6f, Dark), (0.38f, 0.63f, Dark), (0.36f, 0.67f, Teal), (0.36f, 0.9f, Dark), (0.32f, 0.95f, Panel), (0f, 0.95f, Panel));
                var canister = new Shape();
                canister.Turned(Vector3.zero, Quaternion.identity, 12, 0.45f, (0.24f, 0f, Dark), (0.28f, 0.07f, Hull), (0.28f, 0.48f, team), (0.28f, 0.62f, Hull), (0.28f, 0.88f, HullShade), (0.17f, 1.03f, Steel), (0.09f, 1.06f, Hazard), (0.09f, 1.2f, Hazard), (0f, 1.2f, Hazard));
                var panel = new Shape();
                var tip = Quaternion.Euler(-40f, 0f, 0f);
                panel.Box(new Vector3(0f, 0.76f, 0f), new Vector3(1.7f, 0.07f, 1.1f), Panel, tip, 0.4f);
                foreach (float x in new[] { -0.41f, 0.41f }) panel.Box(new Vector3(x, 0.76f, 0f) + tip * Vector3.up * 0.045f, new Vector3(0.76f, 0.03f, 1f), Solar, tip, 0.75f);
                foreach (float x in new[] { -0.66f, 0.66f })
                {
                    panel.Bar(new Vector3(x, 0.05f, -0.45f), new Vector3(x, 0.9f, 0.2f), 0.045f, 0.045f, Steel, 5);
                    panel.Bar(new Vector3(x, 0.05f, 0.45f), new Vector3(x, 0.9f, 0.2f), 0.045f, 0.045f, Steel, 5);
                    panel.Box(new Vector3(x, 0.05f, 0f), new Vector3(0.12f, 0.1f, 1f), team, null, 0.3f);
                }
                var antenna = new Shape();
                for (int i = 0; i < 3; i++) antenna.Bar(Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0.04f, 0.5f), new Vector3(0f, 1.1f, 0f), 0.05f, 0.05f, Steel, 5);
                antenna.Box(new Vector3(0f, 1.1f, 0f), new Vector3(0.3f, 0.3f, 0.3f), team, null, 0.35f);
                Dish(antenna, new Vector3(0f, 1.2f, 0f), new Vector3(0f, 1.45f, 0.05f), new Vector3(0f, 0.8f, 1f), 0.52f);

                FlagKit.Loose(root, Assets, "cone", cone, Put((17.2f, 28.4f, 0f), (17.2f, 35.4f, 0f), (48.2f, 24.3f, 0f)));
                FlagKit.Loose(root, Assets, "barrel", barrel, own, Put((18.6f, 36f, 10f), (20f, 35.8f, 40f), (6.6f, -30.4f, 0f), (7.6f, -31.5f, 25f), (56f, 27.6f, 0f), (57.3f, 28.4f, 0f)));
                FlagKit.Loose(root, Assets, "crate", crate, own, Put((26.2f, -10.6f, 12f), (27.7f, -11.3f, -8f), (26.9f, -9f, 30f), (12.4f, -27.8f, 20f)));
                FlagKit.Loose(root, Assets, "canister", canister, own, Put((31.6f, 13.4f, 0f), (31.9f, 14.6f, 0f)));
                FlagKit.Loose(root, Assets, "panel", panel, own, Put((27.5f, 6.5f, 100f), (28.4f, 9.2f, 80f)));
                FlagKit.Loose(root, Assets, "antenna", antenna, own, Put((24.6f, 14.2f, 0f)));
                FlagKit.Loose(root, Assets, "case", box, Put((7.6f, 2.8f, 30f)));
            }
            // some stand up on the tables
            foreach (Transform t in root.Find("Loose")) t.localPosition = new Vector3(t.localPosition.x, FieldAt(t.localPosition.x, t.localPosition.z) + 0.3f, t.localPosition.z);
        }
    }
}
