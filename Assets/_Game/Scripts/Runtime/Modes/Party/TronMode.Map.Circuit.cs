using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public partial class TronMode
    {
        /// <summary>
        /// Devre Kartı: a motherboard at car scale. Chips, memory and capacitors stand on it and kill like a trail: four big groups on a
        /// ring 35 m out, small ones past 60 m, four small capacitors in the last square. One table (<see cref="Parts"/>) places the
        /// models, draws their glowing skirts and judges the hits; the board's print, traces and far scenery are models laid round the
        /// same rows (ArtSource/Maps/_build/TronCircuit.py). The board is drawn by its own shaders (Resources/Shaders/TronCircuit*):
        /// solder mask with fine traces under it, packets of data running along the glowing buses, a beating skirt of light round every
        /// part. Without them (a shader missing from the build) the palette and plain glows stay.
        /// </summary>
        sealed class CircuitMap : Map
        {
            /// <summary>One deadly part: a box (half sizes, yaw clockwise from above) or a round one (half.x its radius), on the floor</summary>
            readonly struct Part
            {
                public readonly string Art;
                public readonly Vector2 At, Half, Right, Ahead;
                public readonly float Height, Yaw;
                public readonly bool Round;

                public Part(string art, float x, float z, float halfX, float halfZ, float height, float yaw = 0f, bool round = false)
                {
                    Art = art;
                    At = new Vector2(x, z);
                    Half = new Vector2(halfX, halfZ);
                    Height = height;
                    Yaw = yaw;
                    Round = round;
                    float r = yaw * Mathf.Deg2Rad;
                    Right = new Vector2(Mathf.Cos(r), -Mathf.Sin(r));
                    Ahead = new Vector2(Mathf.Sin(r), Mathf.Cos(r));
                }

                /// <summary>The point is on the part grown by pad</summary>
                public bool Holds(Vector2 p, float pad)
                {
                    Vector2 rel = p - At;
                    if (Round) return rel.sqrMagnitude < (Half.x + pad) * (Half.x + pad);
                    return Mathf.Abs(Vector2.Dot(rel, Right)) < Half.x + pad && Mathf.Abs(Vector2.Dot(rel, Ahead)) < Half.y + pad;
                }

                /// <summary>Free distance along a ray to the part grown by pad, up to best; one the ray starts in and leaves does not count</summary>
                public float Ray(Vector2 p, Vector2 d, float pad, float best)
                {
                    Vector2 rel = p - At;
                    if (Round)
                    {
                        float along = -Vector2.Dot(rel, d);
                        if (along <= 0f) return best;
                        float reach = Half.x + pad;
                        float room = reach * reach - (rel.sqrMagnitude - along * along);
                        return room < 0f ? best : Mathf.Min(best, Mathf.Max(0f, along - Mathf.Sqrt(room)));
                    }
                    float px = Vector2.Dot(rel, Right), pz = Vector2.Dot(rel, Ahead);
                    float dx = Vector2.Dot(d, Right), dz = Vector2.Dot(d, Ahead);
                    float from = 0f, to = best;
                    if (!Slab(px, dx, Half.x + pad, ref from, ref to) || !Slab(pz, dz, Half.y + pad, ref from, ref to)) return best;
                    if (from <= 0f && px * dx + pz * dz >= 0f) return best;
                    return Mathf.Min(best, from);
                }

                static bool Slab(float p, float d, float half, ref float from, ref float to)
                {
                    if (Mathf.Abs(d) < 1e-5f) return Mathf.Abs(p) <= half;
                    float a = (-half - p) / d, b = (half - p) / d;
                    if (a > b) (a, b) = (b, a);
                    from = Mathf.Max(from, a);
                    to = Mathf.Min(to, b);
                    return from <= to;
                }

                /// <summary>Corners (or points round) of the footprint grown by grow</summary>
                public void Outline(List<Vector2> into, float grow)
                {
                    into.Clear();
                    if (Round)
                    {
                        for (int i = 0; i < RoundSteps; i++)
                        {
                            float a = i * Mathf.PI * 2f / RoundSteps;
                            into.Add(At + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Half.x + grow));
                        }
                        return;
                    }
                    Vector2 x = Right * (Half.x + grow), z = Ahead * (Half.y + grow);
                    into.Add(At - x - z);
                    into.Add(At + x - z);
                    into.Add(At + x + z);
                    into.Add(At - x + z);
                }
            }

            static Part Cpu(float x, float z) => new("TronCircuitCpu", x, z, 6.5f, 6.5f, 7f);
            static Part Ram(float x, float z) => new("TronCircuitRam", x, z, 8f, 4.5f, 5f);
            static Part Chipset(float x, float z) => new("TronCircuitChipset", x, z, 5.5f, 5.5f, 2.6f);
            static Part CapBig(float x, float z) => new("TronCircuitCapBig", x, z, 2.3f, 2.3f, 6.5f, round: true);
            static Part Cap(float x, float z) => new("TronCircuitCap", x, z, 1.3f, 1.3f, 3.6f, round: true);
            static Part Chip(float x, float z, float yaw) => new("TronCircuitChip", x, z, 3.5f, 2.2f, 1.6f, yaw);
            static Part Qfp(float x, float z, float yaw) => new("TronCircuitQfp", x, z, 3.5f, 3.5f, 1.5f, yaw);
            static Part Coil(float x, float z, float yaw) => new("TronCircuitCoil", x, z, 2.5f, 2.5f, 3.2f, yaw);
            static Part Slot(float x, float z, float yaw) => new("TronCircuitSlot", x, z, 10f, 1.2f, 2.4f, yaw);

            // the same rows as OBSTACLES in TronCircuit.py (and its KINDS the sizes above): the board's print and traces go round them
            static readonly Part[] Parts =
            {
                Cap(17f, 17f), Cap(-17f, 17f), Cap(-17f, -17f), Cap(17f, -17f),
                Cpu(0f, 35.5f), Ram(0f, -35.5f), Chipset(35.5f, 0f),
                CapBig(-35.5f, -6.2f), CapBig(-35.5f, 0f), CapBig(-35.5f, 6.2f),
                Slot(0f, 74f, 0f), Slot(74f, 0f, 90f), Chip(0f, -73f, 0f), Chip(-73f, 0f, 90f),
                Chip(60f, 60f, 45f), Cap(75f, 48f), Cap(48f, 75f),
                Coil(-60f, 60f, 0f), Cap(-75f, 48f), Cap(-48f, 75f),
                Qfp(-60f, -60f, 45f), Cap(-75f, -48f), Cap(-48f, -75f),
                Coil(60f, -60f, 45f), Cap(75f, -48f), Cap(48f, -75f),
            };

            const float ModelHalf = 90f, BoardSize = 350f;
            /// <summary>A nose or middle within Pad of a part's footprint is out (a trail's hit radius); bots' rays stay BotRoom off it</summary>
            const float Pad = 0.75f, BotRoom = 2f;
            const int RoundSteps = 20;

            // starts: a ring in the lane between the big parts and the small ones, off the axes and diagonals the parts stand on;
            // facing in and turned aside as the default ring, the first turn of these with a free run ahead
            const float SpawnRadius = 56f, SpawnPhase = 22.5f, SpawnRun = 30f, SpawnLook = 200f;
            static readonly float[] SpawnTurns = { 35f, -35f, 55f, -55f };

            const float SkirtOut = 0.08f, SkirtLow = 0.03f, SkirtHigh = 0.32f;
            // the plain looks, without the map's own shaders
            const float TraceShine = 0.62f, SkirtShine = 0.75f;

            const string BoardShader = "CarParty/Tron Circuit Board", TraceShader = "CarParty/Tron Circuit Trace",
                PartShader = "CarParty/Tron Circuit Part", SkirtShader = "CarParty/Tron Circuit Skirt";
            // the board: the mask's shine and its pale lift at a low angle; fine traces under the mask and the glints of data along them
            // (the floor only); current swelling out from the middle through the print (the model only). All low: the trails outshine them
            const float MaskSmooth = 0.6f, MaskSheen = 0.1f, MicroTraces = 0.35f, MicroGlints = 0.15f, PrintSwell = 0.3f;
            // the buses: their own glow, and the packets of data along them (m/s, a packet's slot and length in metres, slots filled)
            const float TraceIdle = 0.5f, PacketGlow = 1.5f, PacketSpeed = 9f, PacketSlot = 14f, PacketLength = 3f, PacketFill = 0.5f;
            // the skirt: its fence of light this high, in dashes about this long, beating (rad/s); the parts take its light on their feet,
            // a rim of it, and a band of light across their lids
            const float FenceHigh = 0.55f, DashLength = 1.1f, SkirtGlow = 1f, SkirtBeat = 2.6f;
            const float FootGlow = 0.5f, PartRim = 0.22f, LidScan = 0.35f;

            static readonly Color Mask = new(0.085f, 0.15f, 0.11f);
            static readonly Color Body = new(0.13f, 0.14f, 0.16f);
            static readonly Color Copper = new(0.85f, 0.5f, 0.2f);
            static readonly Color PulseTint = new(1f, 0.78f, 0.42f);
            static readonly Color Sheen = new(0.3f, 0.75f, 0.6f);
            static readonly Color Scan = new(0.55f, 0.9f, 1f);

            // made once and kept (never destroyed), as ArenaKit keeps its lit ones: the map's own shaders' materials, and the plain
            // glows that stand in for them
            static Material floorLook, printLook, traceLook, partLook, skirtLook;
            static Material traceGlow, skirtGlow;

            Mesh skirts;
            bool plainTraces;
            Color traceTint = Color.white;
            readonly List<Vector2> ring = new(), lip = new();

            public override string TipKey => "mode.tron.tip.circuit";

            // a little green in the dark, the copper kept warm
            public override ScreenGrade? Grade => new ScreenGrade
            {
                Temperature = -10f, Tint = -6f, Saturation = 6f, Contrast = 10f, Exposure = -0.12f, Vignette = 0.14f,
                Filter = new Color(0.95f, 1f, 0.97f),
            };

            public override bool HitsObstacle(Vector2 nose, Vector2 middle)
            {
                foreach (var part in Parts)
                    if (part.Holds(nose, Pad) || part.Holds(middle, Pad)) return true;
                return false;
            }

            public override float RayToObstacle(Vector2 p, Vector2 d, float best)
            {
                foreach (var part in Parts) best = part.Ray(p, d, BotRoom, best);
                return best;
            }

            public override Pose? SpawnPose(int rank, int count)
            {
                Vector3 c = Mode.center + Vector3.up * 0.6f;
                float angle = (SpawnPhase + (count <= 1 ? 0f : rank * 360f / count)) * Mathf.Deg2Rad;
                Vector2 out_ = new(Mathf.Sin(angle), Mathf.Cos(angle));
                // alone: on the bare middle, looking down a clear lane
                if (count <= 1) return new Pose(c, ArenaKit.Flat(new Vector3(out_.x, 0f, out_.y)));
                Vector2 at = out_ * SpawnRadius, heading = -out_;
                float most = -1f;
                foreach (float turn in SpawnTurns)
                {
                    Vector2 d = Rotate(-out_, turn);
                    float free = RayToObstacle(at, d, SpawnLook);
                    if (free > most)
                    {
                        most = free;
                        heading = d;
                    }
                    if (free >= SpawnRun) break;
                }
                return new Pose(c + new Vector3(at.x, 0f, at.y), ArenaKit.Flat(new Vector3(heading.x, 0f, heading.y)));
            }

            public override void Build()
            {
                Dispose();
                Vector3 c = Mode.center;
                Transform root = Mode.root;
                if (!Mathf.Approximately(Mode.half, ModelHalf))
                    Debug.LogWarning($"[CarParty] Tron: Devre Kartı is laid out for half {ModelHalf}, not {Mode.half}.");

                // the bare board, out past the wall to where the far parts stand
                float size = Mathf.Max(BoardSize, Mode.half * 2f + 12f);
                var floor = ArenaKit.Box(root, "Floor", c - Vector3.up * 0.5f, new Vector3(size, 1f, size), Mask);

                var board = Laid("TronCircuitBoard");
                Laid("TronCircuitSurround");
                var traces = Laid("TronCircuitTraces");
                Texture palette = PaletteOf(board ? board : traces);
                Board(floor, board, palette);
                Traces(traces, palette);

                var parts = new GameObject("Parts").transform;
                parts.SetParent(root, false);
                parts.position = c;
                foreach (var part in Parts)
                {
                    Vector3 at = c + new Vector3(part.At.x, part.Height * 0.5f, part.At.y);
                    if (part.Round) ArenaKit.Cylinder(parts, part.Art, at, part.Half.x * 2f, part.Height, Body, art: part.Art);
                    else
                        ArenaKit.Box(parts, part.Art, at, new Vector3(part.Half.x * 2f, part.Height, part.Half.y * 2f), Body,
                            Quaternion.Euler(0f, part.Yaw, 0f), collider: false, art: part.Art);
                }
                PartLooks(parts, palette);
                Skirts(parts);

                // inside a dark case: a cool lamp from above, the far parts lost in the haze
                var air = new GameObject("Atmosphere");
                air.transform.SetParent(root, false);
                air.transform.position = c;
                air.AddComponent<DriftAtmosphere>().Within(600f).ClearToSky().Sky(SkyStyle.Indoor).Configure(
                    new Vector3(58f, -32f, 0f), new Color(0.78f, 0.9f, 1f), 0.7f, new Color(0.012f, 0.03f, 0.028f), 0.0038f,
                    new Color(0.012f, 0.028f, 0.03f), new Color(0.2f, 0.3f, 0.3f), new Color(0.14f, 0.2f, 0.19f), new Color(0.05f, 0.08f, 0.07f), 1f);
            }

            // a model laid in arena coordinates, flat or far: no shadows from it
            GameObject Laid(string key)
            {
                var go = ArenaKit.Place(Mode.root, key, Mode.center, Quaternion.identity);
                if (!go) return null;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }

            // the palette texture a placed model is drawn with
            static Texture PaletteOf(GameObject model)
            {
                var lit = model ? model.GetComponentInChildren<Renderer>() : null;
                return lit ? PaletteOf(lit.sharedMaterial) : null;
            }

            static Texture PaletteOf(Material material)
            {
                if (!material) return null;
                if (material.HasProperty("_BaseMap")) return material.GetTexture("_BaseMap");
                return material.HasProperty("_MainTex") ? material.mainTexture : null;
            }

            // the material of one of the map's own shaders, or null when the shader is not there (the plain look stays)
            static Material Own(ref Material kept, string shader, string name)
            {
                if (kept) return kept;
                var found = Shader.Find(shader);
                kept = found ? new Material(found) { name = name } : null;
                return kept;
            }

            // what the model draws with the palette, it draws with the look
            static void Wear(GameObject model, Texture palette, Material look)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var materials = r.sharedMaterials;
                    bool any = false;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        if (PaletteOf(materials[i]) != palette) continue;
                        materials[i] = look;
                        any = true;
                    }
                    if (any) r.sharedMaterials = materials;
                }
            }

            // the board under its mask: the floor in the mask's colour with the fine traces, the model's print in the palette's
            void Board(GameObject floor, GameObject print, Texture palette)
            {
                var look = Own(ref floorLook, BoardShader, "TronCircuitFloor");
                if (!look) return;
                SetBoard(look, Texture2D.whiteTexture, Mask, MicroTraces, MicroGlints, 0f);
                floor.GetComponent<Renderer>().sharedMaterial = look;
                if (!print || !palette) return;
                look = Own(ref printLook, BoardShader, "TronCircuitPrint");
                SetBoard(look, palette, Color.white, 0f, 0f, PrintSwell);
                Wear(print, palette, look);
            }

            void SetBoard(Material look, Texture map, Color tint, float micro, float glints, float swell)
            {
                look.SetTexture("_BaseMap", map);
                look.SetColor("_BaseColor", tint);
                look.SetVector("_Center", Mode.center);
                look.SetFloat("_Smoothness", MaskSmooth);
                look.SetColor("_SheenColor", Sheen);
                look.SetFloat("_Sheen", MaskSheen);
                look.SetFloat("_Detail", micro);
                look.SetColor("_ActivityColor", PulseTint);
                look.SetFloat("_Activity", glints);
                look.SetFloat("_Wave", swell);
            }

            // the glowing buses: lit copper with packets of data along it (the model's second UVs say where along; without them the
            // packets run straight out from the middle). Without the shader the palette's copper unlit and dim, without the palette's
            // texture one plain copper
            void Traces(GameObject traces, Texture palette)
            {
                if (!traces) return;
                traceTint = palette ? Color.white : Copper;
                var look = Own(ref traceLook, TraceShader, "TronCircuitTraces");
                plainTraces = !look;
                if (look)
                {
                    bool along = false;
                    foreach (var filter in traces.GetComponentsInChildren<MeshFilter>())
                        along |= filter.sharedMesh && filter.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1);
                    look.SetTexture("_BaseMap", palette ? palette : Texture2D.whiteTexture);
                    look.SetColor("_BaseColor", traceTint);
                    look.SetVector("_Center", Mode.center);
                    look.SetFloat("_Radial", along ? 0f : 1f);
                    look.SetFloat("_Idle", TraceIdle);
                    look.SetColor("_PulseColor", PulseTint);
                    look.SetFloat("_PulseGlow", PacketGlow);
                    look.SetFloat("_PulseSpeed", PacketSpeed);
                    look.SetFloat("_PulseSpacing", PacketSlot);
                    look.SetFloat("_PulseLength", PacketLength);
                    look.SetFloat("_PulseDensity", PacketFill);
                    foreach (var r in traces.GetComponentsInChildren<Renderer>()) r.sharedMaterial = look;
                    return;
                }
                Solid(ref traceGlow, "TronCircuitTrace", traceTint, TraceShine);
                traceGlow.SetTexture("_BaseMap", palette ? palette : Texture2D.whiteTexture);
                foreach (var r in traces.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = traceGlow;
                    r.receiveShadows = false;
                }
            }

            // the parts: the skirt's light on their feet and a rim of it, a band of light crossing their lids
            void PartLooks(Transform parts, Texture palette)
            {
                if (!palette) return;
                var look = Own(ref partLook, PartShader, "TronCircuitPart");
                if (!look) return;
                Color edge = EdgeColor;
                look.SetTexture("_BaseMap", palette);
                look.SetColor("_BaseColor", Color.white);
                look.SetColor("_EdgeColor", new Color(edge.r, edge.g, edge.b, 1f));
                look.SetFloat("_FloorY", Mode.center.y);
                look.SetFloat("_FootGlow", FootGlow);
                look.SetFloat("_Beat", SkirtBeat);
                look.SetFloat("_Rim", PartRim);
                look.SetColor("_ScanColor", Scan);
                look.SetFloat("_Scan", LidScan);
                Wear(parts.gameObject, palette, look);
            }

            // glowing but solid: drawn with the floor, before the trails and the edge
            static Material Solid(ref Material kept, string name, Color color, float shine)
            {
                if (!kept)
                {
                    kept = ArenaKit.Glow(color, shine);
                    kept.name = name;
                    kept.SetFloat("_ZWrite", 1f);
                    kept.renderQueue = (int)RenderQueue.GeometryLast;
                }
                else ArenaKit.SetGlow(kept, color, shine);
                return kept;
            }

            // a low glowing band round every part's footprint and a lip on the floor out to where a nose dies: drawn from the rows that judge.
            // For the skirt's shader the band is a taller fence that fades up, and every corner says where it is: x round the part in
            // dashes (whole ones all the way round), y 0 the lip's outer edge, 1 the part's foot, 2 the fence's top, z the part's own phase
            void Skirts(Transform parent)
            {
                var look = Own(ref skirtLook, SkirtShader, "TronCircuitSkirt");
                float high = look ? FenceHigh : SkirtHigh;
                var vertices = new List<Vector3>();
                var places = new List<Vector3>();
                var triangles = new List<int>();
                for (int k = 0; k < Parts.Length; k++)
                {
                    var part = Parts[k];
                    part.Outline(ring, SkirtOut);
                    part.Outline(lip, Pad);
                    float round = 0f;
                    for (int i = 0; i < ring.Count; i++) round += Vector2.Distance(ring[i], ring[(i + 1) % ring.Count]);
                    float dashes = Mathf.Max(4f, Mathf.Round(round / DashLength)) / round;
                    float phase = Mathf.Repeat(k * 0.618034f, 1f);
                    float from = 0f;
                    for (int i = 0; i < ring.Count; i++)
                    {
                        int n = (i + 1) % ring.Count;
                        float to = from + Vector2.Distance(ring[i], ring[n]) * dashes;
                        Quad(vertices, triangles, Up(ring[i], SkirtLow), Up(ring[i], high), Up(ring[n], high), Up(ring[n], SkirtLow));
                        places.Add(new Vector3(from, 1f, phase)); places.Add(new Vector3(from, 2f, phase));
                        places.Add(new Vector3(to, 2f, phase)); places.Add(new Vector3(to, 1f, phase));
                        Quad(vertices, triangles, Up(ring[i], SkirtLow), Up(ring[n], SkirtLow), Up(lip[n], SkirtLow), Up(lip[i], SkirtLow));
                        places.Add(new Vector3(from, 1f, phase)); places.Add(new Vector3(to, 1f, phase));
                        places.Add(new Vector3(to, 0f, phase)); places.Add(new Vector3(from, 0f, phase));
                        from = to;
                    }
                }
                skirts = new Mesh { name = "TronCircuitSkirts" };
                skirts.SetVertices(vertices);
                skirts.SetUVs(0, places);
                skirts.SetTriangles(triangles, 0);
                skirts.RecalculateBounds();

                var go = new GameObject("Skirts");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = skirts;
                var renderer = go.AddComponent<MeshRenderer>();
                Color edge = EdgeColor;
                edge.a = 1f;
                if (look)
                {
                    look.SetColor("_Color", edge);
                    look.SetFloat("_Glow", SkirtGlow);
                    look.SetFloat("_Beat", SkirtBeat);
                    renderer.sharedMaterial = look;
                }
                else renderer.sharedMaterial = Solid(ref skirtGlow, "TronCircuitSkirt", edge, SkirtShine);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            static Vector3 Up(Vector2 p, float height) => new(p.x, height, p.y);

            // seen from both sides
            static void Quad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int v = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 1);
                triangles.Add(v); triangles.Add(v + 3); triangles.Add(v + 2);
            }

            // without their shader the plain traces breathe a little
            public override void Frame()
            {
                if (plainTraces && traceGlow) ArenaKit.SetGlow(traceGlow, traceTint, TraceShine * (0.92f + 0.08f * Mathf.Sin(Time.time * 0.9f)));
            }

            public override void Dispose()
            {
                if (skirts)
                {
                    if (Application.isPlaying) Object.Destroy(skirts);
                    else Object.DestroyImmediate(skirts);
                }
                skirts = null;
            }
        }
    }
}
