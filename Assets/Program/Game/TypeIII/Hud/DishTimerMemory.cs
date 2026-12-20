using System;

namespace Hackathon26Win07.Game.TypeIII
{
    // 皿の残り時間の円（仕様書 12.1、W89、#218）の割合を出す。
    // 公開状態にも HudDisplay にも、皿の制限時間（円の分母）は無い。そこで、その客・その注文について最初に見えた
    // 残り Tick を満タンとして覚える。受け取った Tick では Core の値が初期値のままなので、これは制限時間と同じになる。
    // 営業の途中から表示を作り直したときは、最初に見えた値が満タンになる（その限界は仕様の外）。
    public sealed class DishTimerMemory
    {
        string _key;
        long _full;
        long _last;

        // 受け取った後の円の割合（1 が満タン、0 が時間切れ）。key は客と注文の組。
        // key が替わったとき、残りが前より増えたとき（次の皿の初期値）は、今の値を満タンにし直す
        public float Fraction(string key, long remainingTicks)
        {
            if (key != _key || remainingTicks > _last)
            {
                _key = key;
                _full = remainingTicks;
            }
            _last = remainingTicks;
            if (_full <= 0 || remainingTicks <= 0) return 0f;
            return Math.Min(1f, (float)remainingTicks / _full);
        }

        // 受け取る前・客の反応中・注文なしのときに呼ぶ。次に見えた値を、新しい満タンにする
        public void Forget()
        {
            _key = null;
            _full = 0;
            _last = 0;
        }
    }
}
