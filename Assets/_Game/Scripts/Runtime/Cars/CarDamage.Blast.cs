using System.Collections;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>A car blown to bits (a mine under it): panels and wheels fly off, the shell is crushed, sooted and burns until it is mended.</summary>
    public partial class CarDamage
    {
        const int PanelsPerFrame = 1;    // cutting them all loose in one frame would hitch
        const int BurningPieces = 3;
        const float PieceBurns = 5f, SmokeClears = 6f;   // s

        // above 0 while a blast throws the pieces: how much harder than a crash does
        float blastThrow;
        GameObject blastFire;
        Coroutine blowing;

        /// <summary>On every machine: the car comes apart where it is. <see cref="Repair"/> puts it back together.</summary>
        public void BlowApart()
        {
            PutOutBlast();
            blastFire = FxEmitters.SmokeColumn(transform, transform.TransformPoint(localCentre + Vector3.up * (localExtents.y * 0.55f)), 1.7f);
            if (!PartsComeOff || Wrecking == MatchRules.WreckLevel.Off || !isActiveAndEnabled)
            {
                Char();
                return;
            }
            blastUntil = Time.time + BlastLasts;
            blowing = StartCoroutine(ComeApart());
        }

        /// <summary>On every machine: the engine alone blows (a dyno pull too many). The bonnet flies off, the nose is sooted and burns.</summary>
        public void BlowEngine()
        {
            PutOutBlast();
            var nose = transform.TransformPoint(localCentre + new Vector3(0f, localExtents.y * 0.3f, localExtents.z * 0.6f));
            blastFire = FxEmitters.SmokeColumn(transform, nose, 0.9f);
            Soot(nose, localExtents.z * 0.8f, 0.9f);
            var bonnet = panels.Find(p => p.piece == CarPiece.Bonnet);
            if (!PartsComeOff || Wrecking == MatchRules.WreckLevel.Off || !isActiveAndEnabled || bonnet == null || bonnet.off) return;
            blastThrow = 0.8f;
            TearOff(bonnet, ImpactEvent.Legacy(nose + Vector3.down * 0.4f, ImpactEvent.WreckFrom + 4f));
            blastThrow = 0f;
        }

        IEnumerator ComeApart()
        {
            // crushes the shell from below and both flanks, cracks the glass, and shakes the small parts loose (CarBreakaway); a frame
            // each: a dent goes over every vertex
            for (int i = -1; i <= 1; i++)
            {
                var local = localCentre + new Vector3(i * localExtents.x, -localExtents.y * 0.4f, localExtents.z * (i == 0 ? 0.8f : -0.2f));
                blastThrow = 0.8f;
                Hit(transform.TransformPoint(local), ImpactEvent.WreckFrom + 4f);
                blastThrow = 0f;
                yield return null;
                if (i > -1) continue;
                Char();
                yield return null;
            }
            var e = ImpactEvent.Legacy(transform.TransformPoint(localCentre), ImpactEvent.WreckFrom + 4f);
            // in a random order: which two wheels go (LoseWheel's limit) differs each time
            var order = panels.ToArray();
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            int torn = 0;
            foreach (var panel in order)
            {
                // which two wheels go is the owner's draw
                if (panel.off || panel.wheel && (FollowsOwner || Wrecking == MatchRules.WreckLevel.NoWheels)) continue;
                blastThrow = Random.Range(0.6f, 1f);
                if (panel.wheel) LoseWheel(panel);
                else TearOff(panel, e);
                blastThrow = 0f;
                if (++torn % PanelsPerFrame == 0) yield return null;
            }
            int lit = 0;
            foreach (var piece in pieces.ToArray())
            {
                if (!piece || lit >= BurningPieces || (piece.transform.position - transform.position).sqrMagnitude > 400f) continue;
                if (piece.TryGetComponent<Burning>(out _)) continue;
                piece.AddComponent<Burning>();
                var flame = FxEmitters.SmokeColumn(piece.transform, piece.transform.position, 0.35f);
                if (!flame) break;
                lit++;
                FxBursts.After(PieceBurns, () => Snuff(flame));
            }
            blowing = null;
        }

        // marks a piece already alight
        sealed class Burning : MonoBehaviour { }

        // burnt black in patches: the soot mask the scratches share
        void Char()
        {
            foreach (var part in parts)
            {
                if (!part.space) continue;
                part.Touch();
                for (int i = 0; i < part.mask.Count && i < part.moved.Length; i++)
                {
                    var at = part.moved[i] * part.scale * 2.2f;
                    float soot = Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(at.x + at.y + 40f, at.z - at.y + 40f));
                    part.mask[i] = new Vector2(part.mask[i].x, Mathf.Max(part.mask[i].y, soot));
                }
                part.marked = true;
            }
            if (!Application.isPlaying) ShowAll();
        }

        void PutOutBlast()
        {
            if (blowing != null) StopCoroutine(blowing);
            blowing = null;
            blastUntil = 0f;
            blastThrow = 0f;
            Snuff(blastFire);
            blastFire = null;
        }

        // no new flames; the smoke already up stays behind and thins out
        static void Snuff(GameObject fire)
        {
            if (!fire) return;
            fire.transform.SetParent(null, true);
            foreach (var system in fire.GetComponentsInChildren<ParticleSystem>()) system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            if (Application.isPlaying) Destroy(fire, SmokeClears);
            else DestroyImmediate(fire);
        }
    }
}
