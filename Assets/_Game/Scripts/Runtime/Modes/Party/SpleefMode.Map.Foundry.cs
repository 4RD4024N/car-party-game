using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>Dökümhane: steel plates over a pit of molten metal in a melting shop built at a real car's size; when the furnace opens a line of plates glows and drops. Models: ArtSource/Maps/_build/SpleefFoundryModels.py, moving parts: <see cref="SpleefKitchenRig"/>, <see cref="SpleefFoundryCrane"/></summary>
        sealed class FoundryMap : HeatLineMap
        {
            const string FoundryShader = "CarParty/Spleef Foundry";
            const string Plate = "SpleefFoundryCell";

            // heights from the floor's top (the kill plane is at -8), distances past the floor's edge
            const float MetalTop = -7.5f, GroundTop = -1.2f, Roof = 46f, CraneRail = 30f;
            const float PitOut = 14f, FurnaceOut = 54f, SideOut = 58f, NorthOut = 86f, SouthOut = 62f;
            // the tapping arch from the furnace's foot (it faces south), its width and height
            static readonly Vector3 Arch = new(0f, 5.4f, -13.6f);
            static readonly Vector2 ArchSize = new(15.6f, 7.4f);
            static readonly Vector3 PlateSize = new(6.42f, 1f, 6.42f);

            static readonly Color Steel = new(0.24f, 0.26f, 0.29f), SteelB = new(0.2f, 0.215f, 0.24f);
            static readonly Color Concrete = new(0.3f, 0.3f, 0.31f), Sheet = new(0.33f, 0.41f, 0.45f), RoofSheet = new(0.17f, 0.19f, 0.21f), Ochre = new(0.93f, 0.74f, 0.16f);

            Material steel;

            public override string Ground => "Metal";
            public override float SquareCell => 6.5f;
            public override string TipKey => "mode.spleef.tip.foundry";
            protected override string HeatKey => "hud.spleef.furnace";
            protected override string HeatSubKey => "hud.spleef.furnace.sub";

            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? Steel : SteelB;

            public override Material CellLook
            {
                get
                {
                    var look = Look(FoundryShader, "SpleefFoundryPlate");
                    if (look) look.SetVector("_Grid", new Vector4(Mode.center.x - Mode.Half, Mode.center.z - Mode.Half, Mode.CellPitch, 0f));
                    return look;
                }
            }

            public override void DressCell(GameObject cell, int x, int z)
            {
                if (!ArenaKit.HasModel(Plate)) return;
                var piece = Mode.Prop(Mode.root, "Plate", cell.transform.position, PlateSize, Steel, Quaternion.identity, Plate);
                piece.transform.SetParent(cell.transform, true);
                Wear(piece, CellLook);
                cell.GetComponent<Renderer>().enabled = false;
            }

            Vector3 At(float x, float y, float z) => Mode.center + new Vector3(x, y, z);

            // a model at its own size, its front turned from north by yaw
            GameObject Stand(Transform s, string key, float x, float y, float z, float yaw = 0f, Vector3? scale = null, bool shadows = true)
            {
                var go = ArenaKit.Place(s, key, At(x, y, z), Quaternion.Euler(0f, yaw, 0f));
                if (!go) return null;
                go.transform.localScale = scale ?? Vector3.one;
                Wear(go, steel);
                if (!shadows)
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }

            void Span(Transform s, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material look, Color colour)
            {
                var box = Mode.Prop(s, name, At((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), colour, shadows: false);
                if (look) box.GetComponent<Renderer>().sharedMaterial = look;
            }

            static Material Plain(string name, Color colour, string kind)
            {
                var look = Look(FoundryShader, name);
                if (!look) return null;
                look.SetColor("_BaseColor", colour);
                look.SetFloat(kind, 1f);
                return look;
            }

            public override void BuildScenery()
            {
                var s = Mode.Scenery("Foundry");
                float half = Mode.Half, side = half + SideOut, north = half + NorthOut, south = -(half + SouthOut);
                steel = Look(FoundryShader, "SpleefFoundry");

                Pit(s, half);
                Hall(s, side, north, south);

                float furnaceAt = half + FurnaceOut;
                Stand(s, "SpleefFoundryFurnace", 0f, GroundTop, furnaceAt, 180f);
                Machines(s, half, side);

                rig = new GameObject("FoundryRig").AddComponent<SpleefKitchenRig>();
                rig.transform.SetParent(s, false);
                rig.Melts(new Color(1f, 0.55f, 0.15f), FxKind.Spark, new Color(0.45f, 0.4f, 0.38f, 0.3f));
                rig.Build(Mode, Mode.CellPitch, HeatLabel, HeatWarning, At(0f, GroundTop, furnaceAt) + Arch, ArchSize, At(0f, 44f, furnaceAt));
                rig.Heats(steel);

                Crane(s, half, side);

                // the pit's own light on the machines round it
                for (int k = 0; k < 4; k++)
                {
                    Vector3 way = Quaternion.Euler(0f, 90f * k, 0f) * Vector3.forward;
                    var light = new GameObject("PitLight").AddComponent<Light>();
                    light.transform.SetParent(s, false);
                    light.transform.position = Mode.center + way * (half + 8f) + Vector3.down * 3f;
                    light.type = LightType.Point;
                    light.range = 46f;
                    light.intensity = 190f;
                    light.color = new Color(1f, 0.45f, 0.14f);
                    light.shadows = LightShadows.None;
                }

                // evening through the roof lights: cool from above, the pit's orange from below
                Mode.Air(new Vector3(56f, -32f, 0f), new Color(0.88f, 0.94f, 1f), 1.35f, new Color(0.2f, 0.17f, 0.17f), 0.0022f,
                    new Color(0.16f, 0.17f, 0.2f), new Color(0.5f, 0.56f, 0.64f), new Color(0.58f, 0.54f, 0.52f), new Color(0.55f, 0.32f, 0.18f), 1f);
                var air = Mode.root.GetComponentInChildren<DriftAtmosphere>();
                if (air) air.Sky(SkyStyle.Indoor).Glow(0.3f);
            }

            void Pit(Transform s, float half)
            {
                float edge = half + PitOut;
                var metal = Look(FoundryShader, "SpleefFoundryMetal");
                if (metal) metal.SetFloat("_Molten", 1f);
                Span(s, "MoltenMetal", -edge, edge, MetalTop - 0.5f, MetalTop, -edge, edge, metal, new Color(1f, 0.4f, 0.1f));

                // the ground is a frame round the pit: four slabs, a yellow curb along its lip
                var floor = Plain("SpleefFoundryGround", Concrete, "_Slab");
                float far = half + NorthOut + 4f, low = MetalTop - 1f;
                Span(s, "GroundNorth", -far, far, low, GroundTop, edge, far, floor, Concrete);
                Span(s, "GroundSouth", -far, far, low, GroundTop, -far, -edge, floor, Concrete);
                Span(s, "GroundEast", edge, far, low, GroundTop, -edge, edge, floor, Concrete);
                Span(s, "GroundWest", -far, -edge, low, GroundTop, -edge, edge, floor, Concrete);
                var curb = Plain("SpleefFoundryCurb", Ochre, "_Slab");
                foreach (float z in new[] { -1f, 1f })
                {
                    Span(s, "Curb", z * edge - 0.6f, z * edge + 0.6f, GroundTop - 0.2f, GroundTop + 0.5f, -edge - 0.6f, edge + 0.6f, curb, Ochre);
                    // the runner comes over the north one
                    if (z > 0f)
                    {
                        Span(s, "Curb", -edge + 0.6f, -4f, GroundTop - 0.2f, GroundTop + 0.5f, edge - 0.6f, edge + 0.6f, curb, Ochre);
                        Span(s, "Curb", 4f, edge - 0.6f, GroundTop - 0.2f, GroundTop + 0.5f, edge - 0.6f, edge + 0.6f, curb, Ochre);
                    }
                    else Span(s, "Curb", -edge + 0.6f, edge - 0.6f, GroundTop - 0.2f, GroundTop + 0.5f, -edge - 0.6f, -edge + 0.6f, curb, Ochre);
                }

                for (int z = 2; z < Mode.ArenaSide; z += 4)
                for (int x = 2; x < Mode.ArenaSide; x += 4)
                {
                    Vector3 over = Mode.CellCenter(Mode.CellIndex(x, z)) - Mode.center;
                    Stand(s, "SpleefFoundryPier", over.x, -8.05f, over.z, 0f, null, false);
                }
            }

            void Hall(Transform s, float side, float north, float south)
            {
                var wall = Plain("SpleefFoundryWall", Sheet, "_Wall");
                if (wall) wall.SetVector("_Band", new Vector4(Mode.center.y + 17f, 12f, 0f, 0f));
                var roof = Plain("SpleefFoundryRoof", RoofSheet, "_Slab");
                const float thick = 2f;
                // past each other's ends: no coplanar faces
                Span(s, "HallNorth", -side - thick, side + thick, GroundTop - 1f, Roof + 1f, north, north + thick, wall, Sheet);
                Span(s, "HallSouth", -side - thick, side + thick, GroundTop - 1f, Roof + 1f, south - thick, south, wall, Sheet);
                Span(s, "HallEast", side, side + thick, GroundTop - 1f, Roof + 1f, south, north, wall, Sheet);
                Span(s, "HallWest", -side - thick, -side, GroundTop - 1f, Roof + 1f, south, north, wall, Sheet);
                Span(s, "HallRoof", -side, side, Roof, Roof + thick, south, north, roof, RoofSheet);

                // trusses across the hall, a strip of sky between every two, lamps hung under them
                var sky = Mode.Material(ArenaKit.Glow(new Color(0.6f, 0.78f, 1f, 1f), 1.25f));
                sky.SetFloat("_ZWrite", 1f);
                sky.renderQueue = (int)RenderQueue.GeometryLast;
                int bays = Mathf.Max(4, Mathf.RoundToInt((north - south) / 30f));
                float step = (north - south) / bays;
                for (int i = 0; i <= bays; i++)
                {
                    float z = south + i * step;
                    if (i > 0 && i < bays) Stand(s, "SpleefFoundryTruss", 0f, Roof - 9.6f, z, 0f, new Vector3(side / 50f, 1f, 1f), false);
                    foreach (float x in new[] { -1f, 1f })
                    {
                        if (i > 0 && i < bays)
                        {
                            Stand(s, "SpleefFoundryColumn", x * (side - 1.6f), GroundTop, z, x > 0f ? 270f : 90f, null, false);
                            Stand(s, "SpleefFoundryLamp", x * side * 0.45f, Roof - 15.6f, z, 0f, null, false);
                        }
                        if (i == bays) continue;
                        var strip = Mode.Prop(s, "RoofLight", At(x * side * 0.42f, Roof - 0.1f, z + step * 0.5f), new Vector3(side * 0.62f, 0.3f, step * 0.34f), Color.white, shadows: false);
                        var r = strip.GetComponent<Renderer>();
                        r.sharedMaterial = sky;
                        r.receiveShadows = false;
                    }
                }
            }

            void Machines(Transform s, float half, float side)
            {
                // round the pit at the height of a car's eye: what a melting shop has standing about
                float near = half + PitOut + 9f, far = side - 11f;
                Stand(s, "SpleefFoundryBooth", -(half + 30f), GroundTop, half + 26f, 135f);
                Stand(s, "SpleefFoundryBooth", half + 32f, GroundTop, -(half + 28f), 315f);
                for (int i = 0; i < 3; i++)
                {
                    Stand(s, "SpleefFoundryCoils", -near - (i % 2) * 7f, GroundTop, -half * 0.75f + i * 15f, 90f);
                    Stand(s, "SpleefFoundryCoils", half * 0.35f + i * 15f, GroundTop, -near - 5f, 0f);
                    Stand(s, "SpleefFoundryBillets", near + 1f, GroundTop, half * 0.05f + i * 13f, 90f);
                }
                Stand(s, "SpleefFoundryCoils", far - 4f, GroundTop, half * 0.7f, 90f);
                Stand(s, "SpleefFoundryCoils", -far + 4f, GroundTop, half * 0.45f, 90f);
                foreach (float z in new[] { half * 0.25f, half * 0.25f + 15f }) Stand(s, "SpleefFoundrySlagCar", -near - 2f, GroundTop, z, 90f);
                foreach (float x in new[] { -half * 0.65f, -half * 0.65f + 15f }) Stand(s, "SpleefFoundrySlagCar", x, GroundTop, -near - 2f, 0f);
                Stand(s, "SpleefFoundryBillets", half * 0.7f, GroundTop, near + 3f, 0f);
                Stand(s, "SpleefFoundryBillets", -half * 0.62f, GroundTop, near + 3f, 0f);
                foreach (float x in new[] { -1f, 1f })
                    Stand(s, "SpleefFoundryLadle", x * (half + 34f), GroundTop + 17f, half + 12f, 40f * x);
            }

            void Crane(Transform s, float half, float side)
            {
                float rail = side - 4.6f;
                var iron = Plain("SpleefFoundryRail", new Color(0.17f, 0.18f, 0.2f), "_Slab");
                foreach (float x in new[] { -1f, 1f })
                    Span(s, "CraneRail", x * rail - 0.7f, x * rail + 0.7f, CraneRail - 1.6f, CraneRail, -(half + SouthOut - 1f), half + NorthOut - 1f, iron, Steel);
                var moving = new GameObject("Crane").transform;
                moving.SetParent(s, false);
                moving.position = At(0f, CraneRail, 0f);
                Stand(moving, "SpleefFoundryCrane", 0f, CraneRail, 0f, 0f, new Vector3(rail / 49f, 1f, 1f), false);
                var trolley = new GameObject("Trolley").transform;
                trolley.SetParent(moving, false);
                Stand(trolley, "SpleefFoundryTrolley", 0f, CraneRail, 0f, 0f, null, false);
                var ladle = Stand(trolley, "SpleefFoundryLadle", 0f, CraneRail - 0.5f, 0f, 0f, null, false);
                moving.gameObject.AddComponent<SpleefFoundryCrane>().Begin(trolley, ladle ? ladle.transform : null, half * 0.85f, half * 0.7f);
            }
        }
    }
}
