#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W16：HUD と一時停止メニューの Presenter・View（Type III・HUD View）。
    // Handler の代役から表示値と停止状態を流し、設定画面の開閉も代役で返す（presentation.md の単体確認）。
    // View は実 Prefab から作る。
    public sealed class HudPresenterTests
    {
        internal const string HudPrefabPath = "Assets/Prefabs/Game/Hud.prefab";
        internal const string PauseMenuPrefabPath = "Assets/Prefabs/Game/PauseMenu.prefab";
        const float Tolerance = 1e-4f;

        StubHudHandler _handler;
        HudView _hud;
        PauseMenuView _menu;
        HudPresenter _hudPresenter;
        PauseMenuPresenter _menuPresenter;
        GameObject _eventSystem;
        float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _handler = new StubHudHandler(Display());
            _hud = Instantiate<HudView>(HudPrefabPath);
            _menu = Instantiate<PauseMenuView>(PauseMenuPrefabPath);
            _eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            _hudPresenter = new HudPresenter(_handler, _hud);
            _menuPresenter = new PauseMenuPresenter(_handler, _menu);
            _hudPresenter.Initialize();
            _menuPresenter.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            _hudPresenter.Dispose();
            _menuPresenter.Dispose();
            Object.Destroy(_hud.gameObject);
            Object.Destroy(_menu.gameObject);
            Object.Destroy(_eventSystem);
            _handler.Dispose();
        }

        [UnityTest, Description("W16-01")]
        public IEnumerator W16_01_設定80と実効40は別の部品に出て_実効だけを変えても設定の表示は変わらない()
        {
            _handler.HudValue.Value = Display(setPower: 0.8f, effectivePower: 0.4f);
            yield return null;

            Assert.That(_hud.SetPowerFill.anchorMax.x, Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(_hud.EffectivePowerFill.anchorMax.x, Is.EqualTo(0.4f).Within(Tolerance));
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("80%"));
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("40%"));
            Assert.That(_hud.SetPowerFill, Is.Not.SameAs(_hud.EffectivePowerFill), "設定と実効は別の部品");

            _handler.HudValue.Value = Display(setPower: 0.8f, effectivePower: 0.25f);
            yield return null;

            Assert.That(_hud.SetPowerFill.anchorMax.x, Is.EqualTo(0.8f).Within(Tolerance), "設定の表示は変わらない");
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("80%"));
            Assert.That(_hud.EffectivePowerFill.anchorMax.x, Is.EqualTo(0.25f).Within(Tolerance));
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("25%"));
        }

        [UnityTest]
        public IEnumerator 残り時間は分と秒で_端数の秒は切り上げ_得点は数で出る()
        {
            _handler.HudValue.Value = Display(remainingTicks: 135L * GameRules.TicksPerSecond, score: 1234);
            yield return null;
            Assert.That(_hud.RemainingTimeText.text, Is.EqualTo("2:15"));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("1234"));

            _handler.HudValue.Value = Display(remainingTicks: GameRules.TicksPerSecond + 1, score: 0);
            yield return null;
            Assert.That(_hud.RemainingTimeText.text, Is.EqualTo("0:02"));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("0"));

            _handler.HudValue.Value = Display(remainingTicks: 0);
            yield return null;
            Assert.That(_hud.RemainingTimeText.text, Is.EqualTo("0:00"));
        }

        [UnityTest]
        public IEnumerator 温度計は温度と適温帯を目盛りの範囲で写し_範囲外の温度は端に止める()
        {
            _handler.HudValue.Value = Display(temperature: 100f, band: true, bandMin: 60f, bandMax: 120f);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(_hud.TemperatureMarker.anchorMax.y, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(_hud.TemperatureText.text, Is.EqualTo("100"));
            Assert.That(_hud.TargetBand.gameObject.activeSelf, Is.True);
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0.3f).Within(Tolerance));
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(0.6f).Within(Tolerance));

            _handler.HudValue.Value = Display(temperature: 250f, band: false);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(1f).Within(Tolerance), "上の端に止める");
            Assert.That(_hud.TemperatureText.text, Is.EqualTo("250"), "数は Core の値のまま");
            Assert.That(_hud.TargetBand.gameObject.activeSelf, Is.False, "注文のカードがない間は適温帯を出さない");

            _handler.HudValue.Value = Display(temperature: -30f);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(0f).Within(Tolerance), "下の端に止める");
        }

        [UnityTest]
        public IEnumerator 弱体と焼却の目盛りと炎の段階をつまみの部品に写す()
        {
            _handler.HudValue.Value = Display(setPower: 1f, effectivePower: 0.5f, weakened: true, flameStage: 3, burnMark: 0.75f);
            yield return null;
            Assert.That(_hud.WeakenedMark.activeSelf, Is.True);
            Assert.That(_hud.BurnMark.anchorMin.x, Is.EqualTo(0.75f).Within(Tolerance));
            Assert.That(_hud.BurnMark.anchorMax.x, Is.EqualTo(0.75f).Within(Tolerance));
            Assert.That(_hud.FlameStageText.text, Is.EqualTo("3"));

            _handler.HudValue.Value = Display(setPower: 1f, effectivePower: 1f, weakened: false, flameStage: 4, burnMark: 0.75f);
            yield return null;
            Assert.That(_hud.WeakenedMark.activeSelf, Is.False, "解除すると弱体の表示が消える");
            Assert.That(_hud.FlameStageText.text, Is.EqualTo("4"));
        }

        [UnityTest]
        public IEnumerator 鍋側の表情を3通りに色分けし_警告と完成の間だけ吹き出しを出す()
        {
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            yield return null;
            Assert.That(_hud.FaceImage.color, Is.EqualTo(_hud.FaceColor(PotFace.NearBurnWarning)));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.WarningMark.activeSelf, Is.True);

            _handler.HudValue.Value = Display(face: PotFace.Completed);
            yield return null;
            Assert.That(_hud.FaceImage.color, Is.EqualTo(_hud.FaceColor(PotFace.Completed)));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.WarningMark.activeSelf, Is.False);

            _handler.HudValue.Value = Display(face: PotFace.Normal);
            yield return null;
            Assert.That(_hud.FaceImage.color, Is.EqualTo(_hud.FaceColor(PotFace.Normal)));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            Assert.That(_hud.WarningMark.activeSelf, Is.False);

            Assert.That(_hud.FaceColor(PotFace.Normal), Is.Not.EqualTo(_hud.FaceColor(PotFace.Completed)));
            Assert.That(_hud.FaceColor(PotFace.Normal), Is.Not.EqualTo(_hud.FaceColor(PotFace.NearBurnWarning)));
            Assert.That(_hud.FaceColor(PotFace.Completed), Is.Not.EqualTo(_hud.FaceColor(PotFace.NearBurnWarning)));
        }

        [UnityTest]
        public IEnumerator メニューカードは工程の行と今の工程の強調と皿の残り時間を写し_注文がなければ隠す()
        {
            _handler.HudValue.Value = Display(card: null);
            yield return null;
            Assert.That(_hud.Card.activeSelf, Is.False);

            _handler.HudValue.Value = Display(card: Card(currentRow: 1, dishRemainingTicks: 5L * GameRules.TicksPerSecond,
                rows: new[] { Row("stir", HeatLevel.High, 1f, false), Row("simmer", HeatLevel.Low, 0.5f, true) }));
            yield return null;
            Assert.That(_hud.Card.activeSelf, Is.True);
            Assert.That(_hud.DishNameText.text, Is.EqualTo("Fried Rice"));
            Assert.That(_hud.DishRemainingText.gameObject.activeSelf, Is.True);
            Assert.That(_hud.DishRemainingText.text, Is.EqualTo("5"));
            var rows = _hud.ActiveRows();
            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(rows[0].NameText.text, Is.EqualTo("stir"));
            Assert.That(rows[0].Fill.anchorMax.x, Is.EqualTo(1f).Within(Tolerance), "1行目は満タンを保つ");
            Assert.That(rows[0].Highlight.activeSelf, Is.False);
            Assert.That(rows[0].HeatImage.color, Is.EqualTo(_hud.HeatColor(HeatLevel.High)));
            Assert.That(rows[1].Fill.anchorMax.x, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(rows[1].Highlight.activeSelf, Is.True, "今の工程だけを強調する");
            Assert.That(rows[1].HeatImage.color, Is.EqualTo(_hud.HeatColor(HeatLevel.Low)));

            // 受け取る前は皿の残り時間を出さない。行が減れば余った行を隠す
            _handler.HudValue.Value = Display(card: Card(currentRow: 0, dishRemainingTicks: null,
                rows: new[] { Row("fry", HeatLevel.Mid, 0f, true) }));
            yield return null;
            Assert.That(_hud.DishRemainingText.gameObject.activeSelf, Is.False);
            rows = _hud.ActiveRows();
            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].NameText.text, Is.EqualTo("fry"));
            Assert.That(rows[0].Highlight.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator 完成で最後の行が光り_加熱しすぎで最後の行が振動して煙が出る()
        {
            var twoRows = new[] { Row("stir", HeatLevel.High, 1f, false), Row("simmer", HeatLevel.Low, 1f, true) };

            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Completed));
            yield return null;
            var rows = _hud.ActiveRows();
            Assert.That(rows[1].Glow.activeSelf, Is.True);
            Assert.That(rows[0].Glow.activeSelf, Is.False);
            Assert.That(rows[1].IsShaking, Is.False);
            Assert.That(rows[1].Smoke.activeSelf, Is.False);

            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Overheated));
            yield return null;
            rows = _hud.ActiveRows();
            Assert.That(rows[1].Fill.anchorMax.x, Is.EqualTo(1f).Within(Tolerance), "バーは伸びない");
            Assert.That(rows[1].IsShaking, Is.True);
            Assert.That(rows[1].Smoke.activeSelf, Is.True);
            Assert.That(rows[1].Glow.activeSelf, Is.False);
            Assert.That(rows[0].IsShaking, Is.False);
            Assert.That(rows[0].Smoke.activeSelf, Is.False);

            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Cooking));
            yield return null;
            rows = _hud.ActiveRows();
            Assert.That(rows[1].IsShaking, Is.False);
            Assert.That(rows[1].Smoke.activeSelf, Is.False);
            Assert.That(rows[1].Glow.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator 客の反応は種類で色分けし_品質があれば百分率で出し_反応なしでは隠す()
        {
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Success, reactionQuality: 0.85f);
            yield return null;
            Assert.That(_hud.Reaction.activeSelf, Is.True);
            Assert.That(_hud.ReactionImage.color, Is.EqualTo(_hud.ReactionColor(true)));
            Assert.That(_hud.ReactionQualityText.gameObject.activeSelf, Is.True);
            Assert.That(_hud.ReactionQualityText.text, Is.EqualTo("85%"));

            _handler.HudValue.Value = Display(reactionId: ReactionIds.Angry, reactionQuality: null);
            yield return null;
            Assert.That(_hud.Reaction.activeSelf, Is.True);
            Assert.That(_hud.ReactionImage.color, Is.EqualTo(_hud.ReactionColor(false)));
            Assert.That(_hud.ReactionQualityText.gameObject.activeSelf, Is.False);
            Assert.That(_hud.ReactionColor(true), Is.Not.EqualTo(_hud.ReactionColor(false)));

            _handler.HudValue.Value = Display(reactionId: null);
            yield return null;
            Assert.That(_hud.Reaction.activeSelf, Is.False);
        }

        [UnityTest, Description("W16-02")]
        public IEnumerator W16_02_停止中に設定を開いて戻る_再開_タイトルへ戻るを別々に押すと各要求が1回ずつ届く()
        {
            _handler.MenuOpenValue.Value = true;
            Time.timeScale = 0f;
            yield return null;
            Assert.That(_menu.IsVisible, Is.True, "停止中はメニューを出す");

            // 設定を開いて戻る
            Click(_menu.SettingsButton);
            yield return null;
            Assert.That(_handler.OpenSettingsCount, Is.EqualTo(1));
            Assert.That(_handler.SettingsOpenValue.Value, Is.True);
            Assert.That(_menu.SettingsButton.interactable, Is.False, "設定画面を開いている間はメニューを押せない");
            Click(_menu.ResumeButton);
            Assert.That(_handler.ResumeCount, Is.EqualTo(0), "設定画面の裏から再開しない");

            _handler.SettingsOpenValue.Value = false;
            yield return null;
            Assert.That(_menu.IsVisible, Is.True, "設定を閉じた時点では、まだ停止中");
            Assert.That(_menu.ResumeButton.interactable, Is.True);
            Assert.That(_handler.ResumeCount, Is.EqualTo(0));
            Assert.That(_handler.ExitCount, Is.EqualTo(0));
            Assert.That(_handler.OpenSettingsCount, Is.EqualTo(1));

            // 再開。メニューを閉じるのは確定した営業状態（MenuOpen）だけ
            Click(_menu.ResumeButton);
            yield return null;
            Assert.That(_handler.ResumeCount, Is.EqualTo(1));
            Assert.That(_menu.IsVisible, Is.True, "再開を要求しただけでは閉じない");

            // タイトルへ戻る
            Click(_menu.ExitButton);
            yield return null;
            Assert.That(_handler.ExitCount, Is.EqualTo(1));

            Assert.That(_handler.OpenSettingsCount, Is.EqualTo(1));
            Assert.That(_handler.ResumeCount, Is.EqualTo(1));
            Assert.That(Time.timeScale, Is.EqualTo(0f), "メニューは timeScale を変えない");

            _handler.MenuOpenValue.Value = false;
            yield return null;
            Assert.That(_menu.IsVisible, Is.False, "営業状態が戻るとメニューを閉じる");
        }

        [UnityTest]
        public IEnumerator Disposeの後は値を流してもViewが変わらず_ボタンも要求を送らない()
        {
            _handler.HudValue.Value = Display(setPower: 0.8f, effectivePower: 0.4f, score: 10);
            _handler.MenuOpenValue.Value = true;
            yield return null;

            _hudPresenter.Dispose();
            _menuPresenter.Dispose();
            _handler.HudValue.Value = Display(setPower: 0.1f, effectivePower: 0.1f, score: 99, card: Card(0, 60,
                new[] { Row("fry", HeatLevel.Mid, 0f, true) }));
            _handler.MenuOpenValue.Value = false;
            yield return null;

            Assert.That(_hud.SetPowerFill.anchorMax.x, Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("10"));
            Assert.That(_hud.Card.activeSelf, Is.False);
            Assert.That(_menu.IsVisible, Is.True);

            Click(_menu.ResumeButton);
            Click(_menu.SettingsButton);
            Click(_menu.ExitButton);
            Assert.That(_handler.ResumeCount + _handler.OpenSettingsCount + _handler.ExitCount, Is.EqualTo(0));

            Assert.DoesNotThrow(() => _hudPresenter.Dispose(), "2回目の Dispose で例外を出さない");
            Assert.DoesNotThrow(() => _menuPresenter.Dispose());
        }

        [Test]
        public void Prefabのキャンバスは画面比率の規約に従う()
        {
            foreach (var path in new[] { HudPrefabPath, PauseMenuPrefabPath })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var canvas = prefab.GetComponent<Canvas>();
                var scaler = prefab.GetComponent<CanvasScaler>();
                // カメラが空の Screen Space - Camera は renderMode が Overlay を返すので、保存された値を読む
                var renderMode = new SerializedObject(canvas).FindProperty("m_RenderMode").intValue;
                Assert.That((RenderMode)renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera), path);
                Assert.That(canvas.worldCamera, Is.Null, "シーンのカメラは Prefab に保存しない");
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize), path);
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(3840, 2160)), path);
                Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(0.5f), path);
                Assert.That(prefab.GetComponent<GraphicRaycaster>(), Is.Not.Null, path);
            }
            var menu = AssetDatabase.LoadAssetAtPath<GameObject>(PauseMenuPrefabPath).GetComponent<PauseMenuView>();
            foreach (var button in new[] { menu.ResumeButton, menu.SettingsButton, menu.ExitButton })
            {
                foreach (var text in button.GetComponentsInChildren<Text>(true))
                {
                    Assert.That(text.text, Is.Empty, "ボタンの文言は Prefab に保存しない");
                }
            }
        }

        internal static T Instantiate<T>(string path) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            var view = Object.Instantiate(prefab).GetComponent<T>();
            Assert.That(view, Is.Not.Null, path);
            return view;
        }

        // EventSystem を通して押す。押せない（非表示・非活性の）ボタンには届かない
        static void Click(Button button)
        {
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        }

        internal static HudDisplay Display(long remainingTicks = 3600, int score = 0,
            float temperature = 20f, bool band = false, float bandMin = 0f, float bandMax = 0f, PotFace face = PotFace.Normal,
            float setPower = 0f, float effectivePower = 0f, bool weakened = false, int flameStage = 0, float burnMark = 0.75f,
            MenuCardDisplay card = null, string reactionId = null, float? reactionQuality = null)
        {
            return new HudDisplay(remainingTicks, score, temperature, 0f, 200f, band, bandMin, bandMax, face,
                setPower, effectivePower, weakened, flameStage, burnMark, card, card != null, 0, 1, reactionId, reactionQuality);
        }

        static MenuCardDisplay Card(int currentRow, long? dishRemainingTicks, IEnumerable<StepRowDisplay> rows,
            DishCookState state = DishCookState.Cooking)
        {
            return new MenuCardDisplay("fried_rice", "Fried Rice", rows, currentRow, dishRemainingTicks, state);
        }

        static StepRowDisplay Row(string name, HeatLevel heat, float bar, bool current)
        {
            return new StepRowDisplay(name, name, heat, bar, current);
        }

        // IHudHandler の代役。値を ReactiveProperty で流し、操作の回数を数える。
        // 設定画面は開く操作で開いた状態にし、閉じるのはテストが行う（設定画面の代役）
        internal sealed class StubHudHandler : IHudHandler, IDisposable
        {
            public readonly ReactiveProperty<HudDisplay> HudValue;
            public readonly ReactiveProperty<bool> MenuOpenValue = new ReactiveProperty<bool>(false);
            public readonly ReactiveProperty<bool> SettingsOpenValue = new ReactiveProperty<bool>(false);

            public StubHudHandler(HudDisplay initial)
            {
                HudValue = new ReactiveProperty<HudDisplay>(initial);
            }

            public int ResumeCount { get; private set; }
            public int OpenSettingsCount { get; private set; }
            public int ExitCount { get; private set; }

            public ReadOnlyReactiveProperty<HudDisplay> Hud => HudValue;
            public ReadOnlyReactiveProperty<bool> MenuOpen => MenuOpenValue;
            public ReadOnlyReactiveProperty<bool> SettingsOpen => SettingsOpenValue;

            public void Resume() => ResumeCount++;

            public void OpenSettings()
            {
                OpenSettingsCount++;
                SettingsOpenValue.Value = true;
            }

            public void ExitToTitle() => ExitCount++;

            public void Dispose()
            {
                HudValue.Dispose();
                MenuOpenValue.Dispose();
                SettingsOpenValue.Dispose();
            }
        }
    }

    // RegisterHudView() で、シーンに置いた HUD・メニューの Prefab と Presenter が Scope に組み上がり、
    // Scope の破棄で Presenter の購読が解除されること（補足 8.4）。
    public sealed class HudViewRegistrationTests
    {
        [UnityTest]
        public IEnumerator RegisterHudViewでシーンのViewとPresenterが組み上がり_Scopeの破棄で購読を解除する()
        {
            // ほかのテストが読み込んだシーンの HUD を拾わないよう、空のシーンで確かめる
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.CreateScene("HudViewRegistrationTests");
            SceneManager.SetActiveScene(scene);
            using (var handler = new HudPresenterTests.StubHudHandler(HudPresenterTests.Display(score: 7)))
            {
                var hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
                var menu = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
                handler.MenuOpenValue.Value = true;
                var scope = LifetimeScope.Create(builder =>
                {
                    builder.RegisterInstance<IHudHandler>(handler);
                    builder.RegisterHudView();
                });
                yield return null;
                try
                {
                    Assert.That(scope.Container.Resolve<HudView>(), Is.SameAs(hud));
                    Assert.That(scope.Container.Resolve<PauseMenuView>(), Is.SameAs(menu));
                    Assert.That(scope.Container.Resolve<HudPresenter>(), Is.Not.Null);
                    Assert.That(scope.Container.Resolve<PauseMenuPresenter>(), Is.Not.Null);
                    Assert.That(hud.ScoreText.text, Is.EqualTo("7"), "Initialize で購読を始める");
                    Assert.That(menu.IsVisible, Is.True);

                    Object.Destroy(scope.gameObject);
                    yield return null;

                    handler.HudValue.Value = HudPresenterTests.Display(score: 99);
                    handler.MenuOpenValue.Value = false;
                    yield return null;
                    Assert.That(hud.ScoreText.text, Is.EqualTo("7"), "Scope の破棄で購読を解除する");
                    Assert.That(menu.IsVisible, Is.True);
                }
                finally
                {
                    if (scope != null)
                    {
                        Object.Destroy(scope.gameObject);
                    }
                    Object.Destroy(hud.gameObject);
                    Object.Destroy(menu.gameObject);
                }
            }
            if (previous.IsValid())
            {
                SceneManager.SetActiveScene(previous);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
