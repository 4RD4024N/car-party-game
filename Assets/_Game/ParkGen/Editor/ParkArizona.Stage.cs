using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the screen, the diner with the projection booth on its roof, and what stands along the highway
    public static partial class ParkArizona
    {
        static readonly Color32 Pink = new(255, 74, 150, 255), Cyan = new(70, 232, 232, 255), Gold = new(255, 196, 84, 255), Mint = new(92, 190, 176, 255), Chrome = new(206, 214, 220, 255), Plum = new(70, 44, 88, 255);
        // where ParkCinemaRig's parts have always been
        static readonly Vector3 Film = new(0f, 16f, -2.6f), Lens = new(0f, 8.8f, 107.5f);
        const float Deck = 1.8f, Roof = 6.2f;

        static void Neon(Shape s, Color32 colour, float thick, params Vector3[] path)
        {
            for (int i = 0; i < path.Length - 1; i++) s.Bar(path[i], path[i + 1], thick, thick, colour, 6, 0.4f, 3.6f);
        }

        static void Facing(Shape s, Color32 colour, float smooth, float lamp, Vector3 toward, params Vector3[] p)
        {
            if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), toward) < 0f) Array.Reverse(p);
            s.Face(colour, smooth, lamp, p);
        }

        /// <summary>A length of wall round a plan with round corners, and its lid.</summary>
        static void Drum(Shape s, Vector3 at, float yaw, float w, float d, float r, float y0, float y1, Color32 colour, float smooth, float lamp = 0f, bool lid = true, bool under = false)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var ring = Round(-w * 0.5f, w * 0.5f, -d * 0.5f, d * 0.5f, Mathf.Min(r, w * 0.499f, d * 0.499f), 5);
            Vector3 P(int i, float y) => at + turn * new Vector3(ring[i % ring.Length].x, y, ring[i % ring.Length].y);
            for (int i = 0; i < ring.Length; i++)
            {
                if ((ring[i] - ring[(i + 1) % ring.Length]).sqrMagnitude < 1e-5f) continue;
                var e = P(i + 1, 0f) - P(i, 0f);
                Facing(s, colour, smooth, lamp, new Vector3(e.z, 0f, -e.x), P(i, y0), P(i + 1, y0), P(i + 1, y1), P(i, y1));
            }
            var some = Enumerable.Range(0, ring.Length).ToArray();
            if (lid) Facing(s, colour, smooth, lamp, Vector3.up, some.Select(i => P(i, y1)).ToArray());
            if (under) Facing(s, colour, smooth, lamp, Vector3.down, some.Select(i => P(i, y0)).ToArray());
        }

        // five points, thick, looking along the turn's +Z and back
        static void Star(Shape s, Vector3 at, Quaternion turn, float r, Color32 colour, float lamp)
        {
            foreach (int f in new[] { 1, -1 })
                for (int i = 0; i < 10; i++)
                {
                    Vector3 On(int k) => at + turn * new Vector3(Mathf.Sin(k * Mathf.PI / 5f) * (k % 2 == 0 ? r : r * 0.42f), Mathf.Cos(k * Mathf.PI / 5f) * (k % 2 == 0 ? r : r * 0.42f), 0f);
                    Facing(s, colour, 0.5f, lamp, turn * Vector3.forward * f, at + turn * Vector3.forward * (f * r * 0.24f), On(i), On(i + 1));
                }
        }

        static void Stage(Transform root, Transform solid, ParkingHallView hall, ParkCinemaRig rig, Transform[] posts)
        {
            Shape s = new(), a = new(), b = new();
            Tower(root, solid, s, a, b);
            var (reels, popcorn) = Diner(root, solid, s, a, b);
            var coat = CoatBaker.Coat(true);
            ParkKit.Show(root, "Screen and diner", Keep(s.Loose("Stage"), Assets), true, coat);
            var lampsA = ParkKit.Show(root, "Bulbs A", Keep(a.Loose("BulbsA"), Assets), false, coat);
            var lampsB = ParkKit.Show(root, "Bulbs B", Keep(b.Loose("BulbsB"), Assets), false, coat);

            var film = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(film.GetComponent<Collider>());
            film.name = "Film";
            film.transform.SetParent(root, false);
            film.transform.SetLocalPositionAndRotation(Film, Quaternion.LookRotation(Vector3.back));
            film.transform.localScale = new Vector3(39f, 19f, 1f);
            var sheet = film.GetComponent<MeshRenderer>();
            sheet.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/ParkCinema_Film.mat");
            sheet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheet.receiveShadows = false;
            var glow = new GameObject("Film light").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.transform.SetLocalPositionAndRotation(Film + Vector3.forward * 3f, Quaternion.LookRotation(new Vector3(0f, -0.22f, 1f)));
            (glow.type, glow.color, glow.range, glow.intensity, glow.spotAngle, glow.innerSpotAngle, glow.shadows) = (LightType.Spot, Color.white, 150f, 2200f, 135f, 70f, LightShadows.None);
            var lens = new GameObject("Lens").transform;
            lens.SetParent(root, false);
            lens.localPosition = Lens;
            rig.Setup(hall, sheet, glow, lens, posts, reels, popcorn, lampsA.GetComponent<Renderer>(), lampsB.GetComponent<Renderer>());
            rig.Wordless = true;
            rig.Beam = 0.016f;
        }

        // ---------- the screen ----------

        static void Tower(Transform root, Transform solid, Shape s, Shape a, Shape b)
        {
            var c = new Cells();
            // what it stands on: stone to the shoulder of a car, render above, the frame on top
            c.Box(new Vector3(0f, 2.55f, -3.9f), new Vector3(48f, 6.3f, 5f), Adobe, null, false, Clay);
            c.Masonry(new Vector3(0f, 0.7f, -3.9f), new Vector3(48.5f, 2.6f, 5.5f), null, 0.6f, 1.4f);
            c.Box(new Vector3(0f, 5.8f, -3.9f), new Vector3(48.6f, 0.32f, 5.6f), Turquoise, null, true);
            for (int i = 0; i < 7; i++) Picture(s, new Vector3(-18f + i * 6f, 3.72f, -1.34f), Quaternion.identity, i, 1.35f);
            c.Flat(Slabs, 0f, new(-34f, -9f), new(-34f, -1.6f), new(34f, -1.6f), new(34f, -9f));
            // low walls between it and the lot's sides
            foreach (int k in new[] { -1, 1 })
            {
                c.Box(new Vector3(k * 28.4f, 1.05f, -1.35f), new Vector3(8.4f, 3.3f, 0.56f), Adobe);
                c.Box(new Vector3(k * 28.4f, 0.12f, -1.35f), new Vector3(8.4f, 1.44f, 0.64f), Clay);
                c.Box(new Vector3(k * 28.4f, 2.77f, -1.35f), new Vector3(8.44f, 0.16f, 0.82f), ClayDark, null, true);
                ParkKit.Solid(solid, "Front wall", new Vector3(k * 28.6f, 1.2f, -1.75f), new Vector3(9.4f, 4.4f, 1.5f), Surface("Stone"));
            }
            ParkKit.Show(root, "Screen foot", Keep(c.Loose("ScreenFoot"), Assets), true, ParkKit.Ground);
            ParkKit.Solid(solid, "Screen foot", new Vector3(0f, 2.6f, -3.9f), new Vector3(48.4f, 6.4f, 5.4f), Surface("Stone"));

            // the sheet's back, its frame, a pylon in three steps to each side
            s.Box(new Vector3(0f, 16f, -3.3f), new Vector3(40.4f, 20.4f, 1.1f), Cream, null, 0.2f);
            foreach (float y in new[] { 5.98f, 26.02f }) s.Box(new Vector3(0f, y, -2.7f), new Vector3(41.6f, 0.9f, 1.9f), Plum, null, 0.4f);
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(k * 20.35f, 16f, -2.7f), new Vector3(0.9f, 20.9f, 1.9f), Plum, null, 0.4f);
                Drum(s, new Vector3(k * 22.2f, 0f, -3.4f), 0f, 2.9f, 3.4f, 0.9f, 5.9f, 28.4f, Mint, 0.35f);
                Drum(s, new Vector3(k * 23.9f, 0f, -3.6f), 0f, 1.9f, 2.6f, 0.7f, 5.9f, 24.6f, Cream, 0.3f);
                Drum(s, new Vector3(k * 25.2f, 0f, -3.8f), 0f, 1.4f, 2f, 0.6f, 0f, 20.4f, Mint, 0.35f);
                Drum(s, new Vector3(k * 22.2f, 0f, -3.4f), 0f, 3.3f, 3.8f, 1f, 28.4f, 28.9f, Cream, 0.4f, 0f, true, true);
                Neon(s, Pink, 0.1f, new Vector3(k * 21.7f, 6.6f, -1.62f), new Vector3(k * 21.7f, 27.8f, -1.62f));
                Neon(s, Cyan, 0.1f, new Vector3(k * 22.7f, 6.6f, -1.62f), new Vector3(k * 22.7f, 27.8f, -1.62f));
                Neon(s, Gold, 0.09f, new Vector3(k * 24f, 6.6f, -2.22f), new Vector3(k * 24f, 24f, -2.22f));
                Star(s, new Vector3(k * 22.2f, 31f, -3.4f), Quaternion.identity, 2f, Gold, 2.4f);
                s.Bar(new Vector3(k * 22.2f, 28.8f, -3.4f), new Vector3(k * 22.2f, 30.2f, -3.4f), 0.22f, 0.18f, Steel);
                // stays behind it
                for (int i = 0; i < 3; i++)
                {
                    float x = k * (4f + i * 7f);
                    s.Bar(new Vector3(x, 0f, -13f), new Vector3(x, 24.5f, -4f), 0.26f, 0.22f, Steel, 6);
                    s.Bar(new Vector3(x, 0f, -13f), new Vector3(x, 10f, -4f), 0.2f, 0.18f, Steel, 6);
                    s.Bar(new Vector3(x, 12f, -8.5f), new Vector3(x, 15f, -4f), 0.16f, 0.16f, Steel, 6);
                    s.Box(new Vector3(x, 0.2f, -13f), new Vector3(1.4f, 1f, 1.4f), Grey);
                }
            }
            // a crown over the middle: a fan of rays round a sun going down
            for (int i = 0; i <= 8; i++)
            {
                float t = Mathf.Lerp(-70f, 70f, i / 8f) * Mathf.Deg2Rad, r = i % 2 == 0 ? 5.2f : 4.2f;
                Neon(s, i % 2 == 0 ? Pink : Gold, 0.1f, new Vector3(Mathf.Sin(t) * 2.7f, 26.6f + Mathf.Cos(t) * 2.7f, -2.4f), new Vector3(Mathf.Sin(t) * r, 26.6f + Mathf.Cos(t) * r, -2.4f));
            }
            Facing(s, Gold, 0.5f, 2.2f, Vector3.forward, Enumerable.Range(0, 13).Select(i => i * Mathf.PI / 12f).Select(t => new Vector3(Mathf.Cos(t) * 2.2f, 26.5f + Mathf.Sin(t) * 2.2f, -2.3f)).ToArray());
            s.Box(new Vector3(0f, 27.7f, -2.6f), new Vector3(3.4f, 2.4f, 0.4f), Plum, null, 0.4f, 0f, 0.5f);
            // bulbs that run round the frame
            int n = 0;
            void Bulb(float x, float y) => (n++ % 2 == 0 ? a : b).Box(new Vector3(x, y, -1.7f), Vector3.one * 0.3f, Gold, Quaternion.Euler(0f, 0f, 45f), 0.4f, 3.4f);
            for (float x = -20f; x <= 20.01f; x += 1f) Bulb(x, 26.02f);
            for (float y = 25f; y >= 7f; y -= 1f) Bulb(20.35f, y);
            for (float x = 20f; x >= -20.01f; x -= 1f) Bulb(x, 5.98f);
            for (float y = 7f; y <= 25.01f; y += 1f) Bulb(-20.35f, y);
            // the back, for the highway
            for (int i = 0; i < 3; i++) Picture(s, new Vector3(-10.5f + i * 10.5f, 18.4f, -4.15f), Quaternion.Euler(0f, 180f, 0f), i, 4.6f);
        }

        // ---------- the diner ----------

        static (Transform[] reels, Transform popcorn) Diner(Transform root, Transform solid, Shape s, Shape a, Shape b)
        {
            var at = new Vector3(0f, 0f, 110.2f);
            const float w = 26.8f, d = 13.6f, r = 2.6f, front = 103.4f;
            Color32 inside = new(255, 214, 142, 255);
            // chrome in bands, a red stripe, lit glass all round, a deep eave
            Drum(s, at, 0f, w, d, r, Deck - 0.7f, Deck + 0.5f, Coal, 0.4f, 0f, false);
            Drum(s, at, 0f, w - 0.1f, d - 0.1f, r, Deck + 0.5f, Deck + 1.25f, Chrome, 0.85f, 0f, false);
            Drum(s, at, 0f, w + 0.06f, d + 0.06f, r, Deck + 0.62f, Deck + 0.76f, Red, 0.6f);
            Drum(s, at, 0f, w + 0.06f, d + 0.06f, r, Deck + 0.95f, Deck + 1.09f, Red, 0.6f);
            Drum(s, at, 0f, w - 0.3f, d - 0.3f, r, Deck + 1.25f, Deck + 3f, inside, 0.7f, 0.9f, false);
            Drum(s, at, 0f, w + 0.1f, d + 0.1f, r, Deck + 1.2f, Deck + 1.32f, Chrome, 0.85f);
            Drum(s, at, 0f, w - 0.1f, d - 0.1f, r, Deck + 3f, Roof - 0.5f, Mint, 0.5f, 0f, false);
            Drum(s, at, 0f, w + 1.2f, d + 1.2f, r + 0.5f, Roof - 0.5f, Roof - 0.12f, Chrome, 0.85f, 0f, true, true);
            Drum(s, at, 0f, w + 0.5f, d + 0.5f, r + 0.2f, Roof - 0.12f, Roof + 0.12f, Red, 0.5f);
            var eave = Round(-w * 0.5f - 0.64f, w * 0.5f + 0.64f, front - 0.64f, front + d + 0.64f, r + 0.5f, 5).Select(p => new Vector3(p.x, Roof - 0.31f, p.y)).ToArray();
            Neon(s, Pink, 0.07f, eave.Append(eave[0]).ToArray());
            for (float x = -10.4f; x <= 10.5f; x += 1.3f) if (Mathf.Abs(Mathf.Abs(x) - 5.2f) > 0.9f) s.Box(new Vector3(x, Deck + 2.12f, front + 0.13f), new Vector3(0.09f, 1.78f, 0.1f), Chrome, null, 0.8f);
            // people's shapes at the counter: stools and shades hanging over them
            for (float x = -9.8f; x <= 10f; x += 1.96f) s.Turned(new Vector3(x, Deck + 2.5f, front + 0.08f), Quaternion.identity, 8, 0.5f, (0.3f, 0f, Red), (0.08f, 0.3f, Red), (0f, 0.3f, Red));
            // two doors, each under a striped awning
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(k * 5.2f, Deck + 1.5f, front + 0.05f), new Vector3(1.9f, 3f, 0.16f), Chrome, null, 0.8f);
                foreach (int f in new[] { -1, 1 }) s.Box(new Vector3(k * 5.2f + f * 0.43f, Deck + 1.5f, front - 0.05f), new Vector3(0.68f, 2.5f, 0.06f), inside, null, 0.7f, 1.3f);
                for (int i = 0; i < 7; i++) s.Box(new Vector3(k * 5.2f + (i - 3) * 0.44f, Deck + 3.12f, front - 0.42f), new Vector3(0.44f, 0.09f, 1.1f), i % 2 == 0 ? Red : Cream, Quaternion.Euler(-24f, 0f, 0f), 0.2f);
            }
            ParkKit.Solid(solid, "Diner", new Vector3(0f, 4f, 110.2f), new Vector3(w, 7f, d), Surface("Metal"));

            // the booth: a rounded box with a slot the light comes from
            var up = new Vector3(0f, 0f, 110.7f);
            Drum(s, up, 0f, 10.4f, 6.2f, 1.6f, Roof, Roof + 3.9f, Mint, 0.45f, 0f, false);
            Drum(s, up, 0f, 10.5f, 6.3f, 1.6f, Roof + 0.7f, Roof + 0.9f, Chrome, 0.8f);
            Drum(s, up, 0f, 11.2f, 7f, 1.9f, Roof + 3.9f, Roof + 4.25f, Cream, 0.4f, 0f, true, true);
            Neon(s, Cyan, 0.07f, new Vector3(-4f, Roof + 3.6f, 107.5f), new Vector3(4f, Roof + 3.6f, 107.5f));
            s.Box(new Vector3(0f, Lens.y, 107.58f), new Vector3(2.4f, 1.4f, 0.2f), Coal);
            s.Box(new Vector3(0f, Lens.y, 107.5f), new Vector3(1.1f, 0.6f, 0.12f), Cream, null, 0.5f, 4f);
            foreach (int k in new[] { -1, 1 }) s.Box(new Vector3(k * 3.1f, Lens.y, 107.57f), new Vector3(1.3f, 1.2f, 0.12f), inside, null, 0.6f, 1.1f);

            // two reels turning on it
            var reel = new Shape();
            var turn = Quaternion.Euler(90f, 0f, 0f);
            Color32 tin = new(168, 176, 184, 255);
            reel.Turned(Vector3.zero, turn, 24, 0.7f, (0f, -0.3f, Coal), (0.3f, -0.3f, Coal), (0.3f, -0.18f, tin), (1.7f, -0.18f, tin), (1.7f, -0.1f, Coal), (1.45f, -0.1f, Coal), (1.45f, 0.1f, tin), (1.7f, 0.1f, tin), (1.7f, 0.18f, tin), (0.3f, 0.18f, Coal), (0.3f, 0.3f, Coal), (0f, 0.3f, Coal));
            for (int i = 0; i < 5; i++)
                foreach (int f in new[] { -1, 1 })
                {
                    var o = new Vector3(Mathf.Cos(i * Mathf.PI * 0.4f), Mathf.Sin(i * Mathf.PI * 0.4f), 0f) * 0.98f;
                    Facing(reel, Coal, 0.2f, 0f, Vector3.forward * f, Enumerable.Range(0, 12).Select(j => o + new Vector3(Mathf.Cos(j * Mathf.PI / 6f) * 0.4f, Mathf.Sin(j * Mathf.PI / 6f) * 0.4f, f * 0.195f)).ToArray());
                }
            var wheel = Keep(reel.Loose("Reel"), Assets);
            var coat = CoatBaker.Coat(true);
            var reels = new List<Transform>();
            foreach (int k in new[] { -1, 1 })
            {
                var go = ParkKit.Show(root, "Reel", wheel, true, coat);
                go.transform.localPosition = new Vector3(k * 2f, 12.35f, 111f);
                reels.Add(go.transform);
                s.Bar(new Vector3(k * 2f, Roof + 4.2f, 111.45f), new Vector3(k * 2f, 12.4f, 111.45f), 0.2f, 0.16f, Steel);
            }

            // a tub of popcorn as big as a car, turning, and a cone of ice cream
            var tub = new Shape();
            const int sides = 16;
            for (int i = 0; i < sides; i++)
            {
                Vector3 On(int k, float radius, float y) => new(Mathf.Cos(k * Mathf.PI * 2f / sides) * radius, y, Mathf.Sin(k * Mathf.PI * 2f / sides) * radius);
                Facing(tub, i % 2 == 0 ? Red : Cream, 0.4f, 0.35f, On(i, 1f, 0f) + On(i + 1, 1f, 0f), On(i, 1.15f, 0f), On(i + 1, 1.15f, 0f), On(i + 1, 1.7f, 2.7f), On(i, 1.7f, 2.7f));
            }
            var random = new System.Random(5);
            float Next(float x0, float x1) => Mathf.Lerp(x0, x1, (float)random.NextDouble());
            for (int i = 0; i < 26; i++)
            {
                float ring = Mathf.Sqrt(i / 26f) * 1.5f, t = i * 2.4f, size = Next(0.34f, 0.5f);
                tub.Turned(new Vector3(Mathf.Cos(t) * ring, 2.75f + 0.75f * (1f - ring / 1.7f), Mathf.Sin(t) * ring), Quaternion.Euler(Next(-40f, 40f), Next(0f, 360f), Next(-40f, 40f)), 7, 0.2f, 0.3f,
                    (0f, -size, Cream), (size * 0.75f, -size * 0.6f, i % 3 == 0 ? new Color32(250, 214, 130, 255) : Cream), (size, 0f, Cream), (size * 0.7f, size * 0.65f, Cream), (0f, size * 0.9f, Cream));
            }
            var popcorn = ParkKit.Show(root, "Popcorn", Keep(tub.Loose("Popcorn"), Assets), true, coat).transform;
            popcorn.localPosition = new Vector3(-9f, Roof + 0.9f, 109.4f);
            foreach (int k in new[] { -1, 1 }) Drum(s, new Vector3(k * 9f, 0f, 109.4f), 0f, 2.6f, 2.6f, 1.29f, Roof, Roof + 0.88f, Chrome, 0.8f);
            var cone = new Vector3(9f, Roof + 0.88f, 109.4f);
            Color32 wafer = new(226, 160, 84, 255), berry = new(255, 130, 170, 255), vanilla = new(255, 238, 200, 255);
            s.Turned(cone, Quaternion.identity, 14, 0.3f, 0.3f, (0.3f, 0f, wafer), (1.25f, 2.7f, wafer), (1.4f, 2.7f, wafer), (1.4f, 3f, wafer), (0f, 3f, wafer));
            s.Turned(cone + Vector3.up * 3.6f, Quaternion.identity, 14, 0.4f, 0.45f, (0.9f, -0.75f, berry), (1.5f, -0.5f, berry), (1.45f, 0.1f, berry), (1.05f, 0.75f, berry), (0.5f, 1.05f, berry), (0f, 1.15f, berry));
            s.Turned(cone + Vector3.up * 4.9f, Quaternion.identity, 14, 0.4f, 0.45f, (0.8f, -0.55f, vanilla), (1.15f, -0.3f, vanilla), (1.05f, 0.3f, vanilla), (0.6f, 0.75f, vanilla), (0f, 0.92f, vanilla));
            s.Turned(cone + Vector3.up * 6f, Quaternion.identity, 10, 0.7f, (0f, -0.3f, Red), (0.3f, -0.12f, Red), (0.32f, 0.08f, Red), (0f, 0.32f, Red));
            int n = 0;
            for (float x = -12f; x <= 12.01f; x += 0.8f) (n++ % 2 == 0 ? a : b).Box(new Vector3(x, Roof + 0.22f, front - 0.3f), Vector3.one * 0.2f, Gold, null, 0.4f, 3.4f);
            return (reels.ToArray(), popcorn);
        }

        // ---------- along the highway ----------

        static void Roadside(Transform root, TrackBuildResult road, Func<float, float, float> High)
        {
            var samples = road.samples;
            var lines = new Cells();
            foreach (int k in new[] { -1, 1 })
            {
                ParkRoad.Line(lines, samples, k * (RoadHalf - 0.5f), 0.15f, White);
                ParkRoad.Line(lines, samples, k * 0.16f, 0.13f, Yellow);
            }
            ParkKit.Show(root, "Road lines", Keep(lines.Loose("RoadLines"), Assets), false, Paint);
            ParkRoad.Traffic(root, samples, ParkTrucks.Build(), new ParkTraffic.Lane { offset = 2.5f, speed = 17f, cars = 5, trucks = 2 }, new ParkTraffic.Lane { offset = -2.5f, speed = -17f, cars = 5, trucks = 1 });

            var s = new Shape();
            Lines(s, samples, High);
            Motel(root, s);
            Station(root, s);
            // the ways in from the highway
            var ways = new Cells();
            void Way(float x, float z, float yaw, float side, float from)
            {
                Vector2 ahead = On(yaw, 1f), a = new Vector2(x, z) + On(yaw + 90f, side) + ahead * from;
                var edge = samples.OrderBy(p => Vector2.Distance(new Vector2(p.position.x, p.position.z), a + ahead * Vector2.Dot(new Vector2(p.position.x, p.position.z) - a, ahead))).First();
                Vector2 b = new Vector2(edge.position.x, edge.position.z), d = (b - a).normalized, w = new(d.y, -d.x);
                float length = Vector2.Distance(a, b) - RoadHalf + 0.6f;
                int n = Mathf.CeilToInt(length / 1.5f);
                for (int i = 0; i < n; i++)
                    for (int k = -3; k < 3; k++)
                    {
                        Vector3 P(int j, int m)
                        {
                            // opening out where it meets the road
                            float t = j * length / n;
                            var q = a + d * t + w * (m * (1.25f + 1.3f * Mathf.Pow(Mathf.Clamp01(1f - (length - t) / 9f), 2f)));
                            return new Vector3(q.x, High(q.x, q.y) + 0.09f, q.y);
                        }
                        ways.Face(Worn, P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1));
                    }
            }
            Way(Fuel.x, Fuel.z, Fuel.yaw, -12f, 14f);
            Way(Inn.x, Inn.z, Inn.yaw + 90f, 11f, 35f);
            ParkKit.Show(root, "Ways in", Keep(ways.Loose("WaysIn"), Assets), false, ParkKit.Ground);
            // tall signs either side of the screen, an arrow into the lot
            foreach (int k in new[] { -1, 1 })
            {
                var foot = new Vector3(k * 45f, High(k * 45f, -4f), -4f);
                foreach (int f in new[] { -1, 1 }) s.Box(foot + new Vector3(f * 1.5f, 6f, 0f), new Vector3(0.6f, 13f, 0.6f), f < 0 ? Mint : Cream, null, 0.4f);
                Drum(s, foot, 0f, 6.8f, 1.1f, 0.5f, 5f, 9.2f, Plum, 0.4f, 0f, true, true);
                foreach (int f in new[] { -1, 1 })
                {
                    var look = Quaternion.Euler(0f, f > 0 ? 0f : 180f, 0f);
                    float z = 0.62f * f;
                    for (int i = 0; i < 3; i++) Picture(s, foot + new Vector3((i - 1) * 2.05f, 7.1f, z), look, i + (k > 0 ? 1 : 0), 0.98f);
                    // toward the lot
                    float to = -k;
                    Neon(s, Cyan, 0.13f, foot + new Vector3(-to * 3f, 10.6f, z), foot + new Vector3(to * 1.4f, 10.6f, z), foot + new Vector3(to * 1.4f, 9.7f, z), foot + new Vector3(to * 3.8f, 11.2f, z), foot + new Vector3(to * 1.4f, 12.7f, z), foot + new Vector3(to * 1.4f, 11.8f, z), foot + new Vector3(-to * 3f, 11.8f, z), foot + new Vector3(-to * 3f, 10.6f, z));
                }
                s.Box(foot + new Vector3(0f, 11.2f, 0f), new Vector3(5.6f, 1.6f, 0.9f), Red, null, 0.4f);
                Star(s, foot + Vector3.up * 14.6f, Quaternion.identity, 1.9f, Gold, 2.4f);
            }
            ParkKit.Show(root, "Roadside", Keep(s.Loose("Roadside"), Assets), true, CoatBaker.Coat(true));

            // what moves out there, from the drift desert's canyon
            var canyon = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/TrackGen/Tracks/Parts/DriftParts_Canyon.prefab");
            void Take(string name, int which, Vector3 at, float yaw, float size = 1f)
            {
                var from = canyon.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ElementAt(which);
                var go = UnityEngine.Object.Instantiate(from.gameObject, root);
                go.name = name;
                go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                go.transform.localScale = from.localScale * size;
            }
            Vector3 Foot(float x, float z, float sunk = 0.4f) => new(x, High(x, z) - sunk, z);
            Take("Wind pump", 0, Foot(-62f, 96f), 150f, 1.15f);
            Take("Pumpjack", 0, Foot(98f, 84f), 215f);
            Take("Pumpjack", 1, Foot(126f, 60f), 195f);
            Take("Balloons", 0, new Vector3(0f, -60f, -60f), 0f);
            Take("Vultures", 0, Vector3.zero, 0f);
            Take("Tumbleweeds", 0, new Vector3(0f, 0.9f, -32f), 90f);
            Prop(root, "Assets/_Game/CombatGen/Themes/Shared/CityGenWaterTower.prefab", Foot(-74f, -22f, 0.2f), 30f);
        }

        // telegraph poles on the road's far side, two wires to a pole
        static void Lines(Shape s, TrackSample[] samples, Func<float, float, float> High)
        {
            Color32 pole = new(96, 68, 50, 255);
            var last = new Vector3[2];
            float next = 20f;
            foreach (var p in samples)
            {
                if (p.distance < next) continue;
                next = p.distance + 46f;
                var foot = p.position - p.right * (RoadHalf + 7f) * Mathf.Sign(p.right.z);
                foot.y = High(foot.x, foot.z);
                var turn = Quaternion.LookRotation(p.tangent, Vector3.up);
                s.Bar(foot + Vector3.down * 0.5f, foot + Vector3.up * 9.4f, 0.23f, 0.17f, pole, 7, 0.1f);
                s.Box(foot + Vector3.up * 8.6f, new Vector3(2.8f, 0.24f, 0.24f), pole, turn, 0.1f);
                for (int i = 0; i < 2; i++)
                {
                    var hook = foot + Vector3.up * 8.86f + turn * new Vector3(i == 0 ? -1.2f : 1.2f, 0f, 0f);
                    s.Box(hook, new Vector3(0.18f, 0.3f, 0.18f), Mint, turn, 0.7f);
                    if (last[i] != default)
                        for (int k = 0; k < 5; k++)
                        {
                            Vector3 Sag(float t) => Vector3.Lerp(last[i], hook, t) + Vector3.down * (4f * t * (1f - t) * 1.3f);
                            s.Bar(Sag(k / 5f), Sag((k + 1) / 5f), 0.035f, 0.035f, Coal, 3, 0.2f);
                        }
                    last[i] = hook;
                }
            }
        }

        // a row of rooms under one long roof, the office at its end
        static void Motel(Transform root, Shape far)
        {
            var place = new GameObject("Motel").transform;
            place.SetParent(root, false);
            place.SetLocalPositionAndRotation(new Vector3(Inn.x, 2f, Inn.z), Quaternion.Euler(0f, Inn.yaw, 0f));
            const float w = 54f, d = 8f, high = 3.3f;
            var h = new CityHouseKit.Draft();
            foreach (var (yaw, out1, half) in new[] { (0f, d * 0.5f, w * 0.5f), (180f, d * 0.5f, w * 0.5f), (90f, w * 0.5f, d * 0.5f), (-90f, w * 0.5f, d * 0.5f) })
            {
                h.On(yaw, out1);
                h.Pane(-half, half, -0.6f, high, 0f, Adobe);
                h.Box(-half - 0.05f, half + 0.05f, -0.6f, 0.75f, 0f, 0.08f, Clay);
                if (yaw != 0f)
                {
                    for (float x = -half + 3f; x < half - 2f; x += 6f) h.Window(x, 1.5f, 1.3f, 0.9f, White, true);
                    continue;
                }
                for (int i = 0; i < 9; i++)
                {
                    float x = -half + 3f + i * 6f;
                    h.Box(x - 2.2f, x - 1.1f, 0f, 2.3f, 0f, 0.1f, i % 2 == 0 ? Turquoise : ClayDark);
                    h.Window(x + 1f, 0.95f, 2f, 1.35f, White, true);
                    h.Box(x - 2.95f, x - 2.72f, 0f, high - 0.2f, 1.9f, 2.13f, White, "");
                }
            }
            h.Free();
            h.Box(-w * 0.5f - 0.5f, w * 0.5f + 0.5f, high - 0.2f, high + 0.35f, -d * 0.5f - 0.5f, d * 0.5f + 2.6f, White, "");
            h.Box(-w * 0.5f - 0.55f, w * 0.5f + 0.55f, high - 0.02f, high + 0.2f, -d * 0.5f - 0.55f, d * 0.5f + 2.65f, Turquoise, "");
            h.Box(-w * 0.5f, w * 0.5f, -0.5f, 0.12f, d * 0.5f, d * 0.5f + 2.3f, Slabs, "");
            // the office, higher, round a chimney of stone
            h.Box(w * 0.5f, w * 0.5f + 8f, -0.6f, 4.6f, -d * 0.5f, d * 0.5f + 2f, Clay, "");
            h.Box(w * 0.5f - 0.5f, w * 0.5f + 8.8f, 4.6f, 5.05f, -d * 0.5f - 0.6f, d * 0.5f + 3.4f, White, "");
            h.Box(w * 0.5f + 0.4f, w * 0.5f + 2f, -0.6f, 7.4f, d * 0.5f + 0.8f, d * 0.5f + 2.5f, ClayDark, "");
            h.On(0f, d * 0.5f + 2f);
            for (int i = 0; i < 3; i++) h.Window(w * 0.5f + 3.3f + i * 1.7f, 0.5f, 1.5f, 3f, White);
            var loose = h.Loose("Motel");
            var split = CityFacades.Split(loose, "Motel");
            UnityEngine.Object.DestroyImmediate(loose);
            ParkKit.Show(place, "Rooms", Keep(split, Assets), true, ParkKit.Ground, Windows);
            var yard = new Cells();
            yard.Rect(Worn, 0.05f, -34f, 36f, 6.2f, 16.5f);
            ParkKit.Show(place, "Yard", Keep(yard.Loose("MotelYard"), Assets), false, ParkKit.Ground);
            // its sign: a moon and a star over the office, a line of light along the eave
            Matrix4x4 m = Matrix4x4.TRS(place.localPosition, place.localRotation, Vector3.one);
            Vector3 On(float x, float y, float z) => m.MultiplyPoint3x4(new Vector3(x, y, z));
            Neon(far, Pink, 0.08f, On(-w * 0.5f, high + 0.45f, d * 0.5f + 2.6f), On(w * 0.5f - 0.6f, high + 0.45f, d * 0.5f + 2.6f));
            var post = On(w * 0.5f + 1.2f, 7.2f, d * 0.5f + 1.6f);
            far.Bar(post, post + Vector3.up * 2.4f, 0.22f, 0.22f, Steel);
            var heart = post + Vector3.up * 4.4f;
            foreach (int f in new[] { 1, -1 })
                for (int i = 0; i < 12; i++)
                {
                    // a crescent
                    Vector3 Rim(int k, bool inner)
                    {
                        float t = Mathf.Lerp(50f, 310f, k / 12f) * Mathf.Deg2Rad;
                        var p = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 2.2f;
                        if (inner) p = new Vector2(0.55f + (p.x - 0.55f) * Mathf.Lerp(1f, 0.52f, Mathf.Sin(k * Mathf.PI / 12f)), p.y * Mathf.Lerp(1f, 0.8f, Mathf.Sin(k * Mathf.PI / 12f)));
                        return heart + place.localRotation * new Vector3(p.x, p.y, f * 0.2f);
                    }
                    Facing(far, Cyan, 0.5f, 2f, place.localRotation * Vector3.forward * f, Rim(i, false), Rim(i + 1, false), Rim(i + 1, true), Rim(i, true));
                }
            Star(far, heart + place.localRotation * new Vector3(1.1f, 0.3f, 0f), place.localRotation, 0.9f, Gold, 2.6f);
        }

        // two pumps under a round-cornered roof, the shop behind, a truck filling up
        static void Station(Transform root, Shape s)
        {
            var at = new Vector3(Fuel.x, 2f, Fuel.z);
            var turn = Quaternion.Euler(0f, Fuel.yaw, 0f);
            Vector3 On(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            Color32 inside = new(255, 214, 142, 255);
            var c = new Cells();
            void Ground4(Vector2Int cell, float y, float x0, float x1, float z0, float z1)
            {
                var p = new[] { On(x0, y, z0), On(x0, y, z1), On(x1, y, z1), On(x1, y, z0) };
                c.Face(cell, p);
            }
            Ground4(Worn, 0.05f, -20f, 20f, -7f, 15f);
            ParkKit.Show(root, "Station yard", Keep(c.Loose("StationYard"), Assets), false, ParkKit.Ground);
            Drum(s, On(0f, 0f, -9f), Fuel.yaw, 17f, 7f, 1.2f, -0.6f, 0.9f, Red, 0.4f, 0f, false);
            Drum(s, On(0f, 0f, -9f), Fuel.yaw, 16.8f, 6.8f, 1.2f, 0.9f, 2.7f, inside, 0.6f, 0.9f, false);
            Drum(s, On(0f, 0f, -9f), Fuel.yaw, 17f, 7f, 1.2f, 2.7f, 4f, Cream, 0.4f);
            Drum(s, On(0f, 0f, -9f), Fuel.yaw, 17.8f, 7.8f, 1.5f, 3.5f, 3.75f, Red, 0.5f, 0f, true, true);
            for (float x = -7f; x <= 7.1f; x += 2f) s.Box(On(x, 1.8f, -5.55f), new Vector3(0.14f, 1.9f, 0.12f), Cream, turn);
            Drum(s, On(0f, 0f, 2.5f), Fuel.yaw, 17f, 9f, 3.6f, 5f, 5.7f, Cream, 0.5f, 0f, true, true);
            Drum(s, On(0f, 0f, 2.5f), Fuel.yaw, 17.1f, 9.1f, 3.6f, 5.25f, 5.45f, Red, 0.5f, 1.2f);
            s.Turned(On(0f, 4.99f, 2.5f), turn * Quaternion.Euler(180f, 0f, 0f), 20, 0.4f, 2f, (0f, 0f, Warm), (2.6f, 0f, Warm), (2.6f, -0.05f, Warm));
            foreach (int k in new[] { -1, 1 })
            {
                s.Bar(On(k * 5.4f, 0f, 2.5f), On(k * 5.4f, 5.1f, 2.5f), 0.32f, 0.32f, Cream, 12, 0.5f);
                Drum(s, On(k * 3f, 0f, 2.5f), Fuel.yaw, 4f, 1.5f, 0.7f, 0f, 0.24f, Grey, 0.2f);
                foreach (int f in new[] { -1, 1 })
                {
                    Drum(s, On(k * 3f + f * 0.9f, 0f, 2.5f), Fuel.yaw, 0.95f, 0.65f, 0.2f, 0.24f, 1.95f, Red, 0.6f);
                    s.Box(On(k * 3f + f * 0.9f, 1.4f, 2.5f), new Vector3(0.7f, 0.5f, 0.7f), Cream, turn, 0.5f);
                    s.Turned(On(k * 3f + f * 0.9f, 2.25f, 2.5f), Quaternion.identity, 12, 0.5f, 2.2f, (0f, -0.32f, Cream), (0.26f, -0.18f, Cream), (0.33f, 0f, Cream), (0.26f, 0.2f, Cream), (0f, 0.34f, Cream));
                }
            }
            var trucks = ParkTrucks.Build();
            PutTruck(root, trucks[2], "Tanker", On(-3f, 0.05f, 11f), Fuel.yaw + 90f);
        }
    }
}
