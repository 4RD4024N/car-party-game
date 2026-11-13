using CarParty.Cars;
using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>
    /// One hit on a car, with everything its sound, particles, dent and feel need (docs/IMPACT_PLAN.md section 3):
    /// where, which way, how fast straight in and along, how much energy (by the mass of what was hit), what it was
    /// made of, what kind of thing it was and which side of the car took it. Made once by the machine that felt the
    /// hit and replayed with the same values everywhere; what lasts on the car comes from these values alone.
    /// </summary>
    public struct ImpactEvent
    {
        /// <summary>Equivalent speed (m/s) at which <see cref="Weight"/> is 1. Harder hits still count, as 1.</summary>
        public const float MaxEquivalent = 30f;
        /// <summary>Closing speed (m/s) below which a contact is no hit at all.</summary>
        public const float MinSpeed = 3f;
        /// <summary>Tier boundaries (equivalent speed, m/s): Touch | Hit | Smash | Wreck.</summary>
        public const float HitFrom = 4f, SmashFrom = 9f, WreckFrom = 16f;
        /// <summary>The fastest speed or slide (m/s) the network carries in a byte.</summary>
        public const float MaxSlide = 63.75f;

        /// <summary>The contact point (world).</summary>
        public Vector3 point;
        /// <summary>The contact normal, pointing into the car (away from what it hit). Zero when unknown.</summary>
        public Vector3 normal;
        /// <summary>Closing speed straight in along the normal (m/s): how fast, not how hard.</summary>
        public float speed;
        /// <summary>Speed along the contact (m/s): a scrape or a glancing blow is high, a square hit is near 0.</summary>
        public float slide;
        /// <summary>The speed into a fixed wall with the same energy (m/s); see <see cref="EquivalentSpeed(float,float,float)"/>.</summary>
        public float equivalent;
        public ImpactSurface surface;
        public ImpactOther other;
        public ImpactZone zone;
        /// <summary>The other car's paint, when <see cref="other"/> is a car (else clear).</summary>
        public Color otherColor;
        /// <summary>The other car, on this machine (not sent over the network; null when none or unknown).</summary>
        public CarController otherCar;

        /// <summary>0..1: how much energy the hit carried (equivalent speed over <see cref="MaxEquivalent"/>).</summary>
        public readonly float Weight => WeightOf(equivalent);

        public readonly ImpactTier Tier => TierOf(equivalent);

        // ================= The numbers, in one place =================

        /// <summary>
        /// A hit at <paramref name="speed"/> m/s between a car of <paramref name="carMass"/> kg and a body of
        /// <paramref name="otherMass"/> kg, as the speed into a fixed wall with the same energy for the car:
        /// <c>v · √(μ / m_car)</c> with μ the reduced mass <c>m_car · m / (m_car + m)</c>. A mass of 0 or less, or
        /// infinity, is a fixed wall (the full speed).
        /// </summary>
        public static float EquivalentSpeed(float speed, float carMass, float otherMass)
        {
            if (!(otherMass > 0f) || float.IsInfinity(otherMass)) return speed;
            float other = Mathf.Max(0.01f, otherMass);
            return speed * Mathf.Sqrt(other / (other + Mathf.Max(0.01f, carMass)));
        }

        /// <summary>As <see cref="EquivalentSpeed(float,float,float)"/> against a body: none, or a kinematic one, is a fixed wall.</summary>
        public static float EquivalentSpeed(float speed, float carMass, Rigidbody body) =>
            !body || body.isKinematic ? speed : EquivalentSpeed(speed, carMass, body.mass);

        public static float WeightOf(float equivalent) => float.IsFinite(equivalent) ? Mathf.Clamp01(equivalent / MaxEquivalent) : 0f;

        public static ImpactTier TierOf(float equivalent) =>
            equivalent >= WreckFrom ? ImpactTier.Wreck
            : equivalent >= SmashFrom ? ImpactTier.Smash
            : equivalent >= HitFrom ? ImpactTier.Hit
            : ImpactTier.Touch;

        /// <summary>
        /// The side of a car hit at <paramref name="localOffset"/> from the middle of its body box (the car's own
        /// frame) with half extents <paramref name="half"/>: whichever face the point is nearest, in box units. With a
        /// level <paramref name="localNormal"/> (pointing into the car, its own frame) the roof and the underside are
        /// out: a low cone hit under the bumper is a hit on the front.
        /// </summary>
        public static ImpactZone ZoneOf(Vector3 localOffset, Vector3 half, Vector3 localNormal = default)
        {
            bool level = localNormal.sqrMagnitude > 1e-6f && Mathf.Abs(localNormal.normalized.y) < 0.7f;
            float x = localOffset.x / Mathf.Max(0.01f, half.x);
            float y = localOffset.y / Mathf.Max(0.01f, half.y);
            float z = localOffset.z / Mathf.Max(0.01f, half.z);
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), az = Mathf.Abs(z);
            if (!level && ay > ax && ay > az) return y > 0f ? ImpactZone.Roof : ImpactZone.Under;
            if (ax > az) return x > 0f ? ImpactZone.Right : ImpactZone.Left;
            return z >= 0f ? ImpactZone.Front : ImpactZone.Rear;
        }

        /// <summary>
        /// The side of <paramref name="car"/> a hit at <paramref name="point"/> (world) landed on; <paramref name="normal"/>
        /// (world, into the car) when known.
        /// </summary>
        public static ImpactZone ZoneOf(CarController car, Vector3 point, Vector3 normal = default)
        {
            if (!car) return ImpactZone.Front;
            var (center, half, rotation) = car.BodyBox();
            var inverse = Quaternion.Inverse(rotation);
            return ZoneOf(inverse * (point - center), half, inverse * normal);
        }

        /// <summary>
        /// The face of <paramref name="other"/> a hit at <paramref name="point"/> met, pointing into the car. A fast hit
        /// sinks into what it hits before the solver sees it, and the contact normal it reports is then often the car's
        /// own face (straight back along its way): a ray along that normal onto the other collider finds the real face.
        /// Falls back to <paramref name="contactNormal"/>.
        /// </summary>
        public static Vector3 SurfaceNormal(Collider other, Vector3 point, Vector3 contactNormal)
        {
            if (!other || !(contactNormal.sqrMagnitude > 1e-6f)) return contactNormal;
            var ray = new Ray(point + contactNormal * 1.5f, -contactNormal);
            if (!other.Raycast(ray, out var hit, 3f)) return contactNormal;
            // Its outward face is the normal into the car; a face turned away (hit from behind) says nothing.
            return Vector3.Dot(hit.normal, contactNormal) > 0.1f ? hit.normal : contactNormal;
        }

        /// <summary>The speed along the contact: what is left of <paramref name="relativeVelocity"/> off the normal.</summary>
        public static float SlideOf(Vector3 relativeVelocity, Vector3 normal)
        {
            float slide = Vector3.ProjectOnPlane(relativeVelocity, normal).magnitude;
            return float.IsFinite(slide) ? slide : 0f;
        }

        /// <summary>
        /// A hit known only by its point and speed (the old <c>PlayHit(point, impact)</c> callers: weapons and modes).
        /// It sounds and dents as every hit did before materials: a car's metal, its speed counted in full.
        /// </summary>
        public static ImpactEvent Legacy(Vector3 point, float impact) => new()
        {
            point = point,
            speed = impact,
            equivalent = impact,
            surface = ImpactSurface.MetalCar,
            other = ImpactOther.Weapon,
        };

        // ================= Over the network =================

        /// <summary>A unit normal in two bytes (octahedral mapping, 8 bits a component).</summary>
        public static ushort PackNormal(Vector3 n)
        {
            if (!(n.sqrMagnitude > 1e-8f) || !float.IsFinite(n.x + n.y + n.z)) return 0x8080;
            n /= Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z);
            float u = n.x, v = n.z;
            if (n.y < 0f)
            {
                u = (1f - Mathf.Abs(n.z)) * Mathf.Sign(n.x);
                v = (1f - Mathf.Abs(n.x)) * Mathf.Sign(n.z);
            }
            int a = Mathf.Clamp(Mathf.RoundToInt((u * 0.5f + 0.5f) * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt((v * 0.5f + 0.5f) * 255f), 0, 255);
            return (ushort)(a << 8 | b);
        }

        public static Vector3 UnpackNormal(ushort packed)
        {
            float u = (packed >> 8) / 255f * 2f - 1f, v = (packed & 0xFF) / 255f * 2f - 1f;
            var n = new Vector3(u, 1f - Mathf.Abs(u) - Mathf.Abs(v), v);
            if (n.y < 0f)
            {
                float x = (1f - Mathf.Abs(n.z)) * Mathf.Sign(n.x);
                float z = (1f - Mathf.Abs(n.x)) * Mathf.Sign(n.z);
                n.x = x;
                n.z = z;
            }
            return n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.zero;
        }

        /// <summary>A speed (m/s) in one byte: 0 to 63.75 in quarters.</summary>
        public static byte PackSpeed(float speed) => (byte)Mathf.RoundToInt(Mathf.Clamp(float.IsFinite(speed) ? speed : 0f, 0f, MaxSlide) * 4f);
        public static float UnpackSpeed(byte speed) => speed / 4f;
        /// <summary>What kind of thing was hit and which side of the car took it, in one byte.</summary>
        public static byte PackKind(ImpactOther other, ImpactZone zone) => (byte)((byte)other | (byte)zone << 4);

        /// <summary>
        /// The compact form sent with a hit (see <see cref="TryFromNetwork"/>): the equivalent speed goes as it is (the
        /// weight follows from it), the rest in five bytes.
        /// </summary>
        public readonly void ToNetwork(out ushort packedNormal, out byte packedSlide, out byte packedSpeed, out byte packedSurface, out byte packedKind)
        {
            packedNormal = PackNormal(normal);
            packedSlide = PackSpeed(slide);
            packedSpeed = PackSpeed(speed);
            packedSurface = (byte)surface;
            packedKind = PackKind(other, zone);
        }

        /// <summary>
        /// A hit from the network, checked: a point or an equivalent speed that is not finite, or a material or kind
        /// this build does not know, drops it (false). The equivalent speed is bounded to <paramref name="maxSpeed"/>.
        /// </summary>
        public static bool TryFromNetwork(Vector3 point, float equivalent, ushort packedNormal, byte packedSlide, byte packedSpeed,
            byte packedSurface, byte packedKind, float maxSpeed, out ImpactEvent e)
        {
            e = default;
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z) || !float.IsFinite(equivalent)) return false;
            if (packedSurface > (byte)ImpactSurface.Glass) return false;
            int other = packedKind & 0x0F, zone = packedKind >> 4;
            if (other > (int)ImpactOther.Weapon || zone > (int)ImpactZone.Under) return false;
            equivalent = Mathf.Clamp(equivalent, 0f, maxSpeed);
            e = new ImpactEvent
            {
                point = point,
                normal = UnpackNormal(packedNormal),
                // Never slower than its own equivalent speed (a hit carries no more energy than its speed in full).
                speed = Mathf.Max(UnpackSpeed(packedSpeed), equivalent),
                slide = UnpackSpeed(packedSlide),
                equivalent = equivalent,
                surface = (ImpactSurface)packedSurface,
                other = (ImpactOther)other,
                zone = (ImpactZone)zone,
            };
            return true;
        }
    }

    /// <summary>A hit on a car (<see cref="CarController.Impacted"/>).</summary>
    public delegate void ImpactHandler(in ImpactEvent e);
}
