#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using TMPro;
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
        StubSprites _images;
        HudView _hud;
        PauseMenuView _menu;
        HudPresenter _hudPresenter;
        PauseMenuPresenter _menuPresenter;
        RecordingSePlayer _audio;
        GameObject _eventSystem;
        float _timeScale;

        // ---- 停止メニューのボタンの反応（W85b、#218）：選ぶと持ち上がって呼吸し、押すと沈む。長さは Canvas の単位 ----

        // 押している間の色。RGB に 0.85 を掛け、透明度は変えない
        static Color Shaded(Color color) => new Color(color.r * 0.85f, color.g * 0.85f, color.b * 0.85f, color.a);

        static readonly Color PauseLabelInk = new Color32(0x3A, 0x22, 0xA6, 255);

        Button[] PauseButtons => new[] { _menu.SettingsButton, _menu.ExitButton, _menu.ResumeButton };

        PointerEventData LeftPointer() =>
            new PointerEventData(_eventSystem.GetComponent<EventSystem>()) { button = PointerEventData.InputButton.Left };

        static void Send<T>(Button button, BaseEventData data, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler =>
            ExecuteEvents.Execute(button.gameObject, data, handler);

        static RectTransform Child(Button button, string name) => (RectTransform)button.transform.Find(name);

        // 影・絵・文字が同じ姿勢で、当たり判定を持つボタン自身は大きさを変えない。shadow は拡大する前の影の長さ（右下）
        static void AssertPose(Button button, float lift, float minScale, float maxScale, float shadow, string what)
        {
            what = button.name + " " + what;
            float scale = Child(button, "Art").localScale.x;
            Assert.That(scale, Is.InRange(minScale - 0.0001f, maxScale + 0.0001f), what + " の大きさ");
            foreach (var name in new[] { "Art", "Label", "Shadow" })
            {
                var part = Child(button, name);
                Assert.That(part.localScale.x, Is.EqualTo(scale).Within(0.0001f), what + " " + name);
                Assert.That(part.localScale.y, Is.EqualTo(scale).Within(0.0001f), what + " " + name);
                float offset = name == "Shadow" ? shadow * scale : 0f;
                Assert.That(part.anchoredPosition.x, Is.EqualTo(offset).Within(0.01f), what + " " + name + " の横");
                Assert.That(part.anchoredPosition.y, Is.EqualTo(lift - offset).Within(0.01f), what + " " + name + " の高さ");
            }
            Assert.That(button.transform.localScale, Is.EqualTo(Vector3.one), what + " ボタン自身");
        }

        static void AssertLifted(Button button, string what)
        {
            AssertPose(button, 12f, 1.05f * 0.985f, 1.05f * 1.015f, 24f, what);
            Assert.That(button.image.sprite, Is.SameAs(button.spriteState.selectedSprite), button.name + " " + what);
            Assert.That(button.GetComponentInChildren<TMP_Text>().color, Is.EqualTo(PauseLabelInk), button.name + " " + what);
        }

        static void AssertAtRest(Button button, Sprite normal, string what)
        {
            AssertPose(button, 0f, 1f, 1f, 16f, what);
            Assert.That(button.image.sprite, Is.SameAs(normal), button.name + " " + what);
            Assert.That(button.GetComponentInChildren<TMP_Text>().color, Is.EqualTo(PauseLabelInk), button.name + " " + what);
        }

        static void AssertPressed(Button button, string what)
        {
            AssertPose(button, -12f, 1f, 1f, 4f, what);
            Assert.That(button.image.sprite, Is.SameAs(button.spriteState.pressedSprite), button.name + " " + what);
            var color = button.GetComponentInChildren<TMP_Text>().color;
            var expected = Shaded(PauseLabelInk);
            Assert.That(color.r, Is.EqualTo(expected.r).Within(0.003f), button.name + " " + what);
            Assert.That(color.g, Is.EqualTo(expected.g).Within(0.003f), button.name + " " + what);
            Assert.That(color.b, Is.EqualTo(expected.b).Within(0.003f), button.name + " " + what);
            Assert.That(color.a, Is.EqualTo(1f), button.name + " " + what);
        }

        // PlayMode の試験は DOTween を参照しないので、名前で呼ぶ
        static bool HasTween(Button button)
        {
            var type = Type.GetType("DG.Tweening.DOTween, DOTween");
            Assert.That(type, Is.Not.Null);
            var method = type.GetMethod("IsTweening", new[] { typeof(object), typeof(bool) });
            Assert.That(method, Is.Not.Null);
            var owner = button.GetComponent("PauseButtonMotion");
            Assert.That(owner != null, Is.True, button.name);
            return (bool)method.Invoke(null, new object[] { owner, false });
        }

        // メニューを開き、最初の再開の選択を外して、3つともふだんの姿へ向かわせる。返すのは各ボタンのふだんの絵
        Dictionary<Button, Sprite> OpenAtRest()
        {
            // 閉じている間はどのボタンもふだんの絵
            var normals = PauseButtons.ToDictionary(button => button, button => button.image.sprite);
            _handler.MenuOpenValue.Value = true;
            _eventSystem.GetComponent<EventSystem>().SetSelectedGameObject(null);
            return normals;
        }

        [UnityTest, Description("W85b-01"), Category("W85b")]
        public IEnumerator W85b_停止メニューのボタンは選ぶと持ち上がり_当たりは動かず_外すと戻る()
        {
            Time.timeScale = 0f;
            var normals = OpenAtRest();
            yield return new WaitForSecondsRealtime(0.25f);
            foreach (var button in PauseButtons)
            {
                var bounds = (RectTransform)button.transform;
                var origin = bounds.anchoredPosition;
                var size = bounds.rect.size;
                AssertAtRest(button, normals[button], "ふだん");
                foreach (var byPointer in new[] { true, false })
                {
                    if (byPointer) Send(button, LeftPointer(), ExecuteEvents.pointerEnterHandler);
                    else Send(button, new BaseEventData(null), ExecuteEvents.selectHandler);
                    yield return new WaitForSecondsRealtime(0.3f);
                    AssertLifted(button, byPointer ? "載せたとき" : "キーボードなどで選んだとき");
                    Assert.That(bounds.anchoredPosition, Is.EqualTo(origin), button.name);
                    Assert.That(bounds.rect.size, Is.EqualTo(size), button.name);
                    if (byPointer) Send(button, LeftPointer(), ExecuteEvents.pointerExitHandler);
                    else Send(button, new BaseEventData(null), ExecuteEvents.deselectHandler);
                    yield return new WaitForSecondsRealtime(0.25f);
                    AssertAtRest(button, normals[button], "外した後");
                }
            }
        }

        [UnityTest, Description("W85b-02"), Category("W85b")]
        public IEnumerator W85b_停止メニューの選ばれたボタンは営業を止めていても呼吸する()
        {
            Time.timeScale = 0f;
            _handler.MenuOpenValue.Value = true;
            yield return new WaitForSecondsRealtime(0.3f);
            float min = float.MaxValue, max = float.MinValue, end = Time.realtimeSinceStartup + 1.4f;
            while (Time.realtimeSinceStartup < end)
            {
                AssertLifted(_menu.ResumeButton, "呼吸");
                float scale = Child(_menu.ResumeButton, "Art").localScale.x;
                min = Mathf.Min(min, scale);
                max = Mathf.Max(max, scale);
                yield return null;
            }
            Assert.That(max - min, Is.GreaterThan(0.02f), "呼吸の幅");
        }

        [UnityTest, Description("W85b-03"), Category("W85b")]
        public IEnumerator W85b_停止メニューのボタンは押すと沈んで暗くなり_離すと元の状態へ戻る()
        {
            Time.timeScale = 0f;
            var normals = OpenAtRest();
            var events = _eventSystem.GetComponent<EventSystem>();
            yield return new WaitForSecondsRealtime(0.25f);
            foreach (var button in PauseButtons)
            {
                // 載せて押す。押したまま外れても戻っても、離すまでは沈んだまま。外で離すとふだんに戻る
                Send(button, LeftPointer(), ExecuteEvents.pointerEnterHandler);
                Send(button, LeftPointer(), ExecuteEvents.pointerDownHandler);
                AssertPressed(button, "押した直後");
                Send(button, LeftPointer(), ExecuteEvents.pointerExitHandler);
                yield return new WaitForSecondsRealtime(0.2f);
                AssertPressed(button, "押したまま外れた後");
                var held = LeftPointer();
                held.pointerPress = button.gameObject;
                Send(button, held, ExecuteEvents.pointerEnterHandler);
                AssertPressed(button, "押したまま戻ったとき");
                Send(button, held, ExecuteEvents.pointerExitHandler);
                Send(button, held, ExecuteEvents.pointerUpHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertAtRest(button, normals[button], "外で離した後");

                // クリックで選ばれただけのボタンは、外すとふだんに戻る
                Send(button, LeftPointer(), ExecuteEvents.pointerEnterHandler);
                Send(button, LeftPointer(), ExecuteEvents.pointerDownHandler);
                Send(button, LeftPointer(), ExecuteEvents.pointerUpHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertLifted(button, "載せたまま離した後");
                Send(button, LeftPointer(), ExecuteEvents.pointerExitHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertAtRest(button, normals[button], "クリックして外した後");

                // キーボードなどで選んでから押して離すと、選択中に戻る（W92 と同じ）
                events.SetSelectedGameObject(null);
                button.Select();
                yield return new WaitForSecondsRealtime(0.3f);
                Send(button, LeftPointer(), ExecuteEvents.pointerDownHandler);
                AssertPressed(button, "選んでから押した直後");
                Send(button, LeftPointer(), ExecuteEvents.pointerUpHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertLifted(button, "選んだまま離した後");
                events.SetSelectedGameObject(null);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertAtRest(button, normals[button], "選択を外したとき");
            }
        }

        [UnityTest, Description("W85b-04"), Category("W85b")]
        public IEnumerator W85b_停止メニューの無効のボタンは動かさない()
        {
            Time.timeScale = 0f;
            OpenAtRest();
            var button = _menu.ExitButton;
            button.interactable = false;
            yield return null;
            Send(button, LeftPointer(), ExecuteEvents.pointerEnterHandler);
            Send(button, new BaseEventData(null), ExecuteEvents.selectHandler);
            Send(button, LeftPointer(), ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(0.25f);
            AssertPose(button, 0f, 1f, 1f, 0f, "無効");
            Assert.That(button.image.sprite, Is.SameAs(button.spriteState.disabledSprite));
            Assert.That(Child(button, "Shadow").GetComponent<Image>().enabled, Is.False, "無効は影なし");
            Assert.That(HasTween(button), Is.False);
        }

        [UnityTest, Description("W85b-05"), Category("W85b")]
        public IEnumerator W85b_押したまま設定を開くと無効の姿になり_閉じると沈んだ状態は残らない()
        {
            Time.timeScale = 0f;
            var normals = OpenAtRest();
            var button = _menu.ExitButton;
            Send(button, LeftPointer(), ExecuteEvents.pointerEnterHandler);
            Send(button, LeftPointer(), ExecuteEvents.pointerDownHandler);
            _handler.SettingsOpenValue.Value = true;
            foreach (var each in PauseButtons)
            {
                AssertPose(each, 0f, 1f, 1f, 0f, "設定を開いた直後");
                Assert.That(each.image.sprite, Is.SameAs(each.spriteState.disabledSprite), each.name);
                Assert.That(HasTween(each), Is.False, each.name);
            }
            _handler.SettingsOpenValue.Value = false;
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted(_menu.SettingsButton, "閉じた後は設定が選ばれる");
            AssertAtRest(_menu.ExitButton, normals[_menu.ExitButton], "閉じた後");
            AssertAtRest(_menu.ResumeButton, normals[_menu.ResumeButton], "閉じた後");
        }

        [UnityTest, Description("W85b-06"), Category("W85b")]
        public IEnumerator W85b_停止メニューを閉じると動きが止まり_開き直すとふだんから始まる()
        {
            Time.timeScale = 0f;
            var normals = OpenAtRest();
            var button = _menu.ExitButton;
            button.Select();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(HasTween(button), Is.True, "呼吸している");
            Send(button, LeftPointer(), ExecuteEvents.pointerDownHandler);
            _handler.MenuOpenValue.Value = false;
            foreach (var each in PauseButtons)
            {
                AssertAtRest(each, normals[each], "閉じた直後");
                Assert.That(HasTween(each), Is.False, each.name);
            }
            _handler.MenuOpenValue.Value = true;
            AssertAtRest(button, normals[button], "開き直した直後");
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted(_menu.ResumeButton, "開き直すと再開が選ばれる");
            AssertAtRest(button, normals[button], "開き直した後");
        }

        [UnityTest, Description("W85b-07"), Category("W85b")]
        public IEnumerator W85b_停止メニューは最も大きい姿でも隣と帯と枠にぶつからず_文字がはみ出さない()
        {
            _handler.MenuOpenValue.Value = true;
            yield return null;
            Canvas.ForceUpdateCanvases();

            Rect Area(RectTransform part)
            {
                var corners = new Vector3[4];
                part.GetWorldCorners(corners);
                var a = _menu.transform.InverseTransformPoint(corners[0]);
                var b = _menu.transform.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }

            // 1.05×1.015 倍、上へ 12 の姿が、右下の影（24）も含めて占める矩形。ふだんの位置はボタン本体から出す
            Rect Largest(Button button)
            {
                const float scale = 1.05f * 1.015f;
                var rest = Area((RectTransform)button.transform);
                float halfWidth = rest.width * 0.5f * scale, halfHeight = rest.height * 0.5f * scale, shadow = 24f * scale;
                return Rect.MinMaxRect(rest.center.x - halfWidth, rest.center.y + 12f - halfHeight - shadow,
                    rest.center.x + halfWidth + shadow, rest.center.y + 12f + halfHeight);
            }

            var box = Area((RectTransform)_menu.transform.Find("Panel/Box"));
            var header = Area((RectTransform)_menu.transform.Find("Panel/Box/Header"));
            var buttons = PauseButtons;
            for (int i = 0; i < buttons.Length; i++)
            {
                var largest = Largest(buttons[i]);
                Assert.That(largest.yMax, Is.LessThan(header.yMin), buttons[i].name + " と見出しの帯");
                // パネルの枠は内側へ 12
                Assert.That(largest.xMin > box.xMin + 12f && largest.xMax < box.xMax - 12f && largest.yMin > box.yMin + 12f,
                    Is.True, buttons[i].name + " とパネルの枠");
                for (int j = i + 1; j < buttons.Length; j++)
                    Assert.That(largest.Overlaps(Largest(buttons[j])), Is.False, buttons[i].name + " と " + buttons[j].name);

                var label = buttons[i].GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                Assert.That(label.textInfo.lineCount, Is.EqualTo(1), buttons[i].name);
                // 文字は本体と同じ倍率で広がるので、ふだんの枠に収まれば拡大しても収まる
                Assert.That(label.textBounds.size.x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), buttons[i].name);
            }
        }

        // ---- 停止メニューの最初の選択（W74、#218） ----

        [UnityTest, Category("W74")]
        public IEnumerator W74_停止メニューを開くと再開が選ばれ_開いた入力では何も押されない()
        {
            var events = _eventSystem.GetComponent<EventSystem>();
            Assert.That(events.currentSelectedGameObject == null, Is.True, "開く前は何も選ばれていない");

            Time.timeScale = 0f;
            _handler.MenuOpenValue.Value = true;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.ResumeButton.gameObject), "開いたとき、再開が選ばれている");

            // 開いたフレームの後も、押された扱いにならない（開く入力は Escape で、決定は別の入力）
            yield return null;
            yield return null;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.ResumeButton.gameObject));
            Assert.That(_handler.ResumeCount, Is.Zero, "再開は押されない");
            Assert.That(_handler.OpenSettingsCount, Is.Zero);
            Assert.That(_handler.ExitCount, Is.Zero);
            Assert.That(_handler.SettingsOpenValue.Value, Is.False);
            Assert.That(_menu.IsVisible, Is.True, "再開を押すまで閉じない");

            // 閉じたら選びを外す。同じ再開をもう一度開いたときも、選んだ状態から始まる
            _handler.MenuOpenValue.Value = false;
            Assert.That(events.currentSelectedGameObject == null, Is.True, "閉じたら選びを残さない");
            _handler.MenuOpenValue.Value = true;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.ResumeButton.gameObject), "開き直しても再開が選ばれる");
            yield return null;
            Assert.That(_handler.ResumeCount, Is.Zero);
        }

        // 見た目の並びは上から 設定・タイトルへ戻る・再開（W84、v3）。キーボードやコントローラの上下の移動も、この並びに合う。
        // 開いたときに選ばれるのは、いちばん下の再開
        [UnityTest, Category("W84")]
        public IEnumerator W84_停止メニューの上下の移動は見た目の並びに合い_最初は一番下の再開が選ばれる()
        {
            var events = _eventSystem.GetComponent<EventSystem>();
            _handler.MenuOpenValue.Value = true;
            yield return null;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.ResumeButton.gameObject), "最初は再開");

            Assert.That(_menu.ResumeButton.FindSelectableOnUp(), Is.SameAs(_menu.ExitButton), "再開の上はタイトルへ戻る");
            Assert.That(_menu.ExitButton.FindSelectableOnUp(), Is.SameAs(_menu.SettingsButton), "タイトルへ戻るの上は設定");
            Assert.That(_menu.SettingsButton.FindSelectableOnDown(), Is.SameAs(_menu.ExitButton), "設定の下はタイトルへ戻る");
            Assert.That(_menu.ExitButton.FindSelectableOnDown(), Is.SameAs(_menu.ResumeButton), "タイトルへ戻るの下は再開");
        }

        [Test, Category("W74")]
        public void W74_停止メニューを開く入力は決定の入力と重ならない()
        {
            // 停止の切り替えは Escape。UI の決定（Submit）に Escape は割り当てていない
            var asset = UnityEngine.InputSystem.InputActionAsset.FromJson(
                System.IO.File.ReadAllText("Assets/InputSystem_Actions.inputactions"));
            try
            {
                var toggle = asset.FindAction("Control/TogglePause", true).bindings.Select(binding => binding.path).ToArray();
                var submit = asset.FindAction("UI/Submit", true).bindings.Select(binding => binding.path).ToArray();
                Assert.That(toggle, Is.Not.Empty);
                Assert.That(submit, Is.Not.Empty);
                Assert.That(submit.Intersect(toggle), Is.Empty, "開く入力と決定の入力が同じ");
                Assert.That(submit.Where(path => path.IndexOf("escape", StringComparison.OrdinalIgnoreCase) >= 0), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [UnityTest, Category("W74")]
        public IEnumerator W74_退出が決まると押せるのはタイトルへ戻るだけで_再試行できるときは選ばれる()
        {
            var events = _eventSystem.GetComponent<EventSystem>();
            _handler.MenuOpenValue.Value = true;
            yield return null;

            _menuPresenter.ShowExit(canRetry: true);
            Assert.That(_menu.ResumeButton.gameObject.activeSelf, Is.False);
            Assert.That(_menu.SettingsButton.gameObject.activeSelf, Is.False);
            Assert.That(_menu.ExitButton.interactable, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.ExitButton.gameObject));

            // 設定の開閉でも、再開と設定は使えるように戻らない
            _handler.SettingsOpenValue.Value = true;
            _handler.SettingsOpenValue.Value = false;
            Assert.That(_menu.ResumeButton.interactable, Is.False);
            Assert.That(_menu.SettingsButton.interactable, Is.False);
        }

        [UnityTest, Category("W74")]
        public IEnumerator W74_設定を閉じると停止メニューの設定が選ばれ直す()
        {
            var events = _eventSystem.GetComponent<EventSystem>();
            Time.timeScale = 0f;
            _handler.MenuOpenValue.Value = true;
            yield return null;

            // × を押した場合（選択が空）
            events.SetSelectedGameObject(_menu.SettingsButton.gameObject);
            _handler.SettingsOpenValue.Value = true;
            Assert.That(events.currentSelectedGameObject == null, Is.True, "押せなくなると uGUI が選択を外す（前提）");
            _handler.SettingsOpenValue.Value = false;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.SettingsButton.gameObject), "× で閉じた後は設定が選ばれる");
            yield return null;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.SettingsButton.gameObject), "次のフレームも設定が選ばれる");

            // 「閉じる」を押した場合（非表示になった別の部品に選択が残る）
            _handler.SettingsOpenValue.Value = true;
            var stale = new GameObject("Close");
            events.SetSelectedGameObject(stale);
            stale.SetActive(false);
            _handler.SettingsOpenValue.Value = false;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.SettingsButton.gameObject), "閉じるで閉じた後も設定が選ばれる");
            Object.Destroy(stale);

            Assert.That(_handler.OpenSettingsCount, Is.Zero);
            Assert.That(_handler.ResumeCount, Is.Zero);
        }

        [UnityTest, Category("W74")]
        public IEnumerator W74_設定を閉じたとき_メニューが隠れていれば選ばず_有効な選択は動かさない()
        {
            var events = _eventSystem.GetComponent<EventSystem>();
            Time.timeScale = 0f;

            // (1) メニューが閉じているときは、隠れたボタンを選ばない
            _handler.SettingsOpenValue.Value = true;
            _handler.SettingsOpenValue.Value = false;
            Assert.That(events.currentSelectedGameObject == null, Is.True, "隠れたメニューのボタンは選ばない");
            yield return null;

            // (2) 設定が使えないときは再開を選ぶ
            _handler.MenuOpenValue.Value = true;
            _handler.SettingsOpenValue.Value = true;
            _menu.SettingsButton.gameObject.SetActive(false);
            _handler.SettingsOpenValue.Value = false;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.ResumeButton.gameObject));
            _menu.SettingsButton.gameObject.SetActive(true);

            // (3) 有効なボタンの選択は動かさない
            events.SetSelectedGameObject(_menu.ExitButton.gameObject);
            _menu.SetInteractable(true);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(_menu.ExitButton.gameObject));
        }

        [Test, Category("W65"), Description("W65-08")]
        public void 納品ごとに前の合計から数え上げて再通知で戻らない()
        {
            var size = _hud.ScoreText.transform.localScale;
            _handler.HudValue.Value = Display(score: 300);
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("200"));
            Assert.That(_hud.ScoreText.transform.localScale, Is.EqualTo(size), "着地までは跳ねない");
            // 着地の前の再通知で、新しい得点を先に見せない
            _hud.Advance(0.1f);
            _handler.HudValue.Value = Display(score: 300, remainingTicks: 124);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("200"));
            _hud.Advance(0.14f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("200"), "着地の直前");
            Assert.That(_hud.ScoreText.transform.localScale, Is.EqualTo(size));
            _hud.Advance(0.01f + 0.078f);
            Assert.That(_hud.ScoreText.transform.localScale, Is.Not.EqualTo(size), "着地の後に跳ねる");
            _handler.HudValue.Value = Display(score: 300, remainingTicks: 123);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("275"));
            _hud.Advance(0.078f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("300"));
            _hud.Advance(0.11f);
            Assert.That(_hud.ScoreText.transform.localScale, Is.EqualTo(Vector3.one));
            _handler.HudValue.Value = Display(score: 320);
            _handler.Events.OnNext(new DeliverySucceeded(20, 20, 1f));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("300"));
            _hud.Advance(0.24f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("300"));
            _hud.Advance(0.28f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("320"));
            Assert.That(_hud.ScoreText.transform.localScale, Is.EqualTo(size));
        }

        [Test, Category("W65"), Description("W65-09")]
        public void W65_09_着地を待つ間に次の納品が入り反応が無くても最後の得点が正しい()
        {
            var size = _hud.ScoreText.transform.localScale;
            var next = Card(0, null, new[] { Row("fry", HeatLevel.High, 0f, true) });
            _handler.HudValue.Value = Display(score: 100, card: next);
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("0"));
            _hud.Advance(0.1f);
            _handler.HudValue.Value = Display(score: 250, card: next);
            _handler.Events.OnNext(new DeliverySucceeded(14, 150, 1f));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("100"), "1回目の合計から待ち直す");
            Assert.That(_hud.Card.activeSelf, Is.True, "次の注文は待たせない");
            _hud.Advance(1f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("250"));
            Assert.That(_hud.ScoreText.transform.localScale, Is.EqualTo(size));
        }

        [Test, Category("W65"), Description("W65-10")]
        public void W65_10_納品すると得点の後に吹き出しが出て最後にカードが短く退場し次の注文を妨げない()
        {
            var card = (RectTransform)_hud.Card.transform;
            var center = card.anchoredPosition + card.rect.center;
            var order = Card(0, null, new[] { Row("fry", HeatLevel.High, 0f, true) });
            void Deliver(int score)
            {
                _handler.HudValue.Value = Display(score: score - 100, card: order);
                _handler.HudValue.Value = Display(score: score, face: PotFace.Completed,
                    reactionId: ReactionIds.Success, reactionQuality: 0.8f);
                _handler.Events.OnNext(new DeliverySucceeded(8, 100, 0.8f));
            }

            Deliver(100);
            var outgoing = (RectTransform)_hud.transform.Find("OutgoingFrame");
            var incoming = (RectTransform)_hud.transform.Find("IncomingFrame");
            var balloon = _hud.Reaction.transform;
            void AssertFrameWaits(string when)
            {
                Assert.That(outgoing.gameObject.activeSelf, Is.True, when);
                Assert.That(outgoing.localScale, Is.EqualTo(Vector3.one), when);
                Assert.That(Vector2.Distance(outgoing.anchoredPosition, center), Is.LessThan(0.01f), when);
                Assert.That(incoming.GetComponent<Image>().color.a, Is.Zero, when);
            }
            Assert.That(_hud.Card.activeSelf, Is.False, "注文の中身は納品と同時に隠す");
            Assert.That(balloon.localScale.x, Is.LessThan(0.01f));
            AssertFrameWaits("納品の直後");

            _hud.Advance(DeliveryTiming.LandingSeconds + 0.05f);
            Assert.That(_hud.ScoreText.transform.localScale.x, Is.Not.EqualTo(1f), "得点が先に動く");
            Assert.That(balloon.localScale.x, Is.LessThan(0.01f), "吹き出しは得点の後");
            AssertFrameWaits("得点が動いている間");

            _hud.Advance(0.2f); // 0.5 秒
            Assert.That(balloon.localScale.x, Is.GreaterThan(0.1f));
            AssertFrameWaits("吹き出しが広がっている間");

            _hud.Advance(0.4f); // 0.9 秒
            Assert.That(outgoing.gameObject.activeSelf, Is.True);
            Assert.That(outgoing.localScale.x, Is.LessThan(1f), "最後にカードが退場する");
            _hud.Advance(0.2f); // 1.1 秒
            Assert.That(outgoing.gameObject.activeSelf, Is.False, "約 0.3 秒で退場を終える");

            // 退場の途中で次の注文が公開されたら、すぐに入れ替える
            _handler.HudValue.Value = Display(score: 100);
            Deliver(200);
            _hud.Advance(0.8f);
            Assert.That(outgoing.gameObject.activeSelf, Is.True);
            _handler.HudValue.Value = Display(score: 200, card: order);
            Assert.That(_hud.Card.activeSelf, Is.True);
            Assert.That(outgoing.gameObject.activeSelf, Is.False);
            Assert.That(incoming.gameObject.activeSelf, Is.False);
        }

        [Test, Category("W65"), Description("W65-11")]
        public void W65_11_大満足の納品は反応が0Tickでも喜ぶ顔になり警告を優先して時間で戻る()
        {
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
            _handler.HudValue.Value = Display(remainingTicks: 100);
            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
            _hud.Advance(0.3f);
            _handler.HudValue.Value = Display(remainingTicks: 99, face: PotFace.NearBurnWarning);
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
            Assert.That(_hud.WarningMark.activeSelf, Is.True);
            _handler.HudValue.Value = Display(remainingTicks: 98);
            _hud.Advance(0.5f);
            _handler.HudValue.Value = Display(remainingTicks: 97);
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);

            foreach (var quality in new[] { 0.8f, 0.5f })
            {
                _handler.Events.OnNext(new DeliverySucceeded(8, 100, quality));
                AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
            }

            // 虫が混ざった皿は客が怒るが、得点があれば納品は成功。反応の間だけ喜び、反応の後まで延ばさない（仕様書 3・11.2・12.2）
            _handler.Events.OnNext(new BugMixedIn(10, 1, default));
            _handler.HudValue.Value = Display(remainingTicks: 96, face: PotFace.Completed,
                reactionId: ReactionIds.Angry, reactionQuality: 1f, showMixedBug: true);
            _handler.Events.OnNext(new DeliverySucceeded(10, 100, 1f));
            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
            _handler.HudValue.Value = Display(remainingTicks: 95);
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);

            // 反応が 0 Tick なら喜ぶ間が無いので、虫の皿はふだんの顔のまま
            _handler.Events.OnNext(new BugMixedIn(11, 1, default));
            _handler.Events.OnNext(new DeliverySucceeded(11, 100, 1f));
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);

            // 虫の印は次の皿に持ち越さない
            _handler.Events.OnNext(new DeliverySucceeded(12, 100, 1f));
            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
        }

        [Test, Category("W65"), Description("W65-13")]
        public void W65_13_着地を待つ得点は停止中に進まず作り直すと最後の得点で確定する()
        {
            var size = _hud.ScoreText.transform.localScale;
            _handler.HudValue.Value = Display(score: 300);
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            _hud.Advance(0.1f);
            _handler.MenuOpenValue.Value = true;
            _hud.Advance(1f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("200"), "停止中は進まない");
            _handler.MenuOpenValue.Value = false;
            _hud.Advance(0.1f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("200"), "再開は続きから");
            _hud.Advance(1f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("300"));

            _handler.HudValue.Value = Display(score: 400);
            _handler.Events.OnNext(new DeliverySucceeded(20, 100, 1f));
            _hud.Advance(0.1f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("300"));
            _hudPresenter.Dispose();
            _hudPresenter = CreateHudPresenter();
            _hudPresenter.Initialize();
            Assert.That(_hud.ScoreText.text, Is.EqualTo("400"));
            Assert.That(_hud.ScoreText.transform.localScale, Is.EqualTo(size));
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
        }

        [Test, Category("W65"), Description("W65-15")]
        public void W65_15_営業の最後の納品は待たずに数え上げて正しい得点で終わる()
        {
            // 最後の Tick の納品。結果画面へ移るので着地を待たない
            _handler.HudValue.Value = Display(remainingTicks: 0, score: 100);
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("0"));
            _hud.Advance(0.156f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("100"));
            _hud.Advance(1f);

            // 着地を待つ間に営業が終わったら、その場で数え上げを始める
            _handler.HudValue.Value = Display(remainingTicks: 5, score: 200);
            _handler.Events.OnNext(new DeliverySucceeded(20, 100, 1f));
            _hud.Advance(0.1f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("100"));
            _handler.HudValue.Value = Display(remainingTicks: 0, score: 200);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("100"));
            _hud.Advance(0.156f);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("200"));
        }

        // 4種とも、吹き出しは左端を起点に右へ広がる（仕様書 12.1）。出方（行き過ぎ・沈み・揺れ）は種類ごとに違う。
        // 終わる直前の 8 Tick で左へ引き込む動きは4種で共通。倍率を掛けても、起点と縦の中心はずれない
        [TestCase(ReactionKind.Great)]
        [TestCase(ReactionKind.Good)]
        [TestCase(ReactionKind.Meh)]
        [TestCase(ReactionKind.Angry)]
        public void 感想は4種とも左端から右へ広がり最後の八Tickで引き込む(ReactionKind kind)
        {
            var rect = (RectTransform)_hud.Reaction.transform;
            var rest = _hud.ReactionScale;
            _hud.HideReaction();
            var origin = rect.anchoredPosition;
            var restCenter = origin.y + rect.rect.center.y * rest;
            float Right() => rect.anchoredPosition.x + rect.rect.width * rect.localScale.x;
            float Center() => rect.anchoredPosition.y + rect.rect.center.y * rect.localScale.y;

            _hud.ShowReaction(null, null, false, null, 60, kind);
            Assert.That(rect.localScale.x, Is.LessThan(0.01f), "広がり始めは小さい");
            var right = Right();
            var early = 0f;
            for (int i = 0; i < 12; i++)
            {
                _hud.Advance(0.02f);
                // 出始めは右端が伸びていく（行き過ぎの山までは）
                if (i == 1) early = Right();
                if (i == 3) Assert.That(Right(), Is.GreaterThan(early), $"{kind} は右へ広がる");
                right = Mathf.Max(right, Right());
                if (kind != ReactionKind.Angry)
                    Assert.That(rect.anchoredPosition.x, Is.EqualTo(origin.x).Within(0.001f), $"{kind} は左端を動かさない");
                else
                    Assert.That(rect.anchoredPosition.x, Is.InRange(origin.x - ShakeAmplitude, origin.x + ShakeAmplitude));
                // 縦の中心は動かさない。微妙だけは沈むぶんだけ上から降りてくる
                Assert.That(Center(), Is.EqualTo(restCenter).Within(kind == ReactionKind.Meh ? 30f : 0.01f));
            }
            Assert.That(right, Is.GreaterThan(origin.x + rect.rect.width * rest * 0.5f), "右へ広がった");
            _hud.Advance(1f);
            Assert.That(rect.localScale.x, Is.EqualTo(rest).Within(0.001f), "落ち着くと倍率どおり");
            Assert.That(Vector2.Distance(rect.anchoredPosition, origin), Is.LessThan(0.01f));

            _hud.ShowReaction(null, null, false, null, 4, kind);
            Assert.That(rect.localScale.x, Is.EqualTo(rest * 0.875f).Within(0.001f));
            Assert.That(rect.anchoredPosition.x, Is.LessThan(origin.x), "左へ引き込む");
            _hud.ShowReaction(null, null, false, null, 1, kind);
            Assert.That(rect.localScale.x, Is.LessThan(rest * 0.34f));
            Assert.That(Center(), Is.EqualTo(restCenter).Within(0.01f), "引き込んでも縦の中心は動かない");
        }

        const float ShakeAmplitude = 11f;

        [Test]
        public void 感想の行き過ぎは大満足が最も大きく満足がそれより小さく_微妙と怒りは行き過ぎない()
        {
            var rect = (RectTransform)_hud.Reaction.transform;
            float Peak(ReactionKind kind)
            {
                _hud.HideReaction();
                _hud.ShowReaction(null, null, false, null, 60, kind);
                var peak = 0f;
                for (int i = 0; i < 60; i++)
                {
                    _hud.Advance(0.01f);
                    peak = Mathf.Max(peak, rect.localScale.x / _hud.ReactionScale);
                }
                return peak;
            }
            float great = Peak(ReactionKind.Great), good = Peak(ReactionKind.Good);
            Assert.That(good, Is.GreaterThan(1.01f), "満足も少し行き過ぎる");
            Assert.That(great, Is.GreaterThan(good), "大満足のほうが大きく行き過ぎる");
            Assert.That(Peak(ReactionKind.Meh), Is.LessThanOrEqualTo(1.0001f), "微妙は行き過ぎない");
            Assert.That(Peak(ReactionKind.Angry), Is.LessThanOrEqualTo(1.0001f), "怒りは行き過ぎない");
        }

        [Test]
        public void 横に揺れるのは怒りだけ()
        {
            var rect = (RectTransform)_hud.Reaction.transform;
            float Swing(ReactionKind kind)
            {
                _hud.HideReaction();
                var origin = rect.anchoredPosition.x;
                _hud.ShowReaction(null, null, false, null, 60, kind);
                var swing = 0f;
                for (int i = 0; i < 60; i++)
                {
                    _hud.Advance(0.01f);
                    swing = Mathf.Max(swing, Mathf.Abs(rect.anchoredPosition.x - origin));
                }
                return swing;
            }
            Assert.That(Swing(ReactionKind.Angry), Is.GreaterThan(ShakeAmplitude * 0.5f));
            Assert.That(Swing(ReactionKind.Great), Is.LessThan(0.001f));
            Assert.That(Swing(ReactionKind.Good), Is.LessThan(0.001f));
            Assert.That(Swing(ReactionKind.Meh), Is.LessThan(0.001f));
        }

        [TestCase(1f, ReactionKind.Great)]
        [TestCase(0.9f, ReactionKind.Great)]
        [TestCase(0.8f, ReactionKind.Good)]
        [TestCase(0.7f, ReactionKind.Good)]
        [TestCase(0.5f, ReactionKind.Meh)]
        public void 品質から選ばれた絵に合わせて吹き出しの動きの種類が決まる(float quality, ReactionKind expected)
        {
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Success, reactionQuality: quality);
            Assert.That(_hud.ShownReactionKind, Is.EqualTo(expected));
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Angry, reactionQuality: quality);
            Assert.That(_hud.ShownReactionKind, Is.EqualTo(ReactionKind.Angry), "失敗は品質によらず怒り");
        }

        [Test]
        public void キラキラは大満足だけが40msずつずらして出し_消えたときと停止と再表示で残さない()
        {
            _hud.HideReaction();
            _hud.ShowReaction(null, null, false, null, 60, ReactionKind.Great);
            Assert.That(_hud.VisibleSparkles, Is.Zero, "始まりの瞬間は出ていない");
            _hud.Advance(0.02f);
            Assert.That(_hud.VisibleSparkles, Is.EqualTo(1));
            _hud.Advance(0.04f);
            Assert.That(_hud.VisibleSparkles, Is.EqualTo(2), "40ms 遅れて2つ目");
            _hud.Advance(0.04f);
            Assert.That(_hud.VisibleSparkles, Is.EqualTo(3), "さらに40ms 遅れて3つ目");
            _hud.Advance(1f);
            Assert.That(_hud.VisibleSparkles, Is.Zero, "出し終えたら残らない");

            foreach (var end in new Action[]
            {
                () => _hud.HideReaction(),
                () => { _hud.gameObject.SetActive(false); _hud.gameObject.SetActive(true); },
                () => _hudPresenter.Dispose()
            })
            {
                _hud.HideReaction();
                _hud.ShowReaction(null, null, false, null, 60, ReactionKind.Great);
                _hud.Advance(0.1f);
                Assert.That(_hud.VisibleSparkles, Is.Positive);
                end();
                Assert.That(_hud.VisibleSparkles, Is.Zero);
            }
            // 停止（Presenter の Dispose）の後は、Presenter を作り直して続ける
            _hudPresenter = CreateHudPresenter();
            _hudPresenter.Initialize();

            foreach (var kind in new[] { ReactionKind.Good, ReactionKind.Meh, ReactionKind.Angry })
            {
                _hud.HideReaction();
                _hud.ShowReaction(null, null, false, null, 60, kind);
                for (int i = 0; i < 40; i++)
                {
                    _hud.Advance(0.01f);
                    Assert.That(_hud.VisibleSparkles, Is.Zero, $"{kind} にはキラキラを出さない");
                }
            }
        }

        [Test]
        public void 吹き出しの倍率は1か所で決まり_右端と上端を保って記号と虫も同じ比率で大きくなる()
        {
            var rect = (RectTransform)_hud.Reaction.transform;
            Assert.That(_hud.ReactionScale, Is.EqualTo(1.5f), "既定は 1.5 倍（2026-12-19 に 1.1 倍から変更。Prefab に残った古い値 1.1 は使わない）");
            Assert.That(rect.localScale.x, Is.EqualTo(_hud.ReactionScale), "出ていない間の姿勢も同じ倍率");
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var topRight = corners[2];
            var bug = _hud.Reaction.GetComponentsInChildren<Image>(true).Single(img => img.name == "MixedBug");
            var panelScale = rect.parent.lossyScale.x;
            float previousWidth = 0f;
            foreach (var scale in new[] { 1.5f, 1.75f, 2f })
            {
                _hud.SetReactionScale(scale);
                Assert.That(_hud.ReactionScale, Is.EqualTo(scale));
                rect.GetWorldCorners(corners);
                Assert.That(Vector3.Distance(corners[2], topRight) / panelScale, Is.LessThan(0.01f), "右端と上端は動かない");
                var width = corners[2].x - corners[1].x;
                Assert.That(width, Is.GreaterThan(previousWidth), "広げた分は左へ伸びる");
                previousWidth = width;
                Assert.That(width / (rect.rect.width * panelScale), Is.EqualTo(scale).Within(1e-3f));
                Assert.That(_hud.ReactionImage.transform.lossyScale.x / panelScale, Is.EqualTo(scale).Within(1e-3f), "記号も同じ比率");
                Assert.That(bug.transform.lossyScale.x / panelScale, Is.EqualTo(scale).Within(1e-3f), "虫も同じ比率");
                Assert.That(_hud.ReactionQualityText.transform.lossyScale.x / panelScale, Is.EqualTo(scale).Within(1e-3f), "文字も同じ比率");
            }
            _hud.SetReactionScale(1.5f);
        }

        [Test]
        public void 加熱の有無はPresenterがViewへ渡し_停止で元に戻して購読を解く()
        {
            using var heating = new Subject<bool>();
            _hudPresenter.Dispose();
            _hudPresenter = new HudPresenter(_handler, _hud, HudViewCheckScope.Speech(_handler.Events), _images,
                new PauseMenuTexts(), new ReactionSlots(Rules()), Catalog(), new HeatingSource(heating));
            _hudPresenter.Initialize();
            Assert.That(_hud.Heating, Is.False);
            heating.OnNext(true);
            Assert.That(_hud.Heating, Is.True);
            heating.OnNext(false);
            Assert.That(_hud.Heating, Is.False);
            heating.OnNext(true);
            _hudPresenter.Dispose();
            Assert.That(_hud.Heating, Is.False, "停止したら流さない");
            heating.OnNext(true);
            Assert.That(_hud.Heating, Is.False, "停止後の通知は受けない");
        }

        [Test]
        public void 加熱の有無はWorldのOrderのHeatingだけから読み_変わったときだけ流す()
        {
            WorldState World(bool heating) => new WorldState(GameStatus.Running, new GameStatistics(0, 0, 0, null, 0), 600,
                new PotState(new Vec2(1, 1), true, 100f), new FireState(new Vec2(2, 1), 1f, 1f, 3, false),
                new OrderState("fried_rice", "fry", 0.5f, 120f, 160f, 600, 1, 3, true, 0m, 0, 0f, 0,
                    Array.Empty<StepState>(), heating), default, Array.Empty<HazardState>());
            using var world = new ReactiveProperty<WorldState>(World(true));
            var received = new List<bool>();
            using var subscription = HeatingSource.FromWorld(world).Heating.Subscribe(received.Add);
            Assert.That(received, Is.EqualTo(new[] { true }), "購読した時点の値が届く");
            world.Value = World(true);
            world.Value = World(false);
            world.Value = World(false);
            world.Value = World(true);
            Assert.That(received, Is.EqualTo(new[] { true, false, true }));
            using var none = HeatingSource.None.Heating.Subscribe(received.Add);
            Assert.That(received[received.Count - 1], Is.False, "World が無い組み立てでは加熱は進まない");
        }

        [TestCase(99)]
        [TestCase(12345)]
        public void 納品時の得点は右端を固定して拡大し連続通知でも位置がずれない(int points)
        {
            _handler.HudValue.Value = Display(score: points);
            var rect = _hud.ScoreText.rectTransform;
            Vector3 Right() => rect.TransformPoint(new Vector3(rect.rect.xMax, rect.rect.center.y));
            var origin = Right();
            for (int i = 0; i < 2; i++)
            {
                _handler.Events.OnNext(new DeliverySucceeded(8 + i, points, 1f));
                Assert.That(rect.localScale, Is.EqualTo(Vector3.one), "着地までは元の大きさ");
                _hud.Advance(DeliveryTiming.LandingSeconds);
                Assert.That(rect.localScale.x, Is.GreaterThan(1f));
                Assert.That(Vector3.Distance(Right(), origin), Is.LessThan(0.001f));
                _hud.Advance(0.1f);
            }
            _hud.Advance(0.4f);
            Assert.That(Vector3.Distance(Right(), origin), Is.LessThan(0.001f));
            Assert.That(rect.localScale, Is.EqualTo(Vector3.one));
        }

        [TestCase(null)]
        [TestCase(ReactionIds.Success)]
        public void 反応の有無にかかわらず同時完成と納品を別々に表示する(string reaction)
        {
            _handler.HudValue.Value = Display(reactionId: reaction);
            var score = _hud.ScoreText.transform;
            var original = score.localScale;
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            Assert.That(score.localScale, Is.EqualTo(original));
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            Assert.That(score.localScale, Is.EqualTo(original), "着地までは跳ねない");
            _hud.Advance(DeliveryTiming.LandingSeconds);
            _handler.HudValue.Value = Display(remainingTicks: 10, reactionId: reaction);
            Assert.That(score.localScale.x, Is.GreaterThan(original.x));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.Card.activeSelf, Is.False);
            _hudPresenter.Dispose();
            Assert.That(score.localScale, Is.EqualTo(original));
        }

        [UnityTest]
        public IEnumerator 納品の得点欄の拡大は停止中は縮まず_時間で元に戻り_続けて納品しても元の大きさに戻る()
        {
            var score = _hud.ScoreText.transform;
            var original = score.localScale;

            // 拡大の直後にメニューを開く。止まっている間は何フレーム待っても縮まない
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            _hud.Advance(DeliveryTiming.LandingSeconds);
            var enlarged = score.localScale;
            Assert.That(enlarged.x, Is.GreaterThan(original.x));
            _handler.MenuOpenValue.Value = true;
            for (var i = 0; i < 5; i++) yield return null;
            yield return new WaitForSeconds(0.1f);
            Assert.That(score.localScale, Is.EqualTo(enlarged), "停止中は進まない");

            // 閉じると進む。View が使う Time.deltaTime を数え、0.35 秒を少し過ぎた時点で元の大きさに戻る
            _handler.MenuOpenValue.Value = false;
            var elapsed = 0f;
            while (elapsed < 0.36f)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }
            Assert.That(score.localScale, Is.EqualTo(original), "0.35 秒を過ぎれば元に戻る");

            // 拡大の途中で次の納品が来ても、途中の大きさを元の大きさとして覚えない
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            _hud.Advance(DeliveryTiming.LandingSeconds);
            Assert.That(score.localScale.x, Is.GreaterThan(original.x), "拡大の途中");
            _handler.Events.OnNext(new DeliverySucceeded(9, 100, 1f));
            Assert.That(score.localScale, Is.EqualTo(original), "次の着地を待つ間は元の大きさ");
            _hud.Advance(DeliveryTiming.LandingSeconds);
            Assert.That(score.localScale.x, Is.GreaterThan(original.x));
            elapsed = 0f;
            while (elapsed < 0.36f)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }
            Assert.That(score.localScale, Is.EqualTo(original), "続けて納品しても元に戻る");
        }

        [UnityTest]
        public IEnumerator W16_04_完成と納品が同じTickでも台詞が見え_再購読では繰り返さない()
        {
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Success);
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Success);
            yield return null;
            Assert.That(_hud.SpeechBubble.activeInHierarchy, Is.True);
            var text = _hud.SpeechBubble.GetComponentInChildren<TMP_Text>();
            Assert.That(text.text, Is.EqualTo("できた！"));
            Assert.That(text.font, Is.Not.Null);
            Assert.That(_hud.ActiveRows(), Is.Empty);
            _hudPresenter.Dispose();
            using var again = CreateHudPresenter();
            again.Initialize();
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator W16_04_次フレームも成功反応中は完成台詞を保ち_反応が終わると消す()
        {
            _handler.HudValue.Value = Display(remainingTicks: 12, reactionId: ReactionIds.Success);
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            yield return null;

            _handler.HudValue.Value = Display(remainingTicks: 11, reactionId: ReactionIds.Success);
            Assert.That(_hud.SpeechBubble.activeInHierarchy, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("できた！"));

            _handler.HudValue.Value = Display(remainingTicks: 10, reactionId: null);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator W16_04_客の反応が失敗なら完成台詞を消し_反応中も出さない()
        {
            _handler.HudValue.Value = Display(face: PotFace.Completed);
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            // 出ていた台詞が消えたことを言うために、まず出たことを確かめる
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            // 虫が混ざった納品は、得点があっても客の反応は怒りになる。鍋側は反応の間だけ喜ぶが、同じフレームでも台詞を残さない
            _handler.HudValue.Value = Display(remainingTicks: 12, face: PotFace.Completed,
                reactionId: ReactionIds.Angry, reactionQuality: 0.5f, showMixedBug: true);
            _handler.Events.OnNext(new DeliverySucceeded(8, 50, 0.5f));
            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);

            // 前のフレームから出ている台詞も、失敗の反応が始まれば消す
            _handler.HudValue.Value = Display(face: PotFace.Completed);
            _handler.Events.OnNext(new DishCompleted(20, "rice", default));
            yield return null;
            Assert.That(_hud.SpeechBubble.activeInHierarchy, Is.True);
            _handler.HudValue.Value = Display(remainingTicks: 11, reactionId: ReactionIds.Angry);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            _handler.Events.OnNext(new DishFailed(22, "rice", default, DishFailureReason.Oil));
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));
        }

        [UnityTest]
        public IEnumerator W16_04_失敗の表示の後に完成の事象が届いても台詞を出さず_次の皿では出す()
        {
            // Type II は公開状態を配信してから事象を流すので、完成と失敗が同じ Tick のときはこの順になる
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Angry);
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            _handler.Events.OnNext(new DishFailed(8, "rice", default, DishFailureReason.Oil));
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));
            yield return null;
            _handler.HudValue.Value = Display(remainingTicks: 11, reactionId: ReactionIds.Angry);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);

            _handler.HudValue.Value = Display(remainingTicks: 10);
            _handler.Events.OnNext(new DishCompleted(20, "rice", default));
            Assert.That(_hud.SpeechBubble.activeInHierarchy, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("できた！"));
        }

        [Test]
        public void W16_04_焦げ反応中の再購読で慌て顔だけを復元する()
        {
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            _handler.HudValue.Value = Display(face: PotFace.Burnt, reactionId: ReactionIds.Angry);
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
            _hudPresenter.Dispose();
            using var again = CreateHudPresenter();
            again.Initialize();
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
            Assert.That(_hud.WarningMark.activeSelf, Is.False);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            _handler.HudValue.Value = Display(remainingTicks: 9);
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
        }

        [Test]
        public void W16_04_客の反応が失敗でも焦げ警告の台詞は消さない()
        {
            // 表示値の組が警告の表情＋失敗の反応になったときの念のための守り（実際の Core からは出ない）
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            _handler.HudValue.Value = Display(remainingTicks: 11, face: PotFace.NearBurnWarning,
                reactionId: ReactionIds.Angry);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("焦げそう！"));
        }

        [UnityTest]
        public IEnumerator W16_04_反応が0Tickでも同一フレームの再通知で完成台詞を消さない()
        {
            _handler.HudValue.Value = Display();
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            _handler.Events.OnNext(new DeliverySucceeded(8, 100, 1f));
            // 客の反応を挟まず次の注文が届く。受取前のカードには料理の残り時間がない。
            var next = Card(0, null, new[] { Row("fry", HeatLevel.Mid, 0f, true) });
            _handler.HudValue.Value = Display(card: next);
            _handler.HudValue.Value = Display(card: next);
            Assert.That(_hud.Card.activeSelf, Is.True);
            Assert.That(_hud.DishRemainingText.gameObject.activeSelf, Is.False);
            Assert.That(_hud.Reaction.activeSelf, Is.False);
            _hud.Advance(DeliveryTiming.LandingSeconds);
            Assert.That(_hud.ScoreText.transform.localScale.x, Is.GreaterThan(1f));
            yield return null;
            Assert.That(_hud.SpeechBubble.activeInHierarchy, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("できた！"));

            _handler.HudValue.Value = Display(card: next);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        // 反応が 0 Tick だと、公開状態はすぐ次の注文になり、失敗の反応（ReactionId）は一度も届かない
        [TestCase(DishFailureReason.Oil, "ああ〜っ！")]
        [TestCase(DishFailureReason.TimeUp, null)]
        [TestCase(DishFailureReason.ZeroScore, null)]
        public void W16_04_反応が0Tickで完成と失敗が同じTickに重なると完成台詞を残さない(
            DishFailureReason reason, string expected)
        {
            var next = Card(0, null, new[] { Row("fry", HeatLevel.Mid, 0f, true) });
            _handler.HudValue.Value = Display(card: next);
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True, "失敗が届くまでは出ている");
            _handler.Events.OnNext(new DishFailed(8, "rice", default, reason));
            AssertSpeech(expected, "失敗の事象の直後");
            _handler.HudValue.Value = Display(remainingTicks: 11, card: next);
            AssertSpeech(expected, "同じフレームの再通知の後");
        }

        [TestCase(DishFailureReason.Oil, "ああ〜っ！")]
        [TestCase(DishFailureReason.TimeUp, "焦げそう！")]
        [TestCase(DishFailureReason.ZeroScore, "焦げそう！")]
        public void W16_04_焦げ警告中の失敗の事象は_油なら失敗の台詞に替え_時間切れと0点では警告を残す(
            DishFailureReason reason, string expected)
        {
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            _handler.Events.OnNext(new DishFailed(8, "rice", default, reason));
            AssertSpeech(expected, "失敗の事象の直後");
        }

        // expected が null なら吹き出しが出ていないこと。非表示の吹き出しからは文字を取れないので、出ているときだけ比べる
        void AssertSpeech(string expected, string when)
        {
            Assert.That(_hud.SpeechBubble.activeSelf, Is.EqualTo(expected != null), when);
            if (expected == null) return;
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(expected), when);
        }

        [Test]
        public void W16_04_同じフレームでも次の皿の受取と警告を優先する()
        {
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            _handler.HudValue.Value = Display(card: Card(0, 60, new[] { Row("fry", HeatLevel.Mid, 0f, true) }));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);

            _handler.Events.OnNext(new DishCompleted(10, "rice", default));
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("焦げそう！"));
            _handler.HudValue.Value = Display();
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator W16_04_警告を優先し_初期表示と同じ状態の再通知では再生しない()
        {
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            yield return null;
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("焦げそう！"));
            _hudPresenter.Dispose();
            using var again = CreateHudPresenter();
            again.Initialize();
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            Assert.That(_hud.WarningMark.activeSelf, Is.True);
            _handler.HudValue.Value = Display();
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("焦げそう！"));
        }

        [UnityTest]
        public IEnumerator W16_04_失敗の事象で失敗の台詞を1回出し_反応中は保つ()
        {
            _handler.HudValue.Value = Display();
            Fail();
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
            Assert.That(_hud.WarningMark.activeSelf, Is.False);

            _handler.HudValue.Value = Display(remainingTicks: 11, face: PotFace.Burnt, reactionId: ReactionIds.Angry);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));

            // 反応中に表示値が届き直しても、台詞を出し直さない
            _hud.ShowSpeech(null);
            _handler.HudValue.Value = Display(remainingTicks: 10, face: PotFace.Burnt, reactionId: ReactionIds.Angry);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);

            yield return null;
            _handler.HudValue.Value = Display(remainingTicks: 9);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
        }

        [Test]
        public void W16_04_焦げ警告から失敗すると警告ではなく失敗の台詞を出す()
        {
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("焦げそう！"));
            Fail();
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));
            Assert.That(_hud.WarningMark.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator W16_04_失敗の反応中に作り直しても台詞を繰り返さず_次の皿の失敗では出す()
        {
            _handler.HudValue.Value = Display();
            Fail();
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));

            _hudPresenter.Dispose();
            using var again = CreateHudPresenter();
            again.Initialize();
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
            _handler.HudValue.Value = Display(face: PotFace.Burnt, reactionId: ReactionIds.Angry);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);

            // 次の皿の失敗では、また出す
            yield return null;
            _handler.HudValue.Value = Display(remainingTicks: 9);
            Fail(remainingTicks: 8);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));
        }

        [UnityTest]
        public IEnumerator W16_04_失敗の反応が終わると台詞を消し_同じPresenterで次の皿の失敗にもまた出す()
        {
            _handler.HudValue.Value = Display();
            Fail();
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));

            // 反応が終わると消え、顔は通常に戻る
            yield return null;
            _handler.HudValue.Value = Display(remainingTicks: 9);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "反応が終わった後も失敗の台詞が残っている");
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);

            // 作り直さずに次の皿でも失敗すると、また出す
            Fail(remainingTicks: 8);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True, "同じ Presenter で2回目の失敗に台詞が出ない");
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));

            yield return null;
            _handler.HudValue.Value = Display(remainingTicks: 7);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "2回目の反応が終わった後も失敗の台詞が残っている");
        }

        [UnityTest]
        public IEnumerator W16_04_失敗の反応が終わって完成の表情に変わると失敗の台詞を消す()
        {
            _handler.HudValue.Value = Display();
            Fail();
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ああ〜っ！"));

            // 反応の後、次の皿がすでに完成していても、失敗の台詞は残さない（完成の台詞は事象で出す）
            yield return null;
            _handler.HudValue.Value = Display(remainingTicks: 9, face: PotFace.Completed);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "完成の表情に変わった後も失敗の台詞が残っている");
        }

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _handler = new StubHudHandler(Display());
            _images = new StubSprites();
            _hud = Instantiate<HudView>(HudPrefabPath);
            _menu = Instantiate<PauseMenuView>(PauseMenuPrefabPath);
            _eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            _hudPresenter = CreateHudPresenter();
            _audio = new RecordingSePlayer();
            _menuPresenter = new PauseMenuPresenter(_handler, _menu, new PauseMenuTexts(), _images, _audio);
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
            _images.Dispose();
        }

        // 失敗の Tick の流れ。HudHandler が事象を先に受けて慌てた顔を出し、その後で Presenter に事象が届く
        void Fail(long remainingTicks = 3600)
        {
            _handler.HudValue.Value = Display(remainingTicks: remainingTicks, face: PotFace.Burnt,
                reactionId: ReactionIds.Angry);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "表情と事象で二重に言わないよう、表情だけでは出さない");
            _handler.Events.OnNext(new DishFailed(8, "rice", default, DishFailureReason.Burn));
        }

        HudPresenter CreateHudPresenter() => new HudPresenter(_handler, _hud, HudViewCheckScope.Speech(_handler.Events),
            _images, new PauseMenuTexts(), new ReactionSlots(Rules()), Catalog());

        // 客の反応の境目は 0.9 と 0.7
        internal static PresentationRules Rules() => new PresentationRules(0.9f, 0.7f, 0.8f, 0.5f, "#AADDFF", 0.5f, 1, 2, 0, 200);

        // 画像の有無で見え方が変わる4つのスロットだけを持つ。withoutImage に渡した ID は image: null にする。
        // 中身と帯は、返ってきた絵がこのファイルの絵のときだけ出す（HudArtTests は本番の絵を StubSprites.Use で渡す）
        internal static PresentationCatalog Catalog(params string[] withoutImage)
        {
            var slots = new[]
            {
                GameSlotIds.KnobGripSide, GameSlotIds.ThermometerBracket, GameSlotIds.ThermometerLiquid, GameSlotIds.ThermometerMark
            }.ToDictionary(id => id, id => new SlotVisual(withoutImage.Contains(id) ? null : StubImage(id), 1f,
                new Vector2F(0.5f, 0.5f), 0, 0f, false, 100, 100));
            var rules = new GameRules(180 * GameRules.TicksPerSecond, "none", 16, 6);
            return new PresentationCatalog(
                new StageVisualRule(rules, new Vector2F(0, 0), new Vector2F(16, 0), new Vector2F(13.6f, 3.6f),
                    new Vector2F(2.4f, 3.6f), new Vec2(8, 3), 0.35f, 3),
                Rules(), slots, new Dictionary<string, string>(), new Dictionary<string, string>(),
                new Dictionary<string, IReadOnlyList<string>>());
        }

        internal const string LiquidImage = "ui/ui_thermometer_liquid.png";
        internal const string MarkImage = "ui/ui_thermometer_mark.png";

        static string StubImage(string slotId) => slotId switch
        {
            GameSlotIds.ThermometerLiquid => LiquidImage,
            GameSlotIds.ThermometerMark => MarkImage,
            _ => "stub.png"
        };

        void AssertArt(Image image, string slotId)
        {
            Assert.That(image.sprite, Is.SameAs(_images.GetSprite(slotId)), $"{image.name} に {slotId} の絵");
            Assert.That(image.color, Is.EqualTo(Color.white), $"{image.name} の絵を色で染めない");
        }

        [UnityTest, Description("W16-01")]
        public IEnumerator W16_01_設定80と実効40は別の部品に出て_実効だけを変えても設定の表示は変わらない()
        {
            _handler.HudValue.Value = Display(setPower: 0.8f, effectivePower: 0.4f, flameStage: 1);
            yield return null;

            Assert.That(_hud.Knob.GripAngle, Is.EqualTo(81f).Within(0.01f), "握りは設定 80%");
            Assert.That(_hud.Knob.FlameFill, Is.EqualTo(0.47f).Within(Tolerance), "炎は実効 40%");
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("80%"));
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("40%"));

            // 実効だけを、炎の段階が変わる値に下げる。炎は小さくなり、握りは設定のまま動かない
            _handler.HudValue.Value = Display(setPower: 0.8f, effectivePower: 0.2f, flameStage: 0);
            yield return null;

            Assert.That(_hud.Knob.GripAngle, Is.EqualTo(81f).Within(0.01f), "設定の表示は変わらない");
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("80%"));
            Assert.That(_hud.Knob.EffectivePower01, Is.EqualTo(0.2f).Within(Tolerance));
            Assert.That(_hud.Knob.FlameFill, Is.EqualTo(0.29f).Within(Tolerance), "炎は実効 20%（段階 0）まで下がる");
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("20%"));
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
            _handler.HudValue.Value = Display(setPower: 1f, effectivePower: 0.5f, weakened: true, flameStage: 2, burnMark: 0.75f);
            yield return null;
            Assert.That(_hud.WeakenedMark.activeSelf, Is.True);
            Assert.That(_hud.SetPowerText.isActiveAndEnabled, Is.False);
            Assert.That(_hud.EffectivePowerText.isActiveAndEnabled, Is.False);
            Assert.That(_hud.FlameStageText.isActiveAndEnabled, Is.False);
            Assert.That(_hud.WeakenedMark.GetComponentInChildren<Image>().isActiveAndEnabled, Is.True);
            Assert.That(_hud.Knob.BurnMarkAngle, Is.EqualTo(67.5f).Within(0.01f));
            Assert.That(_hud.Knob.BurnMarkLit, Is.False, "実効 50% は境目に届かない");
            Assert.That(_hud.Knob.FlameFill, Is.LessThan(1f), "氷で実効が下がると、炎の段階も下がる");
            Assert.That(_hud.Knob.FlameFill, Is.EqualTo(0.68f).Within(Tolerance));
            Assert.That(_hud.FlameStageText.text, Is.EqualTo("2"));

            _handler.HudValue.Value = Display(setPower: 1f, effectivePower: 1f, weakened: false, flameStage: 3, burnMark: 0.75f);
            yield return null;
            Assert.That(_hud.WeakenedMark.activeSelf, Is.False, "解除すると弱体の表示が消える");
            Assert.That(_hud.EffectivePowerText.isActiveAndEnabled, Is.False);
            Assert.That(_hud.Knob.BurnMarkLit, Is.True, "実効 100% は境目に届く");
            Assert.That(_hud.Knob.FlameFill, Is.EqualTo(1f).Within(Tolerance), "解除すると炎が全部見える");
            Assert.That(_hud.FlameStageText.text, Is.EqualTo("3"));
        }

        [UnityTest]
        public IEnumerator 鍋側の表情を3通りの絵で出し_表情が焦げ警告か完成のときに吹き出しを出す()
        {
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            yield return null;
            AssertArt(_hud.FaceImage, GameSlotIds.PotPanic);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.WarningMark.activeSelf, Is.True);

            _handler.HudValue.Value = Display(face: PotFace.Completed);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False, "表情だけでは完成の台詞を再生しない");
            _handler.Events.OnNext(new DishCompleted(8, "rice", default));
            yield return null;
            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.True);
            Assert.That(_hud.WarningMark.activeSelf, Is.False);

            _handler.HudValue.Value = Display(face: PotFace.Normal);
            yield return null;
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            Assert.That(_hud.WarningMark.activeSelf, Is.False);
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
            AssertArt(rows[0].HeatImage, GameSlotIds.HeatHigh);
            Assert.That(rows[1].Fill.anchorMax.x, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(rows[1].Highlight.activeSelf, Is.True, "今の工程だけを強調する");
            AssertArt(rows[1].HeatImage, GameSlotIds.HeatLow);

            // 受け取る前は皿の残り時間を出さない。行が減れば余った行を隠す
            _handler.HudValue.Value = Display(card: Card(currentRow: 0, dishRemainingTicks: null,
                rows: new[] { Row("fry", HeatLevel.Mid, 0f, true) }));
            yield return null;
            Assert.That(_hud.DishRemainingText.gameObject.activeSelf, Is.False);
            rows = _hud.ActiveRows();
            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].NameText.text, Is.EqualTo("fry"));
            AssertArt(rows[0].HeatImage, GameSlotIds.HeatMid);
            Assert.That(rows[0].Highlight.activeSelf, Is.True);
            var previousRow = rows[0];

            // 工程の行が0行のカードでは、前に作った行を残さない
            _handler.HudValue.Value = Display(card: Card(currentRow: 0, dishRemainingTicks: null,
                rows: new StepRowDisplay[0]));
            yield return null;
            Assert.That(_hud.ActiveRows().Count, Is.EqualTo(0));
            Assert.That(previousRow.gameObject.activeSelf, Is.False, "前の注文の行が残って見えない");
        }

        [Test]
        public void 時計の節目と警告と炎は停止中に動かず同じ秒で再発しない()
        {
            var clock = _hud.RemainingTimeText.rectTransform;
            var face = _hud.FaceImage.rectTransform;
            var flame = _hud.Knob.transform.Find("Lit");
            var origin = clock.anchoredPosition;
            foreach (int seconds in new[] { 120, 60, 30, 10 })
            {
                _handler.HudValue.Value = Display(remainingTicks: (seconds + 1) * GameRules.TicksPerSecond);
                _handler.HudValue.Value = Display(remainingTicks: seconds * GameRules.TicksPerSecond,
                    face: PotFace.NearBurnWarning, effectivePower: 0.8f, flameStage: 3);
                _hud.Advance(0.1f);
                Assert.That(clock.localScale.y, Is.GreaterThan(1.36f));
                Assert.That(clock.localScale.x, Is.EqualTo(1f));
                Assert.That(clock.anchoredPosition.y + clock.rect.yMin * clock.localScale.y,
                    Is.EqualTo(origin.y + clock.rect.yMin).Within(0.01f));
                var height = clock.localScale.y;
                var rotation = face.localRotation;
                var scale = flame.localScale;
                _handler.MenuOpenValue.Value = true;
                _hud.Advance(0.15f);
                Assert.That(clock.localScale.y, Is.EqualTo(height));
                Assert.That(face.localRotation, Is.EqualTo(rotation));
                Assert.That(flame.localScale, Is.EqualTo(scale));
                _handler.MenuOpenValue.Value = false;
                _hud.Advance(0.55f);
                _handler.HudValue.Value = Display(remainingTicks: seconds * GameRules.TicksPerSecond - 1);
                _hud.Advance(0.1f);
                Assert.That(clock.localScale, Is.EqualTo(Vector3.one));
                Assert.That(Vector2.Distance(clock.anchoredPosition, origin), Is.LessThan(0.01f));
                Assert.That(_hud.Knob.FlameFill, Is.Zero);
            }
        }

        [Test]
        public void 公開状態が節目を飛び越えても時計を強調する()
        {
            var clock = _hud.RemainingTimeText.rectTransform;
            _handler.HudValue.Value = Display(remainingTicks: 121 * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "節目に届く前は強調しない");

            _handler.HudValue.Value = Display(remainingTicks: 119 * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale.y, Is.GreaterThan(1.36f), "121 秒から 119 秒に飛んでも 2:00 を通ったので強調する");

            _hud.Advance(0.6f);
            _handler.HudValue.Value = Display(remainingTicks: 118 * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "通り過ぎた節目は繰り返さない");
        }

        // 残り10〜1秒は、秒が変わった瞬間に時計が1回ずつ脈打つ。残り10秒の節目だけは縦の伸びで、脈打ちは重ねない
        [Test]
        public void 残り10秒を切ると1秒ごとに時計が1度だけ脈打つ_10秒は伸びだけで脈打ちを重ねない()
        {
            var clock = _hud.RemainingTimeText.rectTransform;
            _handler.HudValue.Value = Display(remainingTicks: 12 * GameRules.TicksPerSecond);
            _hud.Advance(1.5f);
            _handler.HudValue.Value = Display(remainingTicks: 11 * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "11 秒は動かさない");

            _handler.HudValue.Value = Display(remainingTicks: 10 * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale.x, Is.EqualTo(1f), "10 秒は縦の伸びだけで、脈打ちは重ねない");
            Assert.That(clock.localScale.y, Is.GreaterThan(1.36f));
            _hud.Advance(1f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one));

            for (int seconds = 9; seconds >= 1; seconds--)
            {
                _handler.HudValue.Value = Display(remainingTicks: seconds * GameRules.TicksPerSecond);
                _hud.Advance(0.1f);
                var peak = clock.localScale;
                Assert.That(peak.x, Is.GreaterThan(1.05f), $"{seconds} 秒で脈打つ");
                Assert.That(peak.y, Is.EqualTo(peak.x).Within(1e-4f), "縦だけに伸ばさず、全体を同じ比率で");
                _hud.Advance(0.1f);
                var returning = clock.localScale.x;
                Assert.That(returning, Is.LessThan(peak.x));
                // 同じ秒の通知が続いても、脈打ちを始め直さない
                _handler.HudValue.Value = Display(remainingTicks: seconds * GameRules.TicksPerSecond - 1);
                Assert.That(clock.localScale.x, Is.EqualTo(returning).Within(1e-5f), "1 秒に1回だけ始まる");
                _hud.Advance(0.6f);
                Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "元の大きさに戻る");
            }

            _handler.HudValue.Value = Display(remainingTicks: 0);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "0 秒は脈打たない");
        }

        [Test]
        public void 時計の脈打ちは下辺と左右の中心を動かさず_停止中は進まず_再開で続く()
        {
            var clock = _hud.RemainingTimeText.rectTransform;
            var origin = clock.anchoredPosition;
            Vector3 Bottom() => clock.TransformPoint(new Vector3(clock.rect.center.x, clock.rect.yMin));
            _handler.HudValue.Value = Display(remainingTicks: 12 * GameRules.TicksPerSecond);
            _hud.Advance(1.5f);
            // 10 秒の節目の伸びが収まってから、9 秒の脈打ちを見る
            _handler.HudValue.Value = Display(remainingTicks: 10 * GameRules.TicksPerSecond);
            _hud.Advance(1.5f);
            var bottom = Bottom();
            _handler.HudValue.Value = Display(remainingTicks: 9 * GameRules.TicksPerSecond);
            _hud.Advance(0.05f);
            Assert.That(clock.localScale.x, Is.GreaterThan(1f));
            Assert.That(Vector3.Distance(Bottom(), bottom), Is.LessThan(0.01f), "下辺の中心は動かない");

            var scale = clock.localScale;
            _handler.MenuOpenValue.Value = true;
            _hud.Advance(0.5f);
            Assert.That(clock.localScale, Is.EqualTo(scale), "停止中は進めない");
            _handler.MenuOpenValue.Value = false;
            _hud.Advance(0.05f);
            Assert.That(clock.localScale, Is.Not.EqualTo(scale), "再開で続きから動く");
            _hud.Advance(0.5f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one));
            Assert.That(Vector2.Distance(clock.anchoredPosition, origin), Is.LessThan(0.01f));
        }

        [Test]
        public void 時計の秒が1秒以上飛んでも通り過ぎた秒ぶんは重ねず脈打ちは1回だけ()
        {
            var clock = _hud.RemainingTimeText.rectTransform;
            _handler.HudValue.Value = Display(remainingTicks: 9 * GameRules.TicksPerSecond);
            _hud.Advance(1f);
            _handler.HudValue.Value = Display(remainingTicks: 5 * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale.x, Is.InRange(1.05f, 1.1f), "5 秒に飛んでも1回分");
            _hud.Advance(0.6f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one));
            _handler.HudValue.Value = Display(remainingTicks: 8 * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "秒が増える向きには脈打たない");
        }

        [Test]
        public void 残り10秒以下は文字を危険の赤にして点滅させず_11秒と表示し直しと停止では元の色に戻る()
        {
            var text = _hud.RemainingTimeText;
            var normal = text.color;
            _handler.HudValue.Value = Display(remainingTicks: 11 * GameRules.TicksPerSecond);
            Assert.That(text.color, Is.EqualTo(normal), "11 秒は元の色");
            _handler.HudValue.Value = Display(remainingTicks: 10 * GameRules.TicksPerSecond);
            var danger = text.color;
            Assert.That(danger, Is.Not.EqualTo(normal));
            Assert.That(danger.r, Is.GreaterThan(danger.g).And.GreaterThan(danger.b), "赤");
            for (int seconds = 10; seconds >= 1; seconds--)
            {
                _handler.HudValue.Value = Display(remainingTicks: seconds * GameRules.TicksPerSecond);
                for (int i = 0; i < 20; i++)
                {
                    _hud.Advance(0.05f);
                    Assert.That(text.color, Is.EqualTo(danger), "点滅しない（色は変えない）");
                }
            }
            _handler.HudValue.Value = Display(remainingTicks: 60 * GameRules.TicksPerSecond);
            Assert.That(text.color, Is.EqualTo(normal), "次の営業で秒が戻ったら元の色");

            _handler.HudValue.Value = Display(remainingTicks: 4 * GameRules.TicksPerSecond);
            Assert.That(text.color, Is.EqualTo(danger));
            _hudPresenter.Dispose();
            Assert.That(text.color, Is.EqualTo(normal), "停止や退出で色を残さない");
            _hudPresenter = CreateHudPresenter();
            _hudPresenter.Initialize();
            _handler.HudValue.Value = Display(remainingTicks: 60 * GameRules.TicksPerSecond);
            Assert.That(text.color, Is.EqualTo(normal), "表示し直しでも残らない");
        }

        [TestCase(120, 119, false)]
        [TestCase(61, 59, true)]
        [TestCase(125, 55, true)]
        [TestCase(130, 50, true)]
        [TestCase(40, 5, true)]
        [TestCase(10, 0, false)]
        [TestCase(50, 130, false)]
        [TestCase(0, 180, false)]
        public void 時計の節目は進む向きに通ったときだけ一度強調する(int from, int to, bool pulses)
        {
            var clock = _hud.RemainingTimeText.rectTransform;
            _handler.HudValue.Value = Display(remainingTicks: from * GameRules.TicksPerSecond);
            // 初期表示（60 秒）から from へ動いたときの強調が収まるまで待つ
            _hud.Advance(1.5f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one));

            _handler.HudValue.Value = Display(remainingTicks: to * GameRules.TicksPerSecond);
            _hud.Advance(0.1f);
            if (pulses) Assert.That(clock.localScale.y, Is.GreaterThan(1.36f), "節目を通ったので強調する");
            else Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "節目を通っていない（または戻した）ので強調しない");

            _hud.Advance(1.5f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one), "強調は 1 回で収まる");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void 停止中の再購読と再有効化で空枠と評価を即時復元する(bool resubscribe)
        {
            var card = (RectTransform)_hud.Card.transform;
            var center = card.anchoredPosition + card.rect.center;
            _handler.HudValue.Value = Display(card: Card(0, null, new[] { Row("fry", HeatLevel.High, 0f, true) }));
            _handler.HudValue.Value = Display(face: PotFace.Completed, reactionId: ReactionIds.Success, reactionQuality: 1f);
            _hud.Advance(0.1f);
            _handler.MenuOpenValue.Value = true;
            if (resubscribe)
            {
                _hudPresenter.Dispose();
                _hudPresenter = CreateHudPresenter();
                _hudPresenter.Initialize();
            }
            else
            {
                _hud.gameObject.SetActive(false);
                _hud.gameObject.SetActive(true);
            }
            Assert.That(_hud.Card.activeSelf, Is.False);
            Assert.That(_hud.Reaction.activeInHierarchy, Is.True);
            Assert.That(_hud.ReactionQualityText.text, Is.EqualTo("100%"));
            Assert.That(_hud.Reaction.transform.localScale.x, Is.EqualTo(_hud.ReactionScale).Within(0.001f));
            Assert.That(_hud.transform.Find("OutgoingFrame").gameObject.activeSelf, Is.False);
            var frame = (RectTransform)_hud.transform.Find("IncomingFrame");
            Assert.That(frame.gameObject.activeInHierarchy, Is.True);
            Assert.That(frame.localScale, Is.EqualTo(Vector3.one));
            Assert.That(Vector2.Distance(frame.anchoredPosition, center), Is.LessThan(0.01f));
            _handler.MenuOpenValue.Value = false;
            _hud.Advance(0.1f);
            AssertFaceAtRest();
            AssertFaceMovesInWarning();
        }

        [TestCase(null)]
        [TestCase(ReactionIds.Success)]
        public void 完成と納品の再購読ではジャンプと星を繰り返さない(string reaction)
        {
            _handler.HudValue.Value = Display(face: PotFace.Completed, reactionId: reaction);
            _hud.Advance(0.1f);
            Assert.That(_hud.FaceImage.rectTransform.anchoredPosition.y, Is.Positive);
            Assert.That(StarsVisible(), Is.EqualTo(reaction != null));
            _hud.Advance(0.4f);
            _hudPresenter.Dispose();
            _hudPresenter = CreateHudPresenter();
            _hudPresenter.Initialize();
            _hud.Advance(0.1f);
            AssertFaceAtRest();
            AssertFaceMovesInWarning();
        }

        // 再購読で営業中（MenuOpen = false）が流れ、停止が解けて顔が動くことを確かめる
        void AssertFaceMovesInWarning()
        {
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            _hud.Advance(0.05f);
            Assert.That(_hud.FaceImage.rectTransform.localRotation, Is.Not.EqualTo(Quaternion.identity), "再開した HUD は警告の顔が震える");
        }

        [Test]
        public void 完成後に焦げ警告が解除されても同じ皿では跳ね直さない()
        {
            _handler.HudValue.Value = Display(face: PotFace.Completed);
            _hud.Advance(0.3f);
            _handler.HudValue.Value = Display(face: PotFace.NearBurnWarning);
            _hud.Advance(0.05f);
            _handler.HudValue.Value = Display(face: PotFace.Completed);
            _hud.Advance(0.1f);
            AssertFaceAtRest();

            _handler.HudValue.Value = Display(face: PotFace.Completed, reactionId: ReactionIds.Success);
            _hud.Advance(0.1f);
            Assert.That(StarsVisible(), Is.True);
            _handler.HudValue.Value = Display();
            _handler.HudValue.Value = Display(face: PotFace.Completed);
            _hud.Advance(0.1f);
            Assert.That(_hud.FaceImage.rectTransform.anchoredPosition.y, Is.Positive);
        }

        [Test]
        public void 非表示中に届いた納品と工程切替は再表示時に確定し完成の台詞は出さない()
        {
            // OnEvent 先頭の isActiveAndEnabled のガードを外すと落ちるのは、完成の台詞（SpeechBubble）の検査だけ。
            // 得点と行の拡大は、ガードがなくても再表示の OnEnable → SettleMotion が確定させるので、その結果を見ている。
            var score = _hud.ScoreText.transform;
            var clock = _hud.RemainingTimeText.transform;
            var size = score.localScale;
            _handler.HudValue.Value = Display(remainingTicks: 61 * GameRules.TicksPerSecond);
            _hud.gameObject.SetActive(false);
            var rows = new[] { Row("fry", HeatLevel.High, 1f, false), Row("steam", HeatLevel.Low, 0f, true) };
            _handler.HudValue.Value = Display(remainingTicks: 60 * GameRules.TicksPerSecond,
                score: 300, card: Card(1, 60, rows));
            _handler.Events.OnNext(new DeliverySucceeded(8, 300, 1f));
            _handler.Events.OnNext(new StepAdvanced(10, "fried_rice", 1));
            _handler.Events.OnNext(new DishCompleted(12, "fried_rice", default));
            _handler.MenuOpenValue.Value = true;
            _hud.gameObject.SetActive(true);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("300"));
            Assert.That(score.localScale, Is.EqualTo(size));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            Assert.That(_hud.ActiveRows()[1].transform.localScale, Is.EqualTo(Vector3.one));
            _handler.MenuOpenValue.Value = false;
            _hud.Advance(0.1f);
            Assert.That(clock.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void 虫は吹き出し内の怒り記号の右下に一つだけ出て次の反応に持ち越さない()
        {
            for (int i = 0; i < 2; i++)
                _handler.HudValue.Value = Display(reactionId: ReactionIds.Angry, reactionQuality: 0.7f, showMixedBug: true);
            var text = _hud.ReactionQualityText;
            var icon = _hud.Reaction.GetComponentsInChildren<Image>().Single(img => img.name == "MixedBug");
            AssertArt(icon, GameSlotIds.Bug);
            var anger = _hud.ReactionImage.rectTransform;
            Assert.That(anger.rect.width, Is.EqualTo(333f));
            Assert.That(icon.raycastTarget, Is.False);
            var center = anger.anchoredPosition + anger.rect.center;
            var bug = icon.rectTransform;
            Assert.That(bug.anchoredPosition.x, Is.GreaterThan(center.x));
            Assert.That(bug.anchoredPosition.y, Is.LessThan(center.y));
            var bubble = (RectTransform)_hud.Reaction.transform;
            Assert.That(bug.anchoredPosition.x + bug.rect.xMax, Is.LessThan(bubble.rect.width));
            Assert.That(bug.anchoredPosition.y + bug.rect.yMin, Is.GreaterThan(-bubble.rect.height));
            Assert.That(text.enabled, Is.False);
            Assert.That(text.text, Is.EqualTo("70%"));
            _handler.HudValue.Value = Display();
            Assert.That(icon.isActiveAndEnabled, Is.False);
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Success, reactionQuality: 1f);
            Assert.That(icon.isActiveAndEnabled, Is.False);
            Assert.That(text.text, Is.EqualTo("100%"));
        }

        // #359 の指摘（2026-12-20）。虫が混入すると客は怒るが、得点があれば納品は成功（仕様書 3・11.2・12.2）。
        // 喜ぶ絵だけの検査は、Display が Completed を直接渡すので直す前でも通る。星の検査で見分ける
        [Test, Category("W16"), Description("W16")]
        public void W16_虫が混入しても得点のある納品なら反応の間は鍋側が喜び_客は怒ったままで虫の印も出る()
        {
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
            _handler.Events.OnNext(new BugMixedIn(6, 1, default));
            _handler.HudValue.Value = Display(remainingTicks: 3598, face: PotFace.Completed,
                reactionId: ReactionIds.Angry, reactionQuality: 0.7f, showMixedBug: true);
            _handler.Events.OnNext(new DeliverySucceeded(8, 70, 0.7f));
            _hud.Advance(0.1f);

            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
            Assert.That(_hud.FaceImage.rectTransform.anchoredPosition.y, Is.Positive);
            Assert.That(StarsVisible(), Is.True);
            // 客の吹き出しは怒りのまま、虫の印も出る
            Assert.That(_hud.ShownReactionKind, Is.EqualTo(ReactionKind.Angry));
            AssertArt(_hud.ReactionImage, GameSlotIds.ReactionAngry);
            var icon = _hud.Reaction.GetComponentsInChildren<Image>().Single(img => img.name == "MixedBug");
            AssertArt(icon, GameSlotIds.Bug);

            // 同じ反応の再通知では跳ね直さない
            _hud.Advance(0.4f);
            _handler.HudValue.Value = Display(remainingTicks: 3596, face: PotFace.Completed,
                reactionId: ReactionIds.Angry, reactionQuality: 0.7f, showMixedBug: true);
            _hud.Advance(0.05f);
            AssertFaceAtRest();

            // 反応が終わるとふだんの絵に戻り、吹き出しと虫の印も消える
            _handler.HudValue.Value = Display(remainingTicks: 3594);
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
            Assert.That(_hud.Reaction.activeSelf, Is.False);
            Assert.That(icon.isActiveAndEnabled, Is.False);

            // 0点の反応では喜ばず、星も出さない
            _handler.HudValue.Value = Display(remainingTicks: 3592, reactionId: ReactionIds.Angry, reactionQuality: 0f);
            _hud.Advance(0.1f);
            AssertArt(_hud.FaceImage, GameSlotIds.PotCalm);
            Assert.That(StarsVisible(), Is.False);
        }

        [Test]
        public void 虫の有無は絵の有無ではなく指定で決まり絵が無くても怒り記号の配置を保つ()
        {
            _hud.ShowReaction(null, "70%", true, null);
            var anger = _hud.ReactionImage.rectTransform;
            Assert.That(anger.rect.width, Is.EqualTo(333f));
            var bug = _hud.Reaction.GetComponentsInChildren<Image>(true).Single(img => img.name == "MixedBug");
            Assert.That(bug.enabled, Is.False);
            _hud.ShowReaction(null, "70%", false, null);
            Assert.That(anger.rect.width, Is.EqualTo(242f));
        }

        // 本番の PresentationService.GetSprite は画像が無いとダミーの絵を返し、null は返さない（制作データ管理設計書 9章）。
        // そのため虫の画像が無いときは、虫の位置にダミーが出て、怒り記号の配置は変わらない。
        [Test]
        public void 虫の画像が無いと_Presenter_経由ではダミーが虫の位置に出て怒り記号の配置を保つ()
        {
            _hudPresenter.Dispose();
            _hudPresenter = new HudPresenter(_handler, _hud, HudViewCheckScope.Speech(_handler.Events),
                new DummyFor(_images, GameSlotIds.Bug), new PauseMenuTexts(), new ReactionSlots(Rules()), Catalog());
            _hudPresenter.Initialize();
            _handler.HudValue.Value = Display(reactionId: ReactionIds.Angry, reactionQuality: 0.7f, showMixedBug: true);
            Assert.That(_hud.ReactionImage.rectTransform.rect.width, Is.EqualTo(333f));
            var bug = _hud.Reaction.GetComponentsInChildren<Image>(true).Single(img => img.name == "MixedBug");
            Assert.That(bug.enabled, Is.True);
            Assert.That(bug.sprite, Is.SameAs(_images.GetSprite("dummy")));
        }

        // 指定したスロットだけ、本番と同じく null ではなくダミーの絵を返す
        sealed class DummyFor : ISpriteResolver
        {
            readonly ISpriteResolver _inner;
            readonly string _missing;

            public DummyFor(ISpriteResolver inner, string missing)
            {
                _inner = inner;
                _missing = missing;
            }

            public Sprite GetSprite(string slotId) => _inner.GetSprite(slotId == _missing ? "dummy" : slotId);
        }

        [Test]
        public void 評価記号の大きさと虫の並びは_Prefab_の値から決まり位置は吹き出しの内側の中心へ置く()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            var host = new GameObject("InactiveHost");
            host.SetActive(false);
            try
            {
                // 非表示の親の下に置くと Awake が遅れるので、起動前に Prefab の値を書き換えられる
                var hud = Object.Instantiate(prefab, host.transform).GetComponent<HudView>();
                var symbol = hud.ReactionImage.rectTransform;
                symbol.anchoredPosition = new Vector2(10f, -20f);
                symbol.sizeDelta = new Vector2(100f, 120f);
                using (var serialized = new SerializedObject(hud))
                {
                    serialized.FindProperty("reactionWithBugPosition").vector2Value = new Vector2(7f, -9f);
                    serialized.FindProperty("reactionWithBugSize").floatValue = 150f;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                var bug = hud.Reaction.GetComponentsInChildren<Image>(true).Single(img => img.name == "MixedBug");
                bug.rectTransform.anchoredPosition = new Vector2(30f, -40f);
                host.SetActive(true);

                Assert.That(bug.enabled, Is.False, "Prefab では虫を非表示にしておく");
                // 大きさは Prefab の値のまま。倍率は localScale で掛け、位置は吹き出しの内側の中心から置き直す（2026-12-19）。
                // 左上基準なので、絵の四角の中心は (x + 幅 × 倍率 / 2, -y + 高さ × 倍率 / 2)（吹き出しの左上から、y は下向き）
                Vector2 Center(RectTransform rect) => new Vector2(rect.anchoredPosition.x + rect.sizeDelta.x * rect.localScale.x / 2f,
                    -rect.anchoredPosition.y + rect.sizeDelta.y * rect.localScale.y / 2f);
                hud.ShowReaction(null, null);
                Assert.That(symbol.sizeDelta, Is.EqualTo(new Vector2(100f, 120f)));
                Assert.That(symbol.localScale.x, Is.EqualTo(1.5f), "通常の評価記号の追加の倍率");
                // 絵の中心が内側の中心（277, 194.5）に来る。絵は四角の少し上に描いてあるので、四角は 0.038 × 高さ × 倍率だけ下
                Assert.That(Center(symbol).x, Is.EqualTo(277f).Within(0.01f));
                Assert.That(Center(symbol).y, Is.EqualTo(194.5f + 0.038f * 120f * 1.5f).Within(0.01f));
                var bugPrefabCenter = new Vector2(30f, 40f);
                hud.ShowReaction(null, null, true, _images.GetSprite(GameSlotIds.Bug));
                Assert.That(symbol.sizeDelta, Is.EqualTo(new Vector2(150f, 150f)));
                Assert.That(symbol.localScale.x, Is.EqualTo(1.15f), "虫のときは怒り記号と虫を 1.15 倍にまとめて大きくする");
                Assert.That(bug.rectTransform.localScale.x, Is.EqualTo(1.15f));
                // 並びは保つ（Prefab の記号の中心 (7+75, 9+75) と虫の中心 (30, 40) の差 × 1.15）
                var symbolPrefabCenter = new Vector2(7f + 75f, 9f + 75f);
                var bugCenter = new Vector2(bug.rectTransform.anchoredPosition.x, -bug.rectTransform.anchoredPosition.y);
                Assert.That((bugCenter - Center(symbol)).x, Is.EqualTo(1.15f * (bugPrefabCenter - symbolPrefabCenter).x).Within(0.01f), "虫の並びは Prefab の値の 1.15 倍");
                Assert.That((bugCenter - Center(symbol)).y, Is.EqualTo(1.15f * (bugPrefabCenter - symbolPrefabCenter).y).Within(0.01f));
                Assert.That(hud.Reaction.GetComponentsInChildren<Image>(true).Count(img => img.name == "MixedBug"), Is.EqualTo(1));
                hud.ShowReaction(null, null);
                Assert.That(symbol.sizeDelta, Is.EqualTo(new Vector2(100f, 120f)));
                Assert.That(symbol.localScale.x, Is.EqualTo(1.5f));
                Assert.That(bug.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(30f, -40f)), "虫を出さないときは Prefab の位置と倍率に戻す");
                Assert.That(bug.rectTransform.localScale.x, Is.EqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void 虫の_Image_が未設定でも反応は例外なく出せる()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            var host = new GameObject("InactiveHost");
            host.SetActive(false);
            try
            {
                var hud = Object.Instantiate(prefab, host.transform).GetComponent<HudView>();
                using (var serialized = new SerializedObject(hud))
                {
                    serialized.FindProperty("mixedBugImage").objectReferenceValue = null;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                host.SetActive(true);

                var symbol = hud.ReactionImage.rectTransform;
                hud.ShowReaction(null, null);
                var position = symbol.anchoredPosition;
                var scale = symbol.localScale;
                var size = symbol.sizeDelta;
                Assert.DoesNotThrow(() => hud.ShowReaction(null, null, true, _images.GetSprite(GameSlotIds.Bug)));
                Assert.That(hud.Reaction.activeSelf, Is.True);
                Assert.That(symbol.anchoredPosition, Is.EqualTo(position), "虫が出ないときは評価記号を虫ありの位置へ動かさない");
                Assert.That(symbol.localScale, Is.EqualTo(scale), "虫が出ないときは評価記号を虫ありの倍率にしない");
                Assert.That(symbol.sizeDelta, Is.EqualTo(size));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        bool StarsVisible() => _hud.GetComponentsInChildren<Image>(true)
            .Any(image => image.name == "Sparkle" && image.isActiveAndEnabled);

        void AssertFaceAtRest()
        {
            AssertArt(_hud.FaceImage, GameSlotIds.PotHappy);
            Assert.That(_hud.FaceImage.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(_hud.FaceImage.rectTransform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(StarsVisible(), Is.False);
        }

        [Test]
        public void 右上の吹き出しが左から広がり新旧の注文枠が同時に動く()
        {
            var card = (RectTransform)_hud.Card.transform;
            var origin = card.anchoredPosition;
            var balloon = (RectTransform)_hud.Reaction.transform;
            var previous = balloon.anchoredPosition;
            Assert.That(_hud.Reaction.activeSelf, Is.False);
            Assert.That(balloon.parent.GetComponent<Image>().enabled, Is.False);
            Assert.That(_hud.CustomerBodyImage.enabled, Is.False);
            var next = Card(0, null, new[] { Row("fry", HeatLevel.High, 0f, true) });
            _handler.HudValue.Value = Display(card: next);
            _handler.HudValue.Value = Display(face: PotFace.Completed, reactionId: ReactionIds.Success, reactionQuality: 1f);
            _hud.Advance(0.1f);
            Assert.That(_hud.Card.activeSelf, Is.False);
            Assert.That(_hud.FaceImage.rectTransform.localScale.x, Is.GreaterThan(1f));
            var panel = (RectTransform)balloon.parent;
            Assert.That(panel.GetComponent<Image>().enabled, Is.False);
            Assert.That(_hud.CustomerBodyImage.enabled, Is.False);
            Assert.That(balloon.Find("Balloon").GetComponent<Image>().isActiveAndEnabled, Is.True);
            var corners = new Vector3[4];
            balloon.GetWorldCorners(corners);
            // 倍率を掛けた吹き出しは客欄より大きく、左へはみ出す。右端と上端は客欄の中に残る
            var topRight = panel.InverseTransformPoint(corners[2]);
            Assert.That(panel.rect.Contains(topRight), Is.True);
            Assert.That(balloon.localScale.x, Is.GreaterThan(1f));
            // 4種とも左端は動かさず、大満足も横に揺れない
            Assert.That(balloon.anchoredPosition.x, Is.EqualTo(previous.x).Within(0.001f));
            // 背景の自身の倍率だけでなく、親（客欄・Canvas）をたどった向きも左右反転していない
            Assert.That(balloon.Find("Balloon").lossyScale.x, Is.Positive);
            Assert.That(_hud.ReactionQualityText.transform.localScale.x, Is.Positive);
            _hud.Advance(0.1f); // 開始から0.20秒。新旧の枠が両方動いている。
            var frame = _hud.transform.Find("OutgoingFrame").GetComponent<Image>();
            var incoming = _hud.transform.Find("IncomingFrame").GetComponent<Image>();
            Assert.That(incoming.isActiveAndEnabled && frame.isActiveAndEnabled, Is.True);
            Assert.That(incoming.transform.childCount, Is.Zero);
            Assert.That(incoming.color.a, Is.Positive);
            Assert.That(frame.transform.childCount, Is.Zero);
            Assert.That(frame.color.a, Is.InRange(0.01f, 0.99f));
            var center = origin + card.rect.center;
            var entry = incoming.rectTransform.anchoredPosition;
            Assert.That(entry.x, Is.GreaterThan(center.x));
            Assert.That(entry.y, Is.LessThan(center.y));
            Assert.That(incoming.transform.localScale.x, Is.LessThan(1f));
            var exit = frame.rectTransform.anchoredPosition;
            Assert.That(exit.x, Is.LessThan(center.x));
            Assert.That(exit.y, Is.LessThan(center.y));
            Assert.That(frame.transform.localScale.x, Is.LessThan(1f));
            _handler.MenuOpenValue.Value = true;
            var frozen = balloon.localScale;
            _hud.Advance(0.35f);
            Assert.That(balloon.localScale, Is.EqualTo(frozen));
            Assert.That(frame.rectTransform.anchoredPosition, Is.EqualTo(exit));
            Assert.That(incoming.rectTransform.anchoredPosition, Is.EqualTo(entry));
            _handler.MenuOpenValue.Value = false;
            _hud.Advance(0.12f); // 0.32秒で旧枠だけ退場
            Assert.That(frame.gameObject.activeSelf, Is.False);
            Assert.That(incoming.transform.localScale.x, Is.GreaterThan(1f));
            _hud.Advance(0.1f); // 0.42秒で新枠が定位置に戻る
            Assert.That(Vector2.Distance(incoming.rectTransform.anchoredPosition, center), Is.LessThan(0.01f));
            Assert.That(incoming.transform.localScale, Is.EqualTo(Vector3.one));
            _handler.HudValue.Value = Display(card: next);
            Assert.That(incoming.gameObject.activeSelf, Is.False);
            Assert.That(_hud.Card.activeSelf, Is.True);
            Assert.That(_hud.Reaction.activeSelf, Is.False);
            Assert.That(balloon.anchoredPosition, Is.EqualTo(previous));
            Assert.That(_hud.FaceImage.rectTransform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(Vector2.Distance(card.anchoredPosition, origin), Is.LessThan(0.01f));
        }

        [Test]
        public void 営業時計の各桁の中心が秒ごとに動かない()
        {
            var clock = _hud.RemainingTimeText;
            var centers = new float[4];
            for (int seconds = 180; seconds >= 0; seconds--)
            {
                _handler.HudValue.Value = Display(remainingTicks: seconds * GameRules.TicksPerSecond);
                clock.ForceMeshUpdate();
                Assert.That(clock.textInfo.characterCount, Is.EqualTo(4));
                for (int i = 0; i < centers.Length; i++)
                {
                    var glyph = clock.textInfo.characterInfo[i];
                    float x = (glyph.bottomLeft.x + glyph.topRight.x) * 0.5f;
                    if (seconds == 180) centers[i] = x;
                    Assert.That(x, Is.EqualTo(centers[i]).Within(0.5f), clock.text);
                }
            }
        }

        [Test]
        public void 工程切替は停止中に進まず再開で戻りカード消去で中断する()
        {
            var rows = new[] { Row("stir", HeatLevel.High, 1f, false), Row("simmer", HeatLevel.Low, 0f, true) };
            _handler.HudValue.Value = Display(band: true, bandMin: 70, bandMax: 90, card: Card(1, 60, rows));
            var next = _hud.ActiveRows()[1];
            var advance = new StepAdvanced(10, "fried_rice", 1);
            _handler.Events.OnNext(advance);
            Assert.That(next.transform.localScale.x, Is.LessThan(1f));
            Assert.That(_hud.ActiveRows()[0].Check.activeSelf, Is.True);
            _handler.MenuOpenValue.Value = true;
            var scale = next.transform.localScale;
            _hud.Advance(0.4f);
            Assert.That(next.transform.localScale, Is.EqualTo(scale));
            _handler.MenuOpenValue.Value = false;
            bool emphasized = false;
            for (int i = 0; i < 25; i++)
            {
                _hud.Advance(0.02f);
                emphasized |= next.HeatImage.transform.localScale.x > 1f && _hud.TargetBand.localScale.x > 1f;
                Assert.That(_hud.TargetBand.localScale.y, Is.EqualTo(1f));
            }
            Assert.That(emphasized, Is.True);
            Assert.That(next.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(_hud.TargetBand.localScale, Is.EqualTo(Vector3.one));
            _handler.Events.OnNext(advance);
            _handler.HudValue.Value = Display();
            _handler.Events.OnNext(advance);
            Assert.That(next.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(_hud.ActiveRows()[0].Glow.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator 営業停止中は設定を開閉しても工程バーが止まり_再開後に動く()
        {
            Time.timeScale = 1f;
            var steps = new[] { Row("stir", HeatLevel.High, 1f, true) };
            _handler.HudValue.Value = Display(card: Card(0, 60, steps, DishCookState.Overheated));
            yield return null;
            var row = _hud.ActiveRows()[0];
            Assert.That(row.IsShaking, Is.True);
            _handler.MenuOpenValue.Value = true;
            var stopped = row.Bar.anchoredPosition;
            foreach (var settings in new[] { false, true, false })
            {
                _handler.SettingsOpenValue.Value = settings;
                yield return null;
                yield return null;
                Assert.That(row.Bar.anchoredPosition, Is.EqualTo(stopped));
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }
            _handler.MenuOpenValue.Value = false;
            for (var i = 0; i < 10 && row.Bar.anchoredPosition == stopped; i++) yield return null;
            Assert.That(row.Bar.anchoredPosition, Is.Not.EqualTo(stopped));
        }

        // MenuOpen の購読はその時点で出ている行にしか配らない。停止したまま初めて作る行には、
        // カードを写すときに停止の状態を渡す（HudPresenter.ApplyCard）
        [UnityTest]
        public IEnumerator 停止したまま初めて出る行は加熱しすぎでも振動せず_再開後に動く()
        {
            Time.timeScale = 1f;
            _handler.MenuOpenValue.Value = true;
            yield return null;
            var steps = new[] { Row("stir", HeatLevel.High, 1f, true) };
            _handler.HudValue.Value = Display(card: Card(0, 60, steps, DishCookState.Overheated));
            var row = _hud.ActiveRows()[0];
            Assert.That(row.IsShaking, Is.True);
            var stopped = row.Bar.anchoredPosition;
            for (var frame = 0; frame < 5; frame++)
            {
                yield return null;
                Assert.That(row.Bar.anchoredPosition, Is.EqualTo(stopped), "停止中に作った行も動かない");
            }
            _handler.MenuOpenValue.Value = false;
            for (var i = 0; i < 10 && row.Bar.anchoredPosition == stopped; i++) yield return null;
            Assert.That(row.Bar.anchoredPosition, Is.Not.EqualTo(stopped), "再開すれば振動する");
        }

        [UnityTest]
        public IEnumerator 停止中に隠れた行は再開後に使い直すと加熱しすぎで振動する()
        {
            Time.timeScale = 1f;
            var twoRows = new[] { Row("stir", HeatLevel.High, 1f, false), Row("simmer", HeatLevel.Low, 0.5f, true) };
            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows));
            yield return null;
            var hidden = _hud.ActiveRows()[1];
            _handler.MenuOpenValue.Value = true;
            // 停止中に1行のカードへ替えると、2行目は隠れたまま再開の配布から外れる
            _handler.HudValue.Value = Display(card: Card(0, 60, new[] { Row("fry", HeatLevel.Mid, 0.5f, true) }));
            yield return null;
            Assert.That(hidden.gameObject.activeSelf, Is.False);
            _handler.MenuOpenValue.Value = false;
            yield return null;

            var overheated = new[] { Row("stir", HeatLevel.High, 1f, false), Row("simmer", HeatLevel.Low, 1f, true) };
            _handler.HudValue.Value = Display(card: Card(1, 60, overheated, DishCookState.Overheated));
            var rows = _hud.ActiveRows();
            Assert.That(rows[1], Is.SameAs(hidden), "隠れた行を使い直す");
            Assert.That(rows[1].IsShaking, Is.True);
            var origin = rows[1].Bar.anchoredPosition;
            for (var i = 0; i < 10 && rows[1].Bar.anchoredPosition == origin; i++) yield return null;
            Assert.That(rows[1].Bar.anchoredPosition, Is.Not.EqualTo(origin), "使い直した行も加熱しすぎで振動する");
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
            var barOrigin = rows[1].Bar.anchoredPosition;
            var rows0Origin = rows[0].Bar.anchoredPosition;

            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Overheated));
            yield return null;
            rows = _hud.ActiveRows();
            Assert.That(rows[1].Fill.anchorMax.x, Is.EqualTo(1f).Within(Tolerance), "バーは伸びない");
            Assert.That(rows[1].IsShaking, Is.True);
            Assert.That(rows[1].Smoke.activeSelf, Is.True);
            // 加熱しすぎの間はバーの位置が動く
            var moved = false;
            for (var frame = 0; frame < 10 && !moved; frame++)
            {
                yield return null;
                moved = (rows[1].Bar.anchoredPosition - barOrigin).sqrMagnitude > Tolerance;
            }
            Assert.That(moved, Is.True, "加熱しすぎの間はバーが振動する");
            // Esc は timeScale を変えず、確定した営業状態で止める。
            _handler.MenuOpenValue.Value = true;
            var frozen = rows[1].Bar.anchoredPosition;
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
                Assert.That(rows[1].Bar.anchoredPosition, Is.EqualTo(frozen));
            }
            _handler.MenuOpenValue.Value = false;
            for (int frame = 0; frame < 10 && rows[1].Bar.anchoredPosition == frozen; frame++) yield return null;
            Assert.That(rows[1].Bar.anchoredPosition, Is.Not.EqualTo(frozen));

            // 一時停止（timeScale 0）の間は振動も止まる（architecture.md 8.2）
            Time.timeScale = 0f;
            yield return null;
            var pausedPosition = rows[1].Bar.anchoredPosition;
            for (var frame = 0; frame < 5; frame++)
            {
                yield return null;
                Assert.That(rows[1].Bar.anchoredPosition, Is.EqualTo(pausedPosition), "停止中はバーが動かない");
            }
            Assert.That(rows[1].IsShaking, Is.True, "止まっても加熱しすぎの状態は残る");
            Time.timeScale = _timeScale;
            Assert.That(rows[0].Bar.anchoredPosition, Is.EqualTo(rows0Origin), "最後の行でないバーは動かない");
            Assert.That(rows[1].Glow.activeSelf, Is.False);
            Assert.That(rows[0].IsShaking, Is.False);
            Assert.That(rows[0].Smoke.activeSelf, Is.False);

            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Cooking));
            yield return null;
            rows = _hud.ActiveRows();
            Assert.That(rows[1].IsShaking, Is.False);
            Assert.That(rows[1].Bar.anchoredPosition, Is.EqualTo(barOrigin), "振動をやめると元の位置に戻る");
            Assert.That(rows[1].Smoke.activeSelf, Is.False);
            Assert.That(rows[1].Glow.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator 客の反応は段階ごとの絵だけを出し_反応なしでは隠す()
        {
            foreach (var (quality, slotId, text) in new[]
            {
                (0.95f, GameSlotIds.ReactionGreat, "95%"), (0.8f, GameSlotIds.ReactionGood, "80%"), (0.5f, GameSlotIds.ReactionMeh, "50%")
            })
            {
                _handler.HudValue.Value = Display(reactionId: ReactionIds.Success, reactionQuality: quality);
                yield return null;
                Assert.That(_hud.Reaction.activeSelf, Is.True);
                AssertArt(_hud.ReactionImage, slotId);
                Assert.That(_hud.ReactionQualityText.enabled, Is.False);
                Assert.That(_hud.ReactionQualityText.text, Is.EqualTo(text));
            }

            _handler.HudValue.Value = Display(reactionId: ReactionIds.Angry, reactionQuality: null);
            yield return null;
            Assert.That(_hud.Reaction.activeSelf, Is.True);
            AssertArt(_hud.ReactionImage, GameSlotIds.ReactionAngry);
            Assert.That(_hud.ReactionQualityText.gameObject.activeSelf, Is.False);

            _handler.HudValue.Value = Display(reactionId: null);
            yield return null;
            Assert.That(_hud.Reaction.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator 残り時間は負の値なら0で止まり_10分以上でも分をそのまま出す()
        {
            _handler.HudValue.Value = Display(remainingTicks: -5L * GameRules.TicksPerSecond);
            yield return null;
            Assert.That(_hud.RemainingTimeText.text, Is.EqualTo("0:00"));

            _handler.HudValue.Value = Display(remainingTicks: 600L * GameRules.TicksPerSecond);
            yield return null;
            Assert.That(_hud.RemainingTimeText.text, Is.EqualTo("10:00"));

            _handler.HudValue.Value = Display(remainingTicks: 754L * GameRules.TicksPerSecond - 1);
            yield return null;
            Assert.That(_hud.RemainingTimeText.text, Is.EqualTo("12:34"), "端数の秒は切り上げ");
        }

        [UnityTest]
        public IEnumerator 皿の残り時間は端数の秒を切り上げる()
        {
            var rows = new[] { Row("fry", HeatLevel.Mid, 0f, true) };
            _handler.HudValue.Value = Display(card: Card(0, 4L * GameRules.TicksPerSecond + 1, rows));
            yield return null;
            Assert.That(_hud.DishRemainingText.text, Is.EqualTo("5"));

            _handler.HudValue.Value = Display(card: Card(0, 1, rows));
            yield return null;
            Assert.That(_hud.DishRemainingText.text, Is.EqualTo("1"), "残りがあれば 0 と出さない");

            _handler.HudValue.Value = Display(card: Card(0, 0, rows));
            yield return null;
            Assert.That(_hud.DishRemainingText.text, Is.EqualTo("0"));
        }

        [UnityTest]
        public IEnumerator 適温帯が目盛りの範囲をはみ出すときは端で止める()
        {
            // 目盛りは 0〜200
            _handler.HudValue.Value = Display(band: true, bandMin: -40f, bandMax: 260f);
            yield return null;
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(1f).Within(Tolerance));

            _handler.HudValue.Value = Display(band: true, bandMin: 150f, bandMax: 260f);
            yield return null;
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0.75f).Within(Tolerance));
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(1f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator 適温帯の下限と上限が逆に来ても_小さいほうを下にして帯を出す()
        {
            // 正本では読み込むときにエラーにする（制作データ管理 8.2・15.1）。検査が入るまでの表示の守りとして並べ替える
            _handler.HudValue.Value = Display(band: true, bandMin: 120f, bandMax: 60f);
            yield return null;
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0.3f).Within(Tolerance));
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(0.6f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator 温度計の目盛りの幅が0か逆のときは_目印と適温帯を下の端に出す()
        {
            _handler.HudValue.Value = Display(temperature: 100f, band: true, bandMin: 60f, bandMax: 120f,
                thermometerMin: 100f, thermometerMax: 100f);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(0f), "幅が0なら0で割らずに下の端");
            Assert.That(_hud.TemperatureMarker.anchorMax.y, Is.EqualTo(0f));
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0f));
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(0f));
            Assert.That(_hud.TemperatureText.text, Is.EqualTo("100"), "数は Core の値のまま");

            _handler.HudValue.Value = Display(temperature: 100f, band: true, bandMin: 60f, bandMax: 120f,
                thermometerMin: 200f, thermometerMax: 0f);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(0f), "逆の目盛りも下の端");
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0f));
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator 温度が数でないときは_目印と適温帯を下の端に出し_温度の文字を伏せる()
        {
            // Core は NaN を出さない前提。来ても NaN の位置や化けた数（int に丸めた結果は環境で変わる）を表示しないための表示の守り
            _handler.HudValue.Value = Display(temperature: float.NaN, band: true, bandMin: float.NaN, bandMax: 120f);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(0f), "NaN は下の端");
            Assert.That(_hud.TemperatureMarker.anchorMax.y, Is.EqualTo(0f));
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0f));
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(0.6f).Within(Tolerance));
            Assert.That(_hud.TemperatureText.text, Is.EqualTo("--"));

            _handler.HudValue.Value = Display(temperature: float.PositiveInfinity);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(1f), "無限大は上の端に止める");
            Assert.That(_hud.TemperatureText.text, Is.EqualTo("--"));

            _handler.HudValue.Value = Display(temperature: float.NegativeInfinity);
            yield return null;
            Assert.That(_hud.TemperatureMarker.anchorMin.y, Is.EqualTo(0f), "負の無限大は下の端に止める");
            Assert.That(_hud.TemperatureText.text, Is.EqualTo("--"));
        }

        [UnityTest]
        public IEnumerator 表示できない数が来ても_位置はNaNにならず_百分率の文字は伏せる()
        {
            // Core は NaN や無限大を出さない前提。来ても NaN の位置や化けた数（"-2147483648%" など）を出さないための表示の守り（B2）。
            // 位置は NaN なら 0、無限大なら端。文字は「--」。
            // View の Clamp01 は無限大を端に止めるが NaN は通すので、Presenter の守りは NaN を入れて確かめる
            var rows = new[] { Row("A", HeatLevel.Mid, float.NaN, true), Row("B", HeatLevel.Low, float.PositiveInfinity, false) };
            _handler.HudValue.Value = Display(setPower: float.NaN, effectivePower: float.NaN, burnMark: float.NaN,
                card: Card(0, 60, rows), reactionId: ReactionIds.Success, reactionQuality: float.NaN);
            yield return null;
            Assert.That(_hud.Knob.GripAngle, Is.EqualTo(-135f), "設定の NaN は 0");
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("--"));
            Assert.That(_hud.Knob.EffectivePower01, Is.EqualTo(0f), "実効の NaN は 0");
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("--"));
            Assert.That(_hud.Knob.BurnMarkAngle, Is.EqualTo(-135f), "焼却目盛りの NaN は 0");
            var active = _hud.ActiveRows();
            Assert.That(active[0].Fill.anchorMax.x, Is.EqualTo(0f), "行のバーの NaN は 0");
            Assert.That(active[1].Fill.anchorMax.x, Is.EqualTo(1f), "行のバーの無限大は端");
            Assert.That(_hud.ReactionQualityText.text, Is.EqualTo("--"), "品質の NaN は伏せる");

            _handler.HudValue.Value = Display(setPower: float.NegativeInfinity, effectivePower: float.PositiveInfinity,
                burnMark: float.NegativeInfinity, reactionId: ReactionIds.Success, reactionQuality: float.PositiveInfinity);
            yield return null;
            Assert.That(_hud.Knob.GripAngle, Is.EqualTo(-135f), "負の無限大は下の端");
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("--"));
            Assert.That(_hud.Knob.EffectivePower01, Is.EqualTo(1f), "実効の無限大は端");
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("--"));
            Assert.That(_hud.Knob.BurnMarkAngle, Is.EqualTo(-135f));
            Assert.That(_hud.ReactionQualityText.text, Is.EqualTo("--"));

            _handler.HudValue.Value = Display(setPower: 0.8f, effectivePower: 0.4f, burnMark: 0.75f,
                reactionId: ReactionIds.Success, reactionQuality: 0.85f);
            yield return null;
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("80%"), "数に戻れば普通に出る");
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("40%"));
            Assert.That(_hud.Knob.BurnMarkAngle, Is.EqualTo(67.5f).Within(0.01f));
            Assert.That(_hud.ReactionQualityText.text, Is.EqualTo("85%"));
        }

        [UnityTest]
        public IEnumerator intに収まらない百分率は_正でも負でも文字を伏せる()
        {
            // int に丸めた結果が環境で変わる（"-2147483648%" などになる）数を伏せる守り。正の側も負の側も確かめる（B2）
            _handler.HudValue.Value = Display(setPower: -1e30f, effectivePower: 1e30f);
            yield return null;
            Assert.That(_hud.SetPowerText.text, Is.EqualTo("--"), "負の側に溢れる百分率も伏せる");
            Assert.That(_hud.Knob.GripAngle, Is.EqualTo(-135f));
            Assert.That(_hud.EffectivePowerText.text, Is.EqualTo("--"), "正の側に溢れる百分率も伏せる");
            Assert.That(_hud.Knob.EffectivePower01, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator 適温帯の上限が数でないときも_帯の端はNaNにならない()
        {
            // 上限の NaN は Presenter の Position01 で 0 になり、View が小さいほうを下にして 0〜下限の帯になる
            _handler.HudValue.Value = Display(band: true, bandMin: 60f, bandMax: float.NaN);
            yield return null;
            Assert.That(_hud.TargetBand.anchorMin.y, Is.EqualTo(0f), "NaN の上限は 0 として扱う");
            Assert.That(_hud.TargetBand.anchorMax.y, Is.EqualTo(0.3f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator HUDが隠れている間に作った行でも_バーの元の位置は型の位置のまま()
        {
            // 画像を割り当てたときにバーの位置を動かしても、振動の後で型の位置に戻ること
            var template = _hud.GetComponentsInChildren<StepRowView>(true)[0];
            var origin = new Vector2(30f, 5f);
            template.Bar.anchoredPosition = origin;
            var twoRows = new[] { Row("stir", HeatLevel.High, 1f, false), Row("simmer", HeatLevel.Low, 1f, true) };

            // HUD が隠れている間は、作った行の Awake が呼ばれない
            _hud.gameObject.SetActive(false);
            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Cooking));
            yield return null;
            _hud.gameObject.SetActive(true);
            yield return null;
            var rows = _hud.ActiveRows();
            Assert.That(rows[1].Bar.anchoredPosition, Is.EqualTo(origin), "隠れている間に作っても型の位置");

            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Overheated));
            yield return null;
            yield return null;
            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Cooking));
            yield return null;
            Assert.That(rows[1].Bar.anchoredPosition, Is.EqualTo(origin), "振動をやめると型の位置に戻る");
        }

        [UnityTest]
        public IEnumerator 行を2から1から2に変えても_使い直した行に古い光と振動と煙が残らない()
        {
            var twoRows = new[] { Row("stir", HeatLevel.High, 1f, false), Row("simmer", HeatLevel.Low, 1f, true) };
            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Cooking));
            yield return null;
            var rows = _hud.ActiveRows();
            var barOrigin = rows[1].Bar.anchoredPosition;

            _handler.HudValue.Value = Display(card: Card(1, 60, twoRows, DishCookState.Overheated));
            yield return null;
            yield return null;
            rows = _hud.ActiveRows();
            Assert.That(rows[1].IsShaking, Is.True);

            _handler.HudValue.Value = Display(card: Card(0, 60, new[] { Row("fry", HeatLevel.Mid, 1f, true) },
                DishCookState.Completed));
            yield return null;
            rows = _hud.ActiveRows();
            Assert.That(rows.Count, Is.EqualTo(1));
            Assert.That(rows[0].Glow.activeSelf, Is.True);

            _handler.HudValue.Value = Display(card: Card(0, 60,
                new[] { Row("boil", HeatLevel.Mid, 0.2f, true), Row("steam", HeatLevel.Low, 0f, false) }));
            yield return null;
            rows = _hud.ActiveRows();
            Assert.That(rows.Count, Is.EqualTo(2));
            for (var i = 0; i < rows.Count; i++)
            {
                Assert.That(rows[i].Glow.activeSelf, Is.False, "行 " + i + " に光が残らない");
                Assert.That(rows[i].IsShaking, Is.False, "行 " + i + " に振動が残らない");
                Assert.That(rows[i].Smoke.activeSelf, Is.False, "行 " + i + " に煙が残らない");
            }
            Assert.That(rows[0].Highlight.activeSelf, Is.True);
            Assert.That(rows[1].Highlight.activeSelf, Is.False, "使い直した行に古い強調が残らない");
            Assert.That(rows[1].NameText.text, Is.EqualTo("steam"));
            Assert.That(rows[1].Fill.anchorMax.x, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(rows[1].Bar.anchoredPosition, Is.EqualTo(barOrigin), "使い直した行のバーは元の位置");
        }

        [UnityTest, Description("W16-02")]
        public IEnumerator W16_02_停止中に設定を開いて戻る_再開_タイトルへ戻るを別々に押すと各要求が1回ずつ届く()
        {
            _handler.MenuOpenValue.Value = true;
            Time.timeScale = 0f;
            yield return null;
            Assert.That(_menu.IsVisible, Is.True, "停止中はメニューを出す");

            Button ByLabel(string label) => _menu.GetComponentsInChildren<Button>()
                .Single(button => button.GetComponentInChildren<TMP_Text>().text == label);
            void CheckLabels()
            {
                Assert.That(ByLabel("再開"), Is.SameAs(_menu.ResumeButton));
                Assert.That(ByLabel("設定"), Is.SameAs(_menu.SettingsButton));
                Assert.That(ByLabel("タイトルへ戻る"), Is.SameAs(_menu.ExitButton));
            }

            CheckLabels();
            Click(ByLabel("設定"));
            yield return null;
            Assert.That(_audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 1)));
            Assert.That(_handler.OpenSettingsCount, Is.EqualTo(1));
            Assert.That(_handler.SettingsOpenValue.Value, Is.True);
            // 設定画面を開いている間はメニューの3つのボタンを押せない。再開と途中退出を受け付けないのは
            // Handler（#144 の 8f85ff9）で、View の interactable は見た目の上での二重の守り
            Assert.That(_menu.ResumeButton.interactable, Is.False);
            Assert.That(_menu.SettingsButton.interactable, Is.False);
            Assert.That(_menu.ExitButton.interactable, Is.False);
            Click(_menu.ResumeButton);
            Click(_menu.SettingsButton);
            Click(_menu.ExitButton);
            Assert.That(_handler.ResumeCount, Is.EqualTo(0), "設定画面の裏から再開しない");
            Assert.That(_handler.ExitCount, Is.EqualTo(0), "設定画面の裏からタイトルへ戻らない");
            Assert.That(_handler.OpenSettingsCount, Is.EqualTo(1), "設定画面を重ねて開かない");
            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioIds.UiConfirm }));

            _handler.SettingsOpenValue.Value = false;
            yield return null;
            Assert.That(_menu.IsVisible, Is.True, "設定を閉じた時点では、まだ停止中");
            Assert.That(_menu.ResumeButton.interactable, Is.True);
            Assert.That(_handler.ResumeCount, Is.EqualTo(0));
            Assert.That(_handler.ExitCount, Is.EqualTo(0));
            Assert.That(_handler.OpenSettingsCount, Is.EqualTo(1));
            Assert.That(_audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 1)));

            // 再開。メニューを閉じるのは確定した営業状態（MenuOpen）だけ
            CheckLabels();
            Click(ByLabel("再開"));
            yield return null;
            Assert.That(_audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 2)));
            Assert.That(_handler.ExitCount, Is.Zero);
            Assert.That(_handler.ResumeCount, Is.EqualTo(1));
            Assert.That(_menu.IsVisible, Is.True, "再開を要求しただけでは閉じない");

            // タイトルへ戻る
            Click(ByLabel("タイトルへ戻る"));
            yield return null;
            Assert.That(_handler.ExitCount, Is.EqualTo(1));

            Assert.That(_handler.OpenSettingsCount, Is.EqualTo(1));
            Assert.That(_handler.ResumeCount, Is.EqualTo(1));
            Assert.That(Time.timeScale, Is.EqualTo(0f), "メニューは timeScale を変えない");
            Assert.That(_audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 3)));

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

            Assert.That(_hud.Knob.GripAngle, Is.EqualTo(81f).Within(0.01f));
            Assert.That(_hud.ScoreText.text, Is.EqualTo("10"));
            Assert.That(_hud.Card.activeSelf, Is.False);
            Assert.That(_menu.IsVisible, Is.True);

            Click(_menu.ResumeButton);
            Click(_menu.SettingsButton);
            Click(_menu.ExitButton);
            Assert.That(_handler.ResumeCount + _handler.OpenSettingsCount + _handler.ExitCount, Is.EqualTo(0));
            Assert.That(_audio.Played, Is.Empty);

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
                var texts = button.GetComponentsInChildren<TMP_Text>(true);
                Assert.That(texts, Has.Length.EqualTo(1), button.name + " の文字");
                foreach (var text in texts)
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
            MenuCardDisplay card = null, string reactionId = null, float? reactionQuality = null,
            float thermometerMin = 0f, float thermometerMax = 200f, bool showMixedBug = false)
        {
            return new HudDisplay(remainingTicks, score, temperature, thermometerMin, thermometerMax, band, bandMin, bandMax, face,
                setPower, effectivePower, weakened, flameStage, burnMark, card, card != null, 0, 1, reactionId, reactionQuality, showMixedBug);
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
            public readonly Subject<GameEvent> Events = new Subject<GameEvent>();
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
                Events.Dispose();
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
        // World は HudViewRegistration が加熱の有無（Order.Heating）を読むために購読する。この確認では World を使わないので、空のまま流す
        sealed class SpeechOutput : IGameOutput, IDisposable
        {
            public SpeechOutput(Observable<GameEvent> events, ReadOnlyReactiveProperty<WorldState> world)
            {
                Events = events;
                World = world;
            }

            public Observable<GameEvent> Events { get; }
            // 開始の合図（W56）が購読する
            public ReadOnlyReactiveProperty<WorldState> World { get; }
            public void Dispose() { }
            public ReadOnlyReactiveProperty<GameStatus> Status => throw new NotSupportedException();
        }

        static PresentationCatalog Catalog()
        {
            var rules = new GameRules(180 * GameRules.TicksPerSecond, "none", 16, 6);
            return new PresentationCatalog(
                new StageVisualRule(rules, new Vector2F(0, 0), new Vector2F(16, 0), new Vector2F(13.6f, 3.6f),
                    new Vector2F(2.4f, 3.6f), new Vec2(8, 3), 0.35f, 3),
                HudPresenterTests.Rules(),
                new Dictionary<string, SlotVisual>(), new Dictionary<string, string>(),
                new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<string>>
                {
                    [GameLineKeys.PotDone] = new[] { "カタログの完成台詞" },
                    [GameLineKeys.PotBurnWarning] = new[] { "カタログの警告台詞" },
                    [GameLineKeys.PotFailed] = new[] { "カタログの失敗台詞" }
                });
        }

        Scene _previous;
        Scene _scene;
        // 代役と Scope は TearDown で片付ける。破棄の対象はリストと GameObject で持つ
        readonly List<IDisposable> _disposables = new List<IDisposable>();
        GameObject _scopeObject;
        HudView _hud;
        PauseMenuView _menu;

        // assert が失敗しても、作ったシーンと Scope を後のテストに残さない
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_scopeObject != null)
            {
                Object.Destroy(_scopeObject);
            }
            if (_hud != null)
            {
                Object.Destroy(_hud.gameObject);
            }
            if (_menu != null)
            {
                Object.Destroy(_menu.gameObject);
            }
            foreach (var disposable in _disposables)
            {
                disposable.Dispose();
            }
            _disposables.Clear();
            if (_previous.IsValid())
            {
                SceneManager.SetActiveScene(_previous);
            }
            if (_scene.IsValid() && _scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        T Resolve<T>()
        {
            return _scopeObject.GetComponent<LifetimeScope>().Container.Resolve<T>();
        }

        [UnityTest]
        public IEnumerator RegisterHudViewでシーンのViewとPresenterが組み上がり_Scopeの破棄で購読を解除する()
        {
            // ほかのテストが読み込んだシーンの HUD を拾わないよう、空のシーンで確かめる
            _previous = SceneManager.GetActiveScene();
            _scene = SceneManager.CreateScene("HudViewRegistrationTests");
            SceneManager.SetActiveScene(_scene);
            var handler = new HudPresenterTests.StubHudHandler(HudPresenterTests.Display(score: 7));
            _disposables.Add(handler);
            var images = new StubSprites();
            _disposables.Add(images);
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _menu = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
            handler.MenuOpenValue.Value = true;
            // 開店済みで営業中の状態
            var world = new ReactiveProperty<WorldState>(new WorldState(GameStatus.Running,
                new GameStatistics(0, 0, 0, null, 0), 1, default, default, default, default, Array.Empty<HazardState>()));
            _disposables.Add(world);
            _scopeObject = LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance<IHudHandler>(handler);
                builder.RegisterInstance<IUiTextReader>(new PauseMenuTexts());
                builder.RegisterInstance<ISpriteResolver>(images);
                builder.RegisterInstance<IAudioPlayer>(new RecordingSePlayer());
                builder.RegisterInstance<IGameOutput>(new SpeechOutput(handler.Events, world));
                builder.RegisterInstance(Catalog());
                builder.RegisterHudView();
            }).gameObject;
            yield return null;

            Assert.That(Resolve<HudView>(), Is.SameAs(_hud));
            Assert.That(Resolve<PauseMenuView>(), Is.SameAs(_menu));
            Assert.That(Resolve<HudPresenter>(), Is.Not.Null);
            Assert.That(Resolve<EndSignalView>(), Is.SameAs(_hud.GetComponentInChildren<EndSignalView>()));
            Assert.That(Resolve<EndSignalPresenter>(), Is.Not.Null);
            Assert.That(Resolve<PauseMenuPresenter>(), Is.Not.Null);
            Assert.That(_hud.ScoreText.text, Is.EqualTo("7"), "Initialize で購読を始める");
            handler.Events.OnNext(new DishCompleted(8, "rice", default));
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("カタログの完成台詞"));
            handler.HudValue.Value = HudPresenterTests.Display(score: 7, face: PotFace.NearBurnWarning);
            Assert.That(_hud.SpeechBubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("カタログの警告台詞"));
            Assert.That(_menu.IsVisible, Is.True);

            Object.Destroy(_scopeObject);
            yield return null;

            handler.HudValue.Value = HudPresenterTests.Display(score: 99);
            handler.Events.OnNext(new DishCompleted(10, "rice", default));
            Assert.That(_hud.SpeechBubble.activeSelf, Is.False);
            handler.MenuOpenValue.Value = false;
            yield return null;
            Assert.That(_hud.ScoreText.text, Is.EqualTo("7"), "Scope の破棄で購読を解除する");
            Assert.That(_menu.IsVisible, Is.True);
        }
    }
}
#endif
