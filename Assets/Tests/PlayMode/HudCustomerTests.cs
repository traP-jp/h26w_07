#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using HeatLevel = Hackathon26Win07.Game.Core.HeatLevel;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W66：客の上半身（仕様書 12.1）と、納品の着地に合わせた顔の変わり方（仕様書 12.2）。
    // 本物の HudHandler・HudUseCase・HudPresenter と Hud.prefab を組み、Core と同じ順（World の後に事象）で流す。
    public sealed class HudCustomerTests
    {
        const int Seed = 7;
        static readonly string[] TwoCustomers = { "c1", "c2" };

        FakeGameOutput _output;
        HudHandler _handler;
        StubSprites _images;
        HudView _hud;
        HudPresenter _presenter;
        Camera _camera;
        RenderTexture _screen;

        [SetUp]
        public void SetUp()
        {
            _images = new StubSprites();
            _output = new FakeGameOutput(Waiting(1));
            Open(TwoCustomers);
        }

        [TearDown]
        public void TearDown()
        {
            Close();
            _output.Dispose();
            _images.Dispose();
            if (_camera != null)
            {
                // 描画先を付けたままのカメラを破棄する前に、先に外す（付いたまま Release すると別のエラーが出るおそれがある）
                _camera.targetTexture = null;
                Object.Destroy(_camera.gameObject);
            }
            if (_screen != null)
            {
                _screen.Release();
                Object.Destroy(_screen);
            }
        }

        // HUD を開く。営業の途中からなら、いまの公開状態で始まる
        void Open(string[] customers)
        {
            _handler = new HudHandler(_output,
                new HudUseCase(HudPresenterTests.Catalog(), new CustomerSequence(customers, Seed)),
                new FakeGameControl(), new FakeSettingsScreen());
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _presenter = new HudPresenter(_handler, _hud, HudViewCheckScope.Speech(_output.Events), _images,
                new PauseMenuTexts(), new ReactionSlots(HudPresenterTests.Rules()), HudPresenterTests.Catalog());
            _presenter.Initialize();
        }

        void Close()
        {
            _presenter.Dispose();
            Object.Destroy(_hud.gameObject);
            _handler.Dispose();
        }

        [Test, Description("W66-30")]
        public void W66_30_注文を待つ間はふだんの顔の客が出ている()
        {
            AssertFace(GameSlotIds.CustomerCalm(Customer(1)), "1人目を待つ間");
            Assert.That(_hud.Reaction.activeSelf, Is.False);

            _output.SetWorld(Waiting(2));
            Assert.That(Customer(2), Is.Not.EqualTo(Customer(1)), "前提：続けて同じ客は来ない");
            AssertFace(GameSlotIds.CustomerCalm(Customer(2)), "2人目を待つ間");

            // 営業が終わって客がいなくなっても、最後の客を残す
            _output.SetWorld(World(default, remainingTicks: 0));
            AssertFace(GameSlotIds.CustomerCalm(Customer(2)), "営業終了");
        }

        [TestCase(ReactionIds.Success, 1f, 0, "happy", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(大満足)")]
        [TestCase(ReactionIds.Success, 0.75f, 0, "calm", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(満足)")]
        [TestCase(ReactionIds.Success, 0.2f, 0, "meh", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(微妙)")]
        [TestCase(ReactionIds.Angry, 0f, 0, "angry", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(失敗)")]
        [TestCase(ReactionIds.Angry, 1f, 1, "angry", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(虫の混入)")]
        [Description("W66-31")]
        public void W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(string reactionId, float quality, int bugs, string face)
        {
            _output.SetWorld(Reacting(1, reactionId, quality, bugs));
            if (quality > 0f) _output.Publish(new DeliverySucceeded(8, 100, quality));
            else _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            _hud.Advance(DeliveryTiming.ReactionStart + 0.01f);

            AssertFace($"customer.{Customer(1)}.{face}", "着地の後");

            _output.SetWorld(Waiting(2));
            AssertFace(GameSlotIds.CustomerCalm(Customer(2)), "次の注文");
        }

        [Test, Description("W66-32")]
        public void W66_32_納品の顔は吹き出しと同時に変わる()
        {
            var calm = GameSlotIds.CustomerCalm(Customer(1));
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            AssertFace(calm, "納品の直後");

            _hud.Advance(DeliveryTiming.ReactionStart - 0.01f);
            // 着地を待つ間の再通知でも、先に顔を変えない
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f, ticks: 59));
            AssertFace(calm, "吹き出しの直前");
            Assert.That(BalloonScale(), Is.EqualTo(0f).Within(1e-4f), "吹き出しの直前は、まだ広がっていない");

            _hud.Advance(0.03f);
            AssertFace(GameSlotIds.CustomerHappy(Customer(1)), "吹き出しが始まった後");
            Assert.That(BalloonScale(), Is.GreaterThan(0f), "吹き出しも広がり始める");
        }

        [Test, Description("W66-32")]
        public void W66_32_残り時間0の納品では待たずに顔が変わる()
        {
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f, remainingTicks: 0));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            AssertFace(GameSlotIds.CustomerHappy(Customer(1)), "納品の直後");
        }

        [Test, Description("W66-33")]
        public void W66_33_失敗の顔は待たずに変わる()
        {
            _output.SetWorld(Reacting(1, ReactionIds.Angry, 0f));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            AssertFace(GameSlotIds.CustomerAngry(Customer(1)), "失敗の直後");
        }

        [Test, Description("W66-34")]
        public void W66_34_停止中と途中からの表示で客と顔が変わらない()
        {
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            _hud.Advance(0.2f);

            _output.SetStatus(GameStatus.Paused);
            _hud.Advance(1f);
            AssertFace(GameSlotIds.CustomerCalm(Customer(1)), "着地を待つ間に停止している");

            _output.SetStatus(GameStatus.Running);
            AssertFace(GameSlotIds.CustomerCalm(Customer(1)), "再開した直後");
            _hud.Advance(DeliveryTiming.ReactionStart - 0.2f + 0.01f);
            AssertFace(GameSlotIds.CustomerHappy(Customer(1)), "再開して吹き出しが始まった後");

            // 2人目の反応の途中で HUD を作り直す。納品の事象は届き直さない
            _output.SetWorld(Reacting(2, ReactionIds.Success, 0.2f, ticks: 30));
            Close();
            Open(TwoCustomers);
            AssertFace(GameSlotIds.CustomerMeh(Customer(2)), "反応の途中から表示した直後");
        }

        [Test, Description("W66-35")]
        public void W66_35_客の一覧が空なら客を出さない()
        {
            Close();
            Open(Array.Empty<string>());
            Assert.That(Body.enabled, Is.False, "待つ間");

            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            Assert.That(Body.enabled, Is.False, "反応中");
            Assert.That(_hud.Reaction.activeSelf, Is.True, "吹き出しは出る");
        }

        // 絵の透明な余白を除いた「見える範囲」で測る。キラキラ（Sparkle0〜2）は吹き出しの縁の外に出る飾りなので測らない
        [UnityTest, Description("W66-36")]
        public IEnumerator W66_36_客と吹き出しが重ならず画面に収まりしっぽが客の側にある()
        {
            _screen = new RenderTexture(3840, 2160, 0);
            _camera = new GameObject("W66_36.Camera", typeof(Camera)).GetComponent<Camera>();
            // 描画しないカメラで測る。有効なままだと yield return null の間に実際に描画し、-nographics では描画先を作れず
            // RenderTexture.Create failed になる。Canvas の大きさと配置の計算には、描画は要らない（GameSceneTests.LoadGameAt と同じ）
            _camera.enabled = false;
            _camera.targetTexture = _screen;
            Close();
            var customers = UseShippedArt();
            Open(customers);
            _hud.Canvas.worldCamera = _camera;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var canvas = (RectTransform)_hud.transform;
            Assert.That(canvas.rect.width, Is.EqualTo(3840f).Within(1f));
            Assert.That(canvas.rect.height, Is.EqualTo(2160f).Within(1f));

            var cases = new (string label, string reactionId, float quality, int bugs)[]
            {
                ("大満足", ReactionIds.Success, 1f, 0), ("満足", ReactionIds.Success, 0.75f, 0),
                ("微妙", ReactionIds.Success, 0.2f, 0), ("怒り", ReactionIds.Angry, 0f, 0), ("虫", ReactionIds.Angry, 1f, 1),
            };
            var bug = _hud.Reaction
                .GetComponentsInChildren<Image>(true).Single(image => image.name == "MixedBug");
            var balloon = _hud.transform.Find("CustomerPanel/Reaction/Balloon").GetComponent<Image>();
            var problems = new List<string>();
            // 一覧の客それぞれについて、最初に来る番号を求める
            var sequence = new CustomerSequence(customers, Seed);
            var numbers = customers.Select(id => Enumerable.Range(1, 100).First(n => sequence.For(n.ToString()) == id)).ToArray();
            foreach (var number in numbers)
            {
                foreach (var (name, reactionId, quality, bugs) in cases)
                {
                    var label = $"{sequence.For(number.ToString())} の{name}";
                    _output.SetWorld(Waiting(number));
                    var customer = VisibleRect(Body);
                    _output.SetWorld(Reacting(number, reactionId, quality, bugs));
                    customer = Union(customer, VisibleRect(Body));

                    Rect? speech = null;
                    for (var step = 0; step <= 70; step++)
                    {
                        foreach (var image in new[] { balloon, _hud.ReactionImage, bug })
                        {
                            if (!image.enabled) continue;
                            var area = VisibleRect(image);
                            speech = speech.HasValue ? Union(speech.Value, area) : area;
                        }
                        _hud.Advance(0.01f);
                    }
                    Assert.That(bug.enabled, Is.EqualTo(bugs > 0), label + "：前提の虫の絵");

                    if (speech.Value.Overlaps(customer)) problems.Add($"{label}: 客 {customer} と吹き出し {speech} が重なる");
                    if (!Contains(canvas.rect, customer)) problems.Add($"{label}: 客 {customer} が画面 {canvas.rect} の外に出る");
                    if (customer.xMin <= VisibleRect(balloon).center.x)
                        problems.Add($"{label}: 客 {customer} が、しっぽのある吹き出しの右側にいない {VisibleRect(balloon)}");
                }
            }
            Assert.That(problems, Is.Empty);
        }

        // 本番の制作データが割り当てている絵を使う。本番の客の一覧を返す
        string[] UseShippedArt()
        {
            var data = ContentData.Read(file => Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            var catalog = new GameContent(data, "normal").Catalog;
            var slots = catalog.Slots;
            var ids = catalog.Customers.SelectMany(id => new[]
            {
                GameSlotIds.CustomerCalm(id), GameSlotIds.CustomerHappy(id), GameSlotIds.CustomerMeh(id), GameSlotIds.CustomerAngry(id)
            }).Concat(new[]
            {
                GameSlotIds.Balloon, GameSlotIds.Bug, GameSlotIds.ReactionGreat, GameSlotIds.ReactionGood,
                GameSlotIds.ReactionMeh, GameSlotIds.ReactionAngry
            });
            foreach (var id in ids)
            {
                var sprite = Resources.Load<Sprite>("art/" + Path.ChangeExtension(slots[id].Image, null));
                Assert.That(sprite != null, Is.True, id);
                _images.Use(id, sprite);
            }
            return catalog.Customers.ToArray();
        }

        Image Body => _hud.transform.Find("CustomerPanel/CustomerBody").GetComponent<Image>();

        float BalloonScale() => _hud.Reaction.transform.localScale.x;

        static string Customer(int number) => new CustomerSequence(TwoCustomers, Seed).For(number.ToString());

        void AssertFace(string slotId, string when)
        {
            Assert.That(Body.isActiveAndEnabled, Is.True, when + "：客が出ている");
            Assert.That(Body.sprite, Is.SameAs(_images.GetSprite(slotId)), $"{when}：{slotId} の絵（実際は {Body.sprite.name}）");
        }

        // 絵ごとに1回だけ求める（絵に対する、見える画素の範囲の割合。左下が原点）
        readonly Dictionary<Sprite, Rect> _visibleFractions = new Dictionary<Sprite, Rect>();

        // 取り込んだ絵は読み取り不可なので、PNG のファイルを読んで測る。アルファが 0.05 以下の画素は余白とする
        Rect VisibleFraction(Sprite sprite)
        {
            if (_visibleFractions.TryGetValue(sprite, out var cached)) return cached;
            var file = Path.Combine(Directory.GetParent(Application.dataPath).FullName, AssetDatabase.GetAssetPath(sprite));
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(texture.LoadImage(File.ReadAllBytes(file)), Is.True, file);
                var pixels = texture.GetPixels32();
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                for (var y = 0; y < texture.height; y++)
                    for (var x = 0; x < texture.width; x++)
                    {
                        if (pixels[y * texture.width + x].a / 255f <= 0.05f) continue;
                        minX = Mathf.Min(minX, x);
                        maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                Assert.That(maxX, Is.GreaterThanOrEqualTo(0), file + " に見える画素がある");
                var fraction = Rect.MinMaxRect(minX / (float)texture.width, minY / (float)texture.height,
                    (maxX + 1) / (float)texture.width, (maxY + 1) / (float)texture.height);
                _visibleFractions.Add(sprite, fraction);
                return fraction;
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        // 絵の見える範囲を、HUD の座標（3840×2160）で返す
        Rect VisibleRect(Image image)
        {
            var rect = image.rectTransform;
            var local = rect.rect;
            var size = image.sprite.rect.size;
            if (image.preserveAspect)
            {
                // Image と同じく、絵の縦横比を保って四角の中に収め、余りは pivot で分ける
                var fitted = size * Mathf.Min(local.width / size.x, local.height / size.y);
                local = new Rect(local.position + Vector2.Scale(local.size - fitted, rect.pivot), fitted);
            }
            var fraction = VisibleFraction(image.sprite);
            var visible = new Rect(local.position + Vector2.Scale(fraction.position, local.size), Vector2.Scale(fraction.size, local.size));
            Vector2 a = _hud.transform.InverseTransformPoint(rect.TransformPoint(visible.min));
            Vector2 b = _hud.transform.InverseTransformPoint(rect.TransformPoint(visible.max));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
            Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        static bool Contains(Rect outer, Rect inner)
        {
            const float tolerance = 0.5f; // 座標の変換の丸め
            return inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance &&
                   inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;
        }

        // customerNumber 番目の客が注文を待っている
        static WorldState Waiting(int customerNumber) => World(new CustomerState(customerNumber.ToString(), null, 0, null));

        static WorldState Reacting(int customerNumber, string reactionId, float quality, int bugs = 0, long ticks = 60,
            long remainingTicks = 6000) =>
            World(new CustomerState(customerNumber.ToString(), reactionId, ticks, quality), bugs, remainingTicks);

        static WorldState World(CustomerState customer, int bugs = 0, long remainingTicks = 6000)
        {
            var steps = new[] { new StepState("fry", HeatLevel.High, 0f) };
            var order = new OrderState("rice", "fry", 0f, 120f, 160f, 1800, 0, 1, true, 0m, bugs, 0f, 0, steps, false);
            return new WorldState(GameStatus.Running, new GameStatistics(100, 0, 0, null, 0), remainingTicks,
                new PotState(new Vec2(6, 3), false, 25f), default, order, customer, Array.Empty<HazardState>());
        }

        // IGameOutput の代役。Core と同じく、World を先に替え、その後で事象を流す
        sealed class FakeGameOutput : IGameOutput, IDisposable
        {
            readonly ReactiveProperty<WorldState> _world;
            readonly ReactiveProperty<GameStatus> _status = new ReactiveProperty<GameStatus>(GameStatus.Running);
            readonly Subject<GameEvent> _events = new Subject<GameEvent>();

            public FakeGameOutput(WorldState initial) => _world = new ReactiveProperty<WorldState>(initial);

            public ReadOnlyReactiveProperty<WorldState> World => _world;
            public ReadOnlyReactiveProperty<GameStatus> Status => _status;
            public Observable<GameEvent> Events => _events;

            public void SetWorld(WorldState world) => _world.Value = world;
            public void SetStatus(GameStatus status) => _status.Value = status;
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
