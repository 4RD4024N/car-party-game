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
        BotNavGraph farmEightNavigation;

        Vector3 FarmEightAt(Vector2 p, float y = 0f) => center + new Vector3(p.x, y, p.y);

        void BuildFarmEight()
        {
            farmEightNavigation = null;
            LoadMap("derby_farm", "DerbyFarmEight");
            if (!map) return;
            var random = new System.Random(812);
            foreach (var (sign, degrees, off) in Layout.Wrecks)
            {
                var at = Layout.OnLoop(sign, degrees, off);
                float a = degrees * Mathf.Deg2Rad;
                Hulk(new Vector3(at.x, 0f, at.y), Quaternion.LookRotation(new Vector3(-Mathf.Sin(a) * sign, 0f, Mathf.Cos(a))) * Quaternion.Euler(0f, 14f, 0f), random);
            }
            var motion = new GameObject("FarmLife").AddComponent<DerbyFarmEightMotion>();
            motion.transform.SetParent(root, false);
            motion.SetWheel(map.Moving("pump"));
            if (!ArenaKit.HasModel("DerbyFarmEightCrow")) return;
            for (int i = 0; i < 6; i++)
            {
                var crow = ArenaKit.Box(root, "Crow", center, new Vector3(1.4f, 0.22f, 0.6f), new Color(0.07f, 0.07f, 0.08f), collider: false, art: "DerbyFarmEightCrow");
                motion.AddCrow(crow.transform, FarmEightAt(new Vector2(Layout.LobeX + 2f, 1f), 19f + i * 1.3f), 9f + i * 2.6f, (i % 2 == 0 ? 1f : -1f) * (0.42f - i * 0.03f), i * 1.1f);
            }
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
