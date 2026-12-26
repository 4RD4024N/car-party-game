using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Lets go of the meshes and materials a stunt track made when its root goes (they are not assets)</summary>
    public class StuntCleanup : MonoBehaviour
    {
        readonly List<Object> owned = new();

        public void Add(Object made) => owned.Add(made);

        void OnDestroy()
        {
            foreach (var made in owned)
                if (made) Destroy(made);
        }
    }
}
