using System;
using System.Collections.Generic;
using System.Linq;

namespace CarParty.CombatGen
{
    /// <summary>Finds every class of a contract with an id attribute, once; ordered by id so results never depend on load order.</summary>
    static class Registry<TContract, TAttribute> where TContract : class where TAttribute : Attribute
    {
        static List<(string id, TContract item)> all;

        public static IReadOnlyList<(string id, TContract item)> All(Func<TAttribute, string> idOf)
        {
            if (all != null) return all;
            all = new List<(string, TContract)>();
            // looked up once per domain, so an unloaded assembly from an earlier domain is never met again
#pragma warning disable UAC0005
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
#pragma warning restore UAC0005
            foreach (var assembly in assemblies)
            {
                if (assembly.IsDynamic) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (var type in types)
                {
                    if (type.IsAbstract || !typeof(TContract).IsAssignableFrom(type)) continue;
                    var attribute = (TAttribute)Attribute.GetCustomAttribute(type, typeof(TAttribute));
                    if (attribute == null || type.GetConstructor(Type.EmptyTypes) == null) continue;
                    all.Add((idOf(attribute), (TContract)Activator.CreateInstance(type)));
                }
            }
            all.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            return all;
        }
    }
}
