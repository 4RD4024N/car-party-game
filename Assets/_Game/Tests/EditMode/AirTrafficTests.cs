using CarParty.Fx;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The airport's aircraft and service vehicles go round without a jump.</summary>
    public class AirTrafficTests
    {
        [Test]
        public void Aircraft_NeverJumpWhileSeen()
        {
            var root = new GameObject("Traffic");
            var plane = new GameObject("Plane").transform;
            plane.SetParent(root.transform, false);
            var air = root.AddComponent<AirTraffic>();
            air.Configure(new[] { plane }, 430f, -320f, 47f);
            const float Step = 0.05f;
            Vector3? last = null;
            Quaternion turned = Quaternion.identity;
            bool flew = false, taxied = false;
            for (float t = 0f; t < air.Round * 2f; t += Step)
            {
                air.Show(plane, t);
                if (!plane.gameObject.activeSelf)
                {
                    last = null;
                    continue;
                }
                var at = plane.localPosition;
                Assert.GreaterOrEqual(at.y, -0.01f, $"under the runway at {t:0.0} s");
                // from out of sight straight to the next approach: one jump, with nobody to see it
                if (last is { } before && (at - before).magnitude < 400f)
                {
                    Assert.Less((at - before).magnitude, 85f * Step + 0.3f, $"a jump at {t:0.0} s");
                    Assert.Less(Quaternion.Angle(turned, plane.localRotation), 6f, $"a snap round at {t:0.0} s");
                }
                (last, turned) = (at, plane.localRotation);
                flew |= at.y > 40f;
                taxied |= at.z > 46f;
            }
            Assert.IsTrue(flew && taxied);
            Object.DestroyImmediate(root);
        }

        [Test]
        public void Vehicles_CutCornersButKeepGoing()
        {
            var go = new GameObject("Vehicle");
            var round = go.AddComponent<DriveRound>();
            round.Configure(new[] { new Vector3(0f, 0f, 0f), new Vector3(60f, 0f, 0f), new Vector3(60f, 0f, 14f), new Vector3(0f, 0f, 14f) }, 6f, 9f, 0f);
            round.Show(0f);
            var last = go.transform.localPosition;
            for (float t = 0.05f; t < 60f; t += 0.05f)
            {
                round.Show(t);
                float moved = (go.transform.localPosition - last).magnitude;
                Assert.Less(moved, 0.35f);
                Assert.Greater(moved, 0.05f, "it stands still");
                last = go.transform.localPosition;
            }
            Object.DestroyImmediate(go);
        }
    }
}
