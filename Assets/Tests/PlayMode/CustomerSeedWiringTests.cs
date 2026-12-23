using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W98（M10）：本番の Game.unity の GameLifetimeScope.Configure を通して、営業の Seed が客の並び（Type III）に届くこと。
    // 仕様書 12.1「どの客が来るかは、その営業の Seed だけで決まる表示用の乱数で選ぶ」。
    // Seed は製品のコードから読まず、Configure が作る sessionId を IGameSessionRegistry.Begin で受け取り、
    // Configure と同じ sessionId.GetHashCode() で期待値を出す。登録メソッド単体の確認は EditMode の W66-22。
    public sealed class CustomerSeedWiringTests
    {
        // 待ちの中で失敗しても、差し替えの登録を後のテストに残さない
        CompositeDisposable _disposables;

        [SetUp]
        public void SetUp() => _disposables = new CompositeDisposable();

        [TearDown]
        public void TearDown() => _disposables.Dispose();

        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();

        [UnityTest, Description("W98-01")]
        public IEnumerator W98_01_本物のGameScopeは営業のSeedで客の並びを決め_営業ごとに並びが変わる()
        {
            var probe1 = new SessionProbe();
            yield return OpenGame(probe1);
            var first = AssertSeeded(probe1);

            // Single の読み込みなので、前の Game シーンは閉じて Scope を作り直す
            var probe2 = new SessionProbe();
            yield return OpenGame(probe2);
            var second = AssertSeeded(probe2);

            Assert.That(probe2.Begun[0], Is.Not.EqualTo(probe1.Begun[0]), "前提：営業ごとに sessionId が変わる");
            Assert.That(second, Is.Not.EqualTo(first), "営業ごとに Seed が変わるのに、客の並びが同じです（仕様書 12.1）。");
        }

        // 営業を最後まで進めない。差し替えた SessionProbe は結果を受け付けないので、Root の状態も変えない
        IEnumerator OpenGame(SessionProbe probe)
        {
            // 2回目の読み込みの前に1回目の登録を消す（積み重なると、古い probe に Begin が届く）
            _disposables.Clear();
            _disposables.Add(LifetimeScope.Enqueue(builder =>
            {
                if (!builder.Exists(typeof(GameSimulation), false)) return;
                builder.RegisterInstance<IGameSessionRegistry>(probe);
            }));
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return GameSceneSteps.WaitForGame();
        }

        static string[] AssertSeeded(SessionProbe probe)
        {
            var game = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            Assert.That(probe.Begun.Count, Is.EqualTo(1), "Game Scope の営業が差し替えた登録に1回だけ始まる");
            var customers = game.Resolve<PresentationCatalog>().Customers;
            // CustomerSequence は2人目から直前の客を除いて選ぶので、2種類だと並びは2通りしかなく、
            // 営業ごとの比較が半分の確率で偶然そろう。3種類なら 3×2^19 通りで、偶然の一致は無視できる
            Assert.That(customers.Count, Is.GreaterThanOrEqualTo(3), "前提：客の種類が3つ以上ある（2種類以下では並びがほとんど変わらない）");
            // For は覚えた並びを返すので、HUD が先に For("1") を呼んでいても結果は変わらない
            var order = Order(game.Resolve<CustomerSequence>());
            Assert.That(order, Is.EqualTo(Order(new CustomerSequence(customers, probe.Begun[0].GetHashCode()))),
                "本番の Scope が営業の Seed を Type III に渡していない");
            return order;
        }

        static string[] Order(CustomerSequence customers) =>
            Enumerable.Range(1, 20).Select(n => customers.For(n.ToString(CultureInfo.InvariantCulture))).ToArray();

        sealed class SessionProbe : IGameSessionRegistry
        {
            public readonly List<Guid> Begun = new List<Guid>();
            public void Begin(Guid sessionId) => Begun.Add(sessionId);
            public void End(Guid sessionId) { }
        }
    }
}
