using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Çöl Kalesi, the wadi layout: the kasbah's castles in their usual place, and between them a dry river bed 2 m deep
    /// winding from one castle's gate to the other's, the same turned half round for both teams. Four ramps lead out of it
    /// (one up each head, toward the gates, and one up each outer bend), bazaar stalls line its rims, and a humped bridge
    /// crosses it at the middle, high enough to drive under. The banks are too steep to climb: into the bed anywhere, out
    /// by a ramp. A car on top races the one below for the head of the wadi.
    /// <para>
    /// All the numbers come from ArtSource/Maps/_build/KingDesertWadiLayout.py (<see cref="KingDesertWadiData"/>), which
    /// builds the models from them too and checks the bots' road graph: a road point on the field stays far enough from
    /// a bank that the bots' sweep cannot reach down over it, and points across the wadi lie further apart than
    /// <see cref="KingDesertWadiData.NavReach"/>, so the only links out of the bed are the ramps.
    /// </para>
    /// </summary>
    public partial class KingCarMode
    {
        void BuildKingDesertWadi()
        {
            root = ArenaKit.Root("KingDesertWadi");
            var holder = new GameObject("WadiRig");
            holder.transform.SetParent(root, false);
            holder.transform.position = center;
            var rig = holder.AddComponent<KingDesertWadiRig>();

            WadiGround(rig);
            WadiWalls();
            WadiCastles(rig);
            WadiBridge(rig);
            WadiField(rig);
            WadiSky(rig);

            // Late afternoon: a low gold sun that puts the bed's near bank in shade, warm dust in the air.
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(800f).ClearToSky().Configure(new Vector3(34f, -62f, 0f), new Color(1f, 0.83f, 0.6f), 1.65f,
                new Color(0.93f, 0.77f, 0.56f), 0.0016f, new Color(0.8f, 0.79f, 0.78f), new Color(0.6f, 0.66f, 0.84f), new Color(1f, 0.82f, 0.62f),
                new Color(0.72f, 0.58f, 0.42f), 1.05f);
        }

        // ================= The ground =================

        // One surface from the same rows as the model's: the field, the banks, the bed and the ramps. Under it, a slab that
        // only something falling through would ever meet; the mode's own check is further down still.
        void WadiGround(KingDesertWadiRig rig)
        {
            var rows = KingDesertWadiData.Rows;
            int count = rows.GetLength(0);
            const int Columns = 6;
            float fx = KingDesertWadiData.FloorHalfX;
            var vertices = new Vector3[count * Columns];
            for (int i = 0; i < count; i++)
            {
                float z = rows[i, 0], bed = rows[i, 5];
                vertices[i * Columns + 0] = new Vector3(-fx, 0f, z);
                vertices[i * Columns + 1] = new Vector3(rows[i, 1], 0f, z);
                vertices[i * Columns + 2] = new Vector3(rows[i, 2], bed, z);
                vertices[i * Columns + 3] = new Vector3(rows[i, 3], bed, z);
                vertices[i * Columns + 4] = new Vector3(rows[i, 4], 0f, z);
                vertices[i * Columns + 5] = new Vector3(fx, 0f, z);
            }
            var triangles = new List<int>((count - 1) * (Columns - 1) * 6);
            for (int i = 0; i < count - 1; i++)
                for (int j = 0; j < Columns - 1; j++)
                {
                    int a = i * Columns + j, b = a + 1, d = a + Columns, c = d + 1;
                    triangles.AddRange(new[] { a, d, c, a, c, b }); // facing up
                }
            var mesh = new Mesh { name = "KingDesertWadiGround" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            rig.Own(mesh);

            var ground = new GameObject("Ground");
            ground.transform.SetParent(root, false);
            ground.transform.position = center;
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            // The same plain sand as the courtyards' floors, which is what the tyres read; shown only if the model is missing.
            var plain = ground.AddComponent<MeshRenderer>();
            plain.sharedMaterial = ArenaKit.Lit(Sand);
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;

            if (ArenaKit.HasModel("KingDesertWadiFloor"))
            {
                plain.enabled = false;
                ArenaKit.Box(root, "Floor", At(0f, 0f, -0.965f), new Vector3(124f, 2.07f, 174f), Sand, collider: false, art: "KingDesertWadiFloor");
            }

            Hidden("Underlay", At(0f, 0f, -3.1f), new Vector3(130f, 1f, 180f));
        }

        GameObject Hidden(string name, Vector3 at, Vector3 size)
        {
            var box = ArenaKit.Box(root, name, at, size, Sand);
            box.GetComponent<Renderer>().enabled = false;
            return box;
        }

        // The outer wall, laid piece to piece and not stretched over its neighbour, the cross walls between the long ones
        // (so no two tops share a corner), and the shell over it.
        void WadiWalls()
        {
            WadiWallRun(At(-HalfX - 0.75f, 0f), HalfZ * 2f + 3f, true);
            WadiWallRun(At(HalfX + 0.75f, 0f), HalfZ * 2f + 3f, true);
            WadiWallRun(At(0f, -HalfZ - 0.75f), HalfX * 2f, false);
            WadiWallRun(At(0f, HalfZ + 0.75f), HalfX * 2f, false);

            const float Shell = 14f;
            foreach (float s in new[] { -1f, 1f })
            {
                Hidden("Shell", At(s * (HalfX + 2.5f), 0f, Shell * 0.5f - 2f), new Vector3(2f, Shell, HalfZ * 2f + 8f));
                Hidden("Shell", At(0f, s * (HalfZ + 2.5f), Shell * 0.5f - 2f), new Vector3(HalfX * 2f + 8f, Shell, 2f));
            }
            Hidden("Ceiling", At(0f, 0f, 25.5f), new Vector3(HalfX * 2f + 8f, 1f, HalfZ * 2f + 8f));
        }

        void WadiWallRun(Vector3 middle, float length, bool alongZ)
        {
            const float Height = 6f;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 10f));
            float piece = length / pieces;
            Vector3 along = alongZ ? Vector3.forward : Vector3.right;
            var turn = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < pieces; i++)
            {
                Vector3 at = middle + along * ((i + 0.5f) * piece - length * 0.5f);
                ArenaKit.Box(root, "Wall", at + Vector3.up * (Height * 0.5f - 0.01f), new Vector3(1.5f, Height, piece), Adobe, turn, art: "KingDesertWall");
            }
        }

        // ================= The castles: where they always stand =================

        void WadiCastles(KingDesertWadiRig rig)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                float front = s * (HalfZ - 23f), back = s * HalfZ;
                WadiWallRun(At(-20f, (front + back) * 0.5f), 23f, true);
                WadiWallRun(At(20f, (front + back) * 0.5f), 23f, true);
                WadiWallRun(At(-13.5f, front), 13f, false);
                WadiWallRun(At(13.5f, front), 13f, false);
                foreach (float x in new[] { -20f, 20f })
                {
                    ArenaKit.Box(root, "Tower", At(x, front, 5.99f), new Vector3(6f, 12f, 6f), Adobe, art: "KingDesertTower");
                    WadiFlag(rig, s < 0f ? "KingDesertWadiFlagRed" : "KingDesertWadiFlagBlue", At(x, front, 11.9f), 70f, s * x);
                }
                var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -s));
                ArenaKit.Box(root, "Gate", At(0f, front, 7f), new Vector3(14f, 2f, 2f), Adobe, facing, collider: false, art: "KingDesertGate");
                string banner = s < 0f ? "KingBannerRed" : "KingBannerBlue";
                Color color = s < 0f ? (Color)Red : Blue;
                foreach (float x in new[] { -10f, 10f })
                    ArenaKit.Box(root, "Banner", At(x, front - s * 0.9f, 3.5f), new Vector3(2f, 4f, 0.2f), color, facing, collider: false, art: banner);
                ArenaKit.Box(root, "Throne", At(0f, back - s * 4f, 1.24f), new Vector3(3f, 2.5f, 2f), Gold, facing, art: "KingThrone");
            }
        }

        // A flag on a pole, turning with the wind about the pole (its model's own place: see the script).
        void WadiFlag(KingDesertWadiRig rig, string key, Vector3 foot, float yaw, float phase)
        {
            if (!ArenaKit.HasModel(key)) return;
            var pole = new GameObject("Flag").transform;
            pole.SetParent(root, false);
            pole.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            ArenaKit.Box(pole, "Cloth", pole.TransformPoint(new Vector3(0.006f, 1.35f, 0.826f)), new Vector3(0.312f, 2.7f, 1.748f), Gold, pole.rotation, collider: false, art: key);
            rig.AddFlag(pole, phase);
        }

        // ================= The bridge: the signature, over the wadi at the middle =================

        void WadiBridge(KingDesertWadiRig rig)
        {
            var yaw = Quaternion.Euler(0f, KingDesertWadiData.BridgeYaw, 0f);
            Vector3 axis = yaw * Vector3.forward, side = yaw * Vector3.right;
            float top = KingDesertWadiData.BridgeTop, under = KingDesertWadiData.BridgeUnder, span = KingDesertWadiData.BridgeSpan,
                foot = KingDesertWadiData.BridgeFoot, wide = KingDesertWadiData.BridgeWide, parapet = KingDesertWadiData.BridgeParapet,
                parapetTop = KingDesertWadiData.BridgeParapetTop;
            bool modelled = ArenaKit.HasModel("KingDesertWadiBridge");

            // Its solids, plain boxes only if the model is missing: the span (room to drive under it), its parapets, and a
            // wedge up from the field at each foot, thick enough to run from the deck down into the ground.
            void Solid(string name, Vector3 at, Vector3 size, Quaternion turn)
            {
                ArenaKit.Box(root, name, at, size, Adobe, turn).GetComponent<Renderer>().enabled = !modelled;
            }

            Solid("BridgeSpan", center + Vector3.up * ((top + under) * 0.5f), new Vector3(wide * 2f, top - under, span * 2f + 0.2f), yaw);
            foreach (float s in new[] { -1f, 1f })
            {
                Solid("BridgeParapet", center + side * s * (wide + parapet * 0.5f) + Vector3.up * ((parapetTop + under) * 0.5f),
                    new Vector3(parapet, parapetTop - under, span * 2f), yaw);

                const float Thick = 3f;
                float run = foot - span, length = Mathf.Sqrt(run * run + top * top);
                Vector3 down = (axis * s * run + Vector3.down * top) / length;
                Vector3 up = (axis * s * top + Vector3.up * run) / length;
                Vector3 middle = center + axis * s * (span + foot) * 0.5f + Vector3.up * (top * 0.5f) - up * Thick * 0.5f;
                Solid("BridgeRamp", middle, new Vector3(wide * 2f, Thick, length), Quaternion.LookRotation(down, up));
            }

            if (modelled)
                ArenaKit.Box(root, "Bridge", At(0f, 0f, 0.85f), new Vector3(8.7f, 3.1f, 31f), Adobe, yaw, collider: false, art: "KingDesertWadiBridge");
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    WadiFlag(rig, "KingDesertWadiFlagGold", center + side * sx * (wide + parapet * 0.5f) + axis * sz * (span - 0.3f) + Vector3.up * (parapetTop + 0.25f),
                        70f, sx * 3f + sz * 5f);
        }

        // ================= The field and the bed =================

        void WadiField(KingDesertWadiRig rig)
        {
            foreach (var stall in KingDesertWadiData.Stalls)
                ArenaKit.Box(root, "Stall", At(stall.x, stall.y, 1.99f), new Vector3(3.5f, 4f, 8f), Adobe, Quaternion.Euler(0f, stall.z, 0f), art: "KingDesertStall");

            // The rock on the banks, looks only: the ground's own surface is what a car meets.
            if (ArenaKit.HasModel("KingDesertWadiBank"))
                foreach (var bank in KingDesertWadiData.Banks)
                    ArenaKit.Box(root, "Bank", At(bank.x, bank.y, -1.025f), new Vector3(1.9f, 1.97f, 6.4f), Adobe, Quaternion.Euler(0f, bank.z, 0f), collider: false,
                        art: "KingDesertWadiBank");

            foreach (var well in KingDesertWadiData.Wells)
                ArenaKit.Box(root, "Well", At(well.x, well.y, 1.49f), new Vector3(4f, 3f, 4f), Adobe, art: "KingDesertWell");
            foreach (var palm in KingDesertWadiData.Palms)
                WadiPalm(rig, palm.x, palm.y);
            foreach (var house in KingDesertWadiData.Houses)
                ArenaKit.Box(root, "House", At(house.x, house.y, 3.09f), new Vector3(10f, 6.2f, 14f), Adobe, Quaternion.Euler(0f, house.x > 0f ? 0f : 180f, 0f), art: "KingDesertHouse");
            foreach (var marker in KingDesertWadiData.Markers)
                ArenaKit.Box(root, "RampMark", At(marker.x, marker.y, 1.49f), new Vector3(1f, 3f, 1f), Adobe, art: "KingDesertWadiMarker");
            float rockY = -2f + KingDesertWadiData.RockHeight * 0.5f - 0.01f;
            foreach (var rock in KingDesertWadiData.Rocks)
                ArenaKit.Box(root, "Rock", At(rock.x, rock.y, rockY), new Vector3(KingDesertWadiData.RockWidth, KingDesertWadiData.RockHeight, KingDesertWadiData.RockDepth),
                    new Color(0.49f, 0.45f, 0.42f), Quaternion.Euler(0f, Mathf.Abs(rock.x * 41f + rock.y * 17f) % 360f, 0f), art: "KingDesertWadiRock");
        }

        // A palm: a trunk to hit, and the whole tree over it on a foot of its own, so the wind can lean it.
        void WadiPalm(KingDesertWadiRig rig, float x, float z)
        {
            ArenaKit.Box(root, "Trunk", At(x, z, 3.49f), new Vector3(0.8f, 7f, 0.8f), Bark).GetComponent<Renderer>().enabled = false;
            if (!ArenaKit.HasModel("KingDesertPalm")) return;
            var foot = new GameObject("Palm").transform;
            foot.SetParent(root, false);
            foot.SetPositionAndRotation(At(x, z, -0.01f), Quaternion.Euler(0f, Mathf.Abs(x * 37f + z * 11f) % 360f, 0f));
            ArenaKit.Box(foot, "Tree", foot.position + Vector3.up * 4f, new Vector3(5.4f, 8f, 5.6f), Bark, foot.rotation, collider: false, art: "KingDesertPalm");
            rig.AddPalm(foot, x + z);
        }

        // ================= Round the courtyard =================

        void WadiSky(KingDesertWadiRig rig)
        {
            // The dune sea far below and round it, mesas and a far kasbah on the skyline: looks only, no shadows.
            if (ArenaKit.HasModel("KingDesertWadiDunes"))
            {
                var dunes = ArenaKit.Box(root, "Dunes", At(0f, 0f, 30f), new Vector3(1100f, 120f, 1100f), Sand, collider: false, art: "KingDesertWadiDunes");
                foreach (var r in dunes.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Vultures wheeling high over the middle, their shadows crossing the field.
            if (ArenaKit.HasModel("KingDesertWadiVulture"))
                foreach (var (radius, height, start, rate) in new[] { (46f, 22.5f, 0f, -11f), (30f, 19f, 130f, -15f), (58f, 24f, 250f, -9f) })
                {
                    var wheel = new GameObject("Wheel").transform;
                    wheel.SetParent(root, false);
                    wheel.SetPositionAndRotation(At(0f, 0f, height), Quaternion.Euler(0f, start, 0f));
                    ArenaKit.Box(wheel, "Vulture", wheel.TransformPoint(new Vector3(radius, 0f, 0f)), new Vector3(3.4f, 0.54f, 1.4f), Bark,
                        wheel.rotation * Quaternion.Euler(0f, 0f, 14f), collider: false, art: "KingDesertWadiVulture");
                    rig.AddWheel(wheel, rate);
                }

            // A dust devil walking each half of the bed, away from the bridge: see-through, no solid.
            if (ArenaKit.HasModel("KingDesertWadiDevil"))
                foreach (float s in new[] { 1f, -1f })
                {
                    var devil = ArenaKit.Box(root, "DustDevil", At(0f, 0f, 2f), new Vector3(3f, 8f, 3f), Sand, collider: false, art: "KingDesertWadiDevil");
                    var veil = ArenaKit.Fade(new Color(0.88f, 0.76f, 0.56f, 0.38f));
                    rig.Own(veil);
                    foreach (var r in devil.GetComponentsInChildren<Renderer>())
                    {
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        var materials = r.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++) materials[i] = veil;
                        r.sharedMaterials = materials;
                    }
                    rig.AddDevil(devil.transform, s);
                }
        }

        // ================= The bots' roads and the reset key =================

        /// <summary>The road graph for this layout: its own points, all of them, at their own heights and reach.</summary>
        BotNavGraph KingDesertWadiNavigation()
        {
            Physics.SyncTransforms();
            var points = new List<Vector3>(KingDesertWadiData.Nav.Length);
            foreach (var n in KingDesertWadiData.Nav) points.Add(center + n);
            return new BotNavGraph(points, KingDesertWadiData.NavReach);
        }

        /// <summary>
        /// The reset key here: back on its wheels on the level it is on (the bed under the bridge, the bridge's deck, the
        /// field), not at the field's height, which under the bridge is inside the deck. Over a bank: above the bank's top.
        /// </summary>
        void KingDesertWadiRespawn(NetworkPlayer player)
        {
            Vector3 position = player.transform.position;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * 0.6f, Vector3.down, RoomHits, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = center.y + 0.8f;
            for (int i = 0; i < count; i++)
            {
                var hit = RoomHits[i];
                if (hit.rigidbody || hit.distance >= best) continue;
                best = hit.distance;
                y = hit.normal.y < 0.7f ? center.y + 0.8f : hit.point.y + 0.8f;
            }
            player.Teleport(new Vector3(position.x, y, position.z), ArenaKit.Flat(player.transform.forward));
        }
    }
}
