using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>The number plate: what may be written on it, its mesh, and where it sits on each car.
    /// The letters are cells of one picture (ArtSource/Plates/gen_plate_letters.py), so every plate shares it and a new text only
    /// moves UVs.</summary>
    public static class CarPlate
    {
        public const int MaxLength = 10;
        public const string FrontName = "PlateFront", RearName = "PlateRear";
        /// <summary>Metres, holder included.</summary>
        public const float Width = 0.52f, Height = 0.115f;

        // gen_plate_letters.py: the same order, then an empty cell, the holder's black and the screws' steel
        const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ÇĞİÖŞÜ";
        const int EmptyCell = 42, HolderCell = 43, SteelCell = 44, SheetColumns = 10;
        const float SheetSize = 1024f, CellWide = 100f, CellHigh = 200f;

        // ------------------------------------------------ the text

        /// <summary>Capital letters (Turkish ones too) and digits only, at most ten. <paramref name="turkish"/>: a typed i becomes İ.</summary>
        public static string Clean(string text, bool turkish = false)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var clean = new StringBuilder(MaxLength);
            foreach (char typed in text.Normalize(NormalizationForm.FormC))
            {
                if (clean.Length >= MaxLength) break;
                char c = typed == 'i' ? turkish ? 'İ' : 'I' : typed == 'ı' ? 'I' : char.ToUpperInvariant(typed);
                if (Letters.IndexOf(c) < 0 && c > 127 && !char.IsSurrogate(c))
                {
                    // é as E
                    string parts = c.ToString().Normalize(NormalizationForm.FormD);
                    if (parts.Length > 1 && CharUnicodeInfo.GetUnicodeCategory(parts[1]) == UnicodeCategory.NonSpacingMark) c = parts[0];
                }
                if (Letters.IndexOf(c) >= 0) clean.Append(c);
            }
            return clean.ToString();
        }

        /// <summary>What the plate shows: its own text, or the player's name while nothing is written on it.</summary>
        public static string Shown(string text, string playerName)
        {
            string own = Clean(text);
            return own.Length > 0 ? own : Clean(playerName);
        }

        // ------------------------------------------------ the mesh

        // half a letter wide each, so an odd number of letters is centred too
        const int FaceColumns = MaxLength * 2, FaceRows = 2;
        const float FaceInset = 0.0085f, FaceDepth = 0.0065f, LetterWide = 0.0465f;

        static readonly Dictionary<string, Mesh> Meshes = new();
        static readonly List<Vector2> StockUvs = new(), Uvs = new();
        static Material material;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Meshes.Clear();
            Spots.Clear();
            material = null;
        }

        /// <summary>The plate with that text, shared: never destroy it or write to it.</summary>
        public static Mesh MeshOf(string text)
        {
            text ??= "";
            if (Meshes.TryGetValue(text, out var mesh) && mesh) return mesh;
            Meshes[text] = mesh = BuildMesh();
            Write(mesh, text);
            return mesh;
        }

        /// <summary>Whether it is one of <see cref="MeshOf"/>'s, and not a car's own (dented) copy.</summary>
        public static bool IsShared(Mesh mesh) => Meshes.ContainsValue(mesh);

        /// <summary>Puts a (clean) text on a plate mesh.</summary>
        public static void Write(Mesh mesh, string text)
        {
            if (StockUvs.Count == 0) BuildMesh();
            if (!mesh || mesh.vertexCount != StockUvs.Count) return;
            Uvs.Clear();
            Uvs.AddRange(StockUvs);
            int first = MaxLength - text.Length;
            for (int half = 0; half < text.Length * 2; half++)
            {
                int cell = Letters.IndexOf(text[half / 2]);
                if (cell < 0) continue;
                float u0 = (cell % SheetColumns + (half & 1) * 0.5f) * CellWide / SheetSize, u1 = u0 + CellWide * 0.5f / SheetSize;
                float top = 1f - cell / SheetColumns * CellHigh / SheetSize, tall = CellHigh / SheetSize;
                for (int row = 0; row < FaceRows; row++)
                {
                    int v = ((first + half) * FaceRows + row) * 4;
                    float v0 = top - tall * row / FaceRows, v1 = top - tall * (row + 1) / FaceRows;
                    Uvs[v] = new Vector2(u0, v0);
                    Uvs[v + 1] = new Vector2(u1, v0);
                    Uvs[v + 2] = new Vector2(u1, v1);
                    Uvs[v + 3] = new Vector2(u0, v1);
                }
            }
            mesh.SetUVs(0, Uvs);
        }

        static Vector2 CentreOf(int cell) =>
            new((cell % SheetColumns + 0.5f) * CellWide / SheetSize, 1f - (cell / SheetColumns + 0.5f) * CellHigh / SheetSize);

        // looks along +Z, its back on Z 0; seen from the front the text runs toward -X
        static Mesh BuildMesh()
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            void Triangle(int a, int b, int c, Vector3 way)
            {
                bool flip = Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), way) < 0f;
                triangles.Add(a);
                triangles.Add(flip ? c : b);
                triangles.Add(flip ? b : c);
            }

            int Point(Vector3 at, Vector3 normal, Vector2 uv)
            {
                points.Add(at);
                normals.Add(normal.normalized);
                uvs.Add(uv);
                return points.Count - 1;
            }

            // the face first: Write counts on it. Its columns of letters, then a plain strip at each end
            Vector2 white = CentreOf(EmptyCell), black = CentreOf(HolderCell), steel = CentreOf(SteelCell);
            float halfWide = Width * 0.5f - FaceInset, halfHigh = Height * 0.5f - FaceInset, lettersFrom = LetterWide * MaxLength * 0.5f;
            void Face(float x0, float x1)
            {
                for (int row = 0; row < FaceRows; row++)
                {
                    float y0 = Mathf.Lerp(halfHigh, -halfHigh, row / (float)FaceRows), y1 = Mathf.Lerp(halfHigh, -halfHigh, (row + 1f) / FaceRows);
                    int a = Point(new Vector3(x0, y0, FaceDepth), Vector3.forward, white), b = Point(new Vector3(x1, y0, FaceDepth), Vector3.forward, white);
                    int c = Point(new Vector3(x1, y1, FaceDepth), Vector3.forward, white), d = Point(new Vector3(x0, y1, FaceDepth), Vector3.forward, white);
                    Triangle(a, b, c, Vector3.forward);
                    Triangle(a, c, d, Vector3.forward);
                }
            }
            for (int i = 0; i < FaceColumns; i++) Face(lettersFrom - i * LetterWide * 0.5f, lettersFrom - (i + 1) * LetterWide * 0.5f);
            Face(halfWide, lettersFrom);
            Face(-lettersFrom, -halfWide);

            // the holder: a rounded frame drawn along its section (inset, height), its side reaching back into the car's skin
            const float Corner = 0.012f;
            const int Arc = 4;
            var section = new[] { new Vector2(0f, -0.03f), new Vector2(0f, 0.0065f), new Vector2(0.002f, 0.009f), new Vector2(0.0065f, 0.009f), new Vector2(0.009f, 0.004f) };
            var round = new List<(Vector2 centre, Vector2 way)>();
            for (int q = 0; q < 4; q++)
                for (int i = 0; i <= Arc; i++)
                {
                    float angle = (q + i / (float)Arc) * Mathf.PI * 0.5f;
                    var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    round.Add((new Vector2((q is 0 or 3 ? 1f : -1f) * (Width * 0.5f - Corner), (q < 2 ? 1f : -1f) * (Height * 0.5f - Corner)), way));
                }
            Vector3 Ring(int at, Vector2 s)
            {
                var (centre, way) = round[at % round.Count];
                var p = centre + way * (Corner - s.x);
                return new Vector3(p.x, p.y, s.y);
            }
            for (int s = 0; s + 1 < section.Length; s++)
            {
                Vector2 along = section[s + 1] - section[s];
                for (int i = 0; i < round.Count; i++)
                {
                    int next = (i + 1) % round.Count;
                    // outward and forward shares of the strip's normal
                    Vector3 Out(int at) => new(round[at].way.x * along.y, round[at].way.y * along.y, along.x);
                    int a = Point(Ring(i, section[s]), Out(i), black), b = Point(Ring(next, section[s]), Out(next), black);
                    int c = Point(Ring(next, section[s + 1]), Out(next), black), d = Point(Ring(i, section[s + 1]), Out(i), black);
                    Triangle(a, b, c, Out(i) + Out(next));
                    Triangle(a, c, d, Out(i) + Out(next));
                }
            }

            // a screw at each end; under the frame and behind the face a thread to them and to the frame, so the plate is one shell and
            // comes off whole in a crash (CarBreakaway)
            const int Sides = 8;
            foreach (float side in new[] { -1f, 1f })
            {
                var middle = new Vector3(side * (halfWide + lettersFrom) * 0.5f, 0f, FaceDepth);
                int top = Point(middle + Vector3.forward * 0.0022f, Vector3.forward, steel);
                int first = points.Count;
                for (int i = 0; i < Sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / Sides;
                    var way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    Point(middle + way * 0.0048f - Vector3.forward * 0.001f, way + Vector3.forward * 0.6f, steel);
                }
                for (int i = 0; i < Sides; i++) Triangle(top, first + i, first + (i + 1) % Sides, Vector3.forward);
                var corner = new Vector3(side * halfWide, halfHigh, FaceDepth);
                int k = Point(corner, Vector3.forward, black), l = Point(points[first + 2], Vector3.forward, black);
                int m = Point(Ring(side > 0f ? Arc / 2 : Arc + 1 + Arc / 2, section[^1]), Vector3.forward, black);
                Triangle(k, l, m, Vector3.back);
            }

            if (StockUvs.Count == 0) StockUvs.AddRange(uvs);
            var mesh = new Mesh { name = "Plate" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Shared: a driven car wears its own copy for its dirt.</summary>
        public static Material Material
        {
            get
            {
                if (material) return material;
                var shader = Shader.Find("CarParty/Car Trim");
                var letters = Resources.Load<Texture2D>("Plate/PlateLetters");
                if (!shader || !letters) return null;
                // read at a slant from the chase camera
                letters.anisoLevel = 8;
                letters.mipMapBias = -0.6f;
                material = new Material(shader) { name = "Plate" };
                material.SetTexture("_BaseMap", letters);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Metallic", 0f);
                material.SetFloat("_Smoothness", 0.35f);
                return material;
            }
        }

        // ------------------------------------------------ its place on each car

        // the middle's height in car space (m) and the size; how far out it stands and how it leans is read off the body it is on
        // (Fit), whatever bumper the car wears. A new car: a flat place clear of lamps, grilles and intakes, seen with car_shots.py --flat
        static readonly Dictionary<string, (float front, float rear, float frontSize, float rearSize)> Heights = new()
        {
            ["sedan"] = (0.265f, 0.612f, 1f, 1f),
            ["sedan-sports"] = (0.284f, 0.524f, 1f, 1f),
            ["hatchback-sports"] = (0.385f, 0.612f, 1f, 1f),
            ["race"] = (0.160f, 0.775f, 0.42f, 0.75f),
            ["race-future"] = (0.158f, 0.398f, 1f, 1f),
            ["suv"] = (0.291f, 0.643f, 1f, 1f),
            ["truck"] = (0.385f, 0.436f, 1f, 1f),
            ["van"] = (0.391f, 0.310f, 1f, 1f),
            ["fiat-126p-mavi"] = (0.303f, 0.480f, 1f, 1f),
            ["dodge-charger-1969"] = (0.253f, 0.310f, 1f, 1f),
            ["mercedes-w124"] = (0.272f, 0.486f, 1f, 1f),
            ["lada-niva"] = (0.297f, 0.574f, 1f, 1f),
            ["lamborghini-countach"] = (0.144f, 0.287f, 0.8f, 1f),
            ["lancia-delta-integrale"] = (0.328f, 0.637f, 1f, 1f),
            ["mitsubishi-l300"] = (0.461f, 0.656f, 1f, 1f),
            ["porsche-911"] = (0.259f, 0.310f, 1f, 1f),
            ["s13-coupe"] = (0.310f, 0.354f, 1f, 1f),
            ["porsche-992"] = (0.284f, 0.190f, 1f, 1f),
            ["golf-mk5"] = (0.354f, 0.404f, 1f, 1f),
            ["rally-sedan"] = (0.354f, 0.373f, 1f, 1f),
            ["saloon-80s"] = (0.284f, 0.530f, 1f, 1f),
            ["s1-quattro"] = (0.240f, 0.354f, 1f, 1f),
            ["yaris"] = (0.373f, 0.328f, 1f, 1f),
            ["coupe-g22"] = (0.152f, 0.606f, 1f, 1f),
            ["muscle-s197"] = (0.316f, 0.448f, 1f, 1f),
            ["rally-hatch"] = (0.170f, 0.505f, 0.8f, 1f),
            ["rally-wedge"] = (0.205f, 0.380f, 0.8f, 1f),
            ["roadster-90s"] = (0.276f, 0.468f, 0.8f, 1f),
            ["patrol-sedan"] = (0.275f, 0.615f, 1f, 1f),
            ["interceptor"] = (0.357f, 0.387f, 1f, 1f),
            ["pony-60s"] = (0.290f, 0.310f, 1f, 1f),
            ["coupe-fd"] = (0.308f, 0.264f, 0.8f, 1f),
            ["coupe-r34"] = (0.255f, 0.368f, 1f, 0.75f),
            ["coupe-a80"] = (0.340f, 0.445f, 0.8f, 1f),
            ["pickup-p703"] = (0.483f, 0.501f, 1f, 1f),
            ["pickup-an120"] = (0.346f, 0.429f, 1f, 1f),
            ["pickup-w470"] = (0.433f, 0.425f, 1f, 1f),
            ["pickup-c10"] = (0.268f, 0.246f, 1f, 1f),
            ["coupe-v10"] = (0.49f, 0.635f, 0.8f, 1f),
            ["hyper-v12"] = (0.290f, 0.488f, 0.8f, 1f),
            ["gt-v8"] = (0.340f, 0.505f, 1f, 1f),
            ["muscle-70"] = (0.375f, 0.425f, 1f, 1f),
            ["muscle-66"] = (0.365f, 0.475f, 1f, 1f),
            ["hatch-80s"] = (0.447f, 0.858f, 0.9f, 1f),
        };

        // a modelled part with a place of its own for the rear plate
        static readonly Dictionary<(string car, string part), float> RearOnPart = new()
        {
            [("s13-coupe", "bumper_rear-street")] = 0.22f,
            [("mitsubishi-l300", "body-pickup")] = 0.425f,
        };

        [System.Serializable]
        public struct Spot
        {
            public bool found;
            public Vector3 position;    // in the body's own space
            public Quaternion rotation;
            public float size;
            public string node;         // the part it is screwed to
        }

        static readonly Dictionary<(Object model, string parts, bool front), Spot> Spots = new();

        /// <summary>Screws both plates to a freshly built body, each to the panel it sits on, so it dents and falls off with it.</summary>
        public static void Fit(Transform body, CarModelLibrary.Entry entry, string parts, string text, Material wear, List<MeshFilter> made = null)
        {
            // the night hunt's creature has none
            if (!body || !entry.model || !Wears(entry) || !wear) return;
            foreach (bool front in new[] { true, false })
            {
                var key = ((Object)entry.model, parts ?? "", front);
                if (!Spots.TryGetValue(key, out var spot))
                    Spots[key] = spot = string.IsNullOrEmpty(parts) && entry.plateSpots is { Length: 2 }
                        ? entry.plateSpots[front ? 0 : 1] : Find(body, entry, parts, front);
                if (!spot.found) continue;
                var plate = new GameObject(front ? FrontName : RearName) { layer = body.gameObject.layer };
                var t = plate.transform;
                t.SetParent(body, false);
                t.localPosition = spot.position;
                t.localRotation = spot.rotation;
                t.localScale = Vector3.one * spot.size;
                var panel = !string.IsNullOrEmpty(spot.node) ? NodeOf(body, spot.node) : null;
                if (panel) t.SetParent(panel, true);
                var filter = plate.AddComponent<MeshFilter>();
                filter.sharedMesh = MeshOf(text);
                plate.AddComponent<MeshRenderer>().sharedMaterial = wear;
                made?.Add(filter);
            }
        }

        /// <summary>Every car a player picks, and the police cars, which only a mode gives out.</summary>
        public static bool Wears(CarModelLibrary.Entry entry) => entry.selectable || entry.model && Heights.ContainsKey(entry.model.name);

        /// <summary>Front and rear on the stock body, looked for on a copy of the model: PrototypeBuilder keeps them in the library, as the search reads
        /// every triangle of the car.</summary>
        public static Spot[] SpotsOf(CarModelLibrary.Entry entry)
        {
            if (!entry.model || !Wears(entry)) return System.Array.Empty<Spot>();
            var body = Object.Instantiate(entry.model);
            try
            {
                return new[] { Find(body.transform, entry, "", true), Find(body.transform, entry, "", false) };
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        static Transform NodeOf(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        const int Across = 27, Up = 9;
        // rows of the body further back than this behind the foremost are not what the plate leans on (over and under a bumper bar)
        const float SameFace = 0.035f;
        static readonly List<Vector3> Vertices = new();
        static readonly List<int> Indices = new();

        // the body behind the plate, sampled every two centimetres: the plate lies along its foremost points
        static Spot Find(Transform body, CarModelLibrary.Entry entry, string parts, bool front)
        {
            var place = Heights.TryGetValue(entry.model.name, out var known) ? known : (front: 0.25f, rear: 0.35f, frontSize: 1f, rearSize: 1f);
            float height = front ? place.front : place.rear, size = front ? place.frontSize : place.rearSize, way = front ? 1f : -1f;
            if (!front && !string.IsNullOrEmpty(parts))
                foreach (string part in parts.Split(','))
                    if (RearOnPart.TryGetValue((entry.model.name, part), out float own)) height = own;
            float halfWide = Width * 0.5f * size, halfHigh = Height * 0.5f * size;
            var depth = new float[Across * Up];
            var owner = new Transform[Across * Up];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;

            var bodyToCar = Matrix4x4.TRS(entry.localPosition, entry.localRotation, Vector3.one * entry.scale);
            var lamps = body.Find("LampRig");
            var wheels = new List<Transform>();
            foreach (string node in entry.wheelNodes)
            {
                var wheel = NodeOf(body, node);
                if (wheel) wheels.Add(wheel);
            }
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || lamps && filter.transform.IsChildOf(lamps) || wheels.Exists(w => filter.transform.IsChildOf(w))) continue;
                var toCar = bodyToCar * body.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                mesh.GetVertices(Vertices);
                for (int i = 0; i < Vertices.Count; i++) Vertices[i] = toCar.MultiplyPoint3x4(Vertices[i]);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                    mesh.GetTriangles(Indices, s);
                    for (int k = 0; k + 2 < Indices.Count; k += 3) Sample(Vertices[Indices[k]], Vertices[Indices[k + 1]], Vertices[Indices[k + 2]], filter.transform);
                }
            }

            void Sample(Vector3 a, Vector3 b, Vector3 c, Transform node)
            {
                float x0 = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), x1 = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), y1 = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                if (x1 < -halfWide || x0 > halfWide || y1 < height - halfHigh || y0 > height + halfHigh) return;
                if (Mathf.Max(a.z * way, Mathf.Max(b.z * way, c.z * way)) < 0f) return; // the other end of the car
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-10f) return;
                float stepX = halfWide * 2f / (Across - 1), stepY = halfHigh * 2f / (Up - 1);
                int i0 = Mathf.Max(0, Mathf.CeilToInt((x0 + halfWide) / stepX)), i1 = Mathf.Min(Across - 1, Mathf.FloorToInt((x1 + halfWide) / stepX));
                int j0 = Mathf.Max(0, Mathf.CeilToInt((y0 - height + halfHigh) / stepY)), j1 = Mathf.Min(Up - 1, Mathf.FloorToInt((y1 - height + halfHigh) / stepY));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float x = -halfWide + i * stepX, y = height - halfHigh + j * stepY;
                        float v = ((x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y)) / area, w = ((b.x - a.x) * (y - a.y) - (x - a.x) * (b.y - a.y)) / area;
                        if (v < -1e-4f || w < -1e-4f || v + w > 1.0001f) continue;
                        float z = (a.z + (b.z - a.z) * v + (c.z - a.z) * w) * way;
                        if (z <= depth[j * Across + i]) continue;
                        depth[j * Across + i] = z;
                        owner[j * Across + i] = node;
                    }
            }

            var rows = new float[Up];
            float foremost = float.MinValue;
            for (int j = 0; j < Up; j++)
            {
                rows[j] = float.MinValue;
                for (int i = 0; i < Across; i++) rows[j] = Mathf.Max(rows[j], depth[j * Across + i]);
                foremost = Mathf.Max(foremost, rows[j]);
            }
            if (foremost < 0.3f) return default;

            // the lean: a line through the foremost rows; through all of them where the body only runs away upward (a flat, long nose)
            int level = 0;
            bool nose = true;
            for (int j = 0; j < Up; j++)
            {
                if (rows[j] >= foremost - SameFace) level++;
                nose &= rows[j] > 0f && (j == 0 || rows[j] < rows[j - 1]);
            }
            float reach = nose && level < 3 ? float.MaxValue : SameFace;
            float n = 0f, sumY = 0f, sumZ = 0f, sumYY = 0f, sumYZ = 0f;
            for (int j = 0; j < Up; j++)
            {
                if (rows[j] < foremost - reach) continue;
                float y = (j / (Up - 1f) * 2f - 1f) * halfHigh;
                n++;
                sumY += y;
                sumZ += rows[j];
                sumYY += y * y;
                sumYZ += y * rows[j];
            }
            float spread = n * sumYY - sumY * sumY;
            float lean = n >= 3f && spread > 1e-8f ? Mathf.Clamp((n * sumYZ - sumY * sumZ) / spread, -1.7f, 0.27f) : 0f;
            float stand = float.MinValue;
            for (int j = 0; j < Up; j++)
                if (rows[j] > 0f) stand = Mathf.Max(stand, rows[j] - lean * (j / (Up - 1f) * 2f - 1f) * halfHigh);

            // the panel most of it touches
            var touching = new Dictionary<Transform, int>();
            Transform panel = null;
            for (int j = 0; j < Up; j++)
                for (int i = 0; i < Across; i++)
                {
                    int at = j * Across + i;
                    if (!owner[at] || depth[at] < stand + lean * (j / (Up - 1f) * 2f - 1f) * halfHigh - SameFace) continue;
                    touching.TryGetValue(owner[at], out int count);
                    touching[owner[at]] = count + 1;
                    if (!panel || count + 1 > touching[panel]) panel = owner[at];
                }
            while (panel && panel != body && !CarDamage.PanelPieceOf(panel.name, out _)) panel = panel.parent;

            var carToBody = bodyToCar.inverse;
            var facing = Quaternion.LookRotation(new Vector3(0f, -lean, way), Vector3.up);
            return new Spot
            {
                found = true, size = size / entry.scale, node = panel && panel != body ? panel.name : null,
                position = carToBody.MultiplyPoint3x4(new Vector3(0f, height, stand * way)),
                rotation = Quaternion.Inverse(entry.localRotation) * facing,
            };
        }
    }
}
