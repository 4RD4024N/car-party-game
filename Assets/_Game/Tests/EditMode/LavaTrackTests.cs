using System.Collections.Generic;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The generated lava roads, over many rounds: whatever the dice say, the road keeps clear of itself and there is a way up it.</summary>
    public class LavaTrackTests
    {
        const int Rounds = 200;
        // a car's body and a hand either side
        const float CarNeeds = 2.8f;

        static IEnumerable<LavaTrack> Tracks(int count)
        {
            foreach (var recipe in LavaRecipe.All)
                for (int seed = 1; seed <= count; seed++) yield return new LavaTrack(recipe, seed * 7919);
        }

        // the road at s that can be driven on, as widths between holes and ridge
        static float Widest(LavaTrack track, float s, out float middle)
        {
            float w = track.HalfWidth(s), island = Mathf.Max(track.Island(s), Mathf.Max(track.Island(s - 3f), track.Island(s + 3f)));
            var shut = new List<(float a, float b)>();
            if (island > 0f) shut.Add((-island, island));
            foreach (var hole in track.holes)
                if (s >= hole.from && s <= hole.to) shut.Add((hole.a, hole.b));
            shut.Sort((p, q) => p.a.CompareTo(q.a));
            float at = -w, best = 0f;
            middle = 0f;
            shut.Add((w, w));
            foreach (var (a, b) in shut)
            {
                float free = Mathf.Min(a, w) - at;
                if (free > best)
                {
                    best = free;
                    middle = at + free * 0.5f;
                }
                at = Mathf.Max(at, b);
            }
            return best;
        }

        [Test]
        public void SameSeed_SameRoad_AndEveryRoundAnother()
        {
            var a = new LavaTrack(LavaRecipe.Canyon, 5);
            var b = new LavaTrack(LavaRecipe.Canyon, 5);
            var c = new LavaTrack(LavaRecipe.Canyon, 6);
            Assert.AreEqual(a.At(3000f).At(0f), b.At(3000f).At(0f));
            Assert.AreEqual(a.stretches.Count, b.stretches.Count);
            Assert.Greater((a.At(3000f).At(0f) - c.At(3000f).At(0f)).magnitude, 5f);
        }

        [Test]
        public void Road_NeverComesNearItself()
        {
            foreach (var track in Tracks(Rounds))
            {
                var at = new List<Vector2>();
                for (float s = -200f; s < 7000f; s += 10f)
                {
                    var p = track.At(s).At(0f);
                    at.Add(new Vector2(p.x, p.z));
                }
                for (int i = 0; i < at.Count; i++)
                    for (int j = i + 8; j < Mathf.Min(at.Count, i + 90); j++)
                        if ((at[i] - at[j]).sqrMagnitude < 34f * 34f) Assert.Fail($"{track.recipe.name} seed {track.seed}: {i * 10 - 200} m and {j * 10 - 200} m are {(at[i] - at[j]).magnitude:0} m apart");
            }
        }

        [Test]
        public void ThereIsAlwaysAWayThrough()
        {
            foreach (var track in Tracks(Rounds))
                for (float s = 0f; s < 7000f; s += 1f)
                    if (Widest(track, s, out _) is var free && free < CarNeeds) Assert.Fail($"{track.recipe.name} seed {track.seed}: {free:0.0} m at {s} m");
        }

        [Test]
        public void TheLane_KeepsOffHolesAndRidge()
        {
            foreach (var track in Tracks(40))
                for (float s = 0f; s < 6000f; s += 1f)
                {
                    float lane = track.Lane(s, 0f);
                    Assert.LessOrEqual(Mathf.Abs(lane), track.HalfWidth(s) - 0.8f, $"{track.recipe.name} seed {track.seed} at {s} m");
                    if (track.Island(s) > 0f) Assert.Greater(Mathf.Abs(lane), track.Island(s) + 0.9f, $"{track.recipe.name} seed {track.seed} at {s} m");
                    foreach (var hole in track.holes)
                        if (s >= hole.from && s <= hole.to) Assert.IsFalse(lane > hole.a - 0.9f && lane < hole.b + 0.9f, $"{track.recipe.name} seed {track.seed} at {s} m: {lane} in {hole.a}..{hole.b}");
                }
        }

        [Test]
        public void Along_FindsEveryPlaceAgain()
        {
            foreach (var track in Tracks(12))
                for (float s = -25f; s < 7000f; s += 6.3f)
                    foreach (float o in new[] { -5f, 0f, 5f })
                    {
                        float found = track.Along(track.At(s).At(o, 0.6f), out float outBy);
                        Assert.AreEqual(s, found, 0.6f, $"{track.recipe.name} seed {track.seed}, {o} m out");
                        Assert.AreEqual(o, outBy, 0.4f, $"{track.recipe.name} seed {track.seed} at {s} m");
                    }
        }

        [Test]
        public void Events_AllCome_NeverAtTheStart_NeverOverEachOther_MoreHigherUp()
        {
            var count = new int[5];
            int low = 0, high = 0;
            foreach (var track in Tracks(Rounds))
            {
                float end = 0f;
                foreach (var it in track.stretches)
                {
                    count[(int)it.kind]++;
                    Assert.GreaterOrEqual(it.from, end, $"{track.recipe.name} seed {track.seed}: {it.kind} at {it.from}");
                    Assert.Greater(it.from, track.recipe.firstEvent - 10f);
                    end = it.to;
                    if (it.from < 1500f) low++;
                    else if (it.from > 4000f && it.from < 5500f) high++;
                }
            }
            for (int k = 0; k < count.Length; k++) Assert.Greater(count[k], Rounds * 8, $"{(LavaEvent)k}");
            Assert.Greater(high, low * 1.15f);
        }

        [Test]
        public void Gaps_CanBeJumped()
        {
            // off the kicker at 16 m/s, falling to the other side
            const float speed = 16f;
            float t = LavaTrack.GapLong / speed, up = speed * LavaTrack.KickHigh / LavaTrack.KickLong;
            Assert.Greater(LavaTrack.KickHigh + up * t - 0.5f * 9.81f * t * t, 0.3f);
        }

        [Test]
        public void Road_IsThere_AndNothingStandsOnIt()
        {
            var none = new Dictionary<string, LavaTrackShape.Model>();
            foreach (var track in Tracks(5))
            {
                var made = new List<Object>();
                try
                {
                    // far off, away from anything the open scene has
                    var root = new Vector3(0f, 5000f, 0f);
                    for (int n = -1; n < 14; n++)
                    {
                        var shape = LavaTrackShape.Leg(track, n, none);
                        Mesh look = new(), solid = new();
                        made.Add(look);
                        made.Add(solid);
                        shape.Into(look, solid);
                        foreach (var v in look.vertices) Assert.IsFalse(float.IsNaN(v.x + v.y + v.z));
                        Assert.Less(shape.vertices.Count, 60000);
                        var go = new GameObject("Leg");
                        made.Add(go);
                        go.transform.position = root;
                        go.AddComponent<MeshCollider>().sharedMesh = solid;
                    }
                    Physics.SyncTransforms();
                    for (float s = 0f; s < 1600f; s += 0.9f)
                    {
                        Widest(track, s, out float way);
                        var it = track.On(s, LavaEvent.Bridge);
                        // the start of a kicker is road too, but higher
                        foreach (float o in it != null ? new[] { 0f } : new[] { way, way - 1f, way + 1f })
                        {
                            var place = track.At(s).At(o);
                            Assert.IsTrue(Physics.Raycast(root + place + Vector3.up * 4f, Vector3.down, out var hit, 8f), $"{track.recipe.name} seed {track.seed}: no road at {s:0.0} m, {o:0.0} out");
                            float over = hit.point.y - root.y - place.y;
                            Assert.That(over, Is.InRange(-0.25f, LavaTrack.KickHigh + 0.2f), $"{track.recipe.name} seed {track.seed} at {s:0.0} m, {o:0.0} out, half {track.HalfWidth(s):0.0}: " + string.Join("; ", track.stretches.FindAll(i => i.to > s - 40f && i.from < s + 40f).ConvertAll(i => $"{i.kind} {i.from:0}-{i.to:0} {i.side}")));
                        }
                    }
                }
                finally
                {
                    foreach (var thing in made) Object.DestroyImmediate(thing);
                }
            }
        }

        [Test]
        public void Lost_InAGap_NotOnTheRoad()
        {
            foreach (var track in Tracks(40))
            {
                for (float s = 0f; s < 5000f; s += 2f)
                {
                    Widest(track, s, out float way);
                    Assert.IsFalse(track.Lost(s, way, 0f));
                }
                foreach (var hole in track.holes)
                    if (!hole.planks) Assert.IsTrue(track.Lost((hole.from + hole.to) * 0.5f, Mathf.Clamp((hole.a + hole.b) * 0.5f, -6f, 6f), -1.8f));
            }
        }

        [Test]
        public void Bridge_LosesItsSidesToTheLava_AndHasThemAgainNextRound()
        {
            var parent = new GameObject("Track").transform;
            var road = new LavaTrackRoad(parent, new Vector3(0f, 4000f, 0f), LavaRecipe.Canyon);
            try
            {
                int seed = 1;
                LavaTrack.Stretch bridge = default;
                for (; bridge.to <= 0f || bridge.from > 1500f; seed++)
                    foreach (var it in LavaTrack.For(LavaRecipe.Canyon, seed + 1).stretches)
                        if (it.kind == LavaEvent.Bridge && bridge.to <= 0f) bridge = it;
                float high = (bridge.from + bridge.to) * 0.5f * LavaRoute.Grade;
                int Planks()
                {
                    int n = 0;
                    foreach (var box in parent.GetComponentsInChildren<BoxCollider>())
                        // not those of a bridge further up
                        if (box.name == "BridgePlank" && box.enabled && Mathf.Abs(box.transform.position.y - 4000f - high) < 4f) n++;
                    return n;
                }
                void Up(float lava)
                {
                    for (int i = 0; i < 150; i++)
                    {
                        road.Refresh(seed, lava, high, 9);
                        if (i % 10 == 0) System.Threading.Thread.Sleep(5);
                    }
                }
                Up(high - 40f);
                int whole = Planks();
                Assert.GreaterOrEqual(whole, 14);
                if (Time.deltaTime > 0f)
                {
                    Up(high - 6f);
                    Assert.AreEqual(0, Planks());
                }
                road.Refresh(seed + 1, LavaClimbPath.LavaStart, 0f, 9);
                Up(high - 40f);
                Assert.AreEqual(whole, Planks());
                Assert.Less(road.Made, 24);
            }
            finally
            {
                road.Clear();
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void Shapes_AreWorkedOutQuickly()
        {
            var none = new Dictionary<string, LavaTrackShape.Model>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var track = new LavaTrack(LavaRecipe.Canyon, 77);
            double road = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            for (int n = 0; n < 20; n++) LavaTrackShape.Leg(track, n, none);
            double leg = clock.Elapsed.TotalMilliseconds / 20;
            Debug.Log($"[Lava] road {road:0} ms, a leg {leg:0.0} ms");
            Assert.Less(leg, 60);
            Assert.Less(road, 1200);
        }
    }
}
