using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>
    /// On a collider nobody sees (an arena's invisible cage, a ceiling over the lamps): it stops cars, not the camera -
    /// the chase camera does not pull in for it (<see cref="CameraOcclusion"/>), since there is nothing in the view to
    /// hide behind.
    /// </summary>
    public sealed class CameraPassThrough : MonoBehaviour { }
}
