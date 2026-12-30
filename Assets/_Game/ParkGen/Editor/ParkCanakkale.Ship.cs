using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using CarParty.TrackGen.EditorTools;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the car ferry TROYA: 146 m, stern to the quay; its open deck is part of the lot, the house over the hold behind it
    public static partial class ParkCanakkale
    {
        static Transform Ship(Transform root, Transform solid)
        {
            Shape s = new();
            Surfaces.DriveSurface metal = Surface("Metal");
            Color32 boot = new(156, 44, 40, 255), dark = new(20, 26, 34, 255), plate = new(116, 68, 56, 255), orange = new(240, 108, 32, 255);

            // hull: ribs from stern to bow, bands from the keel to the bulwark's top
            (float z, float half, float sheer)[] ribs =
            {
                (Stern + 0.2f, 17.9f, 0f), (-60f, 18.1f, 0f), (-90f, 18.1f, 0f), (-126f, 18f, 0f), (-146f, 16.4f, 0.3f), (-160f, 13.2f, 0.8f), (-172f, 8.6f, 1.5f), (-181f, 3.6f, 2.3f), (-185f, 0.3f, 2.8f),
            };
            (float y0, float y1, float in0, float in1, Color32 c)[] bands =
            {
                (-4.4f, -1.95f, 0.9f, 0.955f, boot), (-1.95f, -1.75f, 0.955f, 0.96f, Snow), (-1.75f, 1.1f, 0.96f, 0.995f, Navy), (1.1f, 1.5f, 0.995f, 1.004f, Snow), (1.5f, 3.05f, 1f, 1f, Navy),
            };
            for (int i = 0; i < ribs.Length - 1; i++)
            {
                var (p, q) = (ribs[i], ribs[i + 1]);
                foreach (int k in new[] { -1, 1 })
                {
                    foreach (var (y0, y1, in0, in1, c) in bands)
                    {
                        float A(float y, float lift) => y > 0f ? y + lift : y;
                        Vector3 a = new(k * p.half * in0, A(y0, p.sheer), p.z), b = new(k * q.half * in0, A(y0, q.sheer), q.z), e = new(k * q.half * in1, A(y1, q.sheer), q.z), f = new(k * p.half * in1, A(y1, p.sheer), p.z);
                        if (k > 0) s.Face(c, 0.5f, 0f, a, b, e, f);
                        else s.Face(c, 0.5f, 0f, b, a, f, e);
                    }
                    // the rubbing strake
                    Vector3 m = new(k * p.half * 1.01f, 1.3f + p.sheer, p.z), n = new(k * q.half * 1.01f, 1.3f + q.sheer, q.z);
                    s.Bar(m, n, 0.17f, 0.17f, dark, 6, 0.3f);
                }
                if (i >= 3) s.Face(plate, 0.25f, 0f, new Vector3(-p.half, 1.8f + p.sheer, p.z), new Vector3(p.half, 1.8f + p.sheer, p.z), new Vector3(q.half, 1.8f + q.sheer, q.z), new Vector3(-q.half, 1.8f + q.sheer, q.z));
            }
            // the deck: red-brown plates, their seams, the lashing pots
            Color32[] plates = { plate, new(112, 64, 53, 255), new(120, 70, 60, 255), new(106, 62, 54, 255) };
            float[] across = { -17.5f, -10.4f, -6.2f, 0f, 6.2f, 10.4f, 17.5f };
            for (int k = 0; k * 6f < Stern + 126f; k++)
                for (int i = 0; i < across.Length - 1; i++) s.Face(plates[(i * 5 + k * 3 + i * k) % 4], 0.25f, 0f, Strip(across[i], across[i + 1], Mathf.Max(-126f, Stern - (k + 1) * 6f), Stern - k * 6f, 0f));
            Color32 seam = new(78, 44, 38, 255);
            for (float z = Stern - 6f; z > Hold; z -= 6f) s.Face(seam, 0.2f, 0f, Strip(-17f, 17f, z - 0.035f, z + 0.035f, 0.004f));
            foreach (float x in new[] { -10.4f, -6.2f, 0f, 6.2f, 10.4f }) s.Face(seam, 0.2f, 0f, Strip(x - 0.035f, x + 0.035f, Hold, Stern, 0.004f));
            Solid(solid, "Deck", new Vector3(0f, Deck - 2f, (Stern + Hold) * 0.5f - 1f), new Vector3(36f, 4f, Stern - Hold + 2f), metal);

            // the stern and the bulwarks from inside
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(k * 17.4f, 2.42f, (Stern + Hold) * 0.5f), new Vector3(0.76f, 1.28f, Stern - Hold), Snow, null, 0.4f);
                s.Box(new Vector3(k * 17.4f, 3.12f, (Stern + Hold) * 0.5f), new Vector3(0.9f, 0.14f, Stern - Hold + 0.2f), Navy, null, 0.4f);
                for (float z = -44f; z > Hold; z -= 4.1f) s.Box(new Vector3(k * 16.98f, 2.3f, z), new Vector3(0.12f, 1f, 0.16f), Snow, null, 0.4f);
                Solid(solid, "Bulwark", new Vector3(k * 17.4f, 2.5f, (Stern + Hold) * 0.5f), new Vector3(0.8f, 1.4f, Stern - Hold), metal);
                s.Box(new Vector3(k * 11.4f, 2.4f, Stern - 0.1f), new Vector3(12.9f, 1.3f, 0.5f), Navy, null, 0.4f);
                for (int i = 0; i < 6; i++) s.Box(new Vector3(k * (5.3f + i * 0.5f), 2.4f, Stern + 0.17f), new Vector3(0.24f, 1.3f, 0.06f), i % 2 == 0 ? Amber : dark, null, 0.3f);
                s.Box(new Vector3(k * 11.4f, -1.4f, Stern + 0.1f), new Vector3(12.9f, 6.2f, 0.4f), Navy, null, 0.4f);
                // the ramp's two arms
                s.Box(new Vector3(k * 5.35f, 4.3f, Stern - 0.4f), new Vector3(0.7f, 5f, 0.7f), Snow, null, 0.4f);
                s.Box(new Vector3(k * 5.35f, 6.95f, Stern - 0.4f), new Vector3(0.9f, 0.4f, 0.9f), Navy, null, 0.4f);
                s.Bar(new Vector3(k * 5.05f, 6.6f, Stern - 0.4f), new Vector3(k * 4.72f, 1.1f, -29f), 0.06f, 0.06f, Coal, 6);
                Solid(solid, "Ramp arm", new Vector3(k * 5.35f, 4.3f, Stern - 0.4f), new Vector3(0.7f, 5f, 0.7f), metal);
                // stair houses and lamps on the deck
                float c = k * 15.2f;
                s.Box(new Vector3(c, 3.05f, -72.8f), new Vector3(3.2f, 2.5f, 1.6f), Snow, null, 0.4f);
                s.Box(new Vector3(c, 4.36f, -72.8f), new Vector3(3.4f, 0.14f, 1.8f), Navy, null, 0.4f);
                s.Box(new Vector3(c - k * 1.62f, 2.86f, -72.8f), new Vector3(0.06f, 1.9f, 1f), Sea, null, 0.4f);
                s.Turned(new Vector3(c, 4.4f, -72.8f), Quaternion.identity, 10, 0.4f, (0.34f, 0f, orange), (0.34f, 0.5f, orange), (0.5f, 0.62f, orange), (0.3f, 0.84f, orange), (0f, 0.86f, orange));
                Solid(solid, "Stair house", new Vector3(c, 3.05f, -72.8f), new Vector3(3.2f, 2.5f, 1.6f), metal);
                foreach (float z in new[] { -42f, -72.8f, -102.5f })
                {
                    s.Bar(new Vector3(k * 16.5f, Deck, z), new Vector3(k * 16.5f, 8f, z), 0.13f, 0.1f, Snow, 8, 0.4f);
                    s.Bar(new Vector3(k * 16.5f, 7.8f, z), new Vector3(k * 14.9f, 8.1f, z), 0.07f, 0.07f, Snow, 6, 0.4f);
                    s.Box(new Vector3(k * 14.6f, 8.13f, z), new Vector3(0.9f, 0.14f, 0.44f), Coal);
                    s.Box(new Vector3(k * 14.6f, 8.05f, z), new Vector3(0.78f, 0.05f, 0.34f), Warm, null, 0.4f, 2.4f);
                    Solid(solid, "Deck lamp", new Vector3(k * 16.5f, 4.9f, z), new Vector3(0.24f, 6.2f, 0.28f), metal);
                }
            }

            // the ramp: ribbed plate, yellow edges, its rails
            float slope = Mathf.Atan2(Deck, 16f) * Mathf.Rad2Deg, long1 = Mathf.Sqrt(16f * 16f + Deck * Deck);
            var lean = Quaternion.Euler(slope, 0f, 0f);
            Vector3 mid = new(0f, Deck * 0.5f, -32f);
            s.Box(mid + lean * new Vector3(0f, -0.2f, 0f), new Vector3(9.8f, 0.4f, long1 + 0.1f), new Color32(92, 100, 106, 255), lean, 0.3f);
            for (int i = 0; i < 26; i++) s.Box(mid + lean * new Vector3(0f, 0.004f, -7.8f + i * 0.624f), new Vector3(8.2f, 0.012f, 0.1f), new Color32(128, 136, 140, 255), lean, 0.35f);
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(mid + lean * new Vector3(k * 4.3f, 0.006f, 0f), new Vector3(0.24f, 0.016f, long1), Amber, lean, 0.3f);
                s.Box(mid + lean * new Vector3(k * 4.7f, 0.14f, 0f), new Vector3(0.4f, 0.3f, long1), Amber, lean, 0.3f);
                foreach (float up in new[] { 0.66f, 1.1f }) s.Box(mid + lean * new Vector3(k * 4.7f, up, 0f), new Vector3(0.12f, 0.14f, long1), Snow, lean, 0.4f);
                for (int i = 0; i < 7; i++) s.Box(mid + lean * new Vector3(k * 4.7f, 0.6f, -7.8f + i * 2.6f), new Vector3(0.18f, 1.1f, 0.18f), Snow, lean, 0.4f);
                Solid(solid, "Ramp side", mid + lean * new Vector3(k * 4.7f, 0.55f, 0f), new Vector3(0.4f, 1.3f, long1), metal, lean);
            }
            Solid(solid, "Ramp", mid + lean * new Vector3(0f, -0.5f, 0f), new Vector3(9.8f, 1f, long1 + 0.4f), metal, lean);

            // the house: a wall over the deck's end with the hold's door in it, decks of cabins above, the bridge, the funnel
            foreach (int k in new[] { -1, 1 }) s.Box(new Vector3(k * 11.2f, 4.4f, -116f), new Vector3(13.2f, 5.2f, 20f), Snow, null, 0.4f);
            s.Box(new Vector3(0f, 6.85f, -116f), new Vector3(9.4f, 0.7f, 20f), Snow, null, 0.4f);
            Color32 inside = new(44, 50, 58, 255);
            s.Box(new Vector3(0f, 4.2f, -125.6f), new Vector3(9.3f, 5f, 0.4f), dark);
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(k * 4.62f, 4.2f, -115.8f), new Vector3(0.06f, 5f, 19.4f), inside);
                for (int i = 0; i < 3; i++) s.Box(new Vector3(k * 4.4f, 5.9f, -110f - i * 5f), new Vector3(0.2f, 0.16f, 1.4f), Warm, null, 0.3f, 2f);
                s.Box(new Vector3(k * 4.85f, 4.25f, Hold + 0.06f), new Vector3(0.5f, 4.9f, 0.14f), Amber, null, 0.3f);
                for (int i = 0; i < 5; i++) s.Box(new Vector3(k * 4.85f, 2.4f + i, Hold + 0.14f), new Vector3(0.5f, 0.42f, 0.02f), dark);
            }
            s.Box(new Vector3(0f, 6.72f, Hold + 0.08f), new Vector3(10.2f, 0.5f, 0.18f), Amber, null, 0.3f);
            // doors and life rings on the wall
            foreach (int k in new[] { -1, 1 })
            {
                foreach (float x in new[] { 8f, 14.6f })
                {
                    s.Box(new Vector3(k * x, 2.86f, Hold + 0.04f), new Vector3(1.1f, 2.1f, 0.1f), Sea, null, 0.4f);
                    s.Box(new Vector3(k * x, 3.35f, Hold + 0.1f), new Vector3(0.34f, 0.34f, 0.04f), Glass, null, 0.9f);
                    s.Box(new Vector3(k * x, 4.3f, Hold + 0.16f), new Vector3(0.6f, 0.14f, 0.24f), Warm, null, 0.3f, 2.4f);
                }
                Ring(s, new Vector3(k * 11.3f, 3.4f, Hold + 0.12f), 0.42f, orange);
            }
            void Cabins(float half, float y0, float y1, float z0, float z1, int windows)
            {
                float m = (z0 + z1) * 0.5f, high = y1 - y0;
                s.Box(new Vector3(0f, (y0 + y1) * 0.5f, m), new Vector3(half * 2f, high, z0 - z1), Snow, null, 0.4f);
                // the deck above it stands out, with a rail
                s.Box(new Vector3(0f, y1 + 0.07f, m), new Vector3(half * 2f + 2.2f, 0.18f, z0 - z1 + 2.2f), Snow, null, 0.35f);
                s.Box(new Vector3(0f, y1 - 0.04f, m), new Vector3(half * 2f + 2.3f, 0.1f, z0 - z1 + 2.3f), Sea, null, 0.35f);
                float w = half * 2f / windows;
                for (int i = 0; i < windows; i++)
                {
                    bool lit = (i * 7 + windows) % 5 == 1;
                    foreach (int k in new[] { -1, 1 })
                        s.Box(new Vector3(-half + (i + 0.5f) * w, y0 + high * 0.56f, k > 0 ? z0 : z1), new Vector3(w * 0.74f, high * 0.42f, 0.08f), lit ? Warm : Glass, null, 0.9f, lit ? 1.1f : 0f);
                }
                int along = Mathf.RoundToInt((z0 - z1) / 2.2f);
                for (int i = 0; i < along; i++)
                    foreach (int k in new[] { -1, 1 })
                    {
                        bool lit = (i * 5 + k) % 7 == 2;
                        s.Box(new Vector3(k * half, y0 + high * 0.56f, z0 - (i + 0.5f) * (z0 - z1) / along), new Vector3(0.08f, high * 0.42f, 1.5f), lit ? Warm : Glass, null, 0.9f, lit ? 1.1f : 0f);
                    }
            }
            void Rails(float half, float y, float z0, float z1)
            {
                foreach (float up in new[] { 0.5f, 1.02f })
                {
                    foreach (int k in new[] { -1, 1 }) s.Box(new Vector3(k * half, y + up, (z0 + z1) * 0.5f), new Vector3(0.09f, 0.09f, z0 - z1), Snow);
                    foreach (float z in new[] { z0, z1 }) s.Box(new Vector3(0f, y + up, z), new Vector3(half * 2f, 0.09f, 0.09f), Snow);
                }
                for (int i = 0; i <= 14; i++) foreach (float z in new[] { z0, z1 }) s.Box(new Vector3(-half + i * half / 7f, y + 0.52f, z), new Vector3(0.1f, 1.04f, 0.1f), Snow);
                int n = Mathf.RoundToInt((z0 - z1) / 2.6f);
                for (int i = 1; i < n; i++) foreach (int k in new[] { -1, 1 }) s.Box(new Vector3(k * half, y + 0.52f, z0 - i * (z0 - z1) / n), new Vector3(0.1f, 1.04f, 0.1f), Snow);
            }
            s.Box(new Vector3(0f, 7.1f, -128f), new Vector3(36f, 0.22f, 44.2f), Sea, null, 0.3f);
            s.Box(new Vector3(0f, 4.4f, -138f), new Vector3(34f, 5.2f, 24.4f), Snow, null, 0.4f);
            Rails(17.8f, 7.2f, Hold - 0.2f, -149.8f);
            Cabins(14.4f, 7.2f, 10.2f, Hold - 3f, -147f, 12);
            Rails(15.2f, 10.36f, Hold - 2.2f, -147.8f);
            Cabins(11f, 10.36f, 13.1f, Hold - 7f, -138f, 9);
            // the bridge, wing to wing, its panes in one leaning band
            s.Box(new Vector3(0f, 13.6f, -119f), new Vector3(29f, 0.8f, 6f), Snow, null, 0.4f);
            s.Box(new Vector3(0f, 14.6f, -119f), new Vector3(28.4f, 1.3f, 5.6f), Glass, null, 0.92f);
            for (int i = 0; i <= 12; i++) foreach (float z in new[] { -116.15f, -121.85f }) s.Box(new Vector3(-14.2f + i * 2.367f, 14.6f, z), new Vector3(0.16f, 1.32f, 0.1f), Snow);
            s.Box(new Vector3(0f, 15.4f, -119f), new Vector3(29.6f, 0.36f, 6.8f), Snow, null, 0.4f);
            // funnel with a wave on it, a mast for the radar
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(k * 6f, 16f, -134f), new Vector3(3.4f, 5.6f, 5.2f), Sea, null, 0.45f, 0f, 0.14f);
                s.Box(new Vector3(k * 6f, 16.5f, -134f), new Vector3(3.36f, 0.9f, 5.1f), Snow, null, 0.45f);
                s.Box(new Vector3(k * 6f, 19f, -134f), new Vector3(2.7f, 0.5f, 4.1f), dark);
                s.Bar(new Vector3(k * 6f, 19f, -133.4f), new Vector3(k * 6f, 20f, -133.7f), 0.3f, 0.3f, Coal, 8);
                // lifeboats in their davits
                foreach (float z in new[] { -122f, -132f })
                {
                    Vector3 at = new(k * 16.4f, 9.2f, z);
                    s.Box(at, new Vector3(1.9f, 1f, 6.4f), orange, null, 0.45f, 0f, 0f);
                    s.Box(at + Vector3.up * 0.75f, new Vector3(1.7f, 0.7f, 5f), orange, null, 0.45f, 0f, 0.24f);
                    s.Box(at + Vector3.down * 0.65f, new Vector3(1.3f, 0.4f, 5.4f), Snow, null, 0.4f);
                    foreach (float o in new[] { -2.4f, 2.4f }) s.Box(at + new Vector3(-k * 0.2f, 0.9f, o), new Vector3(2.4f, 0.22f, 0.22f), Snow);
                    foreach (float o in new[] { -2.4f, 2.4f }) s.Box(at + new Vector3(-k * 1.3f, -0.4f, o), new Vector3(0.24f, 2.8f, 0.24f), Snow);
                }
            }
            s.Bar(new Vector3(0f, 15.5f, -119f), new Vector3(0f, 22.6f, -119f), 0.3f, 0.16f, Snow, 8, 0.4f);
            s.Box(new Vector3(0f, 19.4f, -119f), new Vector3(4.4f, 0.2f, 0.2f), Snow);
            s.Box(new Vector3(0f, 22.7f, -119f), new Vector3(0.36f, 0.4f, 0.36f), Red, null, 0.3f, 3f);
            s.Box(new Vector3(0f, 18.1f, -118.3f), new Vector3(1.2f, 0.14f, 1.4f), Snow);
            // the flag at the stern side of the bridge
            s.Bar(new Vector3(12.6f, 15.5f, -116.4f), new Vector3(12.6f, 19.6f, -116.4f), 0.07f, 0.05f, Snow, 6);
            s.Box(new Vector3(13.9f, 18.8f, -116.4f), new Vector3(2.5f, 1.6f, 0.05f), new Color32(200, 24, 34, 255), Quaternion.Euler(0f, 8f, 0f), 0.15f);
            Show(root, "Ferry TROYA", Keep(s.Loose("Troya"), Assets), true, CoatBaker.Coat(true));

            var dish = new Shape();
            dish.Box(Vector3.zero, new Vector3(0.36f, 0.5f, 0.36f), Steel);
            dish.Box(new Vector3(0f, 0.38f, 0f), new Vector3(3.2f, 0.26f, 0.3f), Snow, null, 0.4f);
            dish.Box(new Vector3(0f, 0.38f, 0.17f), new Vector3(3f, 0.14f, 0.04f), Red);
            var radar = Show(root, "Radar", Keep(dish.Loose("Radar"), Assets), false, CoatBaker.Coat(true)).transform;
            radar.localPosition = new Vector3(0f, 18.4f, -118.1f);
            UnityEditor.GameObjectUtility.SetStaticEditorFlags(radar.gameObject, 0);
            return radar;
        }

        static Vector3[] Strip(float x0, float x1, float z0, float z1, float up) => new Vector3[] { new(x0, Deck + up, z1), new(x1, Deck + up, z1), new(x1, Deck + up, z0), new(x0, Deck + up, z0) };

        static void Ring(Shape s, Vector3 at, float r, Color32 colour)
        {
            const int n = 10;
            for (int i = 0; i < n; i++)
            {
                Vector3 On(int k) => at + new Vector3(Mathf.Cos(k * 2f * Mathf.PI / n), Mathf.Sin(k * 2f * Mathf.PI / n), 0f) * r;
                s.Bar(On(i), On(i + 1), 0.09f, 0.09f, i % 5 < 1 ? Snow : colour, 5, 0.3f);
            }
        }

        // ---------- what the game moves ----------

        static void Rig(Transform root, ParkingHallView hall, Transform radar)
        {
            var coat = CoatBaker.Coat(true);
            var tugs = new List<ParkFerryRig.Tug>();
            foreach (var (name, paint, load) in new[] { ("TugYellow", new Color32(240, 180, 36, 255), new Color32(30, 84, 140, 255)), ("TugOrange", new Color32(228, 96, 34, 255), new Color32(34, 122, 104, 255)) })
            {
                var (go, beacon) = ParkThings.Tug(root, Assets, name, paint, load);
                go.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, 58f), Quaternion.Euler(0f, 180f, 0f));
                tugs.Add(new ParkFerryRig.Tug { body = go.GetComponent<Rigidbody>(), wheels = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("_wheel_")).ToArray(), beacon = beacon });
            }

            // signals either side of the lane: at the pier house, the ramp's foot and head, the hold
            Shape cases = new(), warn = new(), go1 = new();
            Color32 red = new(255, 46, 30, 255), green = new(60, 230, 110, 255);
            foreach (var (z, y, x, look) in new[] { (Wall - 0.35f, 3.6f, 5.7f, -1), (-23.7f, 3.1f, 5.3f, 1), (Hold + 0.5f, 5.1f, 6.2f, 1) })
                foreach (int k in new[] { -1, 1 })
                {
                    Vector3 at = new(k * x, y, z);
                    cases.Box(at, new Vector3(0.72f, 1.5f, 0.4f), Coal, null, 0.3f);
                    if (look > 0 && z > -30f) cases.Bar(new Vector3(at.x, 0.4f, z), new Vector3(at.x, y - 0.7f, z), 0.12f, 0.12f, Steel, 8);
                    foreach (int side in new[] { -1, 1 })
                    {
                        warn.Bar(at + new Vector3(0f, 0.36f, side * 0.16f), at + new Vector3(0f, 0.36f, side * 0.24f), 0.27f, 0.25f, red, 12, 0.5f, 4f);
                        go1.Bar(at + new Vector3(0f, -0.36f, side * 0.16f), at + new Vector3(0f, -0.36f, side * 0.24f), 0.27f, 0.25f, green, 12, 0.5f, 3f);
                    }
                }
            Show(root, "Signals", Keep(cases.Loose("Signals"), Assets), true, coat);
            var warnLamps = Show(root, "Lane warning lamps", Keep(warn.Loose("LaneWarn"), Assets), false, coat).GetComponent<Renderer>();
            var goLamps = Show(root, "Lane clear lamps", Keep(go1.Loose("LaneGo"), Assets), false, coat).GetComponent<Renderer>();
            warnLamps.enabled = false; // the rig shows one or the other; the editor the clear one
            Light Point(string name, Vector3 at, Color colour, float range, float intensity)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.localPosition = at;
                (light.type, light.color, light.range, light.intensity, light.shadows) = (LightType.Point, colour, range, intensity, LightShadows.None);
                return light;
            }
            var redLights = new[] { new Vector3(0f, 5.2f, 46f), new Vector3(0f, 7f, -34.5f), new Vector3(0f, 7f, -39.5f), new Vector3(0f, 6.4f, -103.8f) }.Select(p => Point("Lane warning", p, new Color(1f, 0.16f, 0.08f), 22f, 24f)).ToArray();
            foreach (var l in redLights) l.enabled = false;
            var greenLights = new[] { Point("Lane clear", new Vector3(0f, 6.8f, -34.5f), new Color(0.25f, 1f, 0.45f), 16f, 12f) };

            // boats at the wall and out on the water
            var boats = new List<Transform>();
            var hulls = new[] { (new Color32(236, 234, 226, 255), new Color32(30, 92, 160, 255)), (new Color32(34, 104, 150, 255), new Color32(236, 180, 60, 255)), (new Color32(40, 126, 100, 255), new Color32(236, 234, 226, 255)) }
                .Select((h, i) => Keep(ParkThings.Boat(h.Item1, h.Item2).Loose("Boat" + i), Assets)).ToArray();
            int n = 0;
            foreach (var (x, z, yaw) in new[] { (-83f, 40f, 4f), (-83.2f, 29f, 178f), (-83f, 17f, 2f), (-83.4f, 4f, 183f), (-89f, 34f, 40f), (-64f, -30f, 96f), (-44f, -46f, 130f), (52f, -28f, 88f), (66f, -42f, 210f), (-150f, -90f, 60f), (96f, -120f, 250f) })
            {
                var boat = Show(root, "Boat", hulls[n++ % 3], false, coat).transform;
                boat.SetLocalPositionAndRotation(new Vector3(x, SeaLevel, z), Quaternion.Euler(0f, yaw, 0f));
                UnityEditor.GameObjectUtility.SetStaticEditorFlags(boat.gameObject, 0);
                boats.Add(boat);
            }
            ParkThings.Gulls(root, Assets, new Vector3(-20f, 17f, -44f), 7, 42f);

            var rig = new GameObject("ParkFerryRig").AddComponent<ParkFerryRig>();
            rig.transform.SetParent(root, false);
            Vector3 W(float y, float z) => root.TransformPoint(new Vector3(0f, y, z));
            rig.Configure(hall, tugs.ToArray(), W(0f, 58f), W(Deck, -115f), W(0f, SeaZ), W(Deck, Stern), W(0f, Wall), W(Deck, Hold), warnLamps, goLamps, redLights, greenLights, radar, null, null, boats.ToArray());
        }
    }
}
