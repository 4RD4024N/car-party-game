using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// The floor of small pieces. A block nobody has touched is one collider and a few triangles in a mesh shared with its neighbours; only one that is breaking gets a mesh of its
    /// pieces. When each piece goes stands in a small picture (_SpleefChips), and the shaders do the rest (SpleefShared.hlsl, SPLEEF_FLOOR): red blink, tremble, fall.
    /// The pattern is as big as a whole block. Collision and looks both follow <see cref="FloorField"/>.
    /// </summary>
    public sealed class SpleefFloorView
    {
        // seconds a piece is seen falling; the last seconds before it goes in which it trembles; all three also in SpleefShared.hlsl
        const float FallDuration = 2.2f, Alarm = 2f, Gravity = 22f;
        const float ChunkSize = 32f;
        const int Wide = 256;
        // blocks a frame that get their pieces' mesh, and their holes' collision
        const int BuildsAFrame = 5, CooksAFrame = 5;
        // the holes in one block's collision grow in steps this far apart (s), not with every piece
        const float CookEvery = 0.08f;
        const string Keyword = "SPLEEF_FLOOR";
        static readonly int ChipsId = Shader.PropertyToID("_SpleefChips"), BlocksId = Shader.PropertyToID("_SpleefBlocks"), FloorId = Shader.PropertyToID("_SpleefFloor"),
            CutId = Shader.PropertyToID("_SpleefCut"), NowId = Shader.PropertyToID("_SpleefNow");

        readonly PieceFloor pieces;
        readonly CellFloor blocks;
        readonly Transform root, looks, bodies;
        readonly Vector3 centre;
        readonly float thickness;
        readonly int[] rings, slots;
        readonly Color dustColour;
        readonly ParticleSystem dust;
        readonly Material look;

        // when each piece goes (s on the floor's own clock), and how far it is: 0 lies, 1 trembles, 2 falls, 3 out of sight
        readonly float[] due, pixels;
        readonly byte[] phase;
        readonly List<int> active = new();
        readonly Texture2D picture, blockPicture;
        // picture, turn, heat (below 0: blinks as the next ring), -
        readonly Vector4[] tiles;
        readonly Chunk[] chunks;
        readonly int[] chunkOf;

        // of each block: its whole collider; once broken its pieces' mesh and what is left to drive on
        readonly MeshCollider[] whole, rest;
        readonly Mesh[] own, left;
        readonly int[] standing;
        readonly float[] cookedAt;
        readonly Mesh slab;
        readonly HashSet<int> toBuild = new(), stale = new(), toCook = new();
        readonly List<int> done = new();
        readonly List<Lying> lying = new();
        double nextCrack, nextFall;
        int version = -1;
        bool repaint = true, repaintBlocks = true, broken;
        float now;

        sealed class Chunk
        {
            public Mesh mesh;
            public readonly List<int> blocks = new();
            public bool stale = true;
        }

        sealed class Lying
        {
            public Transform thing;
            public int[] on;
            public Vector3 at;
            public Quaternion turn;
        }

        /// <summary>A piece's vertex; the shaders read the numbers (SpleefAttributes)</summary>
        struct Corner
        {
            public Vector3 at, normal;
            // number, -, 0 top 1 side 2 under, light
            public Vector4 chip;
            public Vector2 middle;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position), new(VertexAttribute.Normal), new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),
        };

        // one block's pieces from its middle, and where each one's vertices start
        readonly Corner[] mould, cast;
        readonly int[] first;

        /// <param name="ringOf">Each block's closing ring from the edge in</param>
        /// <param name="material">The floor's look; its shader must know SPLEEF_FLOOR</param>
        /// <param name="pictures">For every block of the grid (across x across): which picture it wears and how it lies (radians)</param>
        public SpleefFloorView(Transform parent, PieceFloor floor, Vector3 middle, float thick, int[] ringOf, Material material, Vector2[] pictures, Color dustTint)
        {
            pieces = floor;
            blocks = floor.Blocks;
            centre = middle;
            thickness = thick;
            rings = ringOf;
            dustColour = dustTint;
            root = parent;
            int n = floor.Count, b = blocks.Count, across = blocks.Across;
            due = new float[n];
            phase = new byte[n];
            System.Array.Fill(due, FloorField.Never);
            int high = (n + Wide - 1) / Wide;
            pixels = new float[Wide * high];
            System.Array.Fill(pixels, FloorField.Never);
            picture = Data(Wide, high, TextureFormat.RFloat);
            blockPicture = Data(across, across, TextureFormat.RGBAFloat);
            tiles = new Vector4[across * across];
            for (int i = 0; i < tiles.Length; i++) tiles[i] = pictures[i];
            slots = new int[b];
            for (int i = 0; i < b; i++)
            {
                var (x, z) = blocks.Spot(i);
                slots[i] = z * across + x;
            }
            look = material;
            if (look) look.EnableKeyword(Keyword);

            whole = new MeshCollider[b];
            rest = new MeshCollider[b];
            own = new Mesh[b];
            left = new Mesh[b];
            standing = new int[b];
            cookedAt = new float[b];
            System.Array.Fill(standing, floor.Per);
            slab = Slab(floor.BlockOutline, thick, 1f + ArenaKit.SeamLap / blocks.Pitch);
            bodies = Child("Blocks", Vector3.zero);
            for (int i = 0; i < b; i++)
            {
                var go = new GameObject("Block");
                go.transform.SetParent(bodies, false);
                go.transform.position = centre + blocks.Middle(i);
                var body = go.AddComponent<MeshCollider>();
                body.convex = true;
                body.sharedMesh = slab;
                whole[i] = body;
            }

            (mould, first) = Mould();
            cast = new Corner[mould.Length];
            looks = Child("FloorLook", centre);
            chunkOf = new int[b];
            chunks = Chunks();
            dust = MakeDust();
            LeaveOut();
            Finish(true);
        }

        Transform Child(string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.position = at;
            return t;
        }

        static Texture2D Data(int wide, int high, TextureFormat format) => new(wide, high, format, false, true)
        {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
        };

        // ---- building ----

        // a hair over the neighbour's: a wheel's ray right on a shared side can miss both. Its top at 0
        static Mesh Slab(Vector2[] ring, float thick, float grow)
        {
            int n = ring.Length;
            var at = new Vector3[n * 2];
            for (int k = 0; k < n; k++)
            {
                at[k] = new Vector3(ring[k].x * grow, 0f, ring[k].y * grow);
                at[k + n] = at[k] + Vector3.down * thick;
            }
            var tris = new List<int>();
            for (int k = 1; k < n - 1; k++)
            {
                tris.AddRange(new[] { 0, k + 1, k });
                tris.AddRange(new[] { n, n + k, n + k + 1 });
            }
            for (int k = 0; k < n; k++)
            {
                int m = (k + 1) % n;
                tris.AddRange(new[] { k, m, m + n, k, m + n, k + n });
            }
            var mesh = new Mesh { name = "BlockSlab", hideFlags = HideFlags.DontSave, vertices = at };
            mesh.SetTriangles(tris, 0);
            return mesh;
        }

        // a ring's corners: its top going round, four to each side, its underside
        void Cast(List<Corner> into, Vector2[] ring, Vector2 middle, int chip)
        {
            void Add(Vector3 p, Vector3 normal, float part, float light) =>
                into.Add(new Corner { at = p, normal = normal, chip = new Vector4(chip, 0f, part, light), middle = middle });
            foreach (var p in ring) Add(new Vector3(p.x, 0f, p.y), Vector3.up, 0f, 1f);
            for (int k = 0; k < ring.Length; k++)
            {
                Vector2 a = ring[k], b = ring[(k + 1) % ring.Length];
                var away = new Vector3(b.y - a.y, 0f, a.x - b.x).normalized;
                foreach (var p in new[] { a, b })
                {
                    Add(new Vector3(p.x, 0f, p.y), away, 1f, 1f);
                    Add(new Vector3(p.x, -thickness, p.y), away, 1f, 0.45f);
                }
            }
            foreach (var p in ring) Add(new Vector3(p.x, -thickness, p.y), Vector3.down, 2f, 0.4f);
        }

        (Corner[], int[]) Mould()
        {
            var all = new List<Corner>();
            var starts = new int[pieces.Per];
            for (int k = 0; k < pieces.Per; k++)
            {
                starts[k] = all.Count;
                Cast(all, pieces.Outline(k), pieces.Own(k), k);
            }
            return (all.ToArray(), starts);
        }

        Chunk[] Chunks()
        {
            var found = new Dictionary<Vector2Int, int>();
            var list = new List<Chunk>();
            for (int i = 0; i < blocks.Count; i++)
            {
                Vector3 m = blocks.Middle(i);
                var at = new Vector2Int(Mathf.FloorToInt(m.x / ChunkSize + 0.5f), Mathf.FloorToInt(m.z / ChunkSize + 0.5f));
                if (!found.TryGetValue(at, out int c))
                {
                    found[at] = c = list.Count;
                    list.Add(new Chunk());
                }
                list[c].blocks.Add(i);
                chunkOf[i] = c;
            }
            var corners = new List<Corner>();
            foreach (var chunk in list)
            {
                corners.Clear();
                foreach (int i in chunk.blocks)
                {
                    int from = corners.Count;
                    Vector3 m = blocks.Middle(i);
                    Cast(corners, pieces.BlockOutline, Vector2.zero, -1 - i);
                    for (int k = from; k < corners.Count; k++) corners[k] = Moved(corners[k], m, corners[k].chip.x);
                }
                chunk.mesh = Draws("FloorChunk", corners.ToArray());
                Index(chunk);
            }
            return list.ToArray();
        }

        static Corner Moved(Corner c, Vector3 by, float chip)
        {
            c.at += by;
            c.middle += new Vector2(by.x, by.z);
            c.chip.x = chip;
            return c;
        }

        Mesh Draws(string name, Corner[] corners)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(corners.Length, Layout);
            mesh.SetVertexBufferData(corners, 0, 0, corners.Length);
            // what falls is still seen
            var box = new Bounds(corners[0].at, Vector3.zero);
            foreach (var c in corners) box.Encapsulate(c.at);
            box.Encapsulate(box.min + Vector3.down * 45f);
            box.Expand(1f);
            mesh.bounds = box;
            var go = new GameObject(name);
            go.transform.SetParent(looks, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look;
            return mesh;
        }

        static readonly List<int> index = new();

        static void Triangle(int a, int b, int c)
        {
            index.Add(a);
            index.Add(b);
            index.Add(c);
        }

        static void Side(int v)
        {
            Triangle(v, v + 2, v + 1);
            Triangle(v + 2, v + 3, v + 1);
        }

        // whole blocks only: a broken one has a mesh of its own
        void Index(Chunk chunk)
        {
            chunk.stale = false;
            index.Clear();
            int n = pieces.BlockOutline.Length, each = n * 6;
            for (int b = 0; b < chunk.blocks.Count; b++)
            {
                if (own[chunk.blocks[b]] || standing[chunk.blocks[b]] == 0) continue;
                int v = b * each, under = v + n * 5;
                for (int k = 1; k < n - 1; k++)
                {
                    Triangle(v, v + k + 1, v + k);
                    Triangle(under, under + k, under + k + 1);
                }
                for (int k = 0; k < n; k++) Side(v + n + k * 4);
            }
            chunk.mesh.SetTriangles(index, 0, false);
        }

        // a broken block: what trembles or falls whole, what stands only its top and the sides next to those
        void Index(int block)
        {
            index.Clear();
            for (int k = 0; k < pieces.Per; k++)
            {
                int i = block * pieces.Per + k, n = pieces.Outline(k).Length, v = first[k], under = v + n * 5;
                if (phase[i] == 3) continue;
                bool stirs = phase[i] != 0, shown = stirs;
                for (int e = 1; e < n - 1; e++) Triangle(v, v + 1 + e, v + e);
                for (int e = 0; e < n; e++)
                {
                    int next = stirs ? -1 : pieces.Past(i, e);
                    if (!stirs && next >= 0 && phase[next] == 0) continue;
                    Side(v + n + e * 4);
                    shown = true;
                }
                if (!shown) continue;
                for (int e = 1; e < n - 1; e++) Triangle(under, under + e, under + e + 1);
            }
            own[block].SetTriangles(index, 0, false);
        }

        void Build(int block)
        {
            Vector3 m = blocks.Middle(block);
            int from = block * pieces.Per;
            for (int k = 0; k < mould.Length; k++) cast[k] = Moved(mould[k], m, mould[k].chip.x + from);
            own[block] = Draws("BrokenBlock", cast);
            chunks[chunkOf[block]].stale = true;
        }

        /// <summary>Something that lies on the floor: it trembles and falls with the first piece under it that goes</summary>
        public void Lay(Transform thing)
        {
            var on = new List<int>();
            var renderers = thing.GetComponentsInChildren<Renderer>();
            Vector3 at = thing.position;
            if (renderers.Length > 0)
            {
                var box = renderers[0].bounds;
                foreach (var r in renderers) box.Encapsulate(r.bounds);
                at = box.center;
                // pieces it covers with more than its rim
                float x = box.extents.x * 0.85f, z = box.extents.z * 0.85f;
                int a = Mathf.CeilToInt(x / (pieces.Pitch * 0.8f)), b = Mathf.CeilToInt(z / (pieces.Pitch * 0.8f));
                for (int i = -a; i <= a; i++)
                    for (int k = -b; k <= b; k++)
                    {
                        int under = pieces.At(at + new Vector3(a > 0 ? x * i / a : 0f, 0f, b > 0 ? z * k / b : 0f) - centre);
                        if (under >= 0 && !on.Contains(under)) on.Add(under);
                    }
            }
            if (on.Count == 0 && pieces.At(at - centre) is var one and >= 0) on.Add(one);
            if (on.Count > 0) lying.Add(new Lying { thing = thing, on = on.ToArray(), at = thing.position, turn = thing.rotation });
        }

        // ---- every frame ----

        /// <param name="heat">How far each block glows by the map's own heat (0: not), its pieces glow instead of blinking; null: none</param>
        public void Draw(PartyModeNet net, bool live, bool playing, Vector3 listener, int previewRing = -1, float[] heat = null)
        {
            if (!live || !net.Floor.Ready)
            {
                if (broken) Mend();
                return;
            }
            var field = net.Floor;
            now = (float)(net.ServerNow - field.Start);
            if (field.Version != version)
            {
                if (broken) Mend();
                version = field.Version;
                field.Changed.Clear();
                for (int i = 0; i < due.Length; i++)
                    if (!field.Solid(i)) Goes(i, field.Due(i));
            }
            foreach (int i in field.Changed)
            {
                Goes(i, field.Due(i));
                if (!playing || now < nextCrack || due[i] < now || due[i] >= FloorField.Never || !Near(i, listener)) continue;
                SoundBank.PlayAt(SoundBank.Clank, centre + pieces.Middle(i), 0.2f);
                nextCrack = now + 0.18;
            }
            field.Changed.Clear();
            Advance(playing, listener);
            float blink = -(0.1f + 0.4f * Blink(now * 1.1f));
            for (int b = 0; b < rings.Length; b++)
            {
                float z = heat != null && heat[b] > 0f ? heat[b] : previewRing >= 0 && rings[b] == previewRing ? blink : 0f;
                if (tiles[slots[b]].z == z) continue;
                tiles[slots[b]].z = z;
                repaintBlocks = true;
            }
            Finish(false);
        }

        void Goes(int i, float at)
        {
            if (due[i] == at) return;
            due[i] = pixels[i] = at;
            repaint = broken = true;
            int block = i / pieces.Per;
            bool stands = at >= FloorField.Never;
            if (!stands && phase[i] >= 2) return;
            if (stands && phase[i] >= 2)
            {
                standing[block]++;
                toCook.Add(block);
            }
            if (!stands && phase[i] == 0) active.Add(i);
            phase[i] = (byte)(stands ? 0 : 1);
            if (stands) active.Remove(i);
            toBuild.Add(block);
            Stir(i);
        }

        // it is drawn otherwise from now on, and so are those round it
        void Stir(int i)
        {
            stale.Add(i / pieces.Per);
            int n = pieces.Outline(i).Length;
            for (int e = 0; e < n; e++)
                if (pieces.Past(i, e) is var next and >= 0) stale.Add(next / pieces.Per);
        }

        void Advance(bool effects, Vector3 listener)
        {
            int kept = 0;
            for (int a = 0; a < active.Count; a++)
            {
                int i = active[a];
                float age = now - due[i];
                if (age >= 0f && phase[i] == 1)
                {
                    phase[i] = 2;
                    int block = i / pieces.Per;
                    standing[block]--;
                    toCook.Add(block);
                    if (effects && age < 0.5f)
                    {
                        if (now >= nextFall && Near(i, listener))
                        {
                            SoundBank.PlayAt(SoundBank.Crunch, centre + pieces.Middle(i), 0.35f);
                            nextFall = now + 0.12;
                        }
                        // one for every few of them, as many go at once
                        if (i % 3 == 0) Puff(i, listener);
                    }
                }
                if (age >= FallDuration)
                {
                    phase[i] = 3;
                    stale.Add(i / pieces.Per);
                    continue;
                }
                active[kept++] = i;
            }
            active.RemoveRange(kept, active.Count - kept);
        }

        void Finish(bool all)
        {
            int left_ = all ? int.MaxValue : BuildsAFrame;
            done.Clear();
            foreach (int b in toBuild)
            {
                if (own[b])
                {
                    done.Add(b);
                    continue;
                }
                if (left_-- <= 0) break;
                Build(b);
                stale.Add(b);
                done.Add(b);
            }
            foreach (int b in done) toBuild.Remove(b);
            foreach (int b in stale)
                if (own[b]) Index(b);
            stale.Clear();
            foreach (var chunk in chunks)
                if (chunk.stale) Index(chunk);

            left_ = all ? int.MaxValue : CooksAFrame;
            done.Clear();
            foreach (int b in toCook)
            {
                if (standing[b] > 0 && !all && (now - cookedAt[b] < CookEvery && now >= cookedAt[b] || Ending(b))) continue;
                if (standing[b] > 0 && left_-- <= 0) break;
                Cook(b);
                cookedAt[b] = now;
                done.Add(b);
            }
            foreach (int b in done) toCook.Remove(b);
            Publish();
            foreach (var l in lying) Carry(l);
        }

        // the rest of the block goes within a blink too: not worth a collider
        bool Ending(int block)
        {
            for (int i = block * pieces.Per; i < (block + 1) * pieces.Per; i++)
                if (due[i] > now + 0.25f) return false;
            return true;
        }

        static readonly List<Vector3> corner = new();

        // what is left of a block to drive on: the tops of its pieces, and walls down into the holes
        void Cook(int block)
        {
            bool intact = standing[block] == pieces.Per, some = standing[block] > 0 && !intact;
            whole[block].enabled = intact;
            if (!some)
            {
                if (rest[block]) rest[block].enabled = false;
                return;
            }
            corner.Clear();
            index.Clear();
            float grow = 1f + ArenaKit.SeamLap / blocks.Pitch;
            for (int k = 0; k < pieces.Per; k++)
            {
                int i = block * pieces.Per + k;
                if (phase[i] >= 2) continue;
                var ring = pieces.Outline(k);
                int v = corner.Count, n = ring.Length;
                foreach (var p in ring) corner.Add(new Vector3(p.x * grow, 0f, p.y * grow));
                foreach (var p in ring) corner.Add(new Vector3(p.x * grow, -thickness, p.y * grow));
                for (int e = 1; e < n - 1; e++) Triangle(v, v + e + 1, v + e);
                for (int e = 0; e < n; e++)
                {
                    int next = pieces.Past(i, e);
                    if (next >= 0 && phase[next] < 2) continue;
                    int m = (e + 1) % n;
                    Triangle(v + e, v + m, v + m + n);
                    Triangle(v + e, v + m + n, v + e + n);
                }
            }
            var mesh = left[block];
            if (!mesh)
            {
                mesh = left[block] = new Mesh { name = "BlockRest", hideFlags = HideFlags.DontSave };
                mesh.MarkDynamic();
                rest[block] = whole[block].gameObject.AddComponent<MeshCollider>();
                rest[block].cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
            }
            mesh.Clear();
            mesh.SetVertices(corner);
            mesh.SetTriangles(index, 0);
            // the same mesh again is cooked anew only when it is set anew
            rest[block].sharedMesh = null;
            rest[block].sharedMesh = mesh;
            rest[block].enabled = true;
        }

        void Publish()
        {
            if (repaint)
            {
                picture.SetPixelData(pixels, 0);
                picture.Apply(false);
            }
            if (repaintBlocks)
            {
                blockPicture.SetPixelData(tiles, 0);
                blockPicture.Apply(false);
            }
            repaint = repaintBlocks = false;
            // only one such floor stands at a time
            Shader.SetGlobalTexture(ChipsId, picture);
            Shader.SetGlobalTexture(BlocksId, blockPicture);
            Shader.SetGlobalVector(FloorId, new Vector4(centre.x, centre.z, blocks.Pitch, blocks.Hex ? blocks.Across : -blocks.Across));
            Shader.SetGlobalVector(CutId, new Vector4(blocks.Hex ? 0f : Mathf.Repeat(blocks.Middle(0).x, blocks.Pitch), pieces.Pitch, thickness, pieces.Row));
            Shader.SetGlobalFloat(NowId, now);
        }

        // ---- the editor's stills, without a round ----

        /// <summary>Pieces as they look at a moment: below 0 so long before they go, else falling</summary>
        public void Still(IEnumerable<int> which, float secondsPast)
        {
            now = 100f;
            foreach (int i in which) Goes(i, now - secondsPast);
            Advance(false, Vector3.zero);
            Finish(true);
        }

        // the pieces past the floor's outline were never there
        void LeaveOut()
        {
            for (int b = 0; b < own.Length; b++)
            {
                if (pieces.Lack(b) == 0) continue;
                for (int i = b * pieces.Per; i < (b + 1) * pieces.Per; i++)
                {
                    if (!pieces.Missing(i)) continue;
                    due[i] = pixels[i] = -FloorField.Long;
                    phase[i] = 3;
                }
                standing[b] -= pieces.Lack(b);
                chunks[chunkOf[b]].stale = true;
                toCook.Add(b);
                if (standing[b] > 0) toBuild.Add(b);
            }
        }

        /// <summary>Every piece back in its place</summary>
        public void Mend()
        {
            broken = false;
            version = -1;
            System.Array.Fill(due, FloorField.Never);
            System.Array.Fill(pixels, FloorField.Never);
            System.Array.Clear(phase, 0, phase.Length);
            active.Clear();
            toBuild.Clear();
            stale.Clear();
            toCook.Clear();
            for (int b = 0; b < own.Length; b++)
            {
                standing[b] = pieces.Per;
                cookedAt[b] = float.NegativeInfinity;
                whole[b].enabled = true;
                if (rest[b]) rest[b].enabled = false;
                own[b] = null;
            }
            for (int k = looks.childCount - 1; k >= 0; k--)
            {
                var go = looks.GetChild(k).gameObject;
                if (go.name != "BrokenBlock") continue;
                Remove(go.GetComponent<MeshFilter>().sharedMesh);
                go.SetActive(false);
                Remove(go);
            }
            LeaveOut();
            for (int i = 0; i < tiles.Length; i++) tiles[i].z = 0f;
            foreach (var chunk in chunks) chunk.stale = true;
            repaint = repaintBlocks = true;
            Finish(true);
        }

        // where the first of the pieces under it is, the way the shader moves them
        void Carry(Lying l)
        {
            if (!l.thing) return;
            float soonest = FloorField.Never;
            foreach (int i in l.on) soonest = Mathf.Min(soonest, due[i]);
            float age = now - soonest;
            bool there = age < FallDuration;
            if (l.thing.gameObject.activeSelf != there) l.thing.gameObject.SetActive(there);
            if (!there) return;
            float progress = Mathf.Clamp01(1f + age / Alarm), k = soonest >= FloorField.Never || age >= 0f ? 0f : Mathf.Lerp(0.6f, 3f, progress * progress);
            float down = age > 0f ? 0.5f * Gravity * age * age : 0f, spin = age > 0f ? age * 30f : 0f, t = Time.time, seed = l.on[0] * 2.4f;
            // a little up, or the shaking pieces come through it
            float a = Mathf.Sin(t * 47f + seed), b = Mathf.Sin(t * 61f + seed * 1.7f);
            l.thing.SetPositionAndRotation(l.at + new Vector3(a * 0.03f * k, (0.05f + b * 0.02f) * k - down, b * 0.03f * k), Quaternion.Euler(b * k + spin, 0f, a * k) * l.turn);
        }

        bool Near(int piece, Vector3 listener) => (centre + pieces.Middle(piece) - listener).sqrMagnitude < 32f * 32f;

        // 0..1 and back once a beat, quick to light and slower to go out
        static float Blink(float beats)
        {
            float t = Mathf.Repeat(beats, 1f);
            return t < 0.25f ? Mathf.SmoothStep(0f, 1f, t * 4f) : Mathf.SmoothStep(1f, 0f, (t - 0.25f) / 0.75f);
        }

        // ---- dust ----

        void Puff(int i, Vector3 listener)
        {
            Vector3 at = centre + pieces.Middle(i);
            if (!dust || (at - listener).sqrMagnitude > 70f * 70f) return;
            for (int k = 0; k < 2; k++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var colour = dustColour * Random.Range(0.85f, 1.1f);
                colour.a = dustColour.a;
                if (!dust.isPlaying) dust.Play();
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = at + way * Random.Range(0.2f, pieces.Pitch), velocity = way * Random.Range(0.3f, 1f) + Vector3.up * Random.Range(0.1f, 0.6f),
                    startSize = Random.Range(0.9f, 1.7f), startLifetime = Random.Range(0.5f, 1f), startColor = colour, rotation = Random.Range(0f, 360f),
                }, 1);
            }
        }

        ParticleSystem MakeDust()
        {
            var go = new GameObject("BreakDust");
            go.transform.SetParent(root, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(system, FxKind.Smoke, 0.2f))
            {
                Remove(go);
                return null;
            }
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 500;
            main.playOnAwake = false;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));
            return system;
        }

        static void Remove(Object thing)
        {
            if (!thing) return;
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }

        /// <summary>Objects go with the map's root, what is not one goes here</summary>
        public void Dispose()
        {
            Remove(slab);
            foreach (var mesh in own) Remove(mesh);
            foreach (var mesh in left) Remove(mesh);
            foreach (var chunk in chunks) Remove(chunk.mesh);
            Remove(picture);
            Remove(blockPicture);
            lying.Clear();
        }

    }
}
