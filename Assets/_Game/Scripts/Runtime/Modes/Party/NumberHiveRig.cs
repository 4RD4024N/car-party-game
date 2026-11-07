using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The hive's life, looks only, each machine on its own clock (nothing here touches a car): bees flying their rounds,
    /// honey strands swelling, drops falling to the pool, rings on it where a drop or a car goes in, the pool's glow.
    /// </summary>
    public class NumberHiveRig : MonoBehaviour
    {
        public const int Ripples = 10;
        const float Gravity = 14f;

        public struct BeeParts
        {
            public Transform Pivot, Left, Right;
        }

        struct Bee
        {
            public BeeParts Parts;
            public float Radius, Height, Speed, Phase, Wobble, Flap;
        }

        struct Strand
        {
            public Transform Shape;
            public Vector3 Tip;
            public float Length, Phase;
        }

        class Drop
        {
            public Transform Shape;
            public Vector3 From, Size;
            public float Wait, Every, Fallen;
            public bool Falling;
        }

        class Ripple
        {
            public Transform Shape;
            public Material Look;
            public float Started, Life, Reach;
        }

        readonly List<Bee> bees = new();
        readonly List<Strand> strands = new();
        readonly List<Drop> drops = new();
        readonly List<Ripple> ripples = new();
        readonly Dictionary<NetworkPlayer, float> carHeights = new();
        Vector3 middle;
        float honeyTop;
        Material pool;
        Color poolTint;
        int nextRipple;

        public void Begin(Vector3 centre, float honeySurface)
        {
            middle = centre;
            honeyTop = honeySurface;
        }

        public void SetPool(Material material, Color tint)
        {
            pool = material;
            poolTint = tint;
        }

        public void AddBee(BeeParts parts, float radius, float height, float speed, float phase, float wobble, float flap) =>
            bees.Add(new Bee { Parts = parts, Radius = radius, Height = height, Speed = speed, Phase = phase, Wobble = wobble, Flap = flap });

        /// <summary><paramref name="tip"/>: where the strand hangs from, its top.</summary>
        public void AddStrand(Transform shape, Vector3 tip, float length) =>
            strands.Add(new Strand { Shape = shape, Tip = tip, Length = length, Phase = strands.Count * 1.7f });

        public void AddDrop(Transform shape, Vector3 from, float firstWait, float every)
        {
            shape.gameObject.SetActive(false);
            drops.Add(new Drop { Shape = shape, From = from, Wait = firstWait, Every = every, Size = shape.localScale });
        }

        public void AddRipple(Transform shape, Material look)
        {
            shape.gameObject.SetActive(false);
            ripples.Add(new Ripple { Shape = shape, Look = look });
        }

        void Update()
        {
            float now = Time.time;
            foreach (var bee in bees) Fly(bee, now);
            foreach (var strand in strands)
            {
                if (!strand.Shape) continue;
                float length = strand.Length * (1f + 0.16f * Mathf.Sin(now * 0.7f + strand.Phase));
                strand.Shape.localScale = new Vector3(0.6f, length, 0.6f);
                strand.Shape.position = strand.Tip + Vector3.down * (length * 0.5f);
            }
            foreach (var drop in drops) Fall(drop, Time.deltaTime);
            foreach (var ripple in ripples) Spread(ripple, now);
            WatchCars();
            if (pool)
            {
                float glow = 1f + 0.07f * Mathf.Sin(now * 0.8f);
                ArenaKit.SetColor(pool, new Color(poolTint.r * glow, poolTint.g * glow, poolTint.b * glow, 1f));
            }
        }

        // A wandering loop round the middle, nose along the way it is going, wings a blur.
        void Fly(in Bee bee, float now)
        {
            var parts = bee.Parts;
            if (!parts.Pivot) return;
            Vector3 here = OnRound(bee, now), ahead = OnRound(bee, now + 0.1f);
            parts.Pivot.position = here;
            Vector3 way = ahead - here;
            if (way.sqrMagnitude > 1e-5f) parts.Pivot.rotation = Quaternion.LookRotation(way);
            float flap = Mathf.Sin(now * bee.Flap + bee.Phase) * 38f;
            if (parts.Right) parts.Right.localRotation = Quaternion.Euler(0f, 0f, flap);
            if (parts.Left) parts.Left.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(0f, 0f, flap);
        }

        Vector3 OnRound(in Bee bee, float time)
        {
            float a = time * bee.Speed + bee.Phase;
            float r = bee.Radius + 4f * Mathf.Sin(a * 2.7f + bee.Phase);
            return middle + new Vector3(Mathf.Sin(a) * r, bee.Height + bee.Wobble * Mathf.Sin(a * 4.1f + bee.Phase * 2f), Mathf.Cos(a) * r);
        }

        void Fall(Drop drop, float deltaTime)
        {
            if (!drop.Shape) return;
            if (!drop.Falling)
            {
                drop.Wait -= deltaTime;
                if (drop.Wait > 0f) return;
                drop.Falling = true;
                drop.Fallen = 0f;
                drop.Shape.gameObject.SetActive(true);
            }
            drop.Fallen += deltaTime;
            Vector3 at = drop.From + Vector3.down * (0.5f * Gravity * drop.Fallen * drop.Fallen);
            // Drawn out as it gathers speed.
            float stretch = 1f + Mathf.Clamp01(drop.Fallen * 0.9f) * 0.7f;
            drop.Shape.localScale = new Vector3(drop.Size.x, drop.Size.y * stretch, drop.Size.z);
            drop.Shape.position = at;
            if (at.y - drop.Size.y * 0.5f * stretch > honeyTop) return;
            StartRipple(at, 1.6f, 7f);
            drop.Falling = false;
            drop.Wait = drop.Every;
            drop.Shape.gameObject.SetActive(false);
        }

        void StartRipple(Vector3 at, float life, float reach)
        {
            if (ripples.Count == 0) return;
            var ripple = ripples[nextRipple];
            nextRipple = (nextRipple + 1) % ripples.Count;
            // Its height is its own rung, given at the start; it only moves over the honey.
            ripple.Shape.position = new Vector3(at.x, ripple.Shape.position.y, at.z);
            ripple.Started = Time.time;
            ripple.Life = life;
            ripple.Reach = reach;
            ripple.Shape.gameObject.SetActive(true);
        }

        void Spread(Ripple ripple, float now)
        {
            if (!ripple.Shape || !ripple.Shape.gameObject.activeSelf) return;
            float t = ripple.Life > 0f ? (now - ripple.Started) / ripple.Life : 1f;
            if (t >= 1f)
            {
                ripple.Shape.gameObject.SetActive(false);
                return;
            }
            float width = Mathf.Lerp(0.6f, ripple.Reach, 1f - (1f - t) * (1f - t));
            ripple.Shape.localScale = new Vector3(width, 0.03f, width);
            float fade = (1f - t) * (1f - t);
            ArenaKit.SetColor(ripple.Look, new Color(1.5f, 1.25f, 0.65f, fade));
        }

        // A car going into the honey: three rings; the kill plane just below hides it.
        void WatchCars()
        {
            foreach (var player in NetworkPlayer.All)
            {
                if (!player) continue;
                float y = player.transform.position.y;
                bool known = carHeights.TryGetValue(player, out float last);
                carHeights[player] = y;
                if (!known || !player.IsInWorld || player.TeleportPending) continue;
                if (last <= honeyTop + 0.8f || y > honeyTop + 0.8f || last - y > 8f) continue;
                Vector3 at = player.transform.position;
                StartRipple(at, 1.1f, 7f);
                StartRipple(at, 1.7f, 12f);
                StartRipple(at, 2.3f, 17f);
            }
        }
    }
}
