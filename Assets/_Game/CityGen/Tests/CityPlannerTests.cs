using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace CarParty.Cities.Tests
{
    public class CityPlannerTests
    {
        const string Path = "Assets/_Game/CityGen/Cities/City_Kiyi.asset";

        static CityDefinition With(int seed)
        {
            var source = AssetDatabase.LoadAssetAtPath<CityDefinition>(Path);
            Assert.NotNull(source, Path);
            var city = UnityEngine.Object.Instantiate(source);
            city.seed = seed;
            return city;
        }

        [Test]
        public void EverySeedIsWholeAndHasNoProblems()
        {
            var bad = Enumerable.Range(1, 30).Select(seed => (seed, plan: CityPlanner.Plan(With(seed)))).Where(x => x.plan.problems.Count > 0)
                .Select(x => $"seed {x.seed}: {string.Join("; ", x.plan.problems.Take(4))}").ToList();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void SameSeedSameCity()
        {
            Assert.AreEqual(CityPlanner.Plan(With(5)).Hash(), CityPlanner.Plan(With(5)).Hash());
            Assert.AreNotEqual(CityPlanner.Plan(With(5)).Hash(), CityPlanner.Plan(With(6)).Hash());
        }

        [Test]
        public void HirsizPolisFindsItsPlacesOnEverySeed()
        {
            var bad = Enumerable.Range(1, 30).Select(seed => (seed, cops: new CityCopsPlan(CityPlanner.Plan(With(seed), false), seed))).Where(x => x.cops.problems.Count > 0)
                .Select(x => $"seed {x.seed}: {string.Join("; ", x.cops.problems.Take(4))}").ToList();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void KerbsKeepTheStreetsWidth()
        {
            foreach (int seed in new[] { 1, 7, 16 })
            {
                var plan = CityPlanner.Plan(With(seed));
                foreach (var block in plan.blocks.Where(b => !b.outside))
                    foreach (var p in block.kerb)
                        foreach (var road in plan.roads.Where(r => RoadSizes.Drivable(r.kind)))
                            Assert.Greater(CityGeometry.Distance(p, road.line), road.Half - 0.45f, $"seed {seed}: kerb at {p} on a {road.kind}");
            }
        }

        [Test]
        public void NoTreeStandsInTheRoad()
        {
            foreach (int seed in new[] { 4, 16, 23 })
            {
                var plan = CityPlanner.Plan(With(seed), false);
                foreach (var tree in plan.props.Where(p => p.kind is PropKind.Tree or PropKind.StreetTree))
                    Assert.IsTrue(plan.blocks.Any(b => b.kerb.Count > 2 && CityGeometry.Inside(b.kerb, tree.at)), $"seed {seed}: tree at {tree.at} is not on a block");
            }
        }

        [Test]
        public void GroundFacesUpAndCoversTheBlocks()
        {
            var plan = CityPlanner.Plan(With(16));
            foreach (var block in plan.blocks.Where(b => b.kerb.Count > 2))
            {
                var t = CityGeometry.Triangulate(block.kerb);
                float area = 0f;
                for (int i = 0; i < t.Count; i += 3)
                    area += CityGeometry.Cross(block.kerb[t[i + 1]] - block.kerb[t[i]], block.kerb[t[i + 2]] - block.kerb[t[i]]) * 0.5f;
                Assert.AreEqual(CityGeometry.Area(block.kerb), area, 0.5f);
            }
        }
    }
}
