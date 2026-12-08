using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The particle looks the library holds (see <see cref="FxLibrary"/>).</summary>
    public enum FxKind
    {
        /// <summary>A soft white puff (4×4 flipbook, alpha blended, lit by CarParty/Fx Smoke): tyre and engine smoke, dust.</summary>
        Smoke,
        /// <summary>A fireball cooling into sooty smoke (6×6 flipbook, alpha blended, CarParty/Fx Smoke: glowing flame, lit soot).</summary>
        Explosion,
        /// <summary>Licks of fire (4×4 flipbook, additive): boost flame, burning.</summary>
        Fire,
        /// <summary>A hot dot (additive), drawn stretched along its velocity: sparks, embers.</summary>
        Spark,
        /// <summary>A bright flash with a few rays (additive).</summary>
        Flare,
        /// <summary>A shockwave ring laid flat on the ground (additive).</summary>
        Ring,
        /// <summary>Bits of wreck flung out (lit, opaque, white: colour paints it): chunks, shards, bent scraps.</summary>
        Debris,
        /// <summary>Drops of paint (lit, opaque, white: colour paints it), small spheres.</summary>
        Blob,
        /// <summary>A beam of light along a line (additive; for LineRenderers: V across it).</summary>
        Beam,
        /// <summary>A drift's smoke off the tyres, drawn by CarParty/Fx Tyre Smoke (no picture); the Smoke puff in a library without it.</summary>
        TyreSmoke,
    }

    /// <summary>Particle materials: flipbooks rendered in Blender (Tools/fx/render_fx.py), built into Resources/FxLibrary by FxLibraryBuilder.</summary>
    [CreateAssetMenu(menuName = "Car Party/Fx Library")]
    public class FxLibrary : ScriptableObject
    {
        /// <summary>Raised when the builder's output changes, so an older library is rebuilt.</summary>
        public const int CurrentVersion = 12;

        [SerializeField] int version;
        [SerializeField] Material smoke, explosion, fire, spark, flare, ring, debris, blob, beam;
        [Tooltip("The skid marks' tyre tread, tiled along the trail.")]
        [SerializeField] Material tread;
        [SerializeField] Mesh debrisMesh, blobMesh;
        [Tooltip("The force field (CarParty/Fx Shield): shields, the mirror. Copied per use, its colour set.")]
        [SerializeField] Material shield;
        [Tooltip("A confetti scrap: a thin double-sided card.")]
        [SerializeField] Mesh confettiMesh;
        [Tooltip("The wreck's bits, picked at random per piece (up to 4: a particle renderer's limit).")]
        [SerializeField] Mesh[] debrisMeshes;
        [Tooltip("Lightning (CarParty/Fx Bolt), for FxBolt's lines.")]
        [SerializeField] Material bolt;
        [Tooltip("A drift's smoke (CarParty/Fx Tyre Smoke); none: the tyres use the smoke puff.")]
        [SerializeField] Material tyreSmoke;

        public int Version => version;
        public Material Tread => tread;
        public Material Shield => shield;
        /// <summary>Lightning for a line renderer; null in a library built before it.</summary>
        public Material Bolt => bolt;
        public Mesh ConfettiMesh => confettiMesh;

        static FxLibrary instance;
        static bool looked;

        /// <summary>The library, or null while none has been built.</summary>
        public static FxLibrary Instance
        {
            get
            {
                if (!looked || (!instance && Application.isEditor))
                {
                    looked = true;
                    instance = Resources.Load<FxLibrary>("FxLibrary");
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            instance = null;
            looked = false;
        }

#if UNITY_EDITOR
        /// <summary>Builder entry point.</summary>
        public void Set(Material smoke, Material explosion, Material fire, Material spark, Material flare, Material ring,
            Material debris, Material tread, Mesh debrisMesh, Material blob, Material beam, Mesh blobMesh)
        {
            this.smoke = smoke;
            this.explosion = explosion;
            this.fire = fire;
            this.spark = spark;
            this.flare = flare;
            this.ring = ring;
            this.debris = debris;
            this.tread = tread;
            this.debrisMesh = debrisMesh;
            this.blob = blob;
            this.beam = beam;
            this.blobMesh = blobMesh;
            version = CurrentVersion;
        }

        public void SetExtras(Material shield, Mesh confettiMesh)
        {
            this.shield = shield;
            this.confettiMesh = confettiMesh;
        }

        public void SetDebrisMeshes(Mesh[] meshes) => debrisMeshes = meshes;

        public void SetBolt(Material bolt) => this.bolt = bolt;

        public void SetTyreSmoke(Material tyreSmoke) => this.tyreSmoke = tyreSmoke;
#endif

        public Material Get(FxKind kind) => kind switch
        {
            FxKind.Smoke => smoke,
            FxKind.Explosion => explosion,
            FxKind.Fire => fire,
            FxKind.Spark => spark,
            FxKind.Flare => flare,
            FxKind.Ring => ring,
            FxKind.Debris => debris,
            FxKind.Blob => blob,
            FxKind.Beam => beam,
            FxKind.TyreSmoke => tyreSmoke ? tyreSmoke : smoke,
            _ => null,
        };

        /// <summary>Flipbook tiles (columns, rows); (1, 1) for a single sprite.</summary>
        public static Vector2Int Tiles(FxKind kind) => kind switch
        {
            FxKind.Smoke => new Vector2Int(4, 4),
            FxKind.Explosion => new Vector2Int(6, 6),
            FxKind.Fire => new Vector2Int(4, 4),
            _ => Vector2Int.one,
        };

        static readonly List<ParticleSystemVertexStream> FlipbookStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend,
        };

        // CarParty/Fx Smoke and Fx Fire read these in this order: TEXCOORD1.yzw the centre, TEXCOORD2.xy age and random
        static readonly List<ParticleSystemVertexStream> SmokeStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend,
            ParticleSystemVertexStream.Center, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
        };

        // CarParty/Fx Spark, Fx Drop, Fx Flare and Fx Shockwave read these: TEXCOORD0.zw age and random
        static readonly List<ParticleSystemVertexStream> AgedStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
        };

        // CarParty/Fx Tyre Smoke reads these: TEXCOORD0.zw age and random, TEXCOORD1.xyz the centre
        static readonly List<ParticleSystemVertexStream> TyreSmokeStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
            ParticleSystemVertexStream.Center,
        };

        /// <summary>Puts the library's kind on a particle system (material, flipbook, frame-blend streams, render mode); false without a library.</summary>
        public static bool Dress(ParticleSystem system, FxKind kind, float randomStart = 0f)
        {
            var library = Instance;
            var material = library ? library.Get(kind) : null;
            if (!material) return false;
            // no drawn tyre smoke in this library: the flipbook puff, dressed as one
            if (kind == FxKind.TyreSmoke && !library.tyreSmoke) kind = FxKind.Smoke;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var tiles = Tiles(kind);
            var sheet = system.textureSheetAnimation;
            if (tiles != Vector2Int.one)
            {
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = tiles.x;
                sheet.numTilesY = tiles.y;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                int frames = tiles.x * tiles.y;
                sheet.startFrame = randomStart > 0f
                    ? new ParticleSystem.MinMaxCurve(0f, Mathf.Floor(frames * randomStart) / frames)
                    : new ParticleSystem.MinMaxCurve(0f);
                sheet.cycleCount = 1;
                renderer.SetActiveVertexStreams(kind is FxKind.Smoke or FxKind.Explosion or FxKind.Fire ? SmokeStreams : FlipbookStreams);
            }
            else
            {
                sheet.enabled = false;
                if (kind is FxKind.Spark or FxKind.Blob or FxKind.Flare or FxKind.Ring or FxKind.Debris) renderer.SetActiveVertexStreams(AgedStreams);
                else if (kind == FxKind.TyreSmoke) renderer.SetActiveVertexStreams(TyreSmokeStreams);
            }

            if (kind == FxKind.Spark)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.045f;
                renderer.lengthScale = 1.6f;
            }
            else if (kind == FxKind.Ring)
            {
                renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            }
            else if (kind == FxKind.Debris && library.debrisMeshes != null && library.debrisMeshes.Length > 0)
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.SetMeshes(library.debrisMeshes, Mathf.Min(4, library.debrisMeshes.Length));
                renderer.meshDistribution = ParticleSystemMeshDistribution.UniformRandom;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            else if ((kind == FxKind.Debris && library.debrisMesh) || (kind == FxKind.Blob && library.blobMesh))
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = kind == FxKind.Blob ? library.blobMesh : library.debrisMesh;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            else renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return true;
        }
    }
}
