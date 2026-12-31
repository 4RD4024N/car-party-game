using System.Collections;
using System.Collections.Generic;

namespace CarParty.Cars
{
    /// <summary>A read-only view of an array whose foreach allocates nothing (an IReadOnlyList's enumerator is boxed on every loop).</summary>
    public readonly struct ReadOnlyArray<T> : IReadOnlyList<T>
    {
        readonly T[] items;

        public ReadOnlyArray(T[] items) => this.items = items;

        public int Count => items?.Length ?? 0;
        public T this[int index] => items[index];

        public Enumerator GetEnumerator() => new(items);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)(items ?? System.Array.Empty<T>())).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

        public struct Enumerator
        {
            readonly T[] items;
            int index;

            public Enumerator(T[] items)
            {
                this.items = items;
                index = -1;
            }

            public bool MoveNext() => items != null && ++index < items.Length;
            public T Current => items[index];
        }
    }

    /// <summary>The same for a list.</summary>
    public readonly struct ReadOnlyItems<T> : IReadOnlyList<T>
    {
        static readonly List<T> None = new();
        readonly List<T> items;

        public ReadOnlyItems(List<T> items) => this.items = items;

        public int Count => items?.Count ?? 0;
        public T this[int index] => items[index];

        public List<T>.Enumerator GetEnumerator() => (items ?? None).GetEnumerator();
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
