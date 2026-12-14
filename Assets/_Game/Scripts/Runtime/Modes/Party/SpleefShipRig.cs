using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Korsan Gemisi's moving parts, read only from replicated cells: the host labels a volley's patches, a patch's deadline is when its ball lands. No colliders</summary>
    public sealed class SpleefShipRig : MonoBehaviour
    {
        const int MaxShots = 6;
        const float BallSize = 2.6f, ArcHeight = 90f, SinkTime = 0.3f;
        const float ShadowLift = 0.08f, DecalHeight = 0.02f;
        const float MuzzleSize = 8f, BlastSize = 7f, BlastDepth = 2f;
        static readonly Color Iron = new(0.1f, 0.1f, 0.11f);
        // Gece Laciverti (#161E2E): shadows are navy, never pure black
        static readonly Color Shade = new(0.086f, 0.118f, 0.18f);
        static readonly Color PowderSmoke = new(0.8f, 0.78f, 0.74f, 0.5f);
        static readonly Color Splinters = new(0.62f, 0.47f, 0.3f, 0.6f);

        sealed class Shot
        {
            public int cell = -1;
            public double landAt;
            public Vector3 from, to;
            public float patch;
            public bool fired, landed;
            public Transform ball, shadow;
            public TrailRenderer trail;
            public Material shadowLook;
        }

        SpleefMode mode;
        float cell;
        Vector3[] muzzles;
        Vector3 aim;
        Transform enemy;
        Vector3 enemyHome;
        Quaternion enemyTurn;
        readonly Shot[] shots = new Shot[MaxShots];
        readonly List<Material> materials = new();

        /// <summary>Seconds until the last ball in the air lands, else 0</summary>
        public float VolleyLeft { get; private set; }

        public void Build(SpleefMode owner, float cellSize, Vector3[] guns, Vector3 fireDirection, Transform enemyShip)
        {
            mode = owner;
            cell = cellSize;
            muzzles = guns;
            aim = fireDirection;
            enemy = enemyShip;
            if (enemy)
            {
                enemyHome = enemy.position;
                enemyTurn = enemy.rotation;
            }
            var smoke = Own(ArenaKit.Fade(PowderSmoke));
            for (int i = 0; i < MaxShots; i++) shots[i] = BuildShot(i, smoke);
        }

        Shot BuildShot(int index, Material smoke)
        {
            var s = new Shot();
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = $"Cannonball_{index}";
            Destroy(ball.GetComponent<Collider>());
            ball.transform.SetParent(transform, false);
            ball.transform.localScale = Vector3.one * BallSize;
            var look = ball.GetComponent<Renderer>();
            look.sharedMaterial = ArenaKit.Lit(Iron);
            look.shadowCastingMode = ShadowCastingMode.Off;
            s.trail = ball.AddComponent<TrailRenderer>();
            s.trail.sharedMaterial = smoke;
            s.trail.time = 0.45f;
            s.trail.startWidth = BallSize * 0.7f;
            s.trail.endWidth = 0f;
            s.trail.minVertexDistance = 1.5f;
            s.trail.shadowCastingMode = ShadowCastingMode.Off;
            s.trail.receiveShadows = false;
            s.ball = ball.transform;
            ball.SetActive(false);

            var disc = ArenaKit.Cylinder(transform, $"CannonShadow_{index}", transform.position, 1f, DecalHeight, Shade);
            s.shadowLook = Own(ArenaKit.Fade(new Color(Shade.r, Shade.g, Shade.b, 0f)));
            var shade = disc.GetComponent<Renderer>();
            shade.sharedMaterial = s.shadowLook;
            shade.shadowCastingMode = ShadowCastingMode.Off;
            shade.receiveShadows = false;
            s.shadow = disc.transform;
            disc.SetActive(false);
            return s;
        }

        Material Own(Material m)
        {
            materials.Add(m);
            return m;
        }

        void Update()
        {
            if (!mode) return;
            Sway();
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            int count = mode.ArenaSide * mode.ArenaSide;
            bool live = net && gm && gm.IsSpawned && gm.Mode == mode && net.CellCount == count
                && (gm.State == GameState.Countdown || gm.State == GameState.Playing || gm.State == GameState.RoundEnd || gm.State == GameState.MatchEnd);
            VolleyLeft = 0f;
            if (!live)
            {
                foreach (var s in shots) Clear(s);
                return;
            }
            double now = net.ServerNow;
            for (int i = 0; i < count; i++)
            {
                byte c = net.Cell(i);
                if (PartyModeNet.StateOf(c) != PartyModeNet.Warning) continue;
                int label = PartyModeNet.LabelOf(c);
                if (label != SpleefMode.ShipPatch2Label && label != SpleefMode.ShipPatch3Label) continue;
                double landAt = net.CellDeadline(i);
                if (landAt > now && !Tracked(i, landAt)) Begin(i, label == SpleefMode.ShipPatch3Label ? 3 : 2, landAt);
            }
            foreach (var s in shots)
            {
                if (s.cell < 0) continue;
                // the floor was reset under a ball in the air (new round)
                if (!s.landed && PartyModeNet.StateOf(net.Cell(s.cell)) == PartyModeNet.Solid)
                {
                    Clear(s);
                    continue;
                }
                Draw(s, now);
                if (s.cell >= 0 && !s.landed) VolleyLeft = Mathf.Max(VolleyLeft, (float)(s.landAt - now));
            }
        }

        // the enemy rides the swell
        void Sway()
        {
            if (!enemy) return;
            float t = Time.time;
            enemy.SetPositionAndRotation(enemyHome + Vector3.up * (Mathf.Sin(t * 0.7f) * 0.6f),
                enemyTurn * Quaternion.Euler(Mathf.Sin(t * 0.5f) * 1.2f, 0f, Mathf.Sin(t * 0.8f + 1f) * 2f));
        }

        bool Tracked(int index, double landAt)
        {
            foreach (var s in shots)
                if (s.cell == index && System.Math.Abs(s.landAt - landAt) < 0.01) return true;
            return false;
        }

        void Begin(int index, int size, double landAt)
        {
            Shot s = null;
            foreach (var free in shots)
                if (free.cell < 0)
                {
                    s = free;
                    break;
                }
            if (s == null) return;
            s.cell = index;
            s.landAt = landAt;
            s.fired = s.landed = false;
            s.patch = size * cell;
            // a 2x2 patch is marked on its low corner cell, a 3x3 on its middle
            s.to = mode.CellCenter(index) + (size == 2 ? new Vector3(cell * 0.5f, 0f, cell * 0.5f) : Vector3.zero);
            s.from = muzzles != null && muzzles.Length > 0 ? muzzles[(index * 7 + size) % muzzles.Length] : s.to + new Vector3(300f, -30f, 0f);
            s.shadow.position = s.to + Vector3.up * ShadowLift;
            s.shadow.gameObject.SetActive(true);
        }

        void Draw(Shot s, double now)
        {
            float left = (float)(s.landAt - now);
            float u = 1f - left / SpleefMode.ShipCannonFlight;
            if (!s.landed)
            {
                // the shadow closes on the patch as the ball comes
                float p = Mathf.Clamp01(u);
                float across = s.patch * Mathf.Lerp(0.4f, 1f, p);
                s.shadow.localScale = new Vector3(across, DecalHeight * 0.5f, across);
                ArenaKit.SetColor(s.shadowLook, new Color(Shade.r, Shade.g, Shade.b, Mathf.Lerp(0.25f, 0.75f, p)));
            }
            if (u < 0f) return;
            if (!s.fired) Fire(s, u);
            if (!s.landed && left <= 0f) Land(s);
            if (s.landed)
            {
                // on through the hole it made
                float since = -left;
                if (since > SinkTime) Clear(s);
                else s.ball.position = s.to + (s.to - s.from - Vector3.up * (4f * ArcHeight)) * (since / SpleefMode.ShipCannonFlight);
                return;
            }
            s.ball.position = Vector3.Lerp(s.from, s.to, u) + Vector3.up * (ArcHeight * 4f * u * (1f - u));
        }

        void Fire(Shot s, float u)
        {
            s.fired = true;
            s.ball.position = Vector3.Lerp(s.from, s.to, u) + Vector3.up * (ArcHeight * 4f * u * (1f - u));
            s.trail.Clear();
            s.ball.gameObject.SetActive(true);
            // seen in mid-flight (joined late): no gun going off
            if (u > 0.3f) return;
            FxBursts.Muzzle(s.from, aim, MuzzleSize);
            SoundBank.PlayBig(SoundBank.Thunder, s.from, 0.5f, 250f, 1400f);
        }

        void Land(Shot s)
        {
            s.landed = true;
            s.shadow.gameObject.SetActive(false);
            // under the planks: no scorch left hanging where the cells were
            PartyFx.Explosion(s.to + Vector3.down * BlastDepth, BlastSize);
            FxBursts.Dust(s.to + Vector3.up * 0.5f, s.patch * 0.5f, Splinters);
        }

        void Clear(Shot s)
        {
            if (s.cell < 0) return;
            s.cell = -1;
            s.ball.gameObject.SetActive(false);
            s.shadow.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            foreach (var m in materials) if (m) Destroy(m);
            materials.Clear();
        }
    }
}
