// B12 #90 の検証用（マージしない）。購読の戻り値を暗黙に捨てると H26W001 でコンパイルが失敗することを見る。
using R3;

namespace B12Probe
{
    public static class DiscardsSubscription
    {
        // D1 期待: error H26W001
        public static void Run(Observable<int> s) { s.Subscribe(x => { }); }
    }
}
