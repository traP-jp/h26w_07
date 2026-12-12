// B12 #90 の検証用（マージしない）。IDisposableAnalyzers の警告が Unity のコンパイルで出るかを見る。
// 各例の先頭の ID（P1〜P7）を、ログの行番号との対応に使う。
using System;
using System.IO;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace B12Probe
{
    // P1 期待: IDISP001（生成した Subject を破棄しない）
    public static class CreatesAndLeaks
    {
        public static void Run()
        {
            var s = new Subject<int>();
            s.OnNext(1);
        }
    }

    // P2 期待: IDISP003（前の値を破棄せずにフィールドへ代入する）
    public sealed class ReassignsField : IStartable, IDisposable
    {
        readonly Subject<int> _source;
        IDisposable _subscription;

        public ReassignsField(Subject<int> source) { _source = source; }

        public void Start() { _subscription = _source.Subscribe(x => { }); }

        public void Dispose() => _subscription?.Dispose();
    }

    // P3 期待: IDISP006（IDisposable のフィールドを持つのに IDisposable を実装しない）
    public sealed class LeaksField
    {
        readonly CompositeDisposable _d = new CompositeDisposable();

        public void Add(Subject<int> s) { s.Subscribe(x => { }).AddTo(_d); }
    }

    // P4 csc.rsp なしなら IDISP004。期待: 出ない（AddTo(CompositeDisposable)）
    public sealed class UsesComposite : IDisposable
    {
        readonly CompositeDisposable _d = new CompositeDisposable();

        public UsesComposite(Subject<int> s) { s.Subscribe(x => { }).AddTo(_d); }

        public void Dispose() => _d.Dispose();
    }

    // P5 csc.rsp なしなら IDISP004。期待: 出ない（AddTo(ref DisposableBag)）
    public sealed class UsesBag : IDisposable
    {
        DisposableBag _bag;

        public UsesBag(Subject<int> s) { s.Subscribe(x => { }).AddTo(ref _bag); }

        public void Dispose() => _bag.Dispose();
    }

    // P6 csc.rsp なしなら IDISP004。期待: 出ない（MonoBehaviour の AddTo(this)）
    public sealed class UsesAddToThis : MonoBehaviour
    {
        void Start() { Observable.EveryUpdate().Subscribe(_ => { }).AddTo(this); }
    }

    // P7 R3 と関係なく IDISP004 の典型（生成した Stream を捨てる）。期待: 出ない（csc.rsp で全体を止めている）
    public static class IgnoresCreatedStream
    {
        public static void Run(string path) { File.OpenRead(path); }
    }
}
