using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Players;
using UnityEngine;
using Layout = CarParty.Modes.DerbyFarmEightLayout;

namespace CarParty.Modes
{
    /// <summary>Çiftlik Çamuru: figure-8 mud track with a crossing in the middle (see <see cref="DerbyFarmEightLayout"/>).</summary>
    public partial class DerbyMode
    {
        static readonly Color FarmEightMud = new(0.4f, 0.33f, 0.24f);
        static readonly Color FarmEightFence = new(0.42f, 0.29f, 0.18f);
        static readonly Color FarmEightHay = new(0.86f, 0.72f, 0.36f);
        const float FarmEightWallHeight = 2.4f;
        const float FarmEightLand = -0.3f; // under the floor's sloping edge

        BotNavGraph farmEightNavigation;

        Vector3 FarmEightAt(Vector2 p, float y = 0f) => center + new Vector3(p.x, y, p.y);

        void BuildFarmEight()
        {
            farmEightNavigation = null;
            root = ArenaKit.Root("DerbyFarmEight");
            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(Layout.FloorX * 2f, 1f, Layout.FloorZ * 2f), FarmEightMud, art: "DerbyFarmEightFloor");
            FarmEightWalls();
            FarmEightRoadStuff();
            FarmEightIslands();
            FarmEightRound();
            Air(new Vector3(26f, -58f, 0f), new Color(1f, 0.79f, 0.55f), 1.5f, new Color(0.93f, 0.79f, 0.62f), 0.0021f,
                new Color(0.66f, 0.74f, 0.88f), new Color(0.62f, 0.68f, 0.86f), new Color(0.98f, 0.8f, 0.62f), new Color(0.42f, 0.36f, 0.24f), 1.05f);
        }

        // every piece has a cage above it (no car thrown over, none onto an island) under one lid
        void FarmEightWalls()
        {
            foreach (var run in Layout.OuterRuns()) FarmEightWallPiece(run);
            foreach (int sign in new[] { 1, -1 })
                foreach (var run in Layout.IslandRuns(sign)) FarmEightWallPiece(run);
            Invisible("DerbyLid", center + Vector3.up * (CageHeight + 1f), new Vector3(Layout.FloorX * 2f + 2f, 2f, Layout.FloorZ * 2f + 2f), Quaternion.identity);
        }

        void FarmEightWallPiece((Vector2 from, Vector2 to, bool straight) run)
        {
            Vector3 p0 = FarmEightAt(run.from), p1 = FarmEightAt(run.to);
            Vector3 mid = (p0 + p1) * 0.5f;
            // straight pieces stay exact (longer, their faces would share a plane); arc pieces run a bit long to close the outer corner
            float length = Vector3.Distance(p0, p1) + (run.straight ? 0f : 0.4f);
            var turn = Quaternion.LookRotation(p1 - p0);
            ArenaKit.Box(root, "DerbyWall", mid + Vector3.up * (FarmEightWallHeight * 0.5f - 0.01f), new Vector3(1.2f, FarmEightWallHeight, length), FarmEightFence, turn, art: "DerbyFarmFence");
            Invisible("DerbyWallAbove", mid + Vector3.up * (FarmEightWallHeight + (CageHeight - FarmEightWallHeight) * 0.5f), new Vector3(1.2f, CageHeight - FarmEightWallHeight, length), turn);
        }

        void FarmEightRoadStuff()
        {
            Prop("Crossing", center + Vector3.up * 0.03f, new Vector3(24.89f, 0.035f, 24.89f), FarmEightMud, 0f, "DerbyFarmEightCrossing");

            // soft bales so nothing noses into a fence's point
            foreach (var corner in new[] { new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) })
                FarmEightBale(corner * (Layout.Corner - 0.15f));
            foreach (var (sign, degrees, off) in Layout.Bales) FarmEightBale(Layout.OnLoop(sign, degrees, off));

