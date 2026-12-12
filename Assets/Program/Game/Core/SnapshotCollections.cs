using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Hackathon26Win07.Game.Core
{
    // Array.AsReadOnly などの ICollection.SyncRoot が元の配列や辞書を返す環境でも、
    // 利用側にはインデックス参照と列挙だけを公開する。要素には不変の値を使う。
    public sealed class SnapshotList<T> : IReadOnlyList<T>
    {
        readonly T[] items;

        public SnapshotList(IEnumerable<T> source) => items = source.ToArray();

        public int Count => items.Length;
        public T this[int index] => items[index];
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public sealed class SnapshotDictionary<T> : IReadOnlyDictionary<string, T>
    {
        readonly Dictionary<string, T> items;

        public SnapshotDictionary(IEnumerable<KeyValuePair<string, T>> source)
        {
            items = source.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        }

        public int Count => items.Count;
        public T this[string key] => items[key];
        public IEnumerable<string> Keys => items.Select(pair => pair.Key);
        public IEnumerable<T> Values => items.Select(pair => pair.Value);
        public bool ContainsKey(string key) => items.ContainsKey(key);
        public bool TryGetValue(string key, out T value) => items.TryGetValue(key, out value);
        public IEnumerator<KeyValuePair<string, T>> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
