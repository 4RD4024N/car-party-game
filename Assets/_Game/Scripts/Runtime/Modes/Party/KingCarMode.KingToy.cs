using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Oyuncak Odası": the king's courtyard on a child's bedroom floor in warm evening lamplight. The castles are toy
    /// castles in their usual place (kings' starts and castle roads hold). The field has towers of building blocks and a
    /// block arch on the castle-to-castle line, two rugs with raised edges to bump over, and the bed across the middle,
    /// 5.2 m clear underneath, to drive through. A toy train runs a figure of eight over the field, round both rugs and
    /// crossing under the bed: a solid that shoves whatever stands on its rails, in the same place on every machine
    /// (<see cref="KingToyRig"/> runs it off the server's clock). Its track stays at |z| &lt; 24, clear of every spawn and
    /// gate. The room's walls and ceiling are solid: nobody leaves, and the mode's <c>y &lt; centre - 10</c> check has
    /// nothing to catch. Everything is laid point-symmetric, so neither team is favoured.
    /// Art: ArtSource/Maps/_build/KingToy.py (a part made at world numbers lands at world numbers).
    /// </summary>
    public partial class KingCarMode
    {
        const string KingToyName = "Oyuncak Odası";

        const float ToySink = 0.01f;            // what props without a bottom face sink into the floor
        const float ToyTier = 2.01f;            // a block's height in a stack: 1 cm over the one under it
        const float ToyRoomTop = 44f;
        const float ToyBedClear = 5.2f;         // the bed's lowest edge, the duvet's hem (the model's slats start at 5.4)
        const float ToyBedTop = 8f;
        const float ToyRugX = 37f, ToyRugHalfX = 10.5f, ToyRugHalfZ = 10f;
        const float ToyRugFloorTop = 0.1f;      // what the tyres meet inside the rim: the rug's layers run from 0.05 to 0.14

        static readonly Color ToyWood = new(0.69f, 0.478f, 0.271f);     // #B07A45
        static readonly Color ToyPlastic = new(0.91f, 0.894f, 0.831f);  // #E8E4D4
        static readonly Color ToyCloth = new(0.839f, 0.157f, 0.157f);   // #D62828
        static readonly Color ToyGreen = new(0.243f, 0.541f, 0.282f);   // #3E8A48

        static readonly string[] ToyBlocks = { "KingToyBlockRed", "KingToyBlockBlue", "KingToyBlockYellow", "KingToyBlockGreen" };
        static readonly Color[] ToyBlockColors =
        {
            new(0.839f, 0.157f, 0.157f), new(0.165f, 0.373f, 0.659f), new(0.98f, 0.851f, 0.251f), ToyGreen,
        };

        // ================= Bot roads =================

        // Once each: down the middle line, under the bed and across the rugs (the block on each rug is gone round by the
        // half list's points beside it).
        static readonly (float x, float z)[] KingToyRoadPoints =
        {
            (0f, 0f), (-8f, 0f), (8f, 0f), (-20f, 0f), (20f, 0f), (-28f, 0f), (28f, 0f), (-46f, 0f), (46f, 0f), (-56f, 0f), (56f, 0f),
        };

        // One half of the field, mirrored to the other: under the bed's foot, through the arch, between the block towers.
        static readonly (float x, float z)[] KingToyHalfPoints =
        {
            (0f, 15f), (0f, 26f), (0f, 33f), (0f, 40f),             // the bed's end, the arch either side
            (-15f, 15f), (15f, 15f), (-22f, 14f), (22f, 14f),       // beside the bed
            (-16f, 26f), (16f, 26f), (-28f, 30f), (28f, 30f),       // between the towers
            (-43f, 30f), (43f, 30f), (-44f, 40f), (44f, 40f), (-24f, 42f), (24f, 42f),
            (-56f, 30f), (56f, 30f), (-55f, 12f), (55f, 12f),       // along the walls
            (-37f, 13f), (37f, 13f),                                // past the rugs
        };

        // ================= The map =================

        void BuildKingToy()
        {
            root = ArenaKit.Root("KingToy");
            var holder = new GameObject("ToyRig");
            holder.transform.SetParent(root, false);
            holder.transform.position = center;
            var rig = holder.AddComponent<KingToyRig>();

            ArenaKit.Box(root, "Floor", At(0f, 0f, -0.5f), new Vector3(HalfX * 2f + 4f, 1f, HalfZ * 2f + 4f), ToyWood, art: "KingToyFloor");
            ToyRoom(rig);
            foreach (float s in new[] { -1f, 1f }) ToyCastle(s);
            ToyBed(rig);
            foreach (float s in new[] { -1f, 1f }) ToyRug(s);
            ToyBlockTowers();
            ToyArch();
            ToyProps(rig);
            ToyTrain(rig);

            // Evening: a low orange sun through the window on the +x wall, the lamps' warmth everywhere else. The dusk colour
            // only shows if a camera ever looks past the walls.
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(new Vector3(20f, -90f, 0f), new Color(1f, 0.67f, 0.42f), 1.05f, new Color(0.42f, 0.29f, 0.25f), 0.0009f,
                    new Color(0.14f, 0.12f, 0.22f), new Color(0.62f, 0.5f, 0.56f), new Color(1f, 0.76f, 0.54f), new Color(0.52f, 0.36f, 0.26f), 1f);
        }

        // ================= The room =================

        // Its walls, skirting 2 cm behind these solids' faces, and a ceiling. They take no sun's shadow: the light comes in
        // through them, as if by the window.
        void ToyRoom(KingToyRig rig)
        {
            const float thick = 2f;
            float height = ToyRoomTop + thick;
            foreach (float s in new[] { -1f, 1f })
            {
                ToySolid("RoomWall", At(s * (HalfX + thick * 0.5f), 0f, height * 0.5f), new Vector3(thick, height, (HalfZ + thick) * 2f));
                ToySolid("RoomWall", At(0f, s * (HalfZ + thick * 0.5f), height * 0.5f), new Vector3((HalfX + thick) * 2f, height, thick));
            }
            ToySolid("Ceiling", At(0f, 0f, ToyRoomTop + thick * 0.5f), new Vector3((HalfX + thick) * 2f, thick, (HalfZ + thick) * 2f));

            ToyNoShadow(ToyProp("Room", At(0f, 0f, 22f), new Vector3(121.2f, 44f, 171.2f), "KingToyRoom"));

            // The curtains either side of the window, on a hinge at the rod.
            foreach (float s in new[] { -1f, 1f })
            {
                if (!ArenaKit.HasModel("KingToyCurtain")) continue;
                var hinge = new GameObject("CurtainHinge").transform;
                hinge.SetParent(root, false);
                hinge.position = At(59.7f, s * 25.1f, 41.6f);
                var cloth = ArenaKit.Box(hinge, "Curtain", hinge.position + new Vector3(-0.5f, -13f, 0f), new Vector3(1f, 26f, 10f), ToyCloth, collider: false, art: "KingToyCurtain");
                ToyNoShadow(cloth);
                rig.AddCurtain(hinge, s);
            }
        }

        // ================= The castle: the same footprint as ever, in plastic =================

        void ToyCastle(float s)
        {
            float front = s * (HalfZ - 23f), back = s * HalfZ;
            // The model is made for +z: its front wall 72 - 10 = 62 out. Mavi's stands as made, Kırmızı's turned half round.
            var turn = s < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            ToyProp("Castle", At(0f, s * 71.74f, 12f), new Vector3(47.2f, 24f, 26.68f), s < 0f ? "KingToyCastleRed" : "KingToyCastleBlue", turn);

            foreach (float sx in new[] { -1f, 1f })
            {
                ToySolid("CastleWall", At(sx * 20f, s * 74.5f, 3.5f), new Vector3(1.5f, 7f, 21f));
                ToySolid("CastleWall", At(sx * 12.5f, front, 3.5f), new Vector3(9f, 7f, 1.5f));
                ToySolid("GatePost", At(sx * 7.5f, front, 4.5f), new Vector3(1f, 9f, 2.1f));
                ToySolidRound("Tower", At(sx * 20f, front, 6f), 6f, 12f);
            }

            var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -s));
            string banner = s < 0f ? "KingBannerRed" : "KingBannerBlue";
            Color color = s < 0f ? (Color)Red : Blue;
            foreach (float x in new[] { -10f, 10f })
                ArenaKit.Box(root, "Banner", At(x, front - s * 0.9f, 3.5f), new Vector3(2f, 4f, 0.2f), color, facing, collider: false, art: banner);
            ArenaKit.Box(root, "Throne", At(0f, back - s * 4f, 1.25f), new Vector3(3f, 2.5f, 2f), Gold, facing, art: "KingThrone");
        }

        // ================= The bed bridge =================

        // Legs at the corners only, the whole field's road clear under it (the train's too), the mobile turning over it.
        void ToyBed(KingToyRig rig)
        {
            ToyProp("Bed", At(0f, 0f, ToyBedTop * 0.5f), new Vector3(24f, ToyBedTop, 30f), "KingToyBed");
            float height = ToyBedTop - ToyBedClear;
            ToySolid("BedTop", At(0f, 0f, ToyBedClear + height * 0.5f), new Vector3(24f, height, 30f));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    ToySolidRound("BedLeg", At(sx * 10.5f, sz * 13.5f, ToyBedClear * 0.5f), 1.4f, ToyBedClear);

            if (!ArenaKit.HasModel("KingToyMobile")) return;
            // Its rod's top pokes through the ceiling. It turns about the rod; the model's box is off to one side of it.
            var hinge = new GameObject("MobileHinge").transform;
            hinge.SetParent(root, false);
            hinge.position = At(0f, 0f, 22.1f);
            var mobile = ArenaKit.Box(hinge, "Mobile", hinge.position + new Vector3(1.05f, 11.071f, 0f), new Vector3(29.037f, 21.859f, 32.2f), ToyPlastic, collider: false, art: "KingToyMobile");
            SurfaceLibrary.AttachToObject(mobile);
            rig.AddSpinner(hinge, 11f);
        }

        // ================= The rugs: raised edges to bump over, a block in the middle =================

        void ToyRug(float s)
        {
            float x = s * ToyRugX;
            ToyNoShadow(ArenaKit.Box(root, "Rug", At(x, 0f, 0.125f), new Vector3(ToyRugHalfX * 2f, 0.25f, ToyRugHalfZ * 2f), ToyCloth, collider: false, art: "KingToyRug"));

            // The rim's arc, 1.5 m wide and 0.25 high with its crest 0.75 in, is the top of a round bar 1.25 m in radius, its
            // axis 1 m under the floor.
            const float radius = 1.25f, axis = -1f, crest = 0.75f;
            foreach (float side in new[] { -1f, 1f })
            {
                ToyRimBar(At(x, side * (ToyRugHalfZ - crest), axis), 0, ToyRugHalfX * 2f - crest * 2f, radius);
                ToyRimBar(At(x + side * (ToyRugHalfX - crest), 0f, axis), 2, ToyRugHalfZ * 2f - crest * 2f, radius);
            }
            // Inside the rim a floor as high as the rug's layers. It starts under the rim's slope, where that is still higher.
            const float inset = 1.2f;
            ToySolid("RugFloor", At(x, 0f, ToyRugFloorTop - 0.5f), new Vector3((ToyRugHalfX - inset) * 2f, 1f, (ToyRugHalfZ - inset) * 2f));

            // The block on the middle stands on that floor, through the medallion.
            ToyBlock(x, 0f, 0, 2, 12f, ToyRugFloorTop);
            ToyBlock(x, 0f, 1, 1, -6f, ToyRugFloorTop);
        }

        void ToyRimBar(Vector3 at, int direction, float between, float radius)
        {
            var bar = new GameObject("RugRim");
            bar.transform.SetParent(root, false);
            bar.transform.position = at;
            var capsule = bar.AddComponent<CapsuleCollider>();
            capsule.direction = direction;
            capsule.radius = radius;
            capsule.height = between + radius * 2f;
        }

        // ================= Building blocks =================

        // A block of 2 x 2 x 2 in a stack, turned a little (so no two sides are ever in one plane). tier 0 stands on baseY.
        void ToyBlock(float x, float z, int tier, int colour, float turn, float baseY = 0f)
        {
            int c = Mathf.Abs(colour) % ToyBlocks.Length;
            ArenaKit.Box(root, "Block", At(x, z, baseY + tier * ToyTier + 1f - ToySink), new Vector3(2f, 2f, 2f), ToyBlockColors[c], Quaternion.Euler(0f, turn, 0f), art: ToyBlocks[c]);
        }

        void ToyStack(float x, float z, int tiers, int colour)
        {
            for (int k = 0; k < tiers; k++)
                ToyBlock(x, z, k, colour + k, ToyTurn(x, z, k));
        }

        // How far a block is turned: never more than 8 degrees, so a stack's solids stay within 1.15 m of its axis (the bots'
        // road points were checked against that).
        static float ToyTurn(float x, float z, int k) => Mathf.Repeat(Mathf.Abs(x * 7f + z * 13f) + k * 5.3f, 16f) - 8f;

        // Blocks side by side along x, 2.3 m apart (turned as far as they go, their corners still miss), each its own height.
        void ToyRow(float x, float z, int colour, params int[] tiers)
        {
            for (int i = 0; i < tiers.Length; i++)
                ToyStack(x + (i - (tiers.Length - 1) * 0.5f) * 2.3f, z, tiers[i], colour + i);
        }

        void ToyBlockTowers()
        {
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    int c = (sx > 0f ? 0 : 1) + (sz > 0f ? 0 : 2);
                    ToyStack(sx * 11f, sz * 22f, 4, c);                 // beside the bed's ends: a king's cover
                    ToyRow(sx * 21f, sz * 33f, c + 1, 2, 3, 2);         // a wall each side of the arch
                    ToyStack(sx * 37f, sz * 33.5f, 5, c + 2);           // the tall one, seen from anywhere
                    ToyRow(sx * 50f, sz * 34f, c + 3, 3, 2);
                    ToyRow(sx * 30f, sz * 46f, c, 1, 2, 1);             // low, in front of the castle's flank
                    // A heap in the corner beside the castle.
                    ToyStack(sx * 30.85f, sz * 69.85f, 3, c + 1);
                    ToyStack(sx * 33.15f, sz * 69.85f, 2, c + 2);
                    ToyStack(sx * 30.85f, sz * 72.15f, 2, c + 3);
                    ToyStack(sx * 33.15f, sz * 72.15f, 1, c);
                }
        }

        // The arch on the middle line, in front of each castle: two stacks and a long bar over the road, 7 m wide and 6 high.
        void ToyArch()
        {
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -4.6f, 4.6f })
                    for (int k = 0; k < 3; k++)
                        ToyBlock(x, s * 33f, k, k + (x > 0f ? 0 : 1), (k - 1) * 4f);
                ArenaKit.Box(root, "ArchBar", At(0f, s * 33f, 3f * ToyTier + 0.5f), new Vector3(11f, 1f, 2.424f), ToyCloth, art: "KingToyPlank");
            }
        }

        // ================= What else is on the floor =================

        void ToyProps(KingToyRig rig)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                // A floor lamp in a far corner of each half. The shade (8 m round) stays inside the room; only the foot is solid.
                Vector3 lamp = At(s * 51f, -s * 76f);
                ToyProp("Lamp", lamp + Vector3.up * (17.8f - ToySink), new Vector3(16f, 35.6f, 16f), "KingToyLamp");
                ToySolidRound("LampFoot", lamp + Vector3.up, 6f, 2f);
                ToyLamp(lamp + Vector3.up * 27f, 95f, 3.2f);

                // A teddy sitting against each flank, looking at the field.
                Vector3 teddy = At(s * 55f, s * 60f);
                var look = Quaternion.LookRotation(new Vector3(-s * 55f, 0f, -s * 60f));
                ToyProp("Teddy", teddy + look * new Vector3(0f, 5.5f - ToySink, 0.537f), new Vector3(8.7f, 11f, 7.073f), "KingToyTeddy", look);
                ToySolidRound("TeddyBody", teddy + Vector3.up * 4.5f, 7.6f, 9f);
                foreach (float side in new[] { -1f, 1f })
                    ToySolidRound("TeddyFoot", teddy + look * new Vector3(side * 2.4f, 1.05f, 2.4f), 2.5f, 2.1f);

                // Picture books in a pile on the other flank.
                ArenaKit.Box(root, "Books", At(-s * 55f + 0.006f, s * 60f, 3.026f - ToySink), new Vector3(9.812f, 6.052f, 13.6f), ToyCloth, art: "KingToyBooks");

                // A spinning top, its waist solid, its rim over the cars' heads.
                if (ArenaKit.HasModel("KingToyTop"))
                {
                    Vector3 tip = At(s * 38f, s * 42f);
                    var hinge = new GameObject("TopHinge").transform;
                    hinge.SetParent(root, false);
                    hinge.position = tip;
                    var top = ArenaKit.Box(hinge, "Top", tip + Vector3.up * 2.5f, new Vector3(5f, 5f, 5f), ToyCloth, collider: false, art: "KingToyTop");
                    SurfaceLibrary.AttachToObject(top);
                    rig.AddTop(hinge, 300f * s);
                }
                ToySolidRound("TopSolid", At(s * 38f, s * 42f, 2.5f), 3.4f, 5f);
            }
            // A little of the lamps' light over the middle of the room, which is far from both.
            ToyLamp(At(0f, 0f, 30f), 80f, 1.6f);
        }

        void ToyLamp(Vector3 at, float range, float level)
        {
            var glow = new GameObject("ToyLampLight");
            glow.transform.SetParent(root, false);
            glow.transform.position = at;
            var light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.5f);
            light.range = range;
            light.intensity = level;
            light.shadows = LightShadows.None;
        }

        // ================= The train =================

        // The track is only looks: low enough to drive over. The engine and its two wagons are one kinematic body each, as
        // long and wide as their models, riding on the rails' top.
        void ToyTrain(KingToyRig rig)
        {
            ToyNoShadow(ToyProp("Track", At(0f, -0.002f, 0.0775f), new Vector3(110.991f, 0.155f, 46.965f), "KingToyTrack"));

            var engine = ToyCarriage("Engine", new Vector3(2f, 2f, 10f), ToyGreen, "KingToyTrain");
            rig.AddCarriage(engine, 0f, 3.3f, 1f);
            rig.AddCarriage(ToyCarriage("Wagon", new Vector3(2f, 1.9f, 6f), ToyCloth, "KingToyWagonA"), 8.5f, 2f, 0.95f);
            rig.AddCarriage(ToyCarriage("Wagon", new Vector3(2f, 1.9f, 6f), ToyCloth, "KingToyWagonB"), 15f, 2f, 0.95f);

            if (!ArenaKit.HasModel("KingToyPuff")) return;
            var steam = new GameObject("Steam").transform;
            steam.SetParent(root, false);
            rig.SetFunnel(engine.transform, new Vector3(0f, 1.1f, 3f));
            for (int i = 0; i < KingToyRig.Puffs; i++)
            {
                var puff = ArenaKit.Box(steam, "Puff", At(0f, 0f, -5f), Vector3.one, ToyPlastic, collider: false, art: "KingToyPuff");
                ToyNoShadow(puff);
                SurfaceLibrary.AttachToObject(puff);
                rig.AddPuff(puff.transform);
            }
        }

        Rigidbody ToyCarriage(string name, Vector3 size, Color color, string art)
        {
            var shape = ArenaKit.Box(root, name, At(0f, 0f, size.y * 0.5f), size, color, art: art);
            SurfaceLibrary.AttachToObject(shape);
            var body = shape.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return body;
        }

        // ================= Helpers =================

        // A piece that is only looks, left out if its model is missing (a plain box this size would hide half the room).
        GameObject ToyProp(string name, Vector3 at, Vector3 size, string art, Quaternion? turn = null)
        {
            if (!ArenaKit.HasModel(art)) return null;
            return ArenaKit.Box(root, name, at, size, ToyPlastic, turn, collider: false, art: art);
        }

        void ToySolid(string name, Vector3 at, Vector3 size)
        {
            var solid = new GameObject(name);
            solid.transform.SetParent(root, false);
            solid.transform.position = at;
            solid.AddComponent<BoxCollider>().size = size;
        }

        // A round solid with no art: the primitive cylinder as a convex collider, unseen (a capsule would let a car under its
        // rounded foot, a box would stick out at the corners).
        void ToySolidRound(string name, Vector3 at, float diameter, float height)
        {
            var round = ArenaKit.Cylinder(root, name, at, diameter, height, ToyPlastic);
            round.GetComponent<Renderer>().enabled = false;
            var solid = round.AddComponent<MeshCollider>();
            solid.sharedMesh = round.GetComponent<MeshFilter>().sharedMesh;
            solid.convex = true;
        }

        static void ToyNoShadow(GameObject shape)
        {
            if (!shape) return;
            foreach (var r in shape.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
