using System;
using System.Reflection;
using CarParty.Surfaces;
using NUnit.Framework;

namespace CarParty.Tests
{
    /// <summary>The grounds every car asks for by name are there, and stay found after a recompile in the editor.</summary>
    public class DriveSurfaceRegistryTests
    {
        [Test]
        public void EveryGroundTheTracksNameIsFound()
        {
            foreach (var name in new[] { "Asphalt", "Kerb", "Grass", "Gravel", "Sand", "Dirt", "Concrete", "Chocolate", "Honey", "LakeIce" })
            {
                var found = DriveSurfaceRegistry.Instance.Find(name);
                Assert.IsNotNull(found, name);
                Assert.AreEqual(name, found.name);
            }
        }

        [Test]
        public void TheNameTablesCount_IsNotCarriedThroughARecompile()
        {
            // a kept count over a dictionary that is not kept finds nothing: asphalt drove as grass
            var count = typeof(DriveSurfaceRegistry).GetField("byNameCount", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(count);
            Assert.IsTrue(Attribute.IsDefined(count, typeof(NonSerializedAttribute)));
        }

        [Test]
        public void TheGolfCourse_HasBothItsTurfAndItsPaths()
        {
            // its material's name ("turf") once made the stone paths grass
            var grounds = MapGrounds.Instance;
            Assert.IsNotNull(grounds);
            var golf = grounds.entries.Find(e => e.mesh == "SOLID_CtfGolf_ground");
            Assert.IsNotNull(golf);
            Assert.AreEqual(golf.triangles, golf.perTriangle.Length);
            foreach (var name in new[] { "Grass", "Stone", "Sand" })
                Assert.IsTrue(Array.Exists(golf.perTriangle, t => t < golf.grounds.Length && golf.grounds[t].name == name), name);
        }

        [Test]
        public void EveryBakedGroundIsThere()
        {
            foreach (var entry in MapGrounds.Instance.entries)
            foreach (var ground in entry.grounds)
                Assert.IsTrue(ground, entry.mesh);
        }
    }
}
