using CarParty.Cars;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>
    /// Where the garage editor's pins point on a car, fixed to the car itself: worked out in its own space from its physics body
    /// (CarController.BodyBounds, the hull box and shape, roof and all) and its front wheel, then carried to the world wherever
    /// the car stands, so the pins ride along when it moves. Same points on the menu garage's lift and in the room.
    /// </summary>
    public static class CarPins
    {
        public const int Count = 12;

        /// <summary>
        /// Always on the car's right (the side the overview looks at), so no pin changes sides as the car or the camera turns: [0] door (paint), [1] under the nose (the front's parts), [2] grille (horn), [3] front wheel's hub (rims),
        /// [4] its tyre, [5] sill (the side's parts), [6] the floor beside the sill (underglow), [7] the rear corner (the rear's parts: the overview looks from the front, where the deck's middle hides behind the roof), [8] over the roof (hat),
        /// [9] the aerial's foot, rear left (CarVisuals.Kit Aerial), [10] the front number plate's end, [11] over the engine.
        /// </summary>
        public static bool Points(CarController car, Vector3[] points)
        {
            if (!car || points == null || points.Length < Count) return false;
            var t = car.transform;
            var b = car.BodyBounds;
            if (b.size.sqrMagnitude < 0.01f) return false;
            float h = b.size.y, len = b.size.z, x = b.center.x + b.extents.x;
            var wheel = Find(t, "Wheel_FR", "wheel-front-right");
            Vector3 hub = wheel ? t.InverseTransformPoint(wheel.position) : new Vector3(x, b.min.y + h * 0.25f, b.max.z - len * 0.2f);
            hub.x = x;
            float radius = Mathf.Clamp(hub.y - b.min.y, 0.2f, 0.5f);
            points[0] = new Vector3(x, b.min.y + h * 0.64f, b.center.z + len * 0.06f);
            points[1] = new Vector3(b.center.x, b.min.y + h * 0.14f, b.max.z);
            points[2] = new Vector3(b.center.x, b.min.y + h * 0.42f, b.max.z);
            points[3] = hub;
            points[4] = hub + new Vector3(0f, radius * 0.86f, 0f);
            points[5] = new Vector3(x, b.min.y + h * 0.2f, b.center.z - len * 0.16f);
            points[6] = new Vector3(x + 0.2f, b.min.y + 0.02f, b.center.z + len * 0.1f);
            points[7] = new Vector3(b.center.x + b.extents.x * 0.92f, b.min.y + h * 0.56f, b.min.z + len * 0.035f);
            points[8] = new Vector3(b.center.x, b.max.y + 0.14f, b.center.z - len * 0.04f);
            points[9] = new Vector3(b.center.x - b.extents.x * 0.62f, b.min.y + h * 0.74f + 0.3f, b.min.z + len * 0.14f);
            var plate = Find(t, CarPlate.FrontName);
            points[10] = plate ? t.InverseTransformPoint(plate.position) + new Vector3(CarPlate.Width * 0.4f, 0f, 0f)
                : new Vector3(b.center.x + b.extents.x * 0.3f, b.min.y + h * 0.28f, b.max.z);
            points[11] = car.TryGetComponent(out CarVisuals visuals) && visuals.EngineSpot(out var engine) ? engine + new Vector3(0f, 0.04f, 0f)
                : new Vector3(b.center.x, b.min.y + h * 0.66f, b.center.z + len * 0.3f);
            for (int i = 0; i < Count; i++) points[i] = t.TransformPoint(points[i]);
            return true;
        }

        static Transform Find(Transform root, params string[] names)
        {
            foreach (var c in root.GetComponentsInChildren<Transform>())
                foreach (var n in names)
                    if (string.Equals(c.name, n, System.StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }
    }
}
