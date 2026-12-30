using System.Collections.Generic;
using CarParty.Impact;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    // The model: PrizeWheel.fbx's parts set together, a spoke between every two slices, and the slices themselves, one for each
    // car a player can drive. They say nothing of the cars: what comes up is a surprise. Seen from the front one looks along +z, x to
    // the right. Measures are prize_wheel.py's.
    public partial class PrizeWheel
    {
        // the wheel and its stand are this much larger than the numbers they are drawn with (prize_wheel.py SIZE)
        const float Size = 1.6f;
        const float CentreY = 5.2f * Size, TyreRadius = 3.785f * Size, TyreHalf = 0.72f * Size;
        const float HubRadius = 0.58f * Size, RimRadius = 2.78f * Size, HubFace = -0.14f * Size, RimFace = -0.4f * Size;
        const float PadZ = -2.065f, SpringSeat = -1.19f, SpringLength = 0.54f;
        static readonly Vector3 PinAt = new(0f, CentreY + 3.66f * Size, -0.98f * Size), BeaconAt = new(0f, CentreY + 4.39f * Size, 0f), BoardAt = new(5.8f, 0f, -1.9f);
        const float BoardYaw = 14f, WordWidth = 1.95f, WordHeight = 0.8f;
        static readonly Vector3 WordAt = new(0f, 0.97f, PadZ - 0.02f);

        static readonly Color Cream = Hex(0xF1EBDC), Amber = Hex(0xF7C52E), LampOff = Hex(0x7A3A08), LampOn = Hex(0xFFA11F);

        // enamel paints, light and dark by turns
        static readonly Color[] SliceColours =
        {
            Hex(0xC8372A), Hex(0xEFE4CB), Hex(0x2B4F9E), Hex(0xE6AE2E), Hex(0x2C7A4B), Hex(0xE57A25), Hex(0x63B4D6), Hex(0x6A3C80), Hex(0x9DAE3C),
            Hex(0x2A9A92), Hex(0x8A4B2C), Hex(0xE29AB0),
        };

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
        static MaterialPropertyBlock block;

        Transform disc, pointer, button;
        readonly List<Transform> springs = new();
        Renderer pad, beacon;
        TextMesh boardHead, boardLine, buttonWord;
        readonly List<Mesh> meshes = new();

        /// <summary>A slice for each car a player can drive, the ones open from the start too.</summary>
        static int Slices
        {
            get
            {
                var look = PrizeWheelLook.Instance;
                int cars = 0;
                if (look && look.cars)
                    for (int i = 0; i < look.cars.Count; i++) if (look.cars.IsSelectable(i)) cars++;
                return Mathf.Max(cars, WheelTickets.Cars.Length);
            }
        }

        // the paints over and over; the last slice, beside the first, never wears the first one's
        static int PaintOf(int slice, int of)
        {
            int paint = slice % SliceColours.Length;
            return slice > 0 && slice == of - 1 && paint == 0 ? SliceColours.Length / 2 : paint;
        }

        static Color SliceColour(int slice, int of) => SliceColours[PaintOf(slice, of)];

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static Vector3 On(float radius, float clockwise, float z)
        {
            float a = clockwise * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * radius, Mathf.Cos(a) * radius, z);
        }

        static float FaceAt(float radius) => Mathf.Lerp(HubFace, RimFace, Mathf.InverseLerp(HubRadius, RimRadius, radius));

        void Build()
        {
            if (disc) return;
            var look = PrizeWheelLook.Instance;
            if (!look || !look.model)
            {
                Debug.LogError("[PrizeWheel] Resources/PrizeWheelLook is missing: Car Party/Maps/Build Prize Wheel Kit makes it.");
                return;
            }
            slices = Slices;
            Part(look, "Frame", transform);

            disc = Child("Disc", new Vector3(0f, CentreY, 0f));
            Part(look, "Wheel", disc);
            var faces = DrawSlices(slices).Show("Slices", disc, look.enamel, ShadowCastingMode.Off);
            Keep(faces.GetComponent<MeshFilter>().sharedMesh);
            Spokes(look, slices);

            pointer = Child("Pointer", PinAt);
            Part(look, "Flapper", pointer);
            var lamp = Child("Beacon", BeaconAt);
            beacon = Part(look, "Beacon", lamp);

            button = Child("Button", Vector3.zero);
            pad = Part(look, "Pad", button);
            buttonWord = Label(button, "Word", WordAt, Quaternion.identity, Cream);
            if (look.wordFont && look.word)
            {
                buttonWord.font = look.wordFont;
                buttonWord.GetComponent<MeshRenderer>().sharedMaterial = look.word;
            }
            foreach (float x in new[] { -1.16f, 1.16f })
                foreach (float y in new[] { 0.52f, 1.3f })
                {
                    var spring = Child("Spring", new Vector3(x, y, SpringSeat));
                    Part(look, "Spring", spring);
                    springs.Add(spring);
                }

            var board = Child("PitBoard", BoardAt);
            board.localRotation = Quaternion.Euler(0f, BoardYaw, 0f);
            Part(look, "Board", board);
            boardHead = Label(board, "Head", new Vector3(0f, 3.63f, -0.2f), Quaternion.identity, Cream);
            boardLine = Label(board, "Line", new Vector3(0f, 2.63f, -0.2f), Quaternion.identity, Amber);

            BuildColliders();
            PaintRunUp();
            BuildLods();
            language = null;
            Look();
        }

        // a part of the model where its pivot belongs; its front, +z as imported, turned to face the cars
        static Renderer Part(PrizeWheelLook look, string name, Transform parent)
        {
            var source = look.model.transform.Find(name);
            if (!source) return null;
            var part = Instantiate(source.gameObject, parent, false);
            part.name = name;
            part.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            return part.GetComponent<Renderer>();
        }

        void Spokes(PrizeWheelLook look, int slices)
        {
            var source = look.model.transform.Find("Spoke");
            if (!source) return;
            var mesh = source.GetComponent<MeshFilter>().sharedMesh;
            var paints = new CombineInstance[mesh.subMeshCount];
            for (int m = 0; m < paints.Length; m++)
            {
                var copies = new CombineInstance[slices];
                for (int i = 0; i < slices; i++)
                    copies[i] = new CombineInstance
                    {
                        mesh = mesh, subMeshIndex = m,
                        transform = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -(i + 0.5f) * 360f / slices) * Quaternion.Euler(0f, 180f, 0f)),
                    };
                var one = new Mesh();
                one.CombineMeshes(copies, true, true);
                paints[m] = new CombineInstance { mesh = one };
            }
            var all = new Mesh { name = "Spokes" };
            all.CombineMeshes(paints, false, false);
            all.RecalculateBounds();
            foreach (var paint in paints)
                if (Application.isPlaying) Destroy(paint.mesh);
                else DestroyImmediate(paint.mesh);
            Keep(all);
            var go = new GameObject("Spokes");
            go.transform.SetParent(disc, false);
            go.AddComponent<MeshFilter>().sharedMesh = all;
            go.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        }

        // a shallow dish of paint, a thin line of cream round each colour's outer end
        static RaceGateKit.Sketch DrawSlices(int slices)
        {
            var s = new RaceGateKit.Sketch();
            float step = 360f / slices;
            int cuts = Mathf.Max(1, Mathf.CeilToInt(step / 6f));
            for (int i = 0; i < slices; i++)
            {
                Color colour = SliceColour(i, slices), line = PaintOf(i, slices) == 1 ? SliceColours[0] : Cream;
                for (int c = 0; c < cuts; c++)
                {
                    float a = (i - 0.5f + c / (float)cuts) * step, b = (i - 0.5f + (c + 1f) / cuts) * step;
                    Vector3 lean = On(-(HubFace - RimFace) / (RimRadius - HubRadius), (a + b) * 0.5f, -1f).normalized;
                    void Band(float r0, float r1, Color paint) =>
                        s.Quad(On(r0, a, FaceAt(r0)), On(r1, a, FaceAt(r1)), On(r1, b, FaceAt(r1)), On(r0, b, FaceAt(r0)), lean, paint, 0.12f);
                    Band(HubRadius, 2.5f * Size, colour);
                    Band(2.5f * Size, 2.545f * Size, line);
                    Band(2.545f * Size, RimRadius, colour);
                }
            }
            return s;
        }

        void BuildColliders()
        {
            GameObject Box(string name, Vector3 min, Vector3 max, ImpactSurface surface)
            {
                var go = Child("Col_" + name, (min + max) * 0.5f).gameObject;
                go.AddComponent<BoxCollider>().size = max - min;
                ImpactSurfaceTag.Set(go, surface);
                return go;
            }
            void Beam(string name, Vector3 a, Vector3 b, float thick)
            {
                var go = Child("Col_" + name, (a + b) * 0.5f);
                go.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                go.gameObject.AddComponent<BoxCollider>().size = new Vector3(thick, (b - a).magnitude, thick);
                ImpactSurfaceTag.Set(go.gameObject, ImpactSurface.MetalBarrier);
            }
            var hit = Box("Button", new Vector3(-1.5f, 0.1f, PadZ), new Vector3(1.5f, 1.8f, -1.7f), ImpactSurface.Rubber);
            hit.AddComponent<PrizeWheelButton>().Hit += ButtonHit;
            Box("Seat", new Vector3(-1.45f, 0f, -1.7f), new Vector3(1.45f, 1.66f, -0.4f), ImpactSurface.MetalBarrier);
            foreach (int side in new[] { -1, 1 })
            {
                Beam("Leg", new Vector3(side * 0.22f, 5.45f, 0.98f) * Size, new Vector3(side * 3f, 0f, 0.98f) * Size, 0.36f * Size);
                Beam("BackLeg", new Vector3(side * 0.2f, 4.85f, 1.1f) * Size, new Vector3(side * 1.9f, 0f, 3.3f) * Size, 0.26f * Size);
            }
            Beam("Cross", new Vector3(-2.35f, 1.22f, 0.98f) * Size, new Vector3(2.35f, 1.22f, 0.98f) * Size, 0.26f * Size);
            Beam("BoardPost", BoardAt, BoardAt + Vector3.up * 3.9f, 0.24f);
            var turn = Quaternion.Euler(0f, BoardYaw, 0f);
            Beam("BoardPanel", BoardAt + turn * new Vector3(-1.3f, 3f, -0.12f), BoardAt + turn * new Vector3(1.3f, 3f, -0.12f), 0.2f);

            // the wheel, for what flies into it; it does not turn, so nothing is flung off
            const int sides = 14;
            var points = new Vector3[sides * 2];
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                points[i] = On(TyreRadius, i * 360f / sides, -TyreHalf);
                points[sides + i] = On(TyreRadius, i * 360f / sides, TyreHalf);
                int k = (i + 1) % sides;
                triangles.AddRange(new[] { i, k, sides + i, k, sides + k, sides + i });
                if (i > 1) triangles.AddRange(new[] { 0, i - 1, i, sides, sides + i, sides + i - 1 });
            }
            var hull = new Mesh { name = "PrizeWheel_Hull", vertices = points, triangles = triangles.ToArray() };
            Keep(hull);
            var wheel = Child("Col_Wheel", new Vector3(0f, CentreY, 0f)).gameObject;
            var collider = wheel.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = hull;
            ImpactSurfaceTag.Set(wheel, ImpactSurface.Rubber);
        }

        // chevrons on the ground into the button
        void PaintRunUp()
        {
            Physics.SyncTransforms();
            var paint = new List<(Vector3, Vector3, Vector3, Vector3, Color)>();
            for (int i = 0; i < 3; i++)
            {
                float tip = PadZ - 1.3f - i * 1.7f;
                foreach (int side in new[] { -1, 1 })
                    paint.Add((new Vector3(0f, 0f, tip), new Vector3(side * 1.5f, 0f, tip - 1.1f), new Vector3(side * 1.5f, 0f, tip - 1.85f), new Vector3(0f, 0f, tip - 0.75f), Amber));
            }
            RaceGateKit.RoadPaint(transform, "RunUp", paint);
            var laid = transform.Find("RunUp");
            if (laid) Keep(laid.GetComponent<MeshFilter>().sharedMesh);
        }

        // the lettering goes first; from across the map all of it
        void BuildLods()
        {
            var all = GetComponentsInChildren<Renderer>(true);
            var plain = System.Array.FindAll(all, r => !r.GetComponent<TextMesh>());
            var lods = gameObject.AddComponent<LODGroup>();
            lods.SetLODs(new[] { new LOD(0.1f, all), new LOD(0.012f, plain) });
            lods.RecalculateBounds();
        }

        Transform Child(string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(transform, false);
            child.localPosition = at;
            return child;
        }

        void Keep(Mesh mesh)
        {
            meshes.Add(mesh);
            if (!Application.isPlaying) mesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
        }

        static TextMesh Label(Transform parent, string name, Vector3 at, Quaternion rotation, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(at, rotation);
            var text = go.AddComponent<TextMesh>();
            var look = RaceGateLook.Instance;
            if (look && look.font) text.font = look.font;
            text.fontSize = 120;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.lineSpacing = 0.8f;
            text.color = colour.linear;
            var renderer = go.GetComponent<MeshRenderer>();
            if (look && look.text) renderer.sharedMaterial = look.text;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return text;
        }

        // capitals are about 0.7 of the font's size and as wide as two thirds of their height
        static void Write(TextMesh text, string words, float height, float width)
        {
            words = (words ?? "").Trim().ToUpper(Loc.Culture);
            if (text.text == words) return;
            text.text = words;
            text.characterSize = Mathf.Min(height, width / (Mathf.Max(1, words.Length) * 0.72f)) / (12f * 0.7f);
        }

        // the button's word as large as its frame lets it, tails and all, and in the middle of it
        void WriteWord(string words)
        {
            words = words.ToUpper(Loc.Culture);
            var font = buttonWord.font;
            int size = buttonWord.fontSize;
            font.RequestCharactersInTexture(words, size);
            float wide = 0f, low = float.MaxValue, high = float.MinValue;
            foreach (char c in words)
            {
                if (!font.GetCharacterInfo(c, out var ink, size)) continue;
                wide += ink.advance;
                low = Mathf.Min(low, ink.minY);
                high = Mathf.Max(high, ink.maxY);
            }
            buttonWord.anchor = TextAnchor.UpperCenter;
            buttonWord.text = words;
            if (wide <= 0f || high <= low) return;
            // a TextMesh draws a pixel of the font a tenth of characterSize large, its first line hung from the font's ascent
            float pixel = Mathf.Min(WordWidth / wide, WordHeight / (high - low));
            buttonWord.characterSize = pixel * 10f;
            float ascent = font.ascent * (float)size / Mathf.Max(1, font.fontSize);
            buttonWord.transform.localPosition = WordAt + Vector3.up * ((ascent - (low + high) * 0.5f) * pixel);
        }

        // the submesh wearing this paint, and no other
        static void Tint(Renderer renderer, string paint, Color colour, float glow = 0f)
        {
            if (!renderer) return;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(BaseColor, colour);
            block.SetColor(Emission, colour.linear * glow);
            var paints = renderer.sharedMaterials;
            for (int i = 0; i < paints.Length; i++)
                if (paints[i] && paints[i].name.EndsWith(paint)) renderer.SetPropertyBlock(block, i);
        }
    }
}
