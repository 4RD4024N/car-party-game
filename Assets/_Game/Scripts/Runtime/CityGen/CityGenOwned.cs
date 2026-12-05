using System.Collections.Generic;
using UnityEngine;

namespace CarParty.CityGen
{
    /// <summary>Destroys the meshes and materials made for a generated city along with it.</summary>
    public class CityGenOwned : MonoBehaviour
    {
        readonly List<Object> owned = new();

        public void Take(IEnumerable<Object> things) => owned.AddRange(things);

        void OnDestroy()
        {
            foreach (var o in owned)
                if (o) Destroy(o);
            owned.Clear();
        }
    }
}
