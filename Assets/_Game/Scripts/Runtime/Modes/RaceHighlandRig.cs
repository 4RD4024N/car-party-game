using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// YARIŞ "İskoç Yaylaları" (Map_Race_Highland, built by PrototypeBuilder.RaceHighland from RaceHighland.fbx): the map's
    /// life, none of it touching a car, every machine playing it from the server clock so nothing is sent.
    /// <list type="bullet">
    /// <item>Sheep wander and graze inside their round paddocks (never past <see cref="SheepReach"/> from the middle: the fence
    /// stands at 14 m).</item>
    /// <item>Mist rolls: soft cards drift down the wind, each fading in and out over its run and away as the camera nears it.</item>
    /// <item>The piper sways on the gatehouse's tower and his pipes carry over the approach to the esses; clan flags wave at the start; the
    /// boat bobs at the jetty; crows wheel round the keep.</item>
    /// </list>
    /// </summary>
    public class RaceHighlandRig : MonoBehaviour
    {
        const float SheepReach = 11.5f;   // m from a paddock's middle, the sheep's own middle (1 m long each way from it)
        const float SheepRoam = 3.2f;     // m about its home
        const float MistRun = 130f;       // m each card drifts before it starts over
        const float MistAlpha = 0.36f;
        const float MistNear = 22f, MistFar = 85f;
        static readonly Vector3 Wind = new Vector3(0.94f, 0f, 0.34f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [SerializeField] Transform[] sheep = new Transform[0];
        [SerializeField] Transform[] sheepPaddocks = new Transform[0];
        [SerializeField] Transform sheepNose, sheepTail;
        [SerializeField] Transform[] flags = new Transform[0];
        [SerializeField] Transform boat, crows, piper, pipes;
        [SerializeField] Renderer[] mist = new Renderer[0];
        [SerializeField] Material mistMaterial;

        Vector3[] sheepHome;
        Quaternion[] flagRest;
        Quaternion[] sheepRest, sheepTurn;
        Vector3 noseFlat;
        Vector3 boatHome, crowsHome, piperHome;
        Quaternion boatRest, crowsRest, piperRest;
        Vector3[] mistHome;
        MaterialPropertyBlock block;
        Material mistInstance;
        Texture2D mistTexture;

        /// <summary>The material the mist cards share; the builder sets it (the rig gives it its soft texture when it runs).</summary>
        public void SetMistMaterial(Material material) => mistMaterial = material;

        /// <summary>Finds the model's parts under this object by their names (RaceHighland.py). The builder calls it.</summary>
        public void Collect()
        {
            var all = GetComponentsInChildren<Transform>(true);
            Transform Find(string name)
            {
                foreach (var t in all)
                    if (t.name == name)
                        return t;
                return null;
            }
            Transform[] Numbered(string prefix)
            {
                var list = new List<Transform>();
                foreach (var t in all)
                    if (t.name.StartsWith(prefix, StringComparison.Ordinal))
                        list.Add(t);
                list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                return list.ToArray();
            }

            // MOV_RaceHighlandSheep_<paddock>_<number>
            sheep = Numbered("MOV_RaceHighlandSheep_");
            sheepPaddocks = new Transform[sheep.Length];
            for (int i = 0; i < sheep.Length; i++)
            {
                var parts = sheep[i].name.Split('_');
                sheepPaddocks[i] = parts.Length > 2 ? Find("MK_PADDOCK_" + parts[2]) : null;
            }
            sheepNose = Find("MK_SHEEP_NOSE");
            sheepTail = Find("MK_SHEEP_TAIL");
            flags = Numbered("MOV_RaceHighlandFlag_");
            boat = Find("MOV_RaceHighlandBoat");
            crows = Find("MOV_RaceHighlandCrows");
            piper = Find("MOV_RaceHighlandPiper");
            pipes = Find("MK_RaceHighlandPipes");
            var cards = Numbered("RaceHighlandMistCard_");
            mist = new Renderer[cards.Length];
            for (int i = 0; i < cards.Length; i++) mist[i] = cards[i].GetComponent<Renderer>();
        }

        void Awake()
        {
            if (sheep.Length == 0 && !piper) Collect();

            sheepHome = new Vector3[sheep.Length];
            sheepRest = new Quaternion[sheep.Length];
            sheepTurn = new Quaternion[sheep.Length];
            for (int i = 0; i < sheep.Length; i++)
            {
                sheepTurn[i] = Quaternion.identity;
                if (!sheep[i]) continue;
                sheepHome[i] = sheep[i].position;
                sheepRest[i] = sheep[i].rotation;
            }
            // Which way the model's noses point in the world (the import's axes turn it from Blender's +X).
            noseFlat = sheepNose && sheepTail ? Vector3.ProjectOnPlane(sheepNose.position - sheepTail.position, Vector3.up) : Vector3.left;
            noseFlat = noseFlat.sqrMagnitude > 0.001f ? noseFlat.normalized : Vector3.left;

            flagRest = new Quaternion[flags.Length];
            for (int i = 0; i < flags.Length; i++)
                if (flags[i]) flagRest[i] = flags[i].rotation;
            if (boat)
            {
                boatHome = boat.position;
                boatRest = boat.rotation;
            }
            if (crows)
            {
                crowsHome = crows.position;
                crowsRest = crows.rotation;
            }
            if (piper)
            {
                piperHome = piper.position;
                piperRest = piper.rotation;
            }

            block = new MaterialPropertyBlock();
            mistHome = new Vector3[mist.Length];
            for (int i = 0; i < mist.Length; i++)
                if (mist[i]) mistHome[i] = mist[i].transform.position;
            if (mistMaterial && mist.Length > 0)
            {
                mistTexture = MakeMistTexture();
                mistInstance = new Material(mistMaterial);
                mistInstance.SetTexture(BaseMapId, mistTexture);
                foreach (var card in mist)
                    if (card) card.sharedMaterial = mistInstance;
            }
        }

        void Start()
        {
            var at = pipes ? pipes : piper;
            if (!at) return;
            var source = at.gameObject.AddComponent<AudioSource>();
            source.clip = PipesClip();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 25f;
            source.maxDistance = 240f;
            source.dopplerLevel = 0f;
            source.volume = 0.7f;
            source.Play();
        }

        void OnDestroy()
        {
            if (mistInstance) Destroy(mistInstance);
            if (mistTexture) Destroy(mistTexture);
        }

        static double Clock()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
        }

        void Update()
        {
            float t = (float)(Clock() % 86400.0);
            for (int i = 0; i < sheep.Length; i++) MoveSheep(i, t);

            for (int i = 0; i < flags.Length; i++)
            {
                if (!flags[i]) continue;
                float swing = Mathf.Sin(t * 1.6f + i * 1.1f) * 9f + Mathf.Sin(t * 3.7f + i * 2f) * 5f;
                flags[i].rotation = Quaternion.AngleAxis(swing, Vector3.up) * flagRest[i];
            }
            if (boat)
            {
                boat.position = boatHome + Vector3.up * (Mathf.Sin(t * 0.8f) * 0.1f);
                boat.rotation = Quaternion.Euler(Mathf.Sin(t * 0.63f) * 1.8f, 0f, Mathf.Sin(t * 0.47f + 1f) * 2.6f) * boatRest;
            }
            if (crows)
            {
                crows.position = crowsHome + Vector3.up * (Mathf.Sin(t * 0.21f) * 1.5f);
                crows.rotation = Quaternion.AngleAxis(t * 13f, Vector3.up) * crowsRest;
            }
            if (piper)
            {
                // Marking time as he plays: a slow lean from foot to foot, a little lift with each step.
                piper.position = piperHome + Vector3.up * (Mathf.Abs(Mathf.Sin(t * 1.9f)) * 0.03f);
                piper.rotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 1.6f, Mathf.Sin(t * 0.37f) * 9f, Mathf.Sin(t * 1.9f) * 2.2f) * piperRest;
            }
        }

        void MoveSheep(int i, float t)
        {
            var s = sheep[i];
            if (!s) return;
            Vector3 now = SheepAt(i, t);
            Vector3 soon = SheepAt(i, t + 0.6f);
            Vector3 walk = soon - now;
            walk.y = 0f;
            float pace = walk.magnitude / 0.6f;
            // The little hop of its walk only while it walks; at a near stop it grazes.
            now.y += Mathf.Abs(Mathf.Sin(t * 5.5f + i)) * 0.035f * Mathf.Clamp01(pace * 4f);
            s.position = now;
            if (pace > 0.08f)
            {
                var wanted = Quaternion.FromToRotation(noseFlat, walk / walk.magnitude);
                // FromToRotation of opposite directions may turn about any axis: keep it upright.
                if (Mathf.Abs(wanted.x) > 0.001f || Mathf.Abs(wanted.z) > 0.001f) wanted = Quaternion.AngleAxis(180f, Vector3.up);
                sheepTurn[i] = Quaternion.Slerp(sheepTurn[i], wanted, Mathf.Clamp01(Time.deltaTime * 1.6f));
                s.rotation = sheepTurn[i] * sheepRest[i];
            }
        }

        // Where sheep i is at time t: a slow loop about its home, pausing to graze (its pace falls to a tenth, then picks up),
        // kept inside the fence.
        Vector3 SheepAt(int i, float t)
        {
            float w = 0.1f + 0.05f * Mathf.Repeat(i * 0.618f, 1f);
            float a = w * t + 0.85f * Mathf.Sin(3f * w * t + i * 1.3f) / 3f;
            Vector3 home = sheepHome[i];
            Vector3 at = home + new Vector3(Mathf.Cos(a + i * 2.1f), 0f, Mathf.Sin(a * 0.77f + i * 0.9f)) * SheepRoam;
            var paddock = i < sheepPaddocks.Length ? sheepPaddocks[i] : null;
            if (paddock)
            {
                Vector3 centre = paddock.position;
                Vector3 out_ = at - centre;
                out_.y = 0f;
                float r = out_.magnitude;
                if (r > SheepReach) at = centre + out_ * (SheepReach / r);
                at.y = home.y;
            }
            return at;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (mist.Length == 0 || !cam) return;
            Vector3 eye = cam.transform.position;
            float t = (float)(Clock() % 86400.0);
            for (int i = 0; i < mist.Length; i++)
            {
                var card = mist[i];
                if (!card) continue;
                float speed = 1.0f + 0.9f * Mathf.Repeat(i * 0.381f, 1f);
                float run = Mathf.Repeat(t * speed / MistRun + i * 0.137f, 1f);
                Vector3 at = mistHome[i] + Wind * ((run - 0.5f) * MistRun)
                             + Vector3.up * (Mathf.Sin(t * 0.17f + i * 1.9f) * 1.4f);
                Transform tr = card.transform;
                tr.position = at;

                // The face to the camera (about the vertical), fading through the run's ends and away near the camera.
                Vector3 toCard = at - eye;
                toCard.y = 0f;
                float distance = toCard.magnitude;
                if (distance > 0.01f) tr.rotation = Quaternion.LookRotation(toCard / distance, Vector3.up);
                float alpha = MistAlpha * Mathf.Sin(run * Mathf.PI) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MistNear, MistFar, distance));
                bool show = alpha > 0.004f;
                if (card.enabled != show) card.enabled = show;
                if (!show) continue;
                block.SetColor(BaseColorId, new Color(0.88f, 0.9f, 0.91f, alpha));
                card.SetPropertyBlock(block);
            }
        }

        // ================= Made here, not imported =================

        // A long, soft cloud: lumpy noise inside an envelope that reaches nothing at all four edges, so a card's edge and where
        // it passes into the ground never show.
        static Texture2D MakeMistTexture()
        {
            const int W = 192, H = 64;
            var texture = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "RaceHighlandMist" };
            var pixels = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f);
                    float across = Mathf.Sin(u * Mathf.PI);
                    float up = Mathf.Sin(v * Mathf.PI);
                    float noise = 0.55f * Mathf.PerlinNoise(u * 5f + 3.1f, v * 2.5f + 7.7f)
                                  + 0.3f * Mathf.PerlinNoise(u * 11f + 9.2f, v * 6f + 1.3f)
                                  + 0.15f * Mathf.PerlinNoise(u * 23f + 4.4f, v * 13f + 5.6f);
                    float alpha = Mathf.Pow(across, 0.8f) * Mathf.Pow(up, 1.3f) * Mathf.Clamp01(noise * 1.9f - 0.25f);
                    pixels[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        const int PipeRate = 22050;
        const float PipeNote = 0.25f;     // an eighth, s
        // A march for the chanter in A, eight bars of eighths: its low G to its high A (see NoteHz).
        const string PipeTune = "AAce" + "aecA" + "ddfa" + "gedB" + "AAce" + "agec" + "dBGB" + "AAAA"
                                + "aage" + "ffec" + "dfaf" + "ecBG" + "Acea" + "gedB" + "cABG" + "AAAA";
        static AudioClip pipesClip;

        static float NoteHz(char note) => note switch
        {
            'G' => 392f,
            'A' => 440f,
            'B' => 494f,
            'c' => 554f,
            'd' => 587f,
            'e' => 659f,
            'f' => 740f,
            'g' => 784f,
            _ => 880f, // a
        };

        // The pipes, once per run of the game: two tenor drones a hair apart and a bass (whole cycles over the loop: it joins
        // cleanly), and the chanter on top, each note opened by the grace note that sets a pipe tune apart.
        static AudioClip PipesClip()
        {
            if (pipesClip) return pipesClip;

            var table = new float[1024];
            float[] harmonics = { 1f, 0.72f, 0.56f, 0.42f, 0.3f, 0.22f, 0.15f, 0.1f };
            float peak = 0f;
            for (int i = 0; i < table.Length; i++)
            {
                float v = 0f;
                for (int h = 0; h < harmonics.Length; h++) v += harmonics[h] * Mathf.Sin((h + 1) * i * Mathf.PI * 2f / table.Length);
                table[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            for (int i = 0; i < table.Length; i++) table[i] /= peak;
            float Reed(float phase) => table[(int)(phase * table.Length) & (table.Length - 1)];

            int total = Mathf.RoundToInt(PipeTune.Length * PipeNote * PipeRate);
            int perNote = Mathf.RoundToInt(PipeNote * PipeRate);
            int grace = Mathf.RoundToInt(0.03f * PipeRate);
            int edge = Mathf.RoundToInt(0.02f * PipeRate);
            var data = new float[total];
            float dt = 1f / PipeRate;
            float chanter = 0f, tenorA = 0f, tenorB = 0f, bass = 0f, soft = 0f;
            for (int i = 0; i < total; i++)
            {
                int n = Mathf.Min(i / perNote, PipeTune.Length - 1);
                char note = PipeTune[n];
                bool graced = i - n * perNote < grace;
                float hz = graced ? (note == 'g' || note == 'a' ? 988f : 784f) : NoteHz(note);
                chanter = Mathf.Repeat(chanter + hz * dt, 1f);
                tenorA = Mathf.Repeat(tenorA + 220f * dt, 1f);
                tenorB = Mathf.Repeat(tenorB + 221f * dt, 1f);
                bass = Mathf.Repeat(bass + 110f * dt, 1f);
                // The chanter dips at the loop's join (its phase need not meet itself there).
                float join = Mathf.Clamp01(Mathf.Min(i, total - 1 - i) / (float)edge);
                float mix = Reed(chanter) * 0.42f * join + (Reed(tenorA) + Reed(tenorB)) * 0.14f + Reed(bass) * 0.2f;
                soft += (mix - soft) * 0.55f;
                data[i] = Mathf.Clamp(soft, -1f, 1f);
            }
            pipesClip = AudioClip.Create("RaceHighlandPipes", total, 1, PipeRate, false);
            pipesClip.SetData(data, 0);
            pipesClip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return pipesClip;
        }
    }
}
