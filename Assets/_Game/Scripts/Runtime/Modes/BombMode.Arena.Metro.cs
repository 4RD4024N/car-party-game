using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The bomb's fourth arena: Metro Istasyonu, a long vaulted station hall by day round <see cref="MetroCenter"/>. Three platforms with two
    /// tracks between, at each end a round concourse 4 m up over the tracks, reached by broad stairs. The land is BombLand_Metro
    /// (ArtSource/Maps/_build/BombLands.py); the twist is the trains (<see cref="BombMetroRig"/>).
    /// </summary>
    public partial class BombMode
    {
        public static readonly Vector3 MetroCenter = new(3000f, 300f, 2400f);

        // local metres from the middle, platforms at 0: island z -14..14, trenches to 24 (car lane to 19 at -2.5, then the rails), side platforms
        // to 38; the hall is 116 m long, the concourses half-round beyond it
        const float MetroHall = 58f, MetroEnd = 46f, MetroSide = 38f, MetroUp = 4f;
        const float MetroTrenchIn = 14f, MetroTrenchOut = 24f, MetroDepth = 2.5f;
        static readonly float[] MetroCrossingX = { -26f, 0f, 26f };

        static readonly Color MetroDark = new(0.086f, 0.118f, 0.18f);
        static readonly Color MetroSteel = new(0.19f, 0.28f, 0.36f);
        static readonly Color MetroRed = new(0.78f, 0.25f, 0.23f);

        readonly HazardClock metroTrains = new(new Vector2(2.5f, 7f));
        bool metroClockSet;
        int metroLastTrench = -1;
        BombMetroRig metroRig;

        Vector3 MAt(float x, float z, float y = 0f) => MetroCenter + new Vector3(x, y, z);

        static Quaternion MetroFacing(Vector3 right) => Quaternion.LookRotation(Vector3.Cross(right.normalized, Vector3.up), Vector3.up);

        GameObject MBox(string name, float x, float z, float y, Vector3 size, Color color, Quaternion? turn = null, bool collider = true, string art = null) =>
            ArenaKit.Box(arenaRoot, name, MAt(x, z, y), size, color, turn, collider, art);

        GameObject MetroSolid(string name, Vector3 world, Vector3 size, Quaternion? turn = null)
        {
            var go = ArenaKit.Box(arenaRoot, name, world, size, MetroDark, turn);
            go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        Transform MetroPlace(string key, Vector3 world, Quaternion turn, Vector3 middle, bool mirrorZ = false, Transform parent = null)
        {
            var holder = new GameObject(key).transform;
            holder.SetParent(parent ? parent : arenaRoot, false);
            holder.SetPositionAndRotation(world, turn);
            if (mirrorZ) holder.localScale = new Vector3(1f, 1f, -1f);
            var model = ArenaKit.Model(holder, key);
            if (model) model.transform.localPosition = middle;
            return model ? holder : null;
        }

        void BuildMetro()
        {
            arenaRoot = ArenaKit.Root("BombMetro");
            metroClockSet = false;
            metroLastTrench = -1;
            metroRig = arenaRoot.gameObject.AddComponent<BombMetroRig>();
            metroRig.Begin(MetroCenter);

            Land("Metro", new Color(0.8f, 0.92f, 1f), 1.25f);
            foreach (int t in new[] { -1, 1 }) MetroTrench(t);
            MetroThings();
            MetroLights();
            FlatThingsThrowNoShade();
            // morning sun down the skylight, along the island
            Air(new Vector3(58f, 78f, 0f), new Color(1f, 0.9f, 0.74f), 1.15f, new Color(0.88f, 0.84f, 0.76f), 0.0022f, new Color(0.5f, 0.72f, 0.95f),
                new Color(0.66f, 0.66f, 0.64f), new Color(0.72f, 0.66f, 0.58f), new Color(0.5f, 0.45f, 0.4f), SkyStyle.Day);
        }

        void MetroTrench(int t)
        {
            float trainMid = t * BombMetroRig.LaneMid;
            foreach (float s in new[] { -1f, 1f })
                metroRig.AddPortal(t, MAt(s * (MetroHall - 0.5f), trainMid - 0.75f, 3.25f), MAt(s * (MetroHall - 0.5f), trainMid + 0.75f, 3.25f));

            foreach (float cx in MetroCrossingX)
            {
                var pivot = new GameObject("CrossingHinge").transform;
                pivot.SetParent(arenaRoot, false);
                pivot.SetPositionAndRotation(MAt(cx, t * MetroTrenchIn, 0f), Quaternion.Euler(0f, t > 0 ? 0f : 180f, 0f));
                var deck = ArenaKit.Box(pivot, "CrossingDeck", pivot.TransformPoint(new Vector3(0f, -0.225f, 5f)), new Vector3(8f, 0.45f, 9.98f),
                    new Color(0.25f, 0.25f, 0.27f), pivot.rotation, art: "BombMetroCrossing");
                metroRig.AddDeck(t, pivot, deck);

                foreach (var (sx, sz, along) in new[] { (cx + 4.8f, t * 12.4f, -1f), (cx - 4.8f, t * 25.6f, 1f) })
                {
                    MetroPlace("BombMetroSignal", MAt(sx, sz), Quaternion.identity, new Vector3(0f, 1.8f, 0f));
                    MetroSolid("SignalPost", MAt(sx, sz, 1.6f), new Vector3(0.3f, 3.2f, 0.3f));
                    var lampPositions = new List<Vector3>();
                    foreach (float lx in new[] { -0.45f, 0.45f })
                        foreach (float lz in new[] { -0.17f, 0.17f })
                            lampPositions.Add(MAt(sx + lx, sz + lz, 2.23f));
                    var arm = new GameObject("GateArm").transform;
                    arm.SetParent(arenaRoot, false);
                    arm.SetPositionAndRotation(MAt(sx, sz + (Mathf.Abs(sz) < 19f ? -t : t) * 0.45f, 1.05f), Quaternion.LookRotation(new Vector3(along, 0f, 0f)));
                    MetroPlace("BombMetroGateArm", arm.position, arm.rotation, new Vector3(0f, 0f, 3.0f), parent: arm);
                    metroRig.AddCrossingSignal(t, MAt(sx, sz, 2.2f), lampPositions, arm);
                }
            }

            var train = new GameObject(t > 0 ? "TrainNorth" : "TrainSouth");
            train.transform.SetParent(arenaRoot, false);
            train.transform.SetPositionAndRotation(MAt(BombMetroRig.ParkX, trainMid, -MetroDepth + 2f), Quaternion.Euler(0f, 90f, 0f));
            ArenaKit.Box(train.transform, "TrainBody", train.transform.position, new Vector3(3f, 4f, 40f), new Color(0.78f, 0.8f, 0.82f), train.transform.rotation,
                art: t > 0 ? "BombMetroTrain" : "BombMetroTrainRed");
            var body = train.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            metroRig.AddTrain(t, body, MetroCenter.z + trainMid, MetroCenter.y - MetroDepth + 2f);
        }

        void MetroThings()
        {
            void Kiosk(float x, float z, float y, float yaw) =>
                MBox("Kiosk", x, z, y + 1.5f, new Vector3(3f, 3f, 3f), MetroRed, Quaternion.Euler(0f, yaw, 0f), art: "BombMetroKiosk");
            foreach (float t in new[] { -1f, 1f })
            {
                float inward = t > 0f ? 180f : 0f;
                Kiosk(t * 20f, t * 35.6f, 0f, inward);
                Kiosk(-t * 66f, t * 20f, MetroUp, inward);
                Kiosk(t * 90f, t * 17f, MetroUp, inward + 40f);
                foreach (float x in new[] { -25f, -4f, 8f })
                    MBox("Bench", x, t * 36.4f, 0.45f, new Vector3(0.67f, 0.9f, 3f), MetroSteel, Quaternion.Euler(0f, t > 0f ? -90f : 90f, 0f), art: "BombMetroBench");

                // over the foot of the island's stairs, hung from the vault
                MetroBoard(MAt(t * 57f, 0f, 8.6f), 90f, true);
                foreach (float z in new[] { -2.4f, 2.4f })
                    PartyProps.Fill(MBox("BoardRod", t * 57f, z, 14.4f, new Vector3(0.16f, 10.2f, 0.16f), MetroSteel, collider: false), "Strut");
                MetroBoard(MAt(t * 21f, 0f, 4.3f), 90f, true);
                foreach (float z in new[] { -2.6f, 2.6f })
                    PartyProps.Wear(MBox("BoardPost", t * 21f, z, 2f, new Vector3(0.24f, 4f, 0.24f), MetroSteel), "BoardPost");

                metroRig.AddPigeons(MAt(t * 30f, -t * 6f), 5, arenaRoot);
                metroRig.AddPigeons(MAt(t * 72f, t * 11f, MetroUp), 5, arenaRoot);
                metroRig.AddPerch(MAt(t * 21f, 0f, 5.06f));
                metroRig.AddPerch(MAt(t * 57f, 0f, 9.36f));
                foreach (float z in new[] { -16f, 16f }) metroRig.AddPerch(MAt(t * 58.3f, z, MetroUp + 1.15f));
                metroRig.AddPerch(MAt(t * 20f, t * 35.6f, 3.02f));
            }
        }

        void MetroBoard(Vector3 middle, float yaw, bool twoFaced)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            ArenaKit.Box(arenaRoot, "Board", middle, new Vector3(6f, 1.5f, 0.412f), MetroDark, turn, collider: false, art: "BombMetroBoard");
            metroRig.AddBoard(middle, turn, twoFaced, arenaRoot);
        }

        void MetroLights()
        {
            foreach (float x in new[] { -80f, -30f, 30f, 80f })
                foreach (float z in Mathf.Abs(x) > MetroHall ? new[] { 0f } : new[] { -26f, 26f })
                {
                    var spot = new GameObject("HallLight").AddComponent<Light>();
                    spot.transform.SetParent(arenaRoot, false);
                    spot.transform.SetPositionAndRotation(MAt(x, z, 14.5f), Quaternion.LookRotation(Vector3.down + new Vector3(0f, 0f, 0.01f)));
                    spot.type = LightType.Spot;
                    spot.spotAngle = 130f;
                    spot.innerSpotAngle = 60f;
                    spot.range = 45f;
                    spot.intensity = 200f;
                    spot.color = new Color(1f, 0.86f, 0.66f);
                    spot.shadows = LightShadows.None;
                }
        }

        public Pose MetroSpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            if (i % 24 >= 12)
            {
                // the side platforms
                int k = i % 24 - 12;
                float t = k % 2 == 0 ? 1f : -1f;
                return new Pose(MetroCenter + new Vector3(-30f + (k / 2) * 12f, 0.6f, t * 30f), Quaternion.Euler(0f, t * 90f, 0f));
            }
            float a = (i * 30f + 15f) * Mathf.Deg2Rad;
            const float rx = 27f, rz = 8.6f;
            Vector3 p = new(Mathf.Sin(a) * rx, 0f, Mathf.Cos(a) * rz);
            Vector3 tangent = new(Mathf.Cos(a) * rx, 0f, -Mathf.Sin(a) * rz);
            return new Pose(MetroCenter + p + Vector3.up * 0.6f, Quaternion.LookRotation(tangent.normalized));
        }

        static ScreenGrade MetroGrade => new()
        {
            Temperature = 8f, Tint = 0f, Saturation = 10f, Contrast = 12f, Exposure = 0.05f, Vignette = 0.08f, Filter = new Color(1.03f, 0.99f, 0.95f),
        };

        void StartMetroHazards()
        {
            metroClockSet = false;
            metroLastTrench = -1;
        }

        /// <summary>Host, every Tick on the metro: a train through one trench, then the other.</summary>
        void TickMetroHazards()
        {
            var net = PartyModeNet.Instance;
            if (!net || !MapShown) return;
            if (!metroClockSet)
            {
                metroTrains.Reset(first: 9f);
                metroClockSet = true;
            }
            if (!metroTrains.Due) return;
            int trench = metroLastTrench > 0 ? -1 : 1;
            metroLastTrench = trench;
            float speed = Random.Range(22f, 27f);
            metroTrains.Start(new ArenaHazard
            {
                Kind = BombMetroRig.TrainKind, Warn = BombMetroRig.WarnSeconds, Duration = BombMetroRig.PassSeconds(speed),
                A = new Vector3(trench, Random.value < 0.5f ? 1f : -1f, speed), B = MetroCenter,
            });
        }

        BotNavGraph MetroNavigation()
        {
            Physics.SyncTransforms();
            var points = new List<Vector3>();
            void P(float x, float z, float y = 0f) => points.Add(MAt(x, z, y + 0.5f));
            for (int k = 0; k < 8; k++)
            {
                float a = (k * 45f + 22.5f) * Mathf.Deg2Rad;
                P(Mathf.Sin(a) * 8f, Mathf.Cos(a) * 7f);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { 17f, 27f, 36f })
                    foreach (float z in new[] { -8f, 0f, 8f }) P(s * x, z);
                foreach (float z in new[] { -10.5f, 10.5f }) P(s * 48f, z);
                foreach (float z in new[] { -31f, 0f, 31f })
                {
                    P(s * 38.5f, z);
                    P(s * 48.5f, z, MetroUp * 0.5f);
                    P(s * 60f, z, MetroUp);
                }
                foreach (float b in new[] { -80f, -50f, -20f, 20f, 50f, 80f })
                {
                    float a = b * Mathf.Deg2Rad;
                    P(s * (MetroHall + Mathf.Cos(a) * MetroEnd * 0.82f), Mathf.Sin(a) * MetroSide * 0.82f, MetroUp);
                    P(s * (MetroHall + 4f + Mathf.Cos(a) * MetroEnd * 0.4f), Mathf.Sin(a) * MetroSide * 0.45f, MetroUp);
                }
            }
            foreach (float t in new[] { -1f, 1f })
            {
                foreach (float cx in MetroCrossingX) P(cx, t * 19f);
                foreach (float x in new[] { -34f, -18f, 0f, 18f, 34f })
                {
                    P(x, t * 16.5f, -MetroDepth);
                    P(x, t * BombMetroRig.LaneMid, -MetroDepth);
                }
                foreach (float x in new[] { -34f, -20f, -8f, 0f, 8f, 20f, 34f })
                {
                    P(x, t * 28f);
                    if (Mathf.Abs(x) != 20f) P(x, t * 32.5f);
                }
                foreach (float s in new[] { -1f, 1f })
                {
                    P(s * 42f, t * 16.5f, -MetroDepth * 0.5f);
                    P(s * 52f, t * 16f);
                }
            }
            // short links only: a long one would run straight over a trench
            return new BotNavGraph(points, 20f);
        }
    }
}
