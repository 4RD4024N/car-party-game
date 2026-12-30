#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.UI
{
    /// <summary>Editor only: the garage in the UI gallery's own scene, where nothing calls Update and no probe can be taken.</summary>
    public sealed partial class MenuGarage
    {
        internal void GalleryTick()
        {
            Update();
        }

        /// <summary>The gallery is shut: the open scene's cars mirror their own sky again.</summary>
        internal void GalleryLeave() => RestoreHorizon();

        /// <summary>Reflections of the room as this camera sees it from the middle (a scripted probe would take the open scene).</summary>
        internal void GalleryReflections(Camera cam, RenderTexture cube)
        {
            if (!probe) return;
            var at = new Pose(cam.transform.position, cam.transform.rotation);
            cam.transform.SetPositionAndRotation(RoomBounds.center, Quaternion.identity);
            cam.RenderToCubemap(cube);
            cam.transform.SetPositionAndRotation(at.position, at.rotation);
            cube.GenerateMips();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = cube;
            probe = null;
        }

        /// <summary>Stands a car on the lift floor by what is drawn of it: there is no physics here to settle it.</summary>
        internal void GalleryStand(Transform car)
        {
            car.SetPositionAndRotation(CarLift.position, Quaternion.LookRotation(Flat(CarLift.forward, Vector3.forward)));
            if (ParkedBounds(out var b)) car.position += Vector3.up * (CarLift.position.y - b.min.y);
        }
    }
}
#endif
