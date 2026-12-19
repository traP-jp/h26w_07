using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hackathon26Win07.Game.TypeIII
{
    // 注文ごとに来る客の見た目を選ぶ（仕様書 12.1、W66）。
    // 営業の Seed だけから決まる表示用の乱数を使い、Core の乱数には触れない（D10-13）。
    // 何番目の客かから毎回同じ答えを返すので、再購読や一時停止で客が変わらない。
    // Unity に依存させない（Content.Tests が直接コンパイルする）。
    public sealed class CustomerSequence
    {
        readonly IReadOnlyList<string> _customers;
        // 求め終えた客（_customers の番号）。1人目から順に足す
        readonly List<int> _chosen = new List<int>();
        ulong _state;

        public CustomerSequence(IReadOnlyList<string> customers, int seed)
        {
            _customers = customers ?? throw new ArgumentNullException(nameof(customers));
            _state = unchecked((uint)seed) ^ 0x57363643555354UL;
        }

        // customerNumber は Core が注文ごとに 1 から増やす番号（CustomerState.CustomerId）。客がいなければ null
        public string For(string customerNumber)
        {
            if (_customers.Count == 0 ||
                !int.TryParse(customerNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
            {
                return null;
            }
            while (_chosen.Count < number)
            {
                _chosen.Add(Next());
            }
            return _customers[_chosen[number - 1]];
        }

        // 2人目からは直前の客を除いて選ぶので、同じ客は続かない
        int Next()
        {
            var count = (ulong)_customers.Count;
            if (count == 1)
            {
                return 0;
            }
            if (_chosen.Count == 0)
            {
                return (int)(Draw() % count);
            }
            var previous = (ulong)_chosen[_chosen.Count - 1];
            return (int)((previous + 1 + Draw() % (count - 1)) % count);
        }

        // SplitMix64。System.Random は実行環境で並びが変わりうるので使わない
        ulong Draw()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                var z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
