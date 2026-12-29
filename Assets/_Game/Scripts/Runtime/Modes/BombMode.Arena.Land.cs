using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What the bomb's code-built arenas share: each one's ground, walls and buildings come as one modelled land
    /// (BombLand_*, ArtSource/Maps/_build/BombLands.py), every one a different outline; the loose things and the moving ones are put on it here.
    /// </summary>
    public partial class BombMode
    {
        /// <summary>Puts the land up at the arena's middle: colliders from its Col_ meshes, earth and lamps in their own materials.</summary>
        void Land(string key, Color window, float glow = 1.6f)
        {
            var land = ArenaKit.Place(arenaRoot, "BombLand_" + key, center, Quaternion.identity);
            if (!land)
            {
                Debug.LogError($"[Bomb] BombLand_{key} is missing: run ArtSource/Maps/_build/BombLands.py");
                ArenaKit.Box(arenaRoot, "Floor", At(0f, 0f, -0.5f), new Vector3(150f, 1f, 150f), Asphalt);
                return;
            }
            var grounds = DriveSurfaceRegistry.Instance;
            var earth = Resources.Load<Material>(key == "Quarry" ? "Party/BombQuarryDirt" : "Party/BombYardDirt");
            foreach (var filter in land.GetComponentsInChildren<MeshFilter>())
            {
                var look = filter.GetComponent<MeshRenderer>();
                string name = filter.name;
                if (name.StartsWith("Col_"))
                {
                    look.enabled = false;
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                    var ground = grounds ? grounds.Find(name.Split('_')[1]) : null;
                    if (ground) DriveSurfaceTag.Set(filter.gameObject, ground);
                }
                else if (name.StartsWith("Dirt_"))
                {
                    if (earth) look.sharedMaterial = earth;
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (name.StartsWith("Glow_"))
                {
                    look.sharedMaterial = name == "Glow_Windows" ? ArenaKit.Glow(window, glow) : ArenaKit.Glow(new Color(1f, 0.93f, 0.76f), 2.2f);
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (name is "Look_Behind" or "Look_Trees" or "Look_Ground" or "Look_Marks" or "Look_Floor" or "Look_Rim")
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static Vector3 Polar(float bearing, float radius, float y = 0f)
        {
            var p = Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * radius;
            p.y = y;
            return p;
        }

        /// <summary>Somewhere a car may be put back: inside the arena's own outline.</summary>
        bool InYard(Vector3 world)
        {
            Vector3 p = world - center;
            var flat = new Vector2(p.x, p.z);
            switch (Modelled ? -1 : Arena)
            {
                case FactoryArena: return flat.magnitude < 67f;
                case ScrapyardArena:
                    return (flat - LotA).magnitude < LotARadius - 2.5f || (flat - LotB).magnitude < LotBRadius - 2.5f
                        || (Mathf.Abs(p.x) < 14f && Mathf.Abs(p.z) < 14f);
                case QuarryArena: return flat.magnitude < PitRadius(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, 2) - 2.5f;
                case MetroArena:
                    float past = Mathf.Max(0f, Mathf.Abs(p.x) - MetroHall) / (MetroEnd - 2.5f);
                    return past * past + Mathf.Pow(p.z / (MetroSide - 2f), 2f) < 1f;
                default: return Mathf.Abs(p.x) < Half - 2f && Mathf.Abs(p.z) < Half - 2f;
            }
        }

        void Air(Vector3 sun, Color sunColour, float sunPower, Color fog, float density, Color sky, Color up, Color round, Color below, SkyStyle style)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(arenaRoot, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky().Sky(style)
                .Configure(sun, sunColour, sunPower, fog, density, sky, up, round, below, 1f);
        }

        void FlatThingsThrowNoShade()
        {
            foreach (var r in arenaRoot.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ the factory: a round yard

        const float PlazaHeight = 1.2f, RailRadius = 34f, RailHeight = 8.55f;

        void BuildFactory()
        {
            arenaRoot = ArenaKit.Root("BombFactory");
            Land("Factory", Color.white);
            GiantBombStatue();
            ContainerYard();
            FuelDepot();
            Crane();
            Ramp(At(-17f, -44.5f), At(-8f, -46.5f, 1.6f), 6f, Hazard, "BombKicker");
            for (int k = 0; k < 4; k++)
                ArenaKit.Cylinder(arenaRoot, "Tyres", At(4f, -48f, 0.3f + k * 0.6f), 2.2f, 0.6f, HazardDark, collider: true, art: "BombTyre");
            RailBombs();
            FlatThingsThrowNoShade();
            Air(new Vector3(42f, -58f, 0f), new Color(1f, 0.93f, 0.82f), 1.5f, new Color(0.72f, 0.8f, 0.88f), 0.0022f, new Color(0.42f, 0.62f, 0.88f),
                new Color(0.55f, 0.66f, 0.82f), new Color(0.62f, 0.6f, 0.58f), new Color(0.3f, 0.29f, 0.3f), SkyStyle.Day);
        }

        // three rows along the ring, gaps between them
        void ContainerYard()
        {
            var random = new System.Random(31);
            foreach (var (bearing, radius, level) in new[]
                     {
                         (79f, 41f, 0), (101f, 41f, 0), (90f, 47.5f, 0), (90f, 47.5f, 1), (76f, 54f, 0), (104f, 54f, 0), (104f, 54f, 1),
                     })
            {
                int pick = random.Next(ContainerColors.Length);
                ArenaKit.Box(arenaRoot, "Container", center + Polar(bearing, radius, 1.3f + level * 2.62f), new Vector3(2.45f, 2.6f, 12.2f), ContainerColors[pick],
                    Quaternion.Euler(0f, bearing + 90f, 0f), art: ContainerKeys[pick]);
            }
        }

        // the works' output goes round overhead, over the inner road
        void RailBombs()
        {
            var ring = new GameObject("RailBombs").transform;
            ring.SetParent(arenaRoot, false);
            ring.position = center;
            for (int k = 0; k < 12; k++)
            {
                var at = center + Polar(k * 30f, RailRadius);
                PartyProps.Wear(ArenaKit.Box(ring, "Hook", at + Vector3.up * (RailHeight - 0.45f), new Vector3(0.2f, 0.9f, 0.2f), Steel, Quaternion.Euler(0f, k * 30f, 0f), collider: false), "RailHook");
                var bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bomb.name = "RailBomb";
                DestroyImmediate(bomb.GetComponent<Collider>());
                bomb.transform.SetParent(ring, false);
                bomb.transform.position = at + Vector3.up * (RailHeight - 1.75f);
                bomb.transform.localScale = Vector3.one * 1.8f;
                bomb.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(BombBlack);
                ArenaKit.Dress(bomb, "BombGiant");
            }
            ring.gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, 5f, 0f);
        }

        static readonly Vector2[] DropSpots = FactorySpots();

        static Vector2[] FactorySpots()
        {
            var spots = new List<Vector2>();
            for (int k = 0; k < 8; k++)
            {
                var near = Polar(k * 45f + 22.5f, 26f);
                var far = Polar(k * 45f, 63f);
                spots.Add(new Vector2(near.x, near.z));
                spots.Add(new Vector2(far.x, far.z));
            }
            return spots.ToArray();
        }

        IEnumerable<Vector3> FactoryNav()
        {
            for (int k = 0; k < 8; k++)
            {
                yield return center + Polar(k * 45f + 22.5f, 24f, 0.5f);
                yield return center + Polar(k * 45f, 33f, 0.5f);
            }
            for (int k = 0; k < 16; k++) yield return center + Polar(k * 22.5f, 62.5f, 0.5f);
            foreach (float b in new[] { 22f, 34f, 40f, 46f, 58f, 131f, 149f })
                foreach (float r in new[] { 42f, 51.5f }) yield return center + Polar(b, r, 0.5f);
            foreach (float b in new[] { 208f, 254f, 270f, 286f, 330f }) yield return center + Polar(b, b > 300f ? 48.5f : 46f, 0.5f);
            foreach (float b in new[] { 228f, 312f }) yield return center + Polar(b, 46f, 2.6f);
            foreach (float b in new[] { 240f, 255f, 270f, 285f, 300f }) yield return center + Polar(b, 46f, 4.7f);
            foreach (float b in new[] { 71f, 90f, 109f, 0f, 180f, 196f }) foreach (float r in new[] { 38f, 44f, 57f }) yield return center + Polar(b, r, 0.5f);
        }
    }
}
