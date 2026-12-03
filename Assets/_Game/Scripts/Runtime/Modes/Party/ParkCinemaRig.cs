using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// PARK USTASI's drive-in (Map_Park_Cinema, built by PrototypeBuilder.ParkCinema from ParkCinema.fbx): the film loop on
    /// the big screen (drawn by hand into a small texture: a countdown leader, a road movie, a saucer over a town, a
    /// romance, the end card, with scratches and flicker), the projector's beam and the screen's light following the
    /// picture, the reels and the popcorn bucket turning, the marquee bulbs chasing, the speaker posts whipping aside when
    /// a car brushes them (they have no collider: a row of them must not stop anybody), and a tall green column over each
    /// lit bay, since the lot is too big and too dark to find one by its floor marks alone. Every machine, looks only.
    /// </summary>
    public sealed class ParkCinemaRig : MonoBehaviour
    {
        const int FilmWidth = 128, FilmHeight = 64;
        const float FilmFps = 12f;
        const float LeaderSeconds = 3f, RoadSeconds = 11f, SaucerSeconds = 10f, RomanceSeconds = 9f, EndSeconds = 3f;
        const float LoopSeconds = LeaderSeconds + RoadSeconds + SaucerSeconds + RomanceSeconds + EndSeconds;
        const float PostReach = 1.5f, PostStiffness = 90f, PostDamping = 5f, PostPush = 2600f, PostMaxTilt = 72f;
        const float BeaconHeight = 26f, BeaconRadius = 2.3f;
        const int MaxBeacons = 12;

        static readonly Color BeaconColor = new(0.3f, 1f, 0.45f);

        [SerializeField] ParkingHallView hall;
        [SerializeField] Renderer film;
        [SerializeField] Light filmLight;
        [SerializeField] Transform lens;
        [SerializeField] Transform[] posts = new Transform[0];
        [SerializeField] Transform[] reels = new Transform[0];
        [SerializeField] Transform popcorn;
        [SerializeField] Renderer bulbsA, bulbsB;

        /// <summary>Editor (the map's builder): what it moves.</summary>
        public void Setup(ParkingHallView hall, Renderer film, Light filmLight, Transform lens, Transform[] posts, Transform[] reels,
            Transform popcorn, Renderer bulbsA, Renderer bulbsB)
        {
            this.hall = hall;
            this.film = film;
            this.filmLight = filmLight;
            this.lens = lens;
            this.posts = posts;
            this.reels = reels;
            this.popcorn = popcorn;
            this.bulbsA = bulbsA;
            this.bulbsB = bulbsB;
        }

        Texture2D texture;
        Material filmMaterial, beamMaterial, beaconMaterial;
        Mesh beamMesh;
        readonly Color32[] pixels = new Color32[FilmWidth * FilmHeight];
        readonly List<GameObject> beacons = new();
        float nextFrame, lightBase;
        Vector3 reelAxis = Vector3.forward;
        Color filmAverage = Color.white;
        float filmLevel = 0.5f;
        System.Random grain;

        // The posts' spring: how far each leans, how fast, which way.
        Quaternion[] postRest;
        float[] postTilt, postSpeed;
        Vector3[] postAxis;

        void Awake()
        {
            grain = new System.Random(19571);
            texture = new Texture2D(FilmWidth, FilmHeight, TextureFormat.RGBA32, false)
            {
                name = "ParkCinemaFilm", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            if (film)
            {
                filmMaterial = film.material;
                filmMaterial.SetTexture("_BaseMap", texture);
                filmMaterial.SetColor("_BaseColor", new Color(1.5f, 1.5f, 1.5f));
            }
            if (filmLight) lightBase = filmLight.intensity;
            BuildBeam();

            postRest = new Quaternion[posts.Length];
            postTilt = new float[posts.Length];
            postSpeed = new float[posts.Length];
            postAxis = new Vector3[posts.Length];
            for (int i = 0; i < posts.Length; i++)
                if (posts[i]) postRest[i] = posts[i].rotation;
        }

        void OnDestroy()
        {
            if (texture) Destroy(texture);
            if (filmMaterial) Destroy(filmMaterial);
            if (beamMaterial) Destroy(beamMaterial);
            if (beaconMaterial) Destroy(beaconMaterial);
            if (beamMesh) Destroy(beamMesh);
        }

        void Update()
        {
            float now = Time.time;
            if (now >= nextFrame)
            {
                nextFrame = now + 1f / FilmFps;
                DrawFilm(now % LoopSeconds);
            }
            if (filmLight)
            {
                filmLight.color = filmAverage;
                filmLight.intensity = lightBase * Mathf.Lerp(0.45f, 1.25f, filmLevel);
            }
            if (beamMaterial)
                ArenaKit.SetColor(beamMaterial, new Color(Mathf.Lerp(0.8f, filmAverage.r, 0.5f), Mathf.Lerp(0.85f, filmAverage.g, 0.5f),
                    Mathf.Lerp(0.95f, filmAverage.b, 0.5f), Mathf.Lerp(0.035f, 0.1f, filmLevel)));

            foreach (var reel in reels)
                if (reel) reel.Rotate(reelAxis, 70f * Time.deltaTime, Space.World);
            if (popcorn) popcorn.Rotate(Vector3.up, 28f * Time.deltaTime, Space.World);

            bool flip = Mathf.FloorToInt(now * 2.5f) % 2 == 0;
            if (bulbsA) bulbsA.enabled = flip;
            if (bulbsB) bulbsB.enabled = !flip;

            UpdatePosts(Time.deltaTime);
            UpdateBeacons(now);
        }

        // ================= The projector's beam =================

        // Three frustums from the lens to the sheet, one inside the other (a brighter core), both ways round.
        void BuildBeam()
        {
            if (!film || !lens) return;
            Vector3 flat = film.transform.position - lens.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) reelAxis = flat.normalized;

            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            Vector3 middle = film.transform.position;
            Vector3[] corners =
            {
                film.transform.TransformPoint(new Vector3(-0.5f, -0.5f, 0f)), film.transform.TransformPoint(new Vector3(0.5f, -0.5f, 0f)),
                film.transform.TransformPoint(new Vector3(0.5f, 0.5f, 0f)), film.transform.TransformPoint(new Vector3(-0.5f, 0.5f, 0f)),
            };
            foreach (float scale in new[] { 1f, 0.68f, 0.36f })
                for (int c = 0; c < 4; c++)
                {
                    int at = vertices.Count;
                    vertices.Add(lens.position);
                    vertices.Add(Vector3.Lerp(middle, corners[c], scale));
                    vertices.Add(Vector3.Lerp(middle, corners[(c + 1) % 4], scale));
                    colors.Add(Color.white);
                    colors.Add(new Color(1f, 1f, 1f, 0.3f));
                    colors.Add(new Color(1f, 1f, 1f, 0.3f));
                    triangles.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 1 });
                }
            beamMesh = new Mesh { name = "ParkCinemaBeam" };
            beamMesh.SetVertices(vertices);
            beamMesh.SetColors(colors);
            beamMesh.SetTriangles(triangles, 0);
            beamMesh.RecalculateBounds();

            var beam = new GameObject("ProjectorBeam");
            beam.transform.SetParent(transform, false);
            beam.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            beam.transform.localScale = Vector3.one;
            beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
            var renderer = beam.AddComponent<MeshRenderer>();
            beamMaterial = ArenaKit.Fade(new Color(0.85f, 0.9f, 1f, 0.06f));
            renderer.sharedMaterial = beamMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ================= The speaker posts =================

        void UpdatePosts(float dt)
        {
            if (postRest == null) return;
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld) continue;
                Vector3 at = car.transform.position;
                for (int i = 0; i < posts.Length; i++)
                {
                    var post = posts[i];
                    if (!post) continue;
                    Vector3 away = post.position - at;
                    away.y = 0f;
                    float sqr = away.sqrMagnitude;
                    if (sqr > PostReach * PostReach || sqr < 0.0001f) continue;
                    postAxis[i] = Vector3.Cross(Vector3.up, away.normalized);
                    postSpeed[i] += PostPush * (1f - Mathf.Sqrt(sqr) / PostReach) * dt;
                }
            }
            for (int i = 0; i < posts.Length; i++)
            {
                if (!posts[i] || (Mathf.Abs(postTilt[i]) < 0.05f && Mathf.Abs(postSpeed[i]) < 0.05f)) continue;
                postSpeed[i] += (-PostStiffness * postTilt[i] - PostDamping * postSpeed[i]) * dt;
                postTilt[i] = Mathf.Clamp(postTilt[i] + postSpeed[i] * dt, -PostMaxTilt, PostMaxTilt);
                bool settled = Mathf.Abs(postTilt[i]) < 0.05f && Mathf.Abs(postSpeed[i]) < 0.05f;
                posts[i].rotation = settled ? postRest[i] : Quaternion.AngleAxis(postTilt[i], postAxis[i]) * postRest[i];
            }
        }

        // ================= The columns over the lit bays =================

        void UpdateBeacons(float now)
        {
            var net = PartyModeNet.Instance;
            int used = 0;
            if (net && hall && net.CellCount == hall.Bays.Length)
                for (int i = 0; i < hall.Bays.Length && used < MaxBeacons; i++)
                {
                    if (net.Cell(i) != 1 || net.ParkedCar(i) != 0) continue;
                    var beacon = Beacon(used++);
                    beacon.transform.position = hall.transform.TransformPoint(hall.Bays[i].position) + Vector3.up * (BeaconHeight * 0.5f);
                    if (!beacon.activeSelf) beacon.SetActive(true);
                }
            for (int i = used; i < beacons.Count; i++)
                if (beacons[i].activeSelf) beacons[i].SetActive(false);
            if (used > 0 && beaconMaterial)
                ArenaKit.SetColor(beaconMaterial, new Color(BeaconColor.r, BeaconColor.g, BeaconColor.b, 0.16f + 0.1f * Mathf.Sin(now * 6f)));
        }

        GameObject Beacon(int index)
        {
            while (beacons.Count <= index)
            {
                beaconMaterial ??= ArenaKit.Fade(new Color(BeaconColor.r, BeaconColor.g, BeaconColor.b, 0.2f));
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                DestroyImmediate(go.GetComponent<Collider>());
                go.name = "BayBeacon";
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(BeaconRadius, BeaconHeight * 0.5f, BeaconRadius);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = beaconMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                go.SetActive(false);
                beacons.Add(go);
            }
            return beacons[index];
        }

        // ================= The film =================

        void DrawFilm(float t)
        {
            float length;
            if (t < LeaderSeconds) { Leader(t); length = LeaderSeconds; }
            else if ((t -= LeaderSeconds) < RoadSeconds) { RoadMovie(t); length = RoadSeconds; }
            else if ((t -= RoadSeconds) < SaucerSeconds) { Saucer(t); length = SaucerSeconds; }
            else if ((t -= SaucerSeconds) < RomanceSeconds) { Romance(t); length = RomanceSeconds; }
            else { t -= RomanceSeconds; EndCard(t); length = EndSeconds; }
            float fade = Mathf.Clamp01(Mathf.Min(t, length - t) / 0.35f);
            Finish(fade);
        }

        // What a real print adds: a flicker over the whole frame, dust, a scratch; then the frame goes up.
        void Finish(float fade)
        {
            float flicker = fade * (0.9f + 0.1f * (float)grain.NextDouble());
            int scratch = grain.NextDouble() < 0.35 ? grain.Next(FilmWidth) : -1;
            for (int n = grain.Next(5); n > 0; n--)
                pixels[grain.Next(pixels.Length)] = new Color32(235, 230, 215, 255);
            long r = 0, g = 0, b = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                if (scratch >= 0 && i % FilmWidth == scratch && grain.NextDouble() < 0.8) p = new Color32(200, 196, 185, 255);
                p.r = (byte)(p.r * flicker);
                p.g = (byte)(p.g * flicker);
                p.b = (byte)(p.b * flicker);
                pixels[i] = p;
                r += p.r;
                g += p.g;
                b += p.b;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            float scale = 1f / (pixels.Length * 255f);
            Color average = new(r * scale, g * scale, b * scale);
            filmLevel = Mathf.Clamp01((average.r + average.g + average.b) / 1.5f);
            // The light's colour alone (its strength is the level): pale, the film's tint over white.
            float top = Mathf.Max(average.r, Mathf.Max(average.g, average.b), 0.05f);
            filmAverage = Color.Lerp(Color.white, new Color(average.r / top, average.g / top, average.b / top), 0.65f);
        }

        // ----- Countdown leader: a sweep round a ring, the number in it.
        void Leader(float t)
        {
            Sky(new Color32(60, 60, 58, 255), new Color32(95, 95, 90, 255));
            int cx = FilmWidth / 2, cy = FilmHeight / 2;
            float sweep = (t % 1f) * Mathf.PI * 2f;
            for (int y = 0; y < FilmHeight; y++)
                for (int x = 0; x < FilmWidth; x++)
                {
                    int dx = x - cx, dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dx, dy);
                    if (a < 0f) a += Mathf.PI * 2f;
                    if (d < 26f && a < sweep) Set(x, y, new Color32(130, 130, 124, 255));
                    if ((d > 26f && d < 28f) || (d > 21f && d < 22f) || x == cx || y == cy) Set(x, y, new Color32(225, 222, 210, 255));
                }
            Text(Mathf.Clamp(3 - Mathf.FloorToInt(t), 1, 3).ToString(), cx - 9, cy - 15, 6, new Color32(20, 20, 20, 255));
        }

        // ----- Road movie: a sunset, the hills sliding by, a little car on the road.
        void RoadMovie(float t)
        {
            Sky(new Color32(255, 160, 70, 255), new Color32(90, 40, 120, 255));
            Disc(92 - (int)(t * 1.4f), 38 - (int)(t * 0.9f), 13, new Color32(255, 225, 120, 255));
            Ridge(t * 3f, 22, 9, 0.09f, new Color32(95, 45, 90, 255));
            Ridge(t * 7f, 18, 6, 0.17f, new Color32(50, 25, 55, 255));
            Rect(0, 0, FilmWidth, 16, new Color32(35, 32, 38, 255));
            for (int x = -(int)(t * 60f) % 16; x < FilmWidth; x += 16)
                Rect(x, 7, x + 8, 9, new Color32(240, 215, 110, 255));
            int bounce = Mathf.RoundToInt(Mathf.Abs(Mathf.Sin(t * 7f)) * 1.3f);
            int car = 24 + (int)(Mathf.Sin(t * 0.7f) * 12f);
            Rect(car, 12 + bounce, car + 30, 19 + bounce, new Color32(205, 40, 45, 255));
            Rect(car + 7, 19 + bounce, car + 22, 25 + bounce, new Color32(170, 30, 40, 255));
            Rect(car + 9, 20 + bounce, car + 20, 24 + bounce, new Color32(150, 215, 240, 255));
            Disc(car + 7, 11, 4, new Color32(15, 15, 18, 255));
            Disc(car + 23, 11, 4, new Color32(15, 15, 18, 255));
            int spoke = Mathf.FloorToInt(t * 20f) % 2;
            Set(car + 7 + spoke, 11, new Color32(190, 190, 190, 255));
            Set(car + 23 - spoke, 11, new Color32(190, 190, 190, 255));
        }

        // ----- A saucer over a town at night, its beam lifting a cow.
        void Saucer(float t)
        {
            Sky(new Color32(30, 45, 95, 255), new Color32(6, 8, 28, 255));
            for (int i = 0; i < 30; i++)
                Set((i * 37 + 11) % FilmWidth, 26 + (i * 23) % 38, new Color32(230, 230, 200, 255));
            Disc(108, 50, 7, new Color32(235, 235, 210, 255));
            int[] towers = { 14, 22, 12, 28, 18, 24, 11, 20, 26, 13, 21 };
            for (int i = 0; i < towers.Length; i++)
            {
                int x0 = i * 12, top = towers[i];
                Rect(x0, 0, x0 + 11, top, new Color32(14, 16, 30, 255));
                for (int wy = 3; wy < top - 2; wy += 4)
                    for (int wx = x0 + 2; wx < x0 + 10; wx += 3)
                        if ((wx * 7 + wy * 13 + i) % 3 != 0) Set(wx, wy, new Color32(250, 220, 110, 255));
            }
            int sx = 64 + (int)(Mathf.Sin(t * 0.6f) * 34f), sy = 44 + (int)(Mathf.Sin(t * 2.1f) * 2f);
            for (int y = 0; y < sy; y++)
            {
                int half = 2 + (sy - y) / 3;
                for (int x = sx - half; x <= sx + half; x++)
                    if (In(x, y))
                    {
                        var p = pixels[x + y * FilmWidth];
                        pixels[x + y * FilmWidth] = new Color32((byte)(p.r / 2 + 70), (byte)(p.g / 2 + 120), (byte)(p.b / 2 + 80), 255);
                    }
            }
            int cowY = Mathf.Min(sy - 6, (int)(t * 5f));
            Rect(sx - 4, cowY, sx + 4, cowY + 4, new Color32(240, 240, 235, 255));
            Rect(sx - 2, cowY + 1, sx + 1, cowY + 3, new Color32(30, 30, 30, 255));
            Rect(sx + 4, cowY + 2, sx + 6, cowY + 5, new Color32(240, 240, 235, 255));
            Rect(sx - 13, sy, sx + 14, sy + 3, new Color32(165, 175, 190, 255));
            Rect(sx - 6, sy + 3, sx + 7, sy + 7, new Color32(120, 220, 200, 255));
            for (int i = 0; i < 5; i++)
                Set(sx - 12 + i * 6, sy + 1, (Mathf.FloorToInt(t * 8f) + i) % 2 == 0 ? new Color32(255, 80, 60, 255) : new Color32(255, 230, 90, 255));
        }

        // ----- Romance: two heads in the dusk, closing in, then a heart.
        void Romance(float t)
        {
            Sky(new Color32(255, 170, 170, 255), new Color32(150, 60, 120, 255));
            Disc(64, 36, 22, new Color32(255, 215, 170, 255));
            float close = Mathf.Clamp01(t / 6f);
            int gap = (int)Mathf.Lerp(42f, 11f, close);
            var dark = new Color32(35, 18, 38, 255);
            int left = 64 - gap, right = 64 + gap;
            Disc(left, 32, 11, dark);
            Rect(left - 5, 0, left + 6, 24, dark);
            Rect(left - 16, 0, left + 16, 12, dark);
            Disc(right, 34, 10, dark);
            Rect(right - 5, 0, right + 6, 26, dark);
            Rect(right - 15, 0, right + 15, 11, dark);
            for (int i = -10; i <= -1; i++) Rect(right + i, 38 + (i + 10) / 3, right + 11, 44, dark); // her hair
            if (t < 6f) return;
            int size = Mathf.Min(7, (int)((t - 6f) * 7f));
            var red = new Color32(240, 40, 70, 255);
            Disc(64 - size / 2, 52, size / 2 + 1, red);
            Disc(64 + size / 2, 52, size / 2 + 1, red);
            for (int y = 0; y <= size; y++)
                Rect(64 - size + y, 51 - y, 64 + size - y + 1, 52 - y, red);
        }

        void EndCard(float t)
        {
            Rect(0, 0, FilmWidth, FilmHeight, new Color32(12, 10, 10, 255));
            string end = Localization.Loc.T("sign.cinema.end");
            Text(end, (FilmWidth - (end.Length * 4 - 1) * 7) / 2, 19, 7, new Color32(240, 232, 210, 255));
            Rect(26, 12, 102, 14, new Color32(200, 40, 40, 255));
            Rect(26, 58, 102, 60, new Color32(200, 40, 40, 255));
        }

        // ----- Drawing

        static bool In(int x, int y) => x >= 0 && y >= 0 && x < FilmWidth && y < FilmHeight;

        void Set(int x, int y, Color32 c)
        {
            if (In(x, y)) pixels[x + y * FilmWidth] = c;
        }

        void Rect(int x0, int y0, int x1, int y1, Color32 c)
        {
            x0 = Mathf.Max(x0, 0);
            y0 = Mathf.Max(y0, 0);
            x1 = Mathf.Min(x1, FilmWidth);
            y1 = Mathf.Min(y1, FilmHeight);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    pixels[x + y * FilmWidth] = c;
        }

        void Disc(int cx, int cy, int r, Color32 c)
        {
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Set(x, y, c);
        }

        void Sky(Color32 low, Color32 high)
        {
            for (int y = 0; y < FilmHeight; y++)
            {
                var c = Color32.Lerp(low, high, (float)y / (FilmHeight - 1));
                for (int x = 0; x < FilmWidth; x++) pixels[x + y * FilmWidth] = c;
            }
        }

        void Ridge(float scroll, int height, int swing, float frequency, Color32 c)
        {
            for (int x = 0; x < FilmWidth; x++)
            {
                float u = (x + scroll) * frequency;
                int top = height + (int)((Mathf.Sin(u) + 0.5f * Mathf.Sin(u * 2.3f + 1f)) * swing * 0.7f);
                for (int y = 0; y < top && y < FilmHeight; y++) pixels[x + y * FilmWidth] = c;
            }
        }

        // A 3 x 5 font: just what the film says (the end card's word in each language, "sign.cinema.end").
        static readonly Dictionary<char, string[]> Glyphs = new()
        {
            { '1', new[] { ".#.", "##.", ".#.", ".#.", "###" } },
            { '2', new[] { "##.", "..#", ".#.", "#..", "###" } },
            { '3', new[] { "##.", "..#", ".#.", "..#", "##." } },
            { 'S', new[] { ".##", "#..", ".#.", "..#", "##." } },
            { 'O', new[] { ".#.", "#.#", "#.#", "#.#", ".#." } },
            { 'N', new[] { "#.#", "###", "###", "#.#", "#.#" } },
            { 'E', new[] { "###", "#..", "##.", "#..", "###" } },
            { 'D', new[] { "##.", "#.#", "#.#", "#.#", "##." } },
        };

        void Text(string text, int x, int y, int scale, Color32 c)
        {
            foreach (char ch in text)
            {
                if (Glyphs.TryGetValue(ch, out var rows))
                    for (int r = 0; r < rows.Length; r++)
                        for (int k = 0; k < 3; k++)
                            if (rows[r][k] == '#')
                                Rect(x + k * scale, y + (4 - r) * scale, x + (k + 1) * scale, y + (5 - r) * scale, c);
                x += 4 * scale;
            }
        }
    }
}
