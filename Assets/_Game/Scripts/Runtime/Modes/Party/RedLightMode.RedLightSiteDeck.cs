using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The red light's map "Şantiye": a zigzag up onto a scaffold deck and down again, with tower cranes swinging their
    /// loads across the road on green and hanging still on red. See <see cref="RedLightSiteDeckRoute"/>,
    /// <see cref="RedLightSiteDeckArena"/> and <see cref="RedLightSiteDeckRig"/>; this is only the mode's side of them:
    /// the light and the watcher where the road ends, and progress along the polyline instead of the strip's z.
    /// </summary>
    public partial class RedLightMode
    {
        RedLightSiteDeckRig siteDeckRig;

        bool SiteDeckOn => Arena == SiteArena;

        // Dusty late afternoon: warm, a little washed out, hard shadows.
        static ScreenGrade SiteDeckGrade => new() { Temperature = 16f, Saturation = -6f, Contrast = 8f, Filter = new Color(1f, 0.97f, 0.9f) };

        /// <summary>Every machine: the site instead of the strip.</summary>
        void BuildSiteDeck()
        {
            root = ArenaKit.Root("RedLightSiteDeck");
            railMaterial = ArenaKit.Fade(GreenLamp);
            siteDeckRig = RedLightSiteDeckArena.Build(root, center, railMaterial);
            SiteDeckLightAndWatcher();
            // A hazy late afternoon of dust, the low sun off to the left of the road.
            Air(new Vector3(24f, -115f, 0f), new Color(1f, 0.8f, 0.56f), 1.45f, new Color(0.82f, 0.68f, 0.5f), 0.0034f,
                new Color(0.66f, 0.68f, 0.72f), new Color(0.62f, 0.62f, 0.72f), new Color(0.95f, 0.76f, 0.56f), new Color(0.46f, 0.36f, 0.26f), 1.02f);
        }

        // The finish's gantry and lamps and the watcher beyond it: the strip's, set on the last leg, which runs along +z as
        // the strip does, so the mode's Update turns the head and lights the lamps the same.
        void SiteDeckLightAndWatcher()
        {
            Vector3 finish = center + new Vector3(RedLightSiteDeckRoute.FinishX, 0f, RedLightSiteDeckRoute.FinishZ);
            float half = RedLightSiteDeckRoute.HalfRoad;
            Vector3 gantry = finish + Vector3.forward * 2f;
            foreach (float s in new[] { -1f, 1f })
                ArenaKit.Box(root, "GantryPost", gantry + new Vector3(s * (half + 1.5f), 6f, 0f), new Vector3(1.2f, 12f, 1.2f), Housing, art: "RedLightGantryPost");
            ArenaKit.LongBox(root, "Gantry", gantry + Vector3.up * 12.5f, new Vector3(half * 2f + 5f, 1.2f, 1.2f), Housing, "RedLightGantry");
            ArenaKit.Box(root, "LightHousing", gantry + Vector3.up * 19f, new Vector3(5f, 13f, 2f), Housing, Quaternion.Euler(0f, 180f, 0f), collider: false, art: "RedLightHousing");
            lamps = new Material[3];
            Color[] off = { RedLamp, AmberLamp, GreenLamp };
            for (int k = 0; k < 3; k++)
            {
                lamps[k] = ArenaKit.Fade(off[k]);
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = "Lamp";
                lamp.transform.SetParent(root, false);
                lamp.transform.position = gantry + new Vector3(0f, 23f - k * 4f, -1.1f);
                lamp.transform.localScale = new Vector3(3.2f, 3.2f, 1.2f);
                var renderer = lamp.GetComponent<Renderer>();
                renderer.sharedMaterial = lamps[k];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Vector3 foot = finish + Vector3.forward * 70f;
            ArenaKit.Box(root, "WatcherStand", foot + Vector3.up * 1f, new Vector3(16f, 2f, 16f), Housing, art: "RedLightStand");
            var body = ArenaKit.Cylinder(root, "WatcherBody", foot + Vector3.up * 10f, 7f, 16f, new Color(0.95f, 0.55f, 0.15f), art: "RedLightWatcherBody");
            body.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            if (!ArenaKit.HasModel("RedLightWatcherBody"))
                ArenaKit.Cylinder(root, "WatcherCollar", foot + Vector3.up * 17.6f, 8f, 1f, new Color(0.98f, 0.85f, 0.25f));
            head = new GameObject("WatcherHead").transform;
            head.SetParent(root, false);
            head.position = foot + Vector3.up * 22f;
            var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(skull.GetComponent<Collider>());
            skull.transform.SetParent(head, false);
            skull.transform.localScale = Vector3.one * 8f;
            skull.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(new Color(0.98f, 0.86f, 0.74f));
            bool headModelled = ArenaKit.Dress(skull, "RedLightWatcherHead");
            var hair = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(hair.GetComponent<Collider>());
            hair.transform.SetParent(head, false);
            hair.transform.localPosition = new Vector3(0f, 1.4f, 0.9f);
            hair.transform.localScale = new Vector3(8.4f, 6.4f, 7.6f);
            hair.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(new Color(0.1f, 0.08f, 0.07f));
            hair.GetComponent<Renderer>().enabled = !headModelled;
            eyeMaterial = ArenaKit.Fade(RedLamp);
            foreach (float s in new[] { -1f, 1f })
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(eye.GetComponent<Collider>());
                eye.transform.SetParent(head, false);
                eye.transform.localPosition = new Vector3(s * 1.6f, 0.3f, -3.7f);
                eye.transform.localScale = new Vector3(1.4f, 1.6f, 0.6f);
                eye.GetComponent<Renderer>().sharedMaterial = eyeMaterial;
            }
            headYaw = 180f;
            head.rotation = Quaternion.Euler(0f, headYaw, 0f);
        }

        /// <summary>A place on the start's row, down the first leg.</summary>
        Pose SiteDeckSpawn(int slot)
        {
            int i = Mathf.Abs(slot);
            float s = -6f - (i / 8) * 7f;
            Vector3 at = RedLightSiteDeckRoute.Point(s, RedLightSiteDeckRoute.RowLateral(i));
            return new Pose(center + at + Vector3.up * 0.6f, Quaternion.Euler(0f, RedLightSiteDeckRoute.Yaw(s), 0f));
        }

        /// <summary>Metres along the road from the start line: below 0 in the pen, past the mode's length over the finish.</summary>
        float SiteDeckAlong(Vector3 position) => RedLightSiteDeckRoute.Project(position - center, out _, out _);

        /// <summary>Past the walls, or under the deck: nowhere a car can be by driving.</summary>
        bool SiteDeckOffRoute(Vector3 position)
        {
            Vector3 local = position - center;
            float s = RedLightSiteDeckRoute.Project(local, out _, out float distance);
            return distance > RedLightSiteDeckRoute.OffRouteDistance || local.y < RedLightSiteDeckRoute.Height(s) - 1.5f;
        }

        /// <summary>Just before a checkpoint's line, across the road and facing on (on the deck at the deck's height).</summary>
        Pose SiteDeckCheckpoint(int quarter, int slot)
        {
            float s = quarter * RedLightSiteDeckRoute.Length / 4f - 2f;
            Vector3 at = RedLightSiteDeckRoute.Point(s, RedLightSiteDeckRoute.RowLateral(slot));
            return new Pose(center + at + Vector3.up * 0.6f, Quaternion.Euler(0f, RedLightSiteDeckRoute.Yaw(s), 0f));
        }

        /// <summary>
        /// Host: on green, on along the road at this speed: keeping its side of the road, round what stands ahead and away
        /// from a load's path, and slowing for the bends.
        /// </summary>
        BotGoal SiteDeckBotGoal(NetworkPlayer bot, float speed, bool boost)
        {
            Vector3 local = bot.transform.position - center;
            float s = RedLightSiteDeckRoute.Project(local, out float lateral, out _);
            float carSpeed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            float look = Mathf.Clamp(carSpeed * 0.9f + 8f, 10f, 26f);
            float want = Mathf.Clamp(lateral, -9f, 9f);

            foreach (var (obstacleS, obstacleLateral, piece, _) in RedLightSiteDeckRoute.Obstacles)
                if (obstacleS > s && obstacleS < s + look + 8f)
                    want = StepAside(want, obstacleLateral, RedLightSiteDeckRoute.HalfWidthOf(piece) + 1.4f);

            bool loadClose = false;
            if (siteDeckRig)
                for (int i = 0; i < siteDeckRig.LoadCount; i++)
                {
                    float loadS = RedLightSiteDeckRoute.Project(siteDeckRig.LoadPosition(i) - center, out float loadLateral, out _);
                    if (loadS < s - 3f || loadS > s + look + 12f) continue;
                    want = StepAside(want, loadLateral, 4f);
                    loadClose = true;
                }

            float cap = speed;
            float toBend = RedLightSiteDeckRoute.ToBend(s);
            if (toBend < 34f) cap = Mathf.Min(cap, Mathf.Lerp(13f, 26f, toBend / 34f));
            if (loadClose) cap = Mathf.Min(cap, 15f);

            float aheadS = Mathf.Min(s + look, RedLightSiteDeckRoute.Length + 20f);
            Vector3 target = center + RedLightSiteDeckRoute.Point(aheadS, want);
            return BotGoal.DriveTo(target, cap, boost: boost && !loadClose && toBend > 40f).AvoidingCars();
        }

        // The nearer side of something this wide, if the line now runs into it (staying on the road).
        static float StepAside(float line, float at, float clearance)
        {
            if (Mathf.Abs(line - at) >= clearance) return line;
            float left = at - clearance, right = at + clearance;
            bool leftOk = left >= -9.5f, rightOk = right <= 9.5f;
            if (leftOk && rightOk) return line - left <= right - line ? left : right;
            return leftOk ? left : right;
        }
    }
}