            var library = Library;
            if (!library) return;
            var random = new System.Random(812);
            foreach (var (sign, degrees, off) in Layout.Wrecks)
            {
                var at = Layout.OnLoop(sign, degrees, off);
                var wreck = new GameObject("DerbyWreck").transform;
                wreck.SetParent(root, false);
                float a = degrees * Mathf.Deg2Rad;
                Vector3 along = new(-Mathf.Sin(a) * sign, 0f, Mathf.Cos(a));
                wreck.SetPositionAndRotation(FarmEightAt(at), Quaternion.LookRotation(along) * Quaternion.Euler(0f, 14f, 0f));
                var bounds = TrafficCar.Dress(wreck, library, library.Selectable(random.Next(library.Count)), new Color(0.3f, 0.2f, 0.15f), out _, out var material);
                if (material) paint.Add(material);
                var box = wreck.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
                if (!CarParty.Fx.FxEmitters.SmokeColumn(root, wreck.position + Vector3.up * 1.2f))
                {
                    var smoke = ArenaKit.Box(root, "WreckSmoke", wreck.position + Vector3.up * 3.5f, new Vector3(2f, 5f, 2f), Tyre, collider: false);
                    if (!ArenaKit.Dress(smoke, "DerbySmoke")) Destroy(smoke);
                }
            }
        }

        void FarmEightBale(Vector2 at) =>
            ArenaKit.Cylinder(root, "Bale", FarmEightAt(at, 0.89f), 2.4f, 1.8f, FarmEightHay, collider: true, art: "DerbyFarmBale");

        void FarmEightIslands()
        {
            Vector2 barnMiddle = new(-Layout.LobeX, 0f), siloMiddle = new(Layout.LobeX, 0f);
            Prop("Infield", FarmEightAt(barnMiddle + new Vector2(3.577f, 0f), 0.02f), new Vector3(41.694f, 2.55f, 34.486f), new Color(0.25f, 0.48f, 0.23f), 0f, "DerbyFarmEightInfieldBarn");
            Prop("Barn", FarmEightAt(barnMiddle + new Vector2(-3f, 0f)), new Vector3(20f, 12f, 14f), new Color(0.56f, 0.26f, 0.19f), 90f, "DerbyFarmBarn");
            foreach (var (x, z, yaw) in new[] { (8.3f, 7.6f, 30f), (7.5f, -7.5f, 200f), (9.7f, -5.6f, 120f) })
                Prop("Cow", FarmEightAt(barnMiddle + new Vector2(x, z), 0.01f), new Vector3(0.686f, 1.55f, 2.525f), new Color(0.9f, 0.9f, 0.88f), yaw, "DerbyFarmEightCow");

            Prop("Infield", FarmEightAt(siloMiddle + new Vector2(-3.577f, 0f), 0.02f), new Vector3(41.694f, 3.4f, 34.486f), new Color(0.43f, 0.66f, 0.29f), 0f, "DerbyFarmEightInfieldSilo");
            Prop("Silo", FarmEightAt(siloMiddle + new Vector2(3f, 5f)), new Vector3(6f, 16f, 6f), new Color(0.55f, 0.55f, 0.57f), 0f, "DerbyFarmSilo");
            Prop("Silo", FarmEightAt(siloMiddle + new Vector2(5.5f, -3f)), new Vector3(6f, 16f, 6f) * 0.85f, new Color(0.55f, 0.55f, 0.57f), 40f, "DerbyFarmSilo");
            Prop("Tractor", FarmEightAt(siloMiddle + new Vector2(-7.5f, 8f)), new Vector3(3f, 3f, 5f), new Color(0.2f, 0.45f, 0.26f), 30f, "DerbyFarmTractor");

            const float pumpYaw = -90f;
            Vector2 pump = siloMiddle + new Vector2(-5.8f, -9f);
            Prop("WindPump", FarmEightAt(pump), new Vector3(4f, 13.42f, 4f), new Color(0.42f, 0.33f, 0.24f), pumpYaw, "DerbyFarmEightMill");
            var motion = new GameObject("FarmLife").AddComponent<DerbyFarmEightMotion>();
            motion.transform.SetParent(root, false);
            var look = Quaternion.Euler(0f, pumpYaw, 0f);
            var wheel = Prop("WindPumpWheel", FarmEightAt(pump) + Vector3.up * (13.06f - 3f) + look * Vector3.forward * 0.85f, new Vector3(6f, 6f, 0.42f), new Color(0.7f, 0.72f, 0.75f), pumpYaw, "DerbyFarmEightMillRotor");
            motion.SetWheel(wheel.transform);

            for (int i = 0; i < 6; i++)
            {
                var crow = Prop("Crow", center, new Vector3(1.4f, 0.22f, 0.6f), new Color(0.07f, 0.07f, 0.08f), 0f, "DerbyFarmEightCrow");
                motion.AddCrow(crow.transform, FarmEightAt(siloMiddle + new Vector2(2f, 1f), 19f + i * 1.3f), 9f + i * 2.6f, (i % 2 == 0 ? 1f : -1f) * (0.42f - i * 0.03f), i * 1.1f);
            }

            foreach (var (x, z, yaw) in new[] { (16.4f, 0f, 90f), (-16.4f, 0f, 90f), (0f, 16.4f, 0f), (0f, -16.4f, 0f) })
                Prop("Sign", FarmEightAt(new Vector2(x, z), -0.01f), new Vector3(2.249f, 3.7f, 0.34f), new Color(0.95f, 0.8f, 0.2f), yaw, "DerbyFarmEightSign");
        }

        void FarmEightRound()
        {
            Prop("Land", center + Vector3.up * FarmEightLand, new Vector3(900f, 45.75f, 900f), new Color(0.38f, 0.56f, 0.26f), 0f, "DerbyFarmEightLand");
            // stand front is Blender -Y, the box's -Z
            Prop("Stand", center + new Vector3(0f, -0.01f, 34f), new Vector3(28f, 8f, 10f), new Color(0.42f, 0.29f, 0.18f), 0f, "DerbyFarmStand");
            Prop("Stand", center + new Vector3(0f, -0.01f, -34f), new Vector3(28f, 8f, 10f), new Color(0.42f, 0.29f, 0.18f), 180f, "DerbyFarmStand");
            Prop("Stand", center + new Vector3(86f, FarmEightLand - 0.01f, 0f), new Vector3(28f, 8f, 10f), new Color(0.42f, 0.29f, 0.18f), 90f, "DerbyFarmStand");
            Prop("Stand", center + new Vector3(-86f, FarmEightLand - 0.01f, 0f), new Vector3(28f, 8f, 10f), new Color(0.42f, 0.29f, 0.18f), -90f, "DerbyFarmStand");
            // mast heads face Blender -Y
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 at = center + new Vector3(sx * 40f, -0.01f, sz * 41f);
                    Vector3 away = at - (center + new Vector3(sx * Layout.LobeX, 0f, 0f));
                    float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                    Prop("Floodlight", at, new Vector3(3f, 18f, 3f), new Color(0.42f, 0.29f, 0.18f), yaw, "DerbyFarmLight");
                }
            foreach (int sign in new[] { 1, -1 })
                foreach (float degrees in new[] { -90f, -30f, 30f, 90f })
                    Prop("Flag", FarmEightAt(Layout.OnLoop(sign, degrees, Layout.HalfRoad + 2.9f), -0.01f), new Vector3(0.8f, 5f, 0.2f), new Color(0.9f, 0.2f, 0.15f), degrees, "DerbyFarmFlag");

            Prop("Tractor", center + new Vector3(-98f, FarmEightLand - 0.01f, -36f), new Vector3(3f, 3f, 5f), new Color(0.2f, 0.45f, 0.26f), 70f, "DerbyFarmTractor");
            foreach (var (x, z) in new[] { (98f, 34f), (101f, 37f), (96f, 38.5f), (-101f, 30f), (-104f, 33f) })
                Prop("Bale", center + new Vector3(x, FarmEightLand - 0.01f, z), new Vector3(2.4f, 1.8f, 2.4f), FarmEightHay, 0f, "DerbyFarmBale");
            var random = new System.Random(813);
            for (int i = 0; i < 44; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float r = 100f + (float)random.NextDouble() * 120f;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r * 0.8f;
                float k = 0.8f + (float)random.NextDouble() * 0.5f;
                if (Mathf.Abs(x) < 112f && Mathf.Abs(z) < 58f) continue;
                Prop("Tree", center + new Vector3(x, FarmEightLand - 0.01f, z), new Vector3(6f, 11f, 6f) * k, new Color(0.25f, 0.42f, 0.2f), a * 50f, "CtfForestTree");
            }
        }

        Pose FarmEightSpawn(int slot)
        {
            var (at, heading) = Layout.Start(slot);
            return new Pose(FarmEightAt(at, 0.6f), ArenaKit.Flat(new Vector3(heading.x, 0f, heading.y)));
        }

        BotNavGraph FarmEightNavigation
        {
            get
            {
                if (farmEightNavigation != null || !root) return farmEightNavigation;
                Physics.SyncTransforms();
                var points = new List<Vector3>();
                foreach (var p in Layout.RoadPoints()) points.Add(FarmEightAt(p, 0.5f));
                return farmEightNavigation = new BotNavGraph(points);
            }
        }

        // bowl goals can lie on an island; keep them on the road so bots don't drive into a fence
        BotGoal FarmEightGoal(BotGoal goal)
        {
            if (!goal.Active) return goal;
            Vector3 local = goal.Target - center;
            Vector2 on = Layout.OnRoad(new Vector2(local.x, local.z));
            goal.Target = center + new Vector3(on.x, local.y, on.y);
            return goal;
        }

        Vector3 FarmEightUnstuck(Vector3 position)
        {
            Vector3 local = position - center;
            Vector2 here = new(local.x, local.z);
            Vector2 middle = Layout.NearestCentre(here);
            Vector2 to = Vector2.MoveTowards(Layout.OnRoad(here), middle, 3f);
            foreach (var (sign, degrees, off) in Layout.Bales)
                if ((Layout.OnLoop(sign, degrees, off) - to).sqrMagnitude < 16f) to = middle;
            foreach (var (sign, degrees, off) in Layout.Wrecks)
                if ((Layout.OnLoop(sign, degrees, off) - to).sqrMagnitude < 25f) to = middle;
            return FarmEightAt(to, 0.8f);
        }
    }
}
