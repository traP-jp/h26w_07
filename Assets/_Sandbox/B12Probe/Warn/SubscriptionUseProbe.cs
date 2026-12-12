// B12 #90 の検証用（マージしない）。購読の戻り値を使う書き方では H26W001 が出ず、コンパイルが通ることを見る。
// 各例の先頭の ID（U1〜U6）を、ログの行番号との対応に使う。
using System;
using R3;
using UnityEngine;

namespace B12Probe
{
    public sealed class UsesSubscription : MonoBehaviour
    {
        readonly CompositeDisposable _composite = new CompositeDisposable();
        IDisposable _held;

        // U1 AddTo
        public void ByAddTo(Observable<int> s) { s.Subscribe(x => { }).AddTo(this); }

        // U2 `_ =` で捨てると明示する
        public void ByDiscard(Observable<int> s) { _ = s.Subscribe(x => { }); }

        // U3 代入（フィールド）
        public void ByAssign(Observable<int> s)
        {
            _held?.Dispose();
            _held = s.Subscribe(x => { });
        }

        // U4 return
        public IDisposable ByReturn(Observable<int> s) { return s.Subscribe(x => { }); }

        // U5 引数渡し
        public void ByArgument(Observable<int> s) { _composite.Add(s.Subscribe(x => { })); }

        // U6 using
        public void ByUsing(Observable<int> s)
        {
            using (s.Subscribe(x => { }))
            {
            }
        }

        void OnDestroy()
        {
            _held?.Dispose();
            _composite.Dispose();
        }
    }
}
