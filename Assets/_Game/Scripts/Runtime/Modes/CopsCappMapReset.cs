using System.Reflection;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// On Map_Cops_Capp: <see cref="CopsAndRobbersMode"/> works out a few things from its map's markers once and keeps them
    /// (the bots' road graph, the water, which drop-off is the hideout), which was right while it had one map. This forgets
    /// them when this map comes and when it goes, on every machine, so they are worked out afresh for whichever map is next.
    /// It reaches the fields by name as <see cref="Core.MapLinks"/> reaches the map's fields. Harmless once the mode keeps
    /// them per map itself.
    /// </summary>
    public class CopsCappMapReset : MonoBehaviour
    {
        void Awake() => Forget();

        void OnDestroy() => Forget();

        static void Forget()
        {
            var mode = FindAnyObjectByType<CopsAndRobbersMode>(FindObjectsInactive.Include);
            if (!mode) return;
            Clear(mode, "navigation");
            Clear(mode, "water");
            Clear(mode, "hideout");
            Clear(mode, "hideoutKnown");
        }

        static void Clear(CopsAndRobbersMode mode, string name)
        {
            var field = typeof(CopsAndRobbersMode).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null) field.SetValue(mode, field.FieldType.IsValueType ? System.Activator.CreateInstance(field.FieldType) : null);
        }
    }
}
