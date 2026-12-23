using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    // W66：注文ごとに来る客の見た目と、反応の段ごとの顔（仕様書 12.1）。並びの決め方は Content.Tests の CustomerSequenceTests が確かめる
    public sealed class CustomerModelTests
    {
        static readonly string[] Customers = { "c1", "c2", "c3" };

        [TestCase(null, "customer.c1.calm")]
        [TestCase(ReactionKind.Good, "customer.c1.calm")]
        [TestCase(ReactionKind.Great, "customer.c1.happy")]
        [TestCase(ReactionKind.Meh, "customer.c1.meh")]
        [TestCase(ReactionKind.Angry, "customer.c1.angry")]
        public void W66_20_反応の段に合う顔を選ぶ(ReactionKind? reaction, string expected)
        {
            Assert.That(CustomerFaces.SlotFor("c1", reaction), Is.EqualTo(expected));
        }

        [Test, Description("W66-21")]
        public void W66_21_注文が替わると客が替わり_反応中と再購読では替わらない()
        {
            using var output = new FakeOutput(World("1"));
            using var settings = new FakeSettings();
            string first, second;
            using (var handler = CreateHandler(output, settings))
            {
                first = handler.Hud.CurrentValue.CustomerId;
                Assert.That(Customers, Does.Contain(first));

                // 反応中と、その間の再通知では同じ客
                for (long ticks = 60; ticks > 57; ticks--)
                {
                    output.WorldProperty.Value = World("1", ReactionIds.Success, ticks);
                    Assert.That(handler.Hud.CurrentValue.CustomerId, Is.EqualTo(first), $"反応の残り {ticks}");
                }

                output.WorldProperty.Value = World("2");
                second = handler.Hud.CurrentValue.CustomerId;
                Assert.That(second, Is.Not.EqualTo(first), "次の注文は別の客");

                output.WorldProperty.Value = World(null);
                Assert.That(handler.Hud.CurrentValue.CustomerId, Is.Null, "客がいない");
            }

            // 2人目の注文の途中から作り直しても、1人目から数えた2人目になる
            output.WorldProperty.Value = World("2", ReactionIds.Angry, 30);
            using (var handler = CreateHandler(output, settings))
            {
                Assert.That(handler.Hud.CurrentValue.CustomerId, Is.EqualTo(second));
            }
        }

        // 登録メソッド単体の確認。本番の GameLifetimeScope が営業の Seed を渡すことは PlayMode の W98-01（CustomerSeedWiringTests）で確かめる。引数を省いたときの値は期待しない
        [Test, Description("W66-22")]
        public void W66_22_RegisterTypeIII単体_渡したSeedで客の並びが決まる()
        {
            var seven = Resolve(b => b.RegisterTypeIII(7));
            var eight = Resolve(b => b.RegisterTypeIII(8));

            Assert.That(seven, Is.EqualTo(Order(new CustomerSequence(Customers, 7))));
            Assert.That(eight, Is.EqualTo(Order(new CustomerSequence(Customers, 8))));
            Assert.That(seven, Is.Not.EqualTo(eight), "前提：Seed 7 と 8 で並びが違う");
        }

        static string[] Resolve(Action<IContainerBuilder> register)
        {
            using var output = new FakeOutput(World("1"));
            using var settings = new FakeSettings();
            var builder = new ContainerBuilder();
            builder.RegisterInstance(Catalog());
            builder.RegisterInstance<IGameOutput>(output);
            builder.RegisterInstance<IGameControl>(new FakeControl());
            builder.RegisterInstance<ISettingsScreen>(settings);
            register(builder);
            using var container = builder.Build();
            var order = Order(container.Resolve<CustomerSequence>());
            Assert.That(container.Resolve<IHudHandler>().Hud.CurrentValue.CustomerId, Is.EqualTo(order[0]),
                "HUD の表示値に、登録した並びの客が入る");
            return order;
        }

        static string[] Order(CustomerSequence customers) =>
            Enumerable.Range(1, 20).Select(number => customers.For(number.ToString())).ToArray();

        static HudHandler CreateHandler(FakeOutput output, FakeSettings settings) => new HudHandler(output,
            new HudUseCase(Catalog(), new CustomerSequence(Customers, 7)), new FakeControl(), settings);

        static PresentationCatalog Catalog() => new PresentationCatalog(
            new StageVisualRule(new GameRules(180 * GameRules.TicksPerSecond, "none", 16, 6), new Vector2F(0, 0),
                new Vector2F(16, 0), new Vector2F(13.6f, 3.6f), new Vector2F(2.4f, 3.6f), new Vec2(8, 3), 0.35f, 3),
            new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 20f, 260f),
            new Dictionary<string, SlotVisual>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
            new Dictionary<string, IReadOnlyList<string>>(), 0.75f, Customers);

        static WorldState World(string customerId, string reactionId = null, long reactionTicks = 0) => new WorldState(
            GameStatus.Running, new GameStatistics(0, 0, 0, null, 0), 6000, default, default, default,
            new CustomerState(customerId, reactionId, reactionTicks, reactionId == null ? (float?)null : 1f),
            Array.Empty<HazardState>());

        sealed class FakeOutput : IGameOutput, IDisposable
        {
            public readonly ReactiveProperty<WorldState> WorldProperty;
            readonly ReactiveProperty<GameStatus> _status = new ReactiveProperty<GameStatus>(GameStatus.Running);

            public FakeOutput(WorldState initial) => WorldProperty = new ReactiveProperty<WorldState>(initial);

            public ReadOnlyReactiveProperty<WorldState> World => WorldProperty;
            public ReadOnlyReactiveProperty<GameStatus> Status => _status;
            public Observable<GameEvent> Events { get; } = Observable.Never<GameEvent>();

            public void Dispose()
            {
                WorldProperty.Dispose();
                _status.Dispose();
            }
        }

        sealed class FakeControl : IGameControl
        {
            public void Request(ControlRequest request) { }
            public void Exit() { }
        }

        sealed class FakeSettings : ISettingsScreen, IDisposable
        {
            readonly ReactiveProperty<bool> _isOpen = new ReactiveProperty<bool>(false);
            public ReadOnlyReactiveProperty<bool> IsOpen => _isOpen;
            public void Open() => _isOpen.Value = true;
            public void Dispose() => _isOpen.Dispose();
        }
    }
}
