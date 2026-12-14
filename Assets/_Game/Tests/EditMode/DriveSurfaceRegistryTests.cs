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
            foreach (var name in new[] { "Asphalt", "Kerb", "Grass", "Gravel", "Sand", "Dirt", "Concrete" })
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
    }
}
