using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>Dökümhane: six-sided steel plates over a pit of molten metal in a melting shop built at a real car's size; when the furnace opens a line of plates glows and drops. Models: ArtSource/Maps/_build/SpleefFoundryModels.py, moving parts: <see cref="SpleefKitchenRig"/>, <see cref="SpleefFoundryCrane"/></summary>
        sealed class FoundryMap : HeatLineMap
        {
            const string FoundryShader = "CarParty/Spleef Foundry";

            // heights from the floor's top (the kill plane is at -8), distances past the floor's flat side (SideOut: past its corners)
            const float MetalTop = -7.5f, GroundTop = 0.95f, Roof = 46f, CraneRail = 30f;
            const float FurnaceOut = 42.6f, SideOut = 38f, NorthOut = 70f, SouthOut = 44f;
            // the rims are modelled for plates this far apart
            const float RimPitch = 6f, DeckOut = 8f, Strip = 0.5f;
            // the tapping arch from the furnace's foot (it faces south), its width and height
            static readonly Vector3 Arch = new(0f, 5.4f, -13.6f);
            static readonly Vector2 ArchSize = new(15.6f, 7.4f);

            static readonly Color Steel = new(0.24f, 0.26f, 0.29f), SteelB = new(0.2f, 0.215f, 0.24f);
            static readonly Color Concrete = new(0.3f, 0.3f, 0.31f), Sheet = new(0.33f, 0.41f, 0.45f), RoofSheet = new(0.17f, 0.19f, 0.21f), Ochre = new(0.93f, 0.74f, 0.16f);

            Material steel;

            public override string Ground => "Metal";
            public override FloorPlan Layout => Mode.Hexagons;
            // from the middle to the floor's flat side, at the tips of its teeth
            float Flat => Mode.ArenaSide / 2 * Mode.CellPitch * 0.8660254f + Mode.CellPitch * 0.5f * HexCells.Along;
            public override string TipKey => "mode.spleef.tip.foundry";
            protected override string HeatKey => "hud.spleef.furnace";
            protected override string HeatSubKey => "hud.spleef.furnace.sub";

            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? Steel : SteelB;

            public override Color DustColor => new(0.42f, 0.4f, 0.4f, 0.5f);
            public override Material CellLook
            {
                get
                {
                    var look = Look(FoundryShader, "SpleefFoundryPlate");
                    if (look) look.SetVector("_Grid", new Vector4(Mode.center.x, Mode.center.z, Mode.CellPitch, 0f));
                    return look;
                }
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
                float half = Mode.Half, flat = Flat, side = half + SideOut, north = flat + NorthOut, south = -(flat + SouthOut);
                steel = Look(FoundryShader, "SpleefFoundry");
                if (steel) steel.SetFloat("_PitY", Mode.center.y);

                Pit(s, flat, Mathf.Max(side, north) + 4f);
                Hall(s, side, north, south);

                float furnaceAt = flat + FurnaceOut;
                Stand(s, "SpleefFoundryFurnace", 0f, GroundTop, furnaceAt, 180f);
                Machines(s, half, flat, side);

                rig = new GameObject("FoundryRig").AddComponent<SpleefKitchenRig>();
                rig.transform.SetParent(s, false);
                rig.Melts(new Color(1f, 0.55f, 0.15f), FxKind.Spark, new Color(0.45f, 0.4f, 0.38f, 0.3f));
                rig.Build(Mode, Mode.CellPitch, HeatLabel, HeatWarning, At(0f, GroundTop, furnaceAt) + Arch, ArchSize, At(0f, 44f, furnaceAt));
                rig.Heats(steel);

                Crane(s, half, side, south, north);

                // the pit's own light on the machines round it
                for (int k = 0; k < 4; k++)
                {
                    Vector3 way = Quaternion.Euler(0f, 90f * k, 0f) * Vector3.forward;
                    var light = new GameObject("PitLight").AddComponent<Light>();
                    light.transform.SetParent(s, false);
                    light.transform.position = Mode.center + way * (flat * 0.72f) + Vector3.down * 3f;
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

            void Pit(Transform s, float flat, float far)
            {
                // the hole in the ground's slabs, square: the apron closes it up to the lip
                float edge = (flat + DeckOut + Strip) * 1.17f;
                var metal = Look(FoundryShader, "SpleefFoundryMetal");
                if (metal) metal.SetFloat("_Molten", 1f);
                Span(s, "MoltenMetal", -edge, edge, MetalTop - 0.5f, MetalTop, -edge, edge, metal, new Color(1f, 0.4f, 0.1f));

                var floor = Plain("SpleefFoundryGround", Concrete, "_Slab");
                if (floor)
                {
                    floor.SetVector("_Grid", new Vector4(Mode.center.x, Mode.center.z, Mode.CellPitch, 0f));
                    floor.SetFloat("_Lane", flat + DeckOut + 3f);
                }
                const float low = MetalTop - 1f, top = GroundTop - 0.05f;
                Span(s, "GroundNorth", -far, far, low, top, edge, far, floor, Concrete);
                Span(s, "GroundSouth", -far, far, low, top, -far, -edge, floor, Concrete);
                Span(s, "GroundEast", edge, far, low, top, -edge, edge, floor, Concrete);
                Span(s, "GroundWest", -far, -edge, low, top, -edge, edge, floor, Concrete);
                var apron = Stand(s, "SpleefFoundryApron", 0f, GroundTop, 0f, 0f, new Vector3(flat + DeckOut + Strip, 1f, flat + DeckOut + Strip), false);
                if (apron && floor)
                    foreach (var r in apron.GetComponentsInChildren<Renderer>()) r.sharedMaterial = floor;

                // the pit's wall and lip are the floor's own outline, its pattern goes on round it as plates that stay: the floor is let into the shop's ground
                float fitted = Mode.CellPitch / RimPitch;
                var frame = Stand(s, "SpleefFoundryRim" + Mode.ArenaSide, 0f, 0f, 0f, 0f, new Vector3(fitted, 1f, fitted), false);
                var fixedLook = Look(FoundryShader, "SpleefFoundryFrame");
                if (frame && fixedLook)
                {
                    fixedLook.SetFloat("_Fixed", 1f);
                    fixedLook.SetFloat("_PitY", Mode.center.y);
                    fixedLook.SetVector("_Grid", new Vector4(Mode.center.x, Mode.center.z, Mode.CellPitch, 0f));
                    foreach (var r in frame.GetComponentsInChildren<Renderer>()) r.sharedMaterial = fixedLook;
                }
                Mode.Floor.Fence(s, Mode.center, 12f, 30f);

                for (int i = 0; i < Mode.Floor.Count; i++)
                {
                    var (x, z) = Mode.Floor.Spot(i);
                    if (x % 4 != 2 || z % 4 != 2) continue;
                    Vector3 over = Mode.Floor.Middle(i);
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

            // a machine beside the pit, its front to it: side 0 is the furnace's, then clockwise; metres along the side from its middle, metres out from the floor
            void Beside(Transform s, string key, float flat, int side, float across, float away, float yaw = 0f)
            {
                Vector3 at = Quaternion.Euler(0f, side * 60f, 0f) * new Vector3(across, 0f, flat + away);
                Stand(s, key, at.x, GroundTop, at.z, side * 60f + 180f + yaw, null, false);
            }

            void Machines(Transform s, float half, float flat, float side)
            {
                const string kit = "SpleefFoundry";
                // the furnace's side: hot billets by the runner, tanks behind
                Beside(s, kit + "Billets", flat, 0, -11.5f, 17f);
                Beside(s, kit + "Billets", flat, 0, 11.5f, 17f);
                Beside(s, kit + "Clutter", flat, 0, -25.5f, 15f);
                Beside(s, kit + "Moulds", flat, 0, 26.5f, 17f);
                Beside(s, kit + "Tanks", flat, 0, -34f, 40f);
                Beside(s, kit + "Tanks", flat, 0, 34f, 40f);
                // north-east: the converter
                Beside(s, kit + "Converter", flat, 1, 0f, 24f);
                Beside(s, kit + "Clutter", flat, 1, -15f, 15f);
                Beside(s, kit + "SlagCar", flat, 1, 15f, 15f);
                // south-east: the gallery with its pumps, tanks behind
                Beside(s, kit + "Gallery", flat, 2, 0f, 18f);
                Beside(s, kit + "Coils", flat, 2, -26f, 17f);
                Beside(s, kit + "Tanks", flat, 2, 7f, 32f);
                Beside(s, kit + "Forklift", flat, 2, 20f, 15f, 60f);
                // south: the rolling line
                Beside(s, kit + "Mill", flat, 3, 0f, 21f);
                Beside(s, kit + "Booth", flat, 3, 22.5f, 21f);
                Beside(s, kit + "Coils", flat, 3, -21f, 18f);
                Beside(s, kit + "Clutter", flat, 3, 13f, 34f);
                // south-west: the press, what it has forged beside it
                Beside(s, kit + "Press", flat, 4, 2f, 22f);
                Beside(s, kit + "Billets", flat, 4, -10.5f, 18f);
                Beside(s, kit + "Clutter", flat, 4, 15f, 15f);
                Beside(s, kit + "Forklift", flat, 4, -20f, 15f, -40f);
                // north-west: a second converter, the ingots cast from it
                Beside(s, kit + "Converter", flat, 5, 2f, 26f);
                Beside(s, kit + "Moulds", flat, 5, -13f, 16f);
                Beside(s, kit + "Coils", flat, 5, 18f, 17f);
                if (flat > 58f)
                    // a bigger floor leaves room towards the corners
                    for (int k = 1; k < 6; k++)
                    {
                        Beside(s, kit + (k % 2 == 0 ? "Coils" : "Billets"), flat, k, -39f, 17f);
                        Beside(s, kit + (k % 2 == 0 ? "Clutter" : "SlagCar"), flat, k, 36.5f, 15f);
                    }
                foreach (float x in new[] { -1f, 1f })
                    Stand(s, "SpleefFoundryLadle", x * (half + 24f), GroundTop + 17f, flat * 0.2f + 26f, 40f * x);
            }

            void Crane(Transform s, float half, float side, float south, float north)
            {
                float rail = side - 4.6f;
                var iron = Plain("SpleefFoundryRail", new Color(0.17f, 0.18f, 0.2f), "_Slab");
                foreach (float x in new[] { -1f, 1f })
                    Span(s, "CraneRail", x * rail - 0.7f, x * rail + 0.7f, CraneRail - 1.6f, CraneRail, south + 1f, north - 1f, iron, Steel);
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
