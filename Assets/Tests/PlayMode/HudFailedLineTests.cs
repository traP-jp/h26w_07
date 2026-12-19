#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W16-04：失敗が確定したときの鍋の台詞（仕様書 11.1・12.2）。
    // 本物の HudHandler・HudUseCase・HudPresenter と Hud.prefab を組み、Core と同じ順（World の後に DishFailed）で流す。
    public sealed class HudFailedLineTests
    {
        const string FailedLine = "ああ〜っ！";
        const string WarningLine = "焦げそう！";
        const string DoneLine = "できた！";

        FakeGameOutput _output;
        HudHandler _handler;
        StubSprites _images;
        HudView _hud;
        HudPresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _output = new FakeGameOutput(World(Pot(true), Order(0f)));
            _handler = new HudHandler(_output, new HudUseCase(HudPresenterTests.Catalog()),
                new FakeGameControl(), new FakeSettingsScreen());
            _images = new StubSprites();
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _presenter = CreatePresenter();
            _presenter.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _presenter.Dispose();
            Object.Destroy(_hud.gameObject);
            _handler.Dispose();
            _output.Dispose();
            _images.Dispose();
        }

        [TestCase(DishFailureReason.Burn)]
        [TestCase(DishFailureReason.Overcook)]
        [TestCase(DishFailureReason.Oil)]
        public void 焦げ_加熱しすぎ_油で失敗が確定すると慌てた顔のまま失敗の台詞を1回出す(DishFailureReason reason)
        {
            // 失敗の Tick：鍋は空になり、客の反応は失敗になる。理由は World の後の事象で届く
            _output.SetWorld(FailedWorld(60));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "事象の前の World では出さない");

            _output.Publish(new DishFailed(8, "rice", default, reason));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(SpeechText(), Is.EqualTo(FailedLine));
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
            Assert.That(_hud.WarningMark.activeSelf, Is.False);

            _output.SetWorld(FailedWorld(59));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(SpeechText(), Is.EqualTo(FailedLine));

            // 慌てた顔の表示値が届き続けても、二重に言わない
            _hud.ShowSpeech(null);
            _output.SetWorld(FailedWorld(58));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        // 出した描画フレームの保護だけでも通らないように、描画フレームを進めてから次の表示値を流す
        [UnityTest]
        public IEnumerator 反応が終わるまで描画フレームをまたいで失敗の台詞を残し_終わると消す()
        {
            _output.SetWorld(FailedWorld(60));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            AssertFailedLine("失敗の事象の直後");

            yield return null;
            _output.SetWorld(FailedWorld(59));
            AssertFailedLine("次の描画フレームの反応中");
            yield return null;
            _output.SetWorld(FailedWorld(58));
            AssertFailedLine("さらに次の描画フレームの反応中");

            yield return null;
            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "反応が終わったら消す");
        }

        [TestCase(DishFailureReason.ZeroScore)]
        [TestCase(DishFailureReason.TimeUp)]
        public void W16_04_0点の納品と時間切れでは失敗の台詞を出さない(DishFailureReason reason)
        {
            _output.SetWorld(FailedWorld(60));
            _output.Publish(new DishFailed(8, "rice", default, reason));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
        }

        [Test]
        public void 焦げ警告の後に焦げて失敗したTickでは警告の台詞を出さない()
        {
            // 焦げ警告の境目は Rules() の 0.8
            _output.SetWorld(World(Pot(true), Order(0.5f)));
            _output.SetWorld(World(Pot(true), Order(0.9f)));
            Assert.That(SpeechText(), Is.EqualTo(WarningLine));

            _output.SetWorld(FailedWorld(60));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);

            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(SpeechText(), Is.EqualTo(FailedLine));
            Assert.That(_hud.WarningMark.activeSelf, Is.False);
        }

        [Test]
        public void 失敗の反応中にPresenterを作り直しても失敗の台詞を繰り返さない()
        {
            _output.SetWorld(FailedWorld(60));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Oil));
            Assert.That(SpeechText(), Is.EqualTo(FailedLine));

            _presenter.Dispose();
            _presenter = CreatePresenter();
            _presenter.Initialize();
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);

            _output.SetWorld(FailedWorld(58));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        // ここから客の反応が短いとき（reactionSec が 0 や 1 Tick）。反応 0 Tick では、失敗の Tick の World がもう次の注文になっている
        [UnityTest]
        public IEnumerator 反応0Tickでも焦げ_加熱しすぎ_油の失敗の台詞を1回出し_次の注文の通知で消さない(
            [Values(DishFailureReason.Burn, DishFailureReason.Overcook, DishFailureReason.Oil)] DishFailureReason reason)
        {
            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "事象の前の World では出さない");
            _output.Publish(new DishFailed(8, "rice", default, reason));
            AssertFailedLine("失敗の事象の直後");

            // 同じ描画フレームの中で次の Tick まで進む
            _output.SetWorld(NextOrderWorld());
            AssertFailedLine("同じ描画フレームの次の注文の通知の後");
            yield return null;
            AssertFailedLine("描画した後");

            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "次の描画フレームの通知で消す");
        }

        [UnityTest]
        public IEnumerator 反応0Tickで完成と油の失敗が同じTickなら_完成ではなく失敗の台詞を残す()
        {
            _output.SetWorld(NextOrderWorld());
            _output.Publish(new DishCompleted(8, "rice", default));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Oil));
            AssertFailedLine("失敗の事象の直後");

            _output.SetWorld(NextOrderWorld());
            yield return null;
            AssertFailedLine("描画した後");

            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator W16_04_反応0Tickで完成と同じTickに0点の納品か時間切れで失敗すると_完成の台詞も失敗の台詞も残さない(
            [Values(DishFailureReason.ZeroScore, DishFailureReason.TimeUp)] DishFailureReason reason)
        {
            _output.SetWorld(NextOrderWorld());
            _output.Publish(new DishCompleted(8, "rice", default));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True, "失敗が届くまでは出ている");
            Assert.That(SpeechText(), Is.EqualTo(DoneLine));

            _output.Publish(new DishFailed(8, "rice", default, reason));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "失敗の事象の直後");
            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "同じ描画フレームの次の注文の通知の後");
            yield return null;
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "描画した後");
        }

        [UnityTest]
        public IEnumerator W16_04_焦げ警告の台詞が出ている間に焦げ_加熱しすぎ_油の失敗の事象が届くと_失敗の台詞に替えて描画まで残す(
            [Values(DishFailureReason.Burn, DishFailureReason.Overcook, DishFailureReason.Oil)] DishFailureReason reason)
        {
            ShowWarningLine();
            _output.Publish(new DishFailed(8, "rice", default, reason));
            AssertFailedLine("失敗の事象の直後");

            _output.SetWorld(NextOrderWorld());
            AssertFailedLine("同じ描画フレームの次の注文の通知の後");
            yield return null;
            AssertFailedLine("描画した後");

            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "次の描画フレームの通知で消す");
        }

        [TestCase(DishFailureReason.ZeroScore)]
        [TestCase(DishFailureReason.TimeUp)]
        public void W16_04_焦げ警告の台詞が出ている間に0点の納品と時間切れの事象が届いても_警告の台詞に触らない(
            DishFailureReason reason)
        {
            ShowWarningLine();
            _output.Publish(new DishFailed(8, "rice", default, reason));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(SpeechText(), Is.EqualTo(WarningLine));

            _output.SetWorld(FailedWorld(60));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "次の公開状態で、今までどおり消える");
        }

        [UnityTest]
        public IEnumerator 反応1Tickで1描画フレームに複数Tick進んでも_失敗の台詞を描画まで残す()
        {
            _output.SetWorld(FailedWorld(1));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            AssertFailedLine("失敗の事象の直後");

            // 反応が終わって次の注文になり、その皿を受け取るところまで、同じ描画フレームで進む
            _output.SetWorld(NextOrderWorld());
            AssertFailedLine("同じ描画フレームで反応が終わった後");
            _output.SetWorld(World(Pot(true), Order(0f)));
            AssertFailedLine("同じ描画フレームで次の皿を受け取った後");
            yield return null;
            AssertFailedLine("描画した後");

            _output.SetWorld(World(Pot(true), Order(0f)));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "次の描画フレームの通知で消す");
        }

        [UnityTest]
        public IEnumerator 反応0Tickで別の皿が続けて失敗すると_皿ごとに失敗の台詞を出す()
        {
            _output.SetWorld(NextOrderWorld());
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            AssertFailedLine("1皿目");
            yield return null;

            _output.SetWorld(World(Pot(true), Order(0f)));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "2皿目を作っている間は消えている");
            yield return null;

            _output.SetWorld(NextOrderWorld());
            _output.Publish(new DishFailed(20, "rice", default, DishFailureReason.Oil));
            AssertFailedLine("2皿目");
            _output.SetWorld(NextOrderWorld());
            yield return null;
            AssertFailedLine("2皿目を描画した後");

            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        [TestCase(DishFailureReason.ZeroScore)]
        [TestCase(DishFailureReason.TimeUp)]
        public void 反応0Tickでも0点の納品と時間切れでは失敗の台詞を出さない(DishFailureReason reason)
        {
            _output.SetWorld(NextOrderWorld());
            _output.Publish(new DishFailed(8, "rice", default, reason));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            _output.SetWorld(NextOrderWorld());
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        [Test]
        public void HUDの非表示中に失敗が決まったら_再表示では顔だけを戻し台詞を出さない()
        {
            _hud.gameObject.SetActive(false);
            _output.SetWorld(FailedWorld(60));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            _hud.gameObject.SetActive(true);
            _output.SetWorld(FailedWorld(59));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
        }

        HudPresenter CreatePresenter() => new HudPresenter(_handler, _hud, HudViewCheckScope.Speech(_output.Events),
            _images, new PauseMenuTexts(), new ReactionSlots(HudPresenterTests.Rules()), HudPresenterTests.Catalog());

        // 焦げ警告の境目（Rules() の 0.8）をまたいで、警告の台詞を出す
        void ShowWarningLine()
        {
            _output.SetWorld(World(Pot(true), Order(0.5f)));
            _output.SetWorld(World(Pot(true), Order(0.9f)));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(SpeechText(), Is.EqualTo(WarningLine));
        }

        string SpeechText() => _hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text;

        void AssertFailedLine(string when)
        {
            Assert.That(_hud.SpeechBubble.activeInHierarchy, Is.True, when);
            Assert.That(SpeechText(), Is.EqualTo(FailedLine), when);
        }

        void AssertArt(Image image, string slotId)
        {
            Assert.That(image.sprite, Is.SameAs(_images.GetSprite(slotId)), $"{image.name} に {slotId} の絵");
        }

        static WorldState FailedWorld(long reactionRemainingTicks) =>
            World(Pot(false), Order(0f), new CustomerState("c1", ReactionIds.Angry, reactionRemainingTicks, 0f));

        // 次の注文が来て、まだ皿を受け取っていない。客の反応はない
        static WorldState NextOrderWorld() =>
            World(Pot(false), Order(0f), new CustomerState("c2", null, 0, null));

        // 組み立ては Assets/Tests/EditMode/HudModelTests.cs の World・Pot・Order を写したもの
        static WorldState World(PotState pot = default, OrderState order = default, CustomerState customer = default)
        {
            return new WorldState(GameStatus.Running, new GameStatistics(0, 0, 0, null, 0), 6000,
                pot, default, order, customer, Array.Empty<HazardState>());
        }

        static PotState Pot(bool hasOrder, float temperature = 25f) => new PotState(new Vec2(6, 3), hasOrder, temperature);

        static OrderState Order(float burnRatio)
        {
            var stepIds = new[] { "fry", "finish" };
            var heats = new[] { HeatLevel.High, HeatLevel.Mid };
            var steps = new[] { 0.5f, 0f }.Select((p, i) => new StepState(stepIds[i], heats[i], p)).ToArray();
            return new OrderState("rice", stepIds[0], 0.25f, 120f, 160f, 1800, 0, 1,
                true, 0m, 0, burnRatio, 0, steps, true);
        }

        // IGameOutput の代役。Core と同じく、World を先に替え、その後で事象を流す
        sealed class FakeGameOutput : IGameOutput, IDisposable
        {
            readonly ReactiveProperty<WorldState> _world;
            readonly ReactiveProperty<GameStatus> _status = new ReactiveProperty<GameStatus>(GameStatus.Running);
            readonly Subject<GameEvent> _events = new Subject<GameEvent>();

            public FakeGameOutput(WorldState initial)
            {
                _world = new ReactiveProperty<WorldState>(initial);
            }

            public ReadOnlyReactiveProperty<WorldState> World => _world;
            public ReadOnlyReactiveProperty<GameStatus> Status => _status;
            public Observable<GameEvent> Events => _events;

            public void SetWorld(WorldState world) => _world.Value = world;
            public void Publish(GameEvent gameEvent) => _events.OnNext(gameEvent);

            public void Dispose()
            {
                _events.Dispose();
                _world.Dispose();
                _status.Dispose();
            }
        }

        sealed class FakeGameControl : IGameControl
        {
            public void Request(ControlRequest request) { }
            public void Exit() { }
        }

        sealed class FakeSettingsScreen : ISettingsScreen
        {
            readonly ReactiveProperty<bool> _isOpen = new ReactiveProperty<bool>(false);
            public void Open() => _isOpen.Value = true;
            public ReadOnlyReactiveProperty<bool> IsOpen => _isOpen;
        }
    }
}
#endif
