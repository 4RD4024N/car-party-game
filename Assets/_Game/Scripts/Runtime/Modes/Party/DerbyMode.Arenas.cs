using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The derby's four arenas, each with its own layout: the dirt oval (<see cref="BuildBowl"/>: concrete walls, tyre
    /// walls, stands), the farm's figure-8 of mud (<see cref="BuildFarmEight"/>), the Roman colosseum with its spina and
    /// lifts (<see cref="BuildColosseum"/>) and the seaside skate park (<see cref="BuildDerbySkate"/>).
    /// The bowl's old farm and harbour dressing below (<see cref="Farm"/>, <see cref="Dock"/> and the theme colours and
    /// art) no longer runs: only the dirt oval is built by <see cref="BuildBowl"/>, and the harbour is retired from the
    /// derby (the drift port owns it).
    /// </summary>
    public partial class DerbyMode
    {
        const int Arenas = 4;
        const int DirtArena = 0, FarmArena = 1, DockArena = 2; // DockArena: retired, its index is the colosseum's now
        static readonly string[] ArenaNames = { "Toprak Arena", "Çiftlik Çamuru", ColosseumArenaName, "Kaykay Parkı" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 dirt, 1 farm, 2 colosseum, 3 skate park), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another bowl than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap()
        {
            switch (Arena)
            {
                case FarmArena: BuildFarmEight(); break;
                case ColosseumArena: BuildColosseum(); break;
                case DerbySkateIndex: BuildDerbySkate(); break;
                default: BuildBowl(); break;
            }
        }

        // The bowl's part of this kind: the dirt arena's own models, or the theme's (DerbyFarm..., DerbyDock...), the
        // dock keeping the dirt arena's tyres.
        string ThemeArt(string part) => Arena switch
        {
            FarmArena => part switch { "Barrier" => "DerbyFarmFence", "Tires" => "DerbyFarmBale", _ => "DerbyFarm" + part },
            DockArena => part switch { "Barrier" => "DerbyDockWall", "Tires" => "DerbyTires", _ => "DerbyDock" + part },
            _ => "Derby" + part,
        };

        Color ThemeFloorColor => Arena switch { FarmArena => new Color(0.4f, 0.33f, 0.24f), DockArena => new Color(0.18f, 0.17f, 0.16f), _ => Dirt };
        Color ThemeWallColor => Arena switch { FarmArena => new Color(0.42f, 0.29f, 0.18f), DockArena => new Color(0.69f, 0.69f, 0.66f), _ => Concrete };
        Color ThemeTyreColor => Arena == FarmArena ? new Color(0.86f, 0.72f, 0.36f) : Tyre;

        GameObject Prop(string name, Vector3 at, Vector3 size, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * size.y * 0.5f, size, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        void ThemeScenery()
        {
            if (Arena == FarmArena) Farm();
            else if (Arena == DockArena) Dock();
        }

        void Farm()
        {
            // Grass beyond the floor, the farm round about.
            ArenaKit.Box(root, "Ground", center + Vector3.down * 0.55f, new Vector3(radius.x * 2f + 260f, 1f, radius.y * 2f + 260f), new Color(0.38f, 0.56f, 0.26f),
                collider: false);
            Prop("Barn", center + new Vector3(-radius.x - 34f, 0f, 18f), new Vector3(20f, 12f, 14f), new Color(0.56f, 0.26f, 0.19f), 90f, "DerbyFarmBarn");
            Prop("Silo", center + new Vector3(-radius.x - 30f, 0f, -8f), new Vector3(6f, 16f, 6f), new Color(0.55f, 0.55f, 0.57f), 0f, "DerbyFarmSilo");
            Prop("Silo", center + new Vector3(-radius.x - 22f, 0f, -12f), new Vector3(6f, 16f, 6f) * 0.85f, new Color(0.55f, 0.55f, 0.57f), 40f, "DerbyFarmSilo");
            Prop("Tractor", center + new Vector3(radius.x + 22f, 0f, -24f), new Vector3(3f, 3f, 5f), new Color(0.2f, 0.45f, 0.26f), 70f, "DerbyFarmTractor");
            Prop("Tractor", center + new Vector3(radius.x + 30f, 0f, 20f), new Vector3(3f, 3f, 5f), new Color(0.2f, 0.45f, 0.26f), 200f, "DerbyFarmTractor");
            var random = new System.Random(9);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector3 at = OnOval(a, 1.55f + (float)random.NextDouble() * 0.6f);
                if (Mathf.Abs(at.x - center.x) > radius.x + 15f && at.x < center.x) continue; // the barn's side
                float k = 0.8f + (float)random.NextDouble() * 0.5f;
                Prop("Tree", at, new Vector3(6f, 11f, 6f) * k, new Color(0.25f, 0.42f, 0.2f), a * 50f, "CtfForestTree");
            }
            Air(new Vector3(38f, -65f, 0f), new Color(1f, 0.88f, 0.7f), 1.55f, new Color(0.86f, 0.82f, 0.72f), 0.0025f,
                new Color(0.58f, 0.76f, 0.94f), new Color(0.58f, 0.72f, 0.95f), new Color(0.95f, 0.85f, 0.7f), new Color(0.42f, 0.38f, 0.26f), 1.05f);
        }

        void Dock()
        {
            // The quay goes on past the floor; water beyond the far side with the ship on it.
            ArenaKit.Box(root, "Quay", center + new Vector3(0f, -0.55f, -40f), new Vector3(radius.x * 2f + 200f, 1f, radius.y * 2f + 150f), new Color(0.22f, 0.21f, 0.2f),
                collider: false);
            var water = ArenaKit.Box(root, "Water", center + new Vector3(0f, -3f, radius.y + 100f), new Vector3(800f, 0.2f, 120f), Color.white, collider: false);
            var waterMaterial = ArenaKit.Glow(new Color(0.03f, 0.07f, 0.12f), 1f);
            paint.Add(waterMaterial);
            water.GetComponent<Renderer>().sharedMaterial = waterMaterial;
            Prop("Ship", center + new Vector3(10f, -6f, radius.y + 62f), new Vector3(60f, 18f, 14f), new Color(0.1f, 0.14f, 0.23f), 90f, "DerbyDockShip");
            Prop("Crane", center + new Vector3(-30f, 0f, radius.y + 32f), new Vector3(20f, 30f, 10f), new Color(0.96f, 0.8f, 0.1f), 0f, "DerbyDockCrane");
            Prop("Crane", center + new Vector3(32f, 0f, radius.y + 32f), new Vector3(20f, 30f, 10f), new Color(0.96f, 0.8f, 0.1f), 0f, "DerbyDockCrane");
            // More container stacks along the far ends, end to end (28 m long each: closer, their sides would lie in one plane).
            foreach (float sx in new[] { -1f, 1f })
                for (int k = -1; k <= 1; k++)
                    Prop("Containers", center + new Vector3(sx * (radius.x + 18f), 0f, k * 28.5f), new Vector3(28f, 8f, 10f), new Color(0.6f, 0.2f, 0.15f),
                        sx > 0 ? 90f : -90f, "DerbyDockStand");
            // The floodlights light the bowl: a spot from each mast's head down into the middle.
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    var spot = new GameObject("Floodlight").AddComponent<Light>();
                    spot.transform.SetParent(root, false);
                    spot.transform.position = center + new Vector3(sx * (radius.x + 6f), 17.5f, sz * (radius.y + 6f));
                    spot.transform.rotation = Quaternion.LookRotation(center + new Vector3(-sx * 10f, 0f, -sz * 6f) - spot.transform.position);
                    spot.type = LightType.Spot;
                    spot.spotAngle = 100f;
                    spot.innerSpotAngle = 60f;
                    spot.range = 110f;
                    spot.intensity = 1600f;
                    spot.color = new Color(1f, 0.93f, 0.8f);
                    spot.shadows = LightShadows.None;
                }
            Air(new Vector3(40f, 120f, 0f), new Color(0.55f, 0.65f, 0.95f), 0.35f, new Color(0.05f, 0.07f, 0.11f), 0.004f,
                new Color(0.03f, 0.05f, 0.1f), new Color(0.2f, 0.24f, 0.38f), new Color(0.22f, 0.2f, 0.24f), new Color(0.08f, 0.08f, 0.1f), 1f);
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
        }
    }
}
