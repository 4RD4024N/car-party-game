using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The disco's layout: the same ten by ten cells turned 45 degrees into a diamond, with 0.4 m seams between them, a
    /// DJ booth at the +z tip, light towers with speaker stacks at the other three, a truss cross carrying the mirror
    /// ball, and a second, huge dance floor far below the kill line inside the club's walls.
    /// Logic stays a 10 x 10 grid: only the world place of a cell changes (<see cref="DiamondCellCenter"/>,
    /// <see cref="DiamondCellAt"/>). Falling off is the game: the booth and the towers are sheer invisible blocks (no
    /// ledge a car could stay on) running down past the fall line, so a car thrown at one drops and is out.
    /// </summary>
    public partial class NumberFloorMode
    {
        const float DiamondGap = 0.4f;
        static readonly Quaternion DiamondTurn = Quaternion.Euler(0f, 45f, 0f);

        // The cells keep their 4.92 m (their model's size), so one cell to the next is 5.32 m.
        float DiamondCellWidth => cellSize - 0.08f;
        float DiamondPitch => DiamondCellWidth + DiamondGap;
        float DiamondHalf => cellsPerSide * DiamondPitch * 0.5f;

        /// <summary>The world place of cell (x, z) of the logical grid, on the floor's top.</summary>
        Vector3 DiamondCellPosition(int x, int z) =>
            center + DiamondTurn * new Vector3((x + 0.5f) * DiamondPitch - DiamondHalf, 0f, (z + 0.5f) * DiamondPitch - DiamondHalf);

        Vector3 DiamondCellCenter(int index) => DiamondCellPosition(index % cellsPerSide, index / cellsPerSide);

        /// <summary>The cell a world point is over or nearest to (a point in a seam goes to one of the two beside it).</summary>
        int DiamondCellAt(Vector3 position)
        {
            Vector3 local = Quaternion.Inverse(DiamondTurn) * (position - center);
            int x = Mathf.Clamp(Mathf.FloorToInt((local.x + DiamondHalf) / DiamondPitch), 0, cellsPerSide - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((local.z + DiamondHalf) / DiamondPitch), 0, cellsPerSide - 1);
            return z * cellsPerSide + x;
        }

        /// <summary>Over the diamond (its seams too), not past its edge.</summary>
        bool DiamondOnFloor(Vector3 position)
        {
            Vector3 local = Quaternion.Inverse(DiamondTurn) * (position - center);
            return Mathf.Abs(local.x) < DiamondHalf && Mathf.Abs(local.z) < DiamondHalf;
        }

        void DiamondDisco()
        {
            DiamondSeamBeds();

            float half = DiamondHalf;
            float tip = (half - DiamondGap * 0.5f) * Mathf.Sqrt(2f); // the corner of the last cell, from the middle
            var dark = new Color(0.12f, 0.12f, 0.14f);

            // ---- The seams and the rim: neon under the gaps and a glowing kerb round the edge, all without colliders ----
            var pink = new Color(1f, 0.17f, 0.84f);
            var cyan = new Color(0.13f, 0.9f, 1f);
            var neonPink = Glow(pink, 3f);
            var neonCyan = Glow(cyan, 3f);
            float length = half * 2f - DiamondGap;
            for (int k = 1; k < cellsPerSide; k++)
            {
                float at = -half + k * DiamondPitch;
                // Two heights: where the lines cross they share no plane.
                DiamondNeon("Seam", new Vector3(at, -1.1f, 0f), new Vector3(0.2f, 0.05f, length), neonPink);
                DiamondNeon("Seam", new Vector3(0f, -1.17f, at), new Vector3(length, 0.05f, 0.2f), neonCyan);
            }
            float kerb = length * 0.5f + 0.2f + 0.125f;
            for (int s = -1; s <= 1; s += 2)
            {
                // A pinwheel: the long pair runs past the corners, the short pair stops short of them, so none overlap.
                DiamondNeon("Kerb", new Vector3(s * kerb, -0.36f, 0f), new Vector3(0.25f, 0.1f, length + 0.9f), neonCyan);
                DiamondNeon("Kerb", new Vector3(0f, -0.36f, s * kerb), new Vector3(length, 0.1f, 0.25f), neonPink);
            }

            // ---- The DJ booth at the +z tip, its front to the floor ----
            float boothDepth = 8.5f;
            float boothZ = tip + 5.2f + boothDepth * 0.5f;
            Prop("DjBooth", center + new Vector3(0f, -9f, boothZ), new Vector3(23.22f, 36.49f, boothDepth), dark, 180f, "NumberDiamondDjBooth");
            DiamondBlock("DjBoothBlock", center + new Vector3(0f, 1.5f, boothZ), new Vector3(23.4f, 21f, boothDepth), 0f);

            // The DJ on the riser (its top at y = 0.4): a root at the feet, turned to the floor, that bobs to the beat.
            var djRoot = new GameObject("Dj").transform;
            djRoot.SetParent(root, false);
            djRoot.SetPositionAndRotation(center + new Vector3(0f, 0.39f, boothZ - 0.2f), Quaternion.Euler(0f, 180f, 0f));
            // The model's bounds are not centred on its feet: (-0.06, 0.24) in its own x and y.
            Vector3 djBox = djRoot.TransformPoint(new Vector3(-0.06f, 1.6f, 0.24f));
            var djBody = ArenaKit.Box(djRoot, "DjBody", djBox, new Vector3(1.97f, 3.2f, 1.08f), dark, djRoot.rotation, collider: false, art: "NumberDiamondDj");
            if (!ArenaKit.HasModel("NumberDiamondDj")) djBody.SetActive(false);
            var armPivot = new GameObject("DjArmPivot").transform;
            armPivot.SetParent(djRoot, false);
            armPivot.localPosition = new Vector3(0.72f, 2.32f, 0f);
            var djArm = ArenaKit.Box(armPivot, "DjArm", armPivot.position + Vector3.up * 0.75f, new Vector3(0.34f, 1.5f, 0.3f), dark, armPivot.rotation, collider: false,
                art: "NumberDiamondDjArm");
            if (!ArenaKit.HasModel("NumberDiamondDjArm")) djArm.SetActive(false);

            // The equaliser in front of the LED wall (see NumberDiamondRig).
            var barColours = new[] { pink, new Color(0.48f, 0.24f, 1f), cyan };
            var barMaterials = new Material[barColours.Length];
            for (int i = 0; i < barColours.Length; i++) barMaterials[i] = Glow(barColours[i], 2.4f);
            var bars = new Transform[16];
            float barY = 0.42f;
            for (int i = 0; i < bars.Length; i++)
            {
                var bar = ArenaKit.Box(root, "EqBar", center + new Vector3(-9f + i * 1.2f, barY + 0.5f, boothZ + 2.2f), new Vector3(0.85f, 1f, 0.18f), Color.white, collider: false);
                var look = bar.GetComponent<Renderer>();
                look.sharedMaterial = barMaterials[i % barMaterials.Length];
                look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bars[i] = bar.transform;
            }

            // ---- The light towers at the other three tips: a deck with two speaker stacks, a mast, the lamp heads ----
            const float towerAt = 52f;
            foreach (var dir in new[] { Vector3.right, Vector3.left, Vector3.back })
            {
                float faceFloor = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
                var turn = Quaternion.Euler(0f, faceFloor, 0f);
                Vector3 foot = center + dir * towerAt;
                Prop("Tower", foot + Vector3.down * 9f, new Vector3(11.12f, 37.71f, 6f), dark, faceFloor, "NumberDiamondTower");
                DiamondBlock("TowerBlock", foot + Vector3.up * 0.5f, new Vector3(11.4f, 19f, 6.2f), faceFloor);
                // The speaker model's cones are on its Blender -Y: its back (local +Z) goes away from the floor.
                float speakerYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                for (int s = -1; s <= 1; s += 2)
                    Prop("Speaker", foot + turn * new Vector3(s * 3.6f, -0.61f, -0.4f), new Vector3(3f, 5f, 3f), dark, speakerYaw, "NumberDiscoSpeaker");
            }

            // ---- The truss cross, the mirror ball on its cable, the spotlights and their beams ----
            Prop("Cross", center + Vector3.up * 26f, new Vector3(1.2f, 1.2f, 104f), dark, 0f, "NumberDiamondCross");
            Prop("Cross", center + Vector3.up * 27f, new Vector3(1.2f, 1.2f, 104f), dark, 90f, "NumberDiamondCross");
            var cable = ArenaKit.Box(root, "BallCable", center + Vector3.up * 24.9f, new Vector3(0.14f, 2.8f, 0.14f), new Color(0.23f, 0.24f, 0.26f), collider: false);
            cable.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            discoBall = Prop("DiscoBall", center + Vector3.up * 17.5f, new Vector3(6f, 6f, 6f), new Color(0.8f, 0.8f, 0.85f), 0f, "NumberDiscoBall").transform;

            var beamMesh = DiamondBeamMesh(62f, 6f, 14);
            var lampPlaces = new[]
            {
                center + new Vector3(towerAt - 2.4f, 18.8f, 0f), center + new Vector3(-towerAt + 2.4f, 18.8f, 0f),
                center + new Vector3(0f, 18.8f, -towerAt + 2.4f), center + new Vector3(0f, 25f, boothZ + 3f),
            };
            var colours = new[] { new Color(1f, 0.2f, 0.8f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.5f, 0.3f, 1f) };
            for (int k = 0; k < lampPlaces.Length; k++)
            {
                var spot = new GameObject("Spotlight").AddComponent<Light>();
                spot.transform.SetParent(root, false);
                spot.transform.position = lampPlaces[k];
                spot.transform.rotation = Quaternion.LookRotation(center - lampPlaces[k]);
                spot.type = LightType.Spot;
                spot.spotAngle = 30f;
                spot.innerSpotAngle = 12f;
                spot.range = 110f; // further off than the old square's lamps: stronger, for the same pool on the floor
                spot.intensity = 1500f;
                spot.color = colours[k];
                spot.shadows = LightShadows.None;
                spotlights.Add(spot.transform); // swept in LateUpdate, with the beam on it

                var beam = new GameObject("SpotBeam");
                beam.transform.SetParent(spot.transform, false);
                beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
                var beamLook = beam.AddComponent<MeshRenderer>();
                var beamColour = colours[k];
                beamColour.a = 0.07f;
                var beamMaterial = Glow(beamColour, 1.5f);
                beamMaterial.SetFloat("_Cull", 0f);
                beamLook.sharedMaterial = beamMaterial;
                beamLook.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                beamLook.receiveShadows = false;
            }

            // ---- The club: the second dance floor down below and the ring of walls with their balconies ----
            Prop("PitFloor", center + Vector3.down * 9.4f, new Vector3(240f, 0.5f, 240f), new Color(0.06f, 0.03f, 0.1f), 0f, "NumberDiamondPit");
            const int walls = 16;
            for (int i = 0; i < walls; i++)
            {
                float a = (i + 0.5f) / walls * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Prop("HallWall", center + dir * 112f + Vector3.down * 10f, new Vector3(45.6f, 52f, 3.24f), new Color(0.14f, 0.12f, 0.31f),
                    Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg, "NumberDiamondHallWall");
            }

            // ---- The beat, and the air: a clear violet night in a club open to the sky ----
            var rig = new GameObject("NumberDiamondRig").AddComponent<NumberDiamondRig>();
            rig.transform.SetParent(root, false);
            rig.Init(djRoot, armPivot, bars, center.y + barY, barMaterials, barColours, neonPink, pink, neonCyan, cyan, beamMesh, NumberColors);

            Air(new Vector3(58f, 200f, 0f), new Color(0.62f, 0.55f, 0.95f), 0.5f, new Color(0.09f, 0.04f, 0.16f), 0.0045f,
                new Color(0.05f, 0.025f, 0.11f), new Color(0.38f, 0.26f, 0.6f), new Color(0.42f, 0.25f, 0.5f), new Color(0.14f, 0.09f, 0.2f), 1.05f);
        }

        // Under each cell's top and a touch wider than the cell, reaching to the middle of the seam all round: a second
        // collider on the cell, so it goes with the cell. A wheel dips 30 cm into a seam and the car jolts over it; the bots'
        // and the wheels' rays down find ground there instead of taking every seam for a hole (BotDriver.Ground).
        void DiamondSeamBeds()
        {
            float across = DiamondPitch / DiamondCellWidth; // the cell's own scale is its width
            foreach (var cell in cellObjects)
            {
                if (!cell) continue;
                var bed = cell.AddComponent<BoxCollider>();
                bed.center = new Vector3(0f, 0.15f, 0f); // the cell's middle is 0.5 under its top: this is 0.35 under it
                bed.size = new Vector3(across, 0.1f, across);
            }
        }

        // A strip of neon laid out in the diamond's own axes, relative to its middle.
        void DiamondNeon(string name, Vector3 local, Vector3 size, Material material)
        {
            var strip = ArenaKit.Box(root, name, center + DiamondTurn * local, size, Color.white, DiamondTurn, collider: false);
            var look = strip.GetComponent<Renderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // An invisible sheer block: a car driven off the tip bumps it and drops. Its top is well out of reach and its foot
        // under the fall line, so no car can come to rest on or under it.
        void DiamondBlock(string name, Vector3 at, Vector3 size, float yaw)
        {
            var block = ArenaKit.Box(root, name, at, size, Color.black, Quaternion.Euler(0f, yaw, 0f));
            block.GetComponent<Renderer>().enabled = false;
        }

        // An open cone from its tip at the origin along +Z, dimming towards the wide end (where the shader takes vertex colours).
        static Mesh DiamondBeamMesh(float length, float radius, int sides)
        {
            var vertices = new Vector3[sides * 3];
            var tints = new Color[vertices.Length];
            var triangles = new int[sides * 3];
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f, b = (i + 1) / (float)sides * Mathf.PI * 2f;
                vertices[i * 3] = Vector3.zero;
                vertices[i * 3 + 1] = new Vector3(Mathf.Cos(b) * radius, Mathf.Sin(b) * radius, length);
                vertices[i * 3 + 2] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, length);
                tints[i * 3] = Color.white;
                tints[i * 3 + 1] = tints[i * 3 + 2] = new Color(1f, 1f, 1f, 0.2f);
                triangles[i * 3] = i * 3;
                triangles[i * 3 + 1] = i * 3 + 1;
                triangles[i * 3 + 2] = i * 3 + 2;
            }
            var mesh = new Mesh { name = "DiamondBeam", vertices = vertices, colors = tints, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
