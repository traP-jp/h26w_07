#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W87（#218）：営業中の操作の案内の表示。HUD は実 Prefab、営業と入力の様子は代役で動かす。
    [Category("W87")]
    public sealed class InputHintPresenterTests
    {
        const float Tolerance = 1e-3f;
        const string ControllerImage = "ui/hint_controller_art.png";
        const string MouseImage = "ui/hint_mouse_art.png";

        static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            [GameUiTextKeys.HintPickup] = "Shift で受け取る",
            [GameUiTextKeys.HintDelivery] = "Shift で納品",
            [GameUiTextKeys.HintPotMove] = "WASD で移動",
            [GameUiTextKeys.HintFireMove] = "矢印キーで移動",
            [GameUiTextKeys.HintPowerKnob] = "で火力操作",
            [GameUiTextKeys.HintPowerMouse] = "ホイールで火力操作"
        };

        sealed class StubOutput : IGameOutput, IDisposable
        {
            public readonly ReactiveProperty<WorldState> WorldValue;

            public StubOutput(WorldState initial) => WorldValue = new ReactiveProperty<WorldState>(initial);

            public ReadOnlyReactiveProperty<WorldState> World => WorldValue;
            public ReadOnlyReactiveProperty<GameStatus> Status => throw new NotSupportedException();
            public Observable<GameEvent> Events => throw new NotSupportedException();
            public void Dispose() => WorldValue.Dispose();
        }

        sealed class StubActivity : IInputActivityReader, IDisposable
        {
            public readonly ReactiveProperty<bool> Pot = new ReactiveProperty<bool>(false);
            public readonly ReactiveProperty<bool> Fire = new ReactiveProperty<bool>(false);
            public readonly ReactiveProperty<bool> Knob = new ReactiveProperty<bool>(false);
            public readonly Subject<Unit> Power = new Subject<Unit>();

            public ReadOnlyReactiveProperty<bool> PotMoving => Pot;
            public ReadOnlyReactiveProperty<bool> FireMoving => Fire;
            public ReadOnlyReactiveProperty<bool> KnobConnected => Knob;
            public Observable<Unit> PowerOperated => Power;

            public void Dispose()
            {
                Pot.Dispose();
                Fire.Dispose();
                Knob.Dispose();
                Power.Dispose();
            }
        }

        RenderTexture _screen;
        Camera _camera;
        HudView _hud;
        StubOutput _output;
        StubActivity _activity;
        StubSprites _images;
        InputHintPresenter _presenter;
        readonly List<Object> _made = new List<Object>();

        // 3840×2160 の Canvas になる画面で、論理座標の台形（左下 0,0・右下 16,0・奥の高さ 3.6）を中央に写す
        [SetUp]
        public void SetUp()
        {
            _screen = new RenderTexture(1920, 1080, 0);
            _camera = new GameObject("InputHintCamera", typeof(Camera)).GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 4.5f;
            _camera.transform.position = new Vector3(8f, 2f, -10f);
            // 描画しないカメラで測る。有効なままだと yield return null の間に実際に描画し、-nographics では描画先を作れず
            // RenderTexture.Create failed になる。Canvas の大きさと配置の計算には、描画は要らない（HudCustomerTests と同じ）
            _camera.enabled = false;
            _camera.targetTexture = _screen;
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _hud.Canvas.worldCamera = _camera;
            _activity = new StubActivity();
            _images = new StubSprites();
        }

        [TearDown]
        public void TearDown()
        {
            _presenter?.Dispose();
            _presenter = null;
            _output?.Dispose();
            _output = null;
            _activity.Dispose();
            _images.Dispose();
            Object.Destroy(_hud.gameObject);
            // 描画先を付けたままのカメラを破棄する前に、先に外す
            _camera.targetTexture = null;
            Object.Destroy(_camera.gameObject);
            _screen.Release();
            Object.Destroy(_screen);
            foreach (var made in _made) Object.Destroy(made);
            _made.Clear();
        }

        // 口は左に3つ（0〜2）、右に3つ（3〜5）
        static LayoutRule Layout() => new LayoutRule(
            new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
            new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
            new[] { new Vec2(3, 5), new Vec2(3, 3), new Vec2(3, 1), new Vec2(13, 5), new Vec2(13, 3), new Vec2(13, 1) });

        static WorldState World(long played = 0, bool canInteract = false, bool hasOrder = false, long opening = 0,
            GameStatus status = GameStatus.Running, Vec2? pot = null, Vec2? fire = null, int pickup = 1, int delivery = 5) =>
            new WorldState(status, new GameStatistics(0, 0, 0, null, played), 6000,
                new PotState(pot ?? new Vec2(6, 3), hasOrder, 20), new FireState(fire ?? new Vec2(10, 3), 0, 0),
                new OrderState("rice", "fry", 0, 0, 0, 0, pickup, delivery), default, Array.Empty<HazardState>(),
                opening, canInteract);

        static PresentationCatalog Catalog(IReadOnlyDictionary<string, string> texts, bool withImages)
        {
            var source = HudPresenterTests.Catalog();
            var slots = source.Slots.ToDictionary(pair => pair.Key, pair => pair.Value);
            foreach (var (id, image) in new[] { (GameSlotIds.HintController, ControllerImage), (GameSlotIds.HintMouse, MouseImage) })
                slots[id] = new SlotVisual(withImages ? image : null, 1f, new Vector2F(0.5f, 0.5f), 0, 0f, false, 96, 96);
            return new PresentationCatalog(source.Stage, source.Rules, slots, source.Names, texts, source.Lines);
        }

        InputHintView Begin(WorldState initial, IReadOnlyDictionary<string, string> texts = null, bool withImages = false,
            bool withActivity = true, bool withLayout = true)
        {
            _output = new StubOutput(initial);
            _presenter = new InputHintPresenter(_output, withActivity ? _activity : null, withLayout ? Layout() : null, _hud,
                Catalog(texts ?? Texts, withImages), _images);
            _presenter.Initialize();
            return _presenter.View;
        }

        void Publish(WorldState world) => _output.WorldValue.Value = world;

        // 中身の違う名前の絵を、スロットの絵として用意する
        Sprite UseArt(string slotId, string name)
        {
            var texture = new Texture2D(4, 4);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            sprite.name = name;
            _made.Add(sprite);
            _made.Add(texture);
            _images.Use(slotId, sprite);
            return sprite;
        }

        static bool Shown(Component part) => part.gameObject.activeInHierarchy;

        static (bool Port, bool Pot, bool Fire) Shown(InputHintView view) => (Shown(view.Port), Shown(view.Pot), Shown(view.Fire));

        [UnityTest]
        public IEnumerator PortHintFollowsCanInteractAndTheDish()
        {
            yield return null;
            var view = Begin(World());
            Assert.That(Shown(view.Port), Is.False);
            // 鍋が口の真上にあっても、公開状態が受け付けなければ出ない
            Publish(World(pot: new Vec2(3, 3)));
            Assert.That(Shown(view.Port), Is.False);

            Publish(World(canInteract: true));
            Assert.That(Shown(view.Port), Is.True);
            Assert.That(view.PortText.text, Is.EqualTo("Shift で受け取る"));
            Assert.That(view.PortGroup.alpha, Is.EqualTo(1f), "フェードしない");
            var pickup = view.Port.anchoredPosition;
            Assert.That(pickup.x, Is.LessThan(1920f), "左の受け取り口");
            Publish(World(canInteract: true, pickup: 2));
            Assert.That(view.Port.anchoredPosition.y, Is.LessThan(pickup.y), "手前の受け取り口");

            Publish(World());
            Assert.That(Shown(view.Port), Is.False, "同じ通知の中で消える");

            Publish(World(canInteract: true, hasOrder: true));
            Assert.That(Shown(view.Port), Is.True);
            Assert.That(view.PortText.text, Is.EqualTo("Shift で納品"));
            var delivery = view.Port.anchoredPosition;
            Assert.That(delivery.x, Is.GreaterThan(1920f), "右の納品口");
            Publish(World(canInteract: true, hasOrder: true, delivery: 3));
            Assert.That(view.Port.anchoredPosition.y, Is.GreaterThan(delivery.y), "奥の納品口");

            // 指定の口が替わったら、跳ねを最初からにする
            view.Advance(0.04f);
            float restY = delivery.y;
            Publish(World(canInteract: true, hasOrder: true));
            Assert.That(view.Port.anchoredPosition.y, Is.EqualTo(restY).Within(Tolerance));
            view.Advance(0.04f);
            Assert.That(view.Port.anchoredPosition.y, Is.EqualTo(restY - 24f).Within(0.01f));
        }

        [Test]
        public void MoveHintsFadeInAndDisappearAtOnce()
        {
            var view = Begin(World(opening: 1));
            Assert.That(Shown(view), Is.EqualTo((false, false, false)));
            Publish(World());
            Assert.That(Shown(view), Is.EqualTo((false, true, true)), "開店の直後");
            Assert.That(view.PotText.text, Is.EqualTo("WASD で移動"));
            Assert.That(view.FireMoveText.text, Is.EqualTo("矢印キーで移動"));
            Assert.That(view.PotText.color, Is.EqualTo(Color.white));
            foreach (float expected in new[] { 0f, 0.3f, 0.6f, 0.6f })
            {
                Assert.That(view.PotGroup.alpha, Is.EqualTo(expected).Within(Tolerance));
                Assert.That(view.FireGroup.alpha, Is.EqualTo(expected).Within(Tolerance));
                view.Advance(0.25f);
            }

            _activity.Pot.Value = true;
            Assert.That(Shown(view), Is.EqualTo((false, false, true)), "次の Tick を待たずに鍋の案内だけ消える");
            _activity.Pot.Value = false;
            _activity.Power.OnNext(Unit.Default);
            Assert.That(Shown(view), Is.EqualTo((false, false, false)), "火の2つは同時に消える");

            Publish(World(299));
            Assert.That(Shown(view), Is.EqualTo((false, false, false)));
            Publish(World(300));
            Assert.That(Shown(view), Is.EqualTo((false, true, true)));
            Assert.That((view.PotGroup.alpha, view.FireGroup.alpha), Is.EqualTo((0f, 0f)), "出し直すと、また薄い所から");
            _activity.Fire.Value = true;
            Assert.That(Shown(view), Is.EqualTo((false, true, false)));
        }

        [UnityTest]
        public IEnumerator MoveHintsFollowThePotAndTheFire()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(_hud.Canvas.scaleFactor, Is.EqualTo(0.5f).Within(Tolerance), "1920×1080 で配置されている");
            var view = Begin(World());
            Vector2 pot = view.Pot.anchoredPosition, fire = view.Fire.anchoredPosition;
            Assert.That(pot.x, Is.LessThan(fire.x));
            Assert.That(pot.y, Is.GreaterThan(fire.y), "鍋の案内は上、火の案内は下");

            // 足元は盤面の表示と同じ投影で求める。世界の1ユニットは Canvas の 240
            var foot = new StageProjection(HudPresenterTests.Catalog().Stage).ToWorld(new Vector2(6, 3));
            Assert.That(pot.x, Is.EqualTo(1920f + (foot.x - 8f) * 240f).Within(1f));

            Publish(World(pot: new Vec2(7, 3)));
            Assert.That(view.Pot.anchoredPosition.x, Is.GreaterThan(pot.x + 100f));
            Assert.That(view.Fire.anchoredPosition, Is.EqualTo(fire), "鍋だけ動いた");
            pot = view.Pot.anchoredPosition;
            Publish(World(pot: new Vec2(7, 3), fire: new Vec2(9, 4)));
            Assert.That(view.Fire.anchoredPosition.x, Is.LessThan(fire.x - 100f));
            Assert.That(view.Fire.anchoredPosition.y, Is.GreaterThan(fire.y));
            Assert.That(view.Pot.anchoredPosition, Is.EqualTo(pot), "火だけ動いた");
        }

        [Test]
        public void PowerHintSwitchesWithTheKnobWhileShown()
        {
            var view = Begin(World());
            view.Advance(0.5f);
            var mouse = view.PowerIcon.sprite;
            Assert.That(view.FirePowerText.text, Is.EqualTo("ホイールで火力操作"));

            _activity.Knob.Value = true;
            Assert.That(Shown(view.FirePowerText), Is.True);
            Assert.That(view.FirePowerText.text, Is.EqualTo("で火力操作"));
            Assert.That(view.PowerIcon.sprite, Is.Not.SameAs(mouse));
            Assert.That(view.FireGroup.alpha, Is.EqualTo(0.6f).Within(Tolerance), "出し直さない");

            _activity.Knob.Value = false;
            Assert.That(view.FirePowerText.text, Is.EqualTo("ホイールで火力操作"));
            Assert.That(view.PowerIcon.sprite, Is.SameAs(mouse));
            Assert.That(Shown(view.PowerIcon), Is.True);
            Assert.That(view.FireGroup.alpha, Is.EqualTo(0.6f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator NothingShowsWhilePausedBeforeOpeningOrFinished()
        {
            var view = Begin(World(opening: 3, canInteract: true));
            Assert.That(Shown(view), Is.EqualTo((false, false, false)), "開店前");
            Publish(World(canInteract: true));
            view.Advance(0.02f);
            Assert.That(Shown(view), Is.EqualTo((true, true, true)));
            float alpha = view.PotGroup.alpha;
            var port = view.Port.anchoredPosition;
            Assert.That(alpha, Is.EqualTo(0.024f).Within(Tolerance));

            Publish(World(canInteract: true, status: GameStatus.Paused));
            Assert.That(Shown(view), Is.EqualTo((false, false, false)), "停止中");
            for (int i = 0; i < 5; i++)
            {
                yield return null;
                _presenter.Tick();
            }
            Publish(World(canInteract: true));
            Assert.That(Shown(view), Is.EqualTo((true, true, true)));
            Assert.That(view.PotGroup.alpha, Is.EqualTo(alpha), "再開で続きから");
            Assert.That(view.Port.anchoredPosition, Is.EqualTo(port));

            Publish(World(played: 1, status: GameStatus.Finished));
            Assert.That(Shown(view), Is.EqualTo((false, false, false)), "終了");
        }

        [Test]
        public void MissingTextHidesOnlyThatHint([ValueSource(nameof(TextKeys))] string missing, [Values(false, true)] bool knob,
            [Values(false, true)] bool hasOrder)
        {
            _activity.Knob.Value = knob;
            var texts = Texts.Where(pair => pair.Key != missing).ToDictionary(pair => pair.Key, pair => pair.Value);
            var view = Begin(World(canInteract: true, hasOrder: hasOrder), texts);
            Assert.That(Shown(view.Port),
                Is.EqualTo(missing != (hasOrder ? GameUiTextKeys.HintDelivery : GameUiTextKeys.HintPickup)));
            Assert.That(Shown(view.Pot), Is.EqualTo(missing != GameUiTextKeys.HintPotMove));
            Assert.That(Shown(view.FireMoveText), Is.EqualTo(missing != GameUiTextKeys.HintFireMove));
            bool power = missing != (knob ? GameUiTextKeys.HintPowerKnob : GameUiTextKeys.HintPowerMouse);
            Assert.That((Shown(view.FirePowerText), Shown(view.PowerIcon)), Is.EqualTo((power, power)));
        }

        static IEnumerable<string> TextKeys() => GameUiTextKeys.Optional;

        [Test]
        public void NoTextsShowNothing()
        {
            var view = Begin(World(canInteract: true), new Dictionary<string, string>());
            Assert.That(Shown(view), Is.EqualTo((false, false, false)));
        }

        [Test]
        public void ImagesFromTheContentAreUsed()
        {
            var controller = UseArt(GameSlotIds.HintController, "hint_controller_art");
            var mouse = UseArt(GameSlotIds.HintMouse, "hint_mouse_art");
            var view = Begin(World(), withImages: true);
            Assert.That(view.PowerIcon.sprite, Is.SameAs(mouse));
            _activity.Knob.Value = true;
            Assert.That(view.PowerIcon.sprite, Is.SameAs(controller));
        }

        [UnityTest]
        public IEnumerator MissingImagesUseDrawnShapesAndAreReleased([Values(false, true)] bool assigned)
        {
            // assigned は、制作データに指定はあるがファイルが無く、ダミー（名前がスロット ID）が返る場合
            var view = Begin(World(), withImages: assigned);
            var mouse = view.PowerIcon.sprite;
            _activity.Knob.Value = true;
            var controller = view.PowerIcon.sprite;
            Assert.That((mouse.name, controller.name), Is.EqualTo(("hint.mouse", "hint.controller")));
            Assert.That(mouse.texture, Is.Not.SameAs(controller.texture));
            var textures = new[] { mouse.texture, controller.texture };
            var root = view.gameObject;

            _presenter.Dispose();
            _presenter.Dispose();
            yield return null;
            Assert.That(root == null && mouse == null && controller == null, Is.True);
            Assert.That(textures.All(texture => texture == null), Is.True);
            Assert.That(_hud.GetComponentInChildren<InputHintView>(true) == null, Is.True);
            Assert.DoesNotThrow(() =>
            {
                Publish(World(1, canInteract: true));
                _activity.Pot.Value = true;
                _activity.Power.OnNext(Unit.Default);
                _presenter.Tick();
            });
        }

        [Test]
        public void WorksWithoutInputActivityOrLayout()
        {
            var view = Begin(World(canInteract: true), withActivity: false);
            Assert.That(Shown(view), Is.EqualTo((true, false, false)));
            _presenter.Dispose();
            _output.Dispose();
            view = Begin(World(canInteract: true), withLayout: false);
            Assert.That(Shown(view), Is.EqualTo((false, true, true)));
        }

        // ほかの HUD を隠さず、ボタンの操作も奪わない。文字は1行に収まり、書体に無い字が無い
        [UnityTest]
        public IEnumerator HintsStayBehindTheHudAndDoNotBlockInput()
        {
            yield return null;
            var view = Begin(World(canInteract: true));
            Assert.That(view.transform.GetSiblingIndex(), Is.Zero);
            Assert.That(view.GetComponentsInChildren<Graphic>(true).Any(graphic => graphic.raycastTarget), Is.False);
            Assert.That(view.GetComponentsInChildren<CanvasGroup>(true).Any(group => group.blocksRaycasts || group.interactable),
                Is.False);
            foreach (var text in new[] { view.PortText, view.PotText, view.FireMoveText, view.FirePowerText })
            {
                text.ForceMeshUpdate();
                Assert.That(text.textInfo.lineCount, Is.EqualTo(1), text.text);
                Assert.That(text.textInfo.characterInfo.Take(text.textInfo.characterCount)
                    .All(c => c.fontAsset == _hud.DishNameText.font), Is.True, text.text);
            }
            Assert.That(view.Port.sizeDelta.x, Is.GreaterThan(200f), "文字の幅に合わせた箱");
            Assert.That(view.Fire.sizeDelta.y, Is.EqualTo(144f), "2行");
        }
    }
}
#endif
