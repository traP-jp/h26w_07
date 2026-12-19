#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Settings;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.UIElements;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W45：本番の Game.unity が、B10 の仮の部品ではなく実経路で組み上がり、画面を操作できること。
    // 保存された内容の検査は EditMode の GameSceneLayoutTests。
    public sealed class GameSceneTests
    {
        GameLifetimeScope _scope;
        Camera _measure;
        RenderTexture _screen;

        IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return GameSceneSteps.WaitForGame();
            _scope = Object.FindFirstObjectByType<GameLifetimeScope>();
        }

        T Get<T>() => _scope.Container.Resolve<T>();

        // 後のテストに本番シーンの営業と画面を残さない
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var empty = SceneManager.CreateScene("GameSceneTests.Empty");
            var game = SceneManager.GetSceneByName("Game");
            SceneManager.SetActiveScene(empty);
            if (game.IsValid() && game.isLoaded) yield return SceneManager.UnloadSceneAsync(game);
            if (_screen == null) yield break;
            _screen.Release();
            Object.Destroy(_screen);
            _screen = null;
        }

        [UnityTest]
        public IEnumerator W45_05_本番シーンは実経路で組み上がり配置と判定形状が渡る()
        {
            yield return LoadGame();
            var scene = _scope.gameObject.scene;

            Assert.That(Get<IGameControl>(), Is.SameAs(Get<FixedTickDriver>()));
            Assert.That(Get<ISettingsScreen>(), Is.SameAs(Get<ISettingsHandler>()));
            var board = Get<BoardView>();
            var hud = Get<HudView>();
            var menu = Get<PauseMenuView>();
            var settings = Get<SettingsView>();
            foreach (var view in new Component[] { board, hud, menu, settings })
                Assert.That(view.gameObject.scene, Is.EqualTo(scene), view.name);
            Assert.That(Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                Is.Empty, "B10 の仮画面が残っていない");

            var stage = _scope.GetComponent<StageLayout>();
            Assert.That(stage != null, Is.True);
            var layout = Get<LayoutRule>();
            Assert.That(layout.Ports, Is.EqualTo(stage.Ports.Select(StageLayout.ToVec2)));
            Assert.That(layout.MovableArea, Is.EqualTo(stage.MovableArea.Select(StageLayout.ToVec2)));
            Assert.That(layout.Spawns[SpawnIds.Pot], Is.EqualTo(StageLayout.ToVec2(stage.PotSpawn)));
            Assert.That(layout.Spawns[SpawnIds.Fire], Is.EqualTo(StageLayout.ToVec2(stage.FireSpawn)));

            HitShape InScene(string name) => scene.GetRootGameObjects().Single(go => go.name == name)
                .GetComponent<HitShapeAuthoring>().ToShape();
            HitShape InPrefab(string name) => AssetDatabase
                .LoadAssetAtPath<GameObject>($"Assets/Prefabs/Game/{name}.prefab")
                .GetComponent<HitShapeAuthoring>().ToShape();
            var shapes = Get<HitShapeSet>();
            AssertSameShape(shapes.Pot, InScene("Pot"), "鍋");
            AssertSameShape(shapes.Fire, InScene("Fire"), "火");
            AssertSameShape(shapes.Bug, InPrefab("Bug"), "虫");
            AssertSameShape(shapes.Ice, InPrefab("Ice"), "氷");
            AssertSameShape(shapes.Oil, InPrefab("Oil"), "油");
            AssertSameShape(shapes.Port, stage.PortShape.ToShape(), "受け渡し口");

            Assert.That(Camera.main != null, Is.True);
            foreach (var canvas in new[] { hud.Canvas, menu.Canvas, settings.GetComponent<Canvas>() })
                Assert.That(canvas.worldCamera, Is.SameAs(Camera.main), canvas.name);

            Assert.That(Get<BoardPresenter>().TryGetView("pot", out _), Is.True);
            var field = board.FixedViews.Single(view => view.SlotId == GameSlotIds.Board);
            var art = field.transform.Find($"{EntityView.VisualName}/{EntityView.ArtName}");
            Assert.That(art != null, Is.True, "調理台の絵が表示されている");
            Assert.That(art.GetComponent<SpriteRenderer>().sprite != null, Is.True, "調理台の絵が表示されている");
        }

        [UnityTest]
        public IEnumerator W45_06_停止メニューと設定のボタンを画面上で押せる()
        {
            yield return LoadGame();
            var events = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(events, Has.Length.EqualTo(1));
            var module = events[0].GetComponent<InputSystemUIInputModule>();
            Assert.That(module != null, Is.True);
            Assert.That(module.actionsAsset != null, Is.True);
            // 下の操作はクリックの処理を直接呼ぶので、実際のマウスに必要な設定はここで確かめる
            Assert.That(module.point != null, Is.True, "マウスの位置のアクションが未設定");
            Assert.That(module.leftClick != null, Is.True, "左クリックのアクションが未設定");

            var output = Get<IGameOutput>();
            var menu = Get<PauseMenuView>();
            var screen = Get<ISettingsScreen>();
            yield return GameSceneSteps.OpenPauseMenu(_scope.Container);
            GameSceneSteps.ClickAtCenter(menu.SettingsButton);
            Assert.That(screen.IsOpen.CurrentValue, Is.True);
            Assert.That(menu.ResumeButton.interactable, Is.False);
            yield return null;
            GameSceneSteps.ClickAtCenter(GameSceneSteps.SettingsButton(_scope.Container, "Close"));
            Assert.That(screen.IsOpen.CurrentValue, Is.False);
            Assert.That(menu.IsVisible && menu.ResumeButton.IsInteractable(), Is.True);
            yield return null;

            long ticks = output.World.CurrentValue.Statistics.PlayedTicks;
            GameSceneSteps.ClickAtCenter(menu.ResumeButton);
            yield return GameSceneSteps.WaitUntil(() => output.Status.CurrentValue == GameStatus.Running &&
                output.World.CurrentValue.Statistics.PlayedTicks > ticks, "営業が再開しません。");
            Assert.That(menu.IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator W45_07_注文カードは6か所の受け渡し口と矢印を隠さない()
        {
            yield return LoadGameAt4K();
            var card = ScreenRect((RectTransform)Get<HudView>().Card.transform);
            var presenter = Get<BoardPresenter>();
            var ports = Get<LayoutRule>().Ports;
            Assert.That(ports, Has.Count.EqualTo(6));

            // 6か所の箱と、各口を指定した場合の▼の範囲を測る。
            var hidden = new List<string>();
            for (int i = 0; i < ports.Count; i++)
            {
                Assert.That(presenter.TryGetView("port." + i, out var port), Is.True, $"口{i}");
                var logical = new Vector2(ports[i].X, ports[i].Z);
                var area = ArtOnBoard(GameSlotIds.Port, logical, port.transform.position);
                if (area.Overlaps(card)) hidden.Add($"口{i} {area}");
                // ▼は跳ね上がって大きくなる動きの間も、カードの裏に入らない
                var arrow = ArrowOnBoard(logical, port.transform.position);
                if (arrow.Overlaps(card)) hidden.Add($"口{i}の▼ {arrow}");
            }
            Assert.That(hidden, Is.Empty, $"注文カード {card} に隠れる口");
        }

        [UnityTest]
        public IEnumerator W48_左の受け取り口の絵だけが接地点を軸に左右反転する()
        {
            yield return LoadGame();
            var presenter = Get<BoardPresenter>();
            var ports = Get<LayoutRule>().Ports;
            var catalog = Get<PresentationCatalog>();
            var pivot = catalog.Slots[GameSlotIds.Port].Pivot;
            var projection = new StageProjection(catalog.Stage);
            Assert.That(ports, Has.Count.EqualTo(6));
            for (int i = 0; i < ports.Count; i++)
            {
                Assert.That(presenter.TryGetView("port." + i, out var port), Is.True, $"口{i}");
                var art = port.transform.Find($"{EntityView.VisualName}/{EntityView.ArtName}");
                // 画像の右と上が画面でどちらを向くかで、裏返しを見分ける
                Vector2 right = art.TransformVector(Vector3.right), up = art.TransformVector(Vector3.up);
                Assert.That(Mathf.Sign(right.x * up.y - right.y * up.x), Is.EqualTo(i < 3 ? -1f : 1f), $"口{i} の裏返し");
                Assert.That(up.y, Is.Positive, $"口{i} は上下には裏返らない");
                // 人間の口の絵は最初から斜めの立体なので、置いた場所の傾き・せん断はかけない
                Assert.That(right.y, Is.EqualTo(0f).Within(1e-4f), $"口{i} 横軸は水平");
                Assert.That(up.x, Is.EqualTo(0f).Within(1e-4f), $"口{i} 縦軸は垂直");
                Assert.That(Mathf.Abs(right.x), Is.EqualTo(up.y).Within(1e-4f), $"口{i} 縦横の倍率");

                var bounds = art.GetComponent<SpriteRenderer>().sprite.bounds;
                var ground = art.TransformPoint(bounds.min + Vector3.Scale(bounds.size, new Vector3(pivot.X, pivot.Y)));
                var foot = projection.ToWorld(new Vector2(ports[i].X, ports[i].Z));
                Assert.That(Vector2.Distance(ground, foot), Is.LessThan(1e-3f), $"口{i} の接地点は動かない");
            }
        }

        // テストからは Tick も Advance も呼ばず、VContainer の更新と、実際の停止・再開の経路だけで確かめる
        [UnityTest]
        public IEnumerator W48_指定口の矢印は本番の更新で動き_停止メニューの間は止まり_再開すると動く()
        {
            yield return LoadGame();
            var presenter = Get<BoardPresenter>();
            string key = null;
            yield return GameSceneSteps.WaitUntil(
                () => (key = presenter.Keys.FirstOrDefault(k => k.EndsWith(".marker", System.StringComparison.Ordinal))) != null,
                "注文が届いても、指定口に▼が出ません。");

            (Vector3 position, Vector3 scale) Pose()
            {
                Assert.That(presenter.TryGetView(key, out var view), Is.True, key);
                var art = view.transform.Find($"{EntityView.VisualName}/{EntityView.ArtName}");
                return (art.position, art.lossyScale);
            }
            bool Moved((Vector3 position, Vector3 scale) from)
            {
                var now = Pose();
                return Vector3.Distance(now.position, from.position) > 0.01f || Vector3.Distance(now.scale, from.scale) > 0.01f;
            }

            var start = Pose();
            yield return GameSceneSteps.WaitUntil(() => Moved(start), $"{key} が動きません。");

            yield return GameSceneSteps.OpenPauseMenu(_scope.Container);
            var paused = Pose();
            // ▼は周期 0.9 秒のうち 0.576 秒は元の姿勢で止まっているので、1周期より長く見る
            for (float waited = 0; waited < 1.2f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
                Assert.That(Moved(paused), Is.False, $"停止メニューを開いて {waited} 秒後に {key} が動いた");
            }

            GameSceneSteps.ClickAtCenter(Get<PauseMenuView>().ResumeButton);
            yield return GameSceneSteps.WaitUntil(() => Moved(paused), $"再開しても {key} が動きません。");
        }

        // 受け取り口に寄せた鍋は、絵の上の端がカードの裏に入ることを許しているので、納品口だけを確かめる
        [UnityTest]
        public IEnumerator W45_07_注文カードは納品口に触れた鍋を隠さない()
        {
            yield return LoadGameAt4K();
            var card = ScreenRect((RectTransform)Get<HudView>().Card.transform);
            var ports = Get<LayoutRule>().Ports;
            Assert.That(ports, Has.Count.EqualTo(6)); // 後半の3つが右の納品口
            var shapes = Get<HitShapeSet>();
            var projection = new StageProjection(Get<PresentationCatalog>().Stage);
            // 鍋が左から近づいて口に触れ始める、口から鍋までの距離
            float reach = shapes.Pot.Outline().Max(point => point.X) - shapes.Port.Outline().Min(point => point.X);
            Assert.That(reach, Is.Positive);

            var hidden = new List<string>();
            for (int i = 3; i < ports.Count; i++)
            {
                var logical = new Vector2(ports[i].X - reach, ports[i].Z);
                var area = ArtOnBoard(GameSlotIds.Pot, logical, projection.ToWorld(logical));
                if (area.Overlaps(card)) hidden.Add($"口{i}の鍋 {area}");
            }
            Assert.That(hidden, Is.Empty, $"注文カード {card} に隠れる鍋");
        }

        [UnityTest]
        public IEnumerator W45_07_注文カードは画面に収まり他のHUDの部品と重ならない()
        {
            yield return LoadGameAt4K();
            var hud = Get<HudView>();
            var cardTransform = hud.Card.transform;
            var card = ScreenRect((RectTransform)cardTransform);
            Assert.That(Contains(new Rect(0, 0, _screen.width, _screen.height), card), Is.True, $"画面の外に出ている: {card}");

            // 吹き出し・警告・客の反応のように、今は隠れている部品も含める
            var others = hud.Canvas.GetComponentsInChildren<Graphic>(true)
                .Where(graphic => !graphic.transform.IsChildOf(cardTransform)).ToArray();
            foreach (var part in new Component[]
            {
                hud.RemainingTimeText, hud.ScoreText, hud.TemperatureText, hud.SetPowerText, hud.FaceImage, hud.ReactionImage
            })
                Assert.That(others, Does.Contain(part), part.name);
            Assert.That(others.Where(graphic => ScreenRect(graphic.rectTransform).Overlaps(card))
                .Select(graphic => $"{graphic.name} {ScreenRect(graphic.rectTransform)}"), Is.Empty, $"注文カード {card} と重なる部品");
        }

        // 吹き出しは倍率を掛けて右上の客欄より大きく出る。出る動き（行き過ぎ・沈み・揺れ・キラキラ）の間も、
        // 画面からはみ出さず、注文カード・時計・得点・6か所の受け渡し口（と▼）に重ならない。1フレームの中で全部測る
        [UnityTest]
        public IEnumerator W48_客の反応の吹き出しは3840x2160で既定の倍率なら画面に収まり他のHUDと受け渡し口に重ならない()
        {
            yield return LoadGameAt(3840, 2160);
            AssertReactionFits(Get<HudView>().ReactionScale, 1f);
        }

        [UnityTest]
        public IEnumerator W48_客の反応の吹き出しは1920x1080でも画面に収まり他のHUDと受け渡し口に重ならない()
        {
            yield return LoadGameAt(1920, 1080);
            AssertReactionFits(Get<HudView>().ReactionScale);
        }

        void AssertReactionFits(params float[] scales)
        {
            var hud = Get<HudView>();
            var shipped = hud.ReactionScale;
            var screen = new Rect(0, 0, _screen.width, _screen.height);
            var others = new List<(string name, Rect area)>
            {
                ("注文カード", ScreenRect((RectTransform)hud.Card.transform)),
                ("時計", ScreenRect(hud.RemainingTimeText.rectTransform)),
                ("得点", ScreenRect(hud.ScoreText.rectTransform)),
            };
            var presenter = Get<BoardPresenter>();
            var ports = Get<LayoutRule>().Ports;
            Assert.That(ports, Has.Count.EqualTo(6));
            for (int i = 0; i < ports.Count; i++)
            {
                Assert.That(presenter.TryGetView("port." + i, out var port), Is.True, $"口{i}");
                var logical = new Vector2(ports[i].X, ports[i].Z);
                others.Add(($"口{i}", ArtOnBoard(GameSlotIds.Port, logical, port.transform.position)));
                others.Add(($"口{i}の▼", ArrowOnBoard(logical, port.transform.position)));
            }

            var problems = new List<string>();
            foreach (var scale in scales)
            {
                hud.SetReactionScale(scale);
                foreach (var kind in new[] { ReactionKind.Great, ReactionKind.Good, ReactionKind.Meh, ReactionKind.Angry })
                {
                    hud.HideReaction();
                    hud.ShowReaction(null, "70%", kind == ReactionKind.Angry, null, 60, kind);
                    var graphics = hud.Reaction.GetComponentsInChildren<Graphic>(true);
                    // 出る間と、落ち着いた後の全部の姿を合わせた範囲
                    var union = Rect.zero;
                    for (int step = 0; step <= 70; step++)
                    {
                        foreach (var graphic in graphics)
                        {
                            var area = ScreenRect(graphic.rectTransform);
                            union = union == Rect.zero ? area : Rect.MinMaxRect(Mathf.Min(union.xMin, area.xMin),
                                Mathf.Min(union.yMin, area.yMin), Mathf.Max(union.xMax, area.xMax), Mathf.Max(union.yMax, area.yMax));
                        }
                        hud.Advance(0.01f);
                    }
                    var label = $"{scale} 倍の{kind}";
                    if (!Contains(screen, union)) problems.Add($"{label}: 画面 {screen} の外に出る {union}");
                    foreach (var (name, area) in others)
                        if (union.Overlaps(area)) problems.Add($"{label}: {name} {area} と重なる {union}");
                }
            }
            hud.HideReaction();
            hud.SetReactionScale(shipped);
            Assert.That(problems, Is.Empty);
        }

        [UnityTest]
        public IEnumerator W48_本番の営業では加熱の有無がWorldのOrderから渡る()
        {
            yield return LoadGame();
            var received = new List<bool>();
            using var subscription = Get<HeatingSource>().Heating.Subscribe(received.Add);
            Assert.That(received, Has.Count.EqualTo(1), "購読した時点の値が届く");
            Assert.That(received[0], Is.EqualTo(Get<IGameOutput>().World.CurrentValue.Order.Heating));
        }

        [UnityTest]
        public IEnumerator W45_07_どの料理の名前と工程と残り時間も注文カードに収まる()
        {
            yield return LoadGameAt4K();
            var hud = Get<HudView>();
            var names = Get<PresentationCatalog>().Names;
            var cardTransform = hud.Card.transform;
            var problems = new List<string>();
            // HudPresenter が次のフレームで書き換えるので、1フレームの中で全部の料理を測る
            foreach (var dish in Get<IGameRulesProvider>().GetRules().Dishes.Values)
            {
                hud.ShowCard(names[dish.Id]);
                hud.ShowDishRemaining((dish.TimeLimitTicks / GameRules.TicksPerSecond).ToString());
                var rows = hud.SetRowCount(dish.Steps.Count);
                for (int i = 0; i < rows.Count; i++)
                {
                    rows[i].Show(names[$"{dish.Id}.{dish.Steps[i].Id}"], Get<ISpriteResolver>().GetSprite(GameSlotIds.HeatHigh), 1f, true);
                    rows[i].SetCookEffects(i == rows.Count - 1, false, i == rows.Count - 1); // 光と煙は最後の工程だけ
                }
                Canvas.ForceUpdateCanvases();

                var card = ScreenRect((RectTransform)cardTransform);
                var measured = 0;
                foreach (var graphic in hud.Card.GetComponentsInChildren<Graphic>())
                {
                    var rect = ScreenRect(graphic.rectTransform);
                    if (!Contains(card, rect)) problems.Add($"{dish.Id}: {graphic.name} {rect} がカード {card} の外");
                    if (!(graphic is TMP_Text text)) continue;
                    measured++;
                    if (text.preferredWidth > text.rectTransform.rect.width || text.preferredHeight > text.rectTransform.rect.height)
                        problems.Add($"{dish.Id}: 「{text.text}」が {text.name} の枠に入らない");
                }
                Assert.That(measured, Is.EqualTo(2 + rows.Count), $"{dish.Id}: 測った文字（料理名・残り時間・工程名）の数");
                var areas = rows.SelectMany(row => new[] { row.NameText.rectTransform, row.Bar })
                    .Append(hud.DishNameText.rectTransform).Append(hud.DishRemainingText.rectTransform).ToArray();
                for (int i = 0; i < areas.Length; i++)
                for (int j = i + 1; j < areas.Length; j++)
                    if (ScreenRect(areas[i]).Overlaps(ScreenRect(areas[j])))
                        problems.Add($"{dish.Id}: {areas[i].name} と {areas[j].name} が重なる");
            }
            Assert.That(problems, Is.Empty);
        }

        // バッチ実行時の画面は 16:9 と限らないので、HUD の基準解像度と同じ大きさの描画先で配置する。
        // -nographics では描画先付きのカメラで描くと Unity が落ちるため、本番のカメラを写した、描画しないカメラで測る
        IEnumerator LoadGameAt4K() => LoadGameAt(3840, 2160);

        // HUD は 3840×2160 を基準に、描画先の幅に合わせて縮む（1920×1080 なら半分）
        IEnumerator LoadGameAt(int width, int height)
        {
            yield return LoadGame();
            _screen = new RenderTexture(width, height, 0);
            _measure = new GameObject("W45_07.Measure", typeof(Camera)).GetComponent<Camera>();
            _measure.CopyFrom(Camera.main);
            _measure.enabled = false;
            _measure.targetTexture = _screen;
            _measure.rect = new Rect(0, 0, 1, 1); // 写した元の画面の黒帯を除く
            Get<HudView>().Canvas.worldCamera = _measure;
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(Get<HudView>().Canvas.scaleFactor, Is.EqualTo(width / 3840f).Within(0.001f), $"HUD が {width}×{height} で配置されている");
        }

        // BoardPresenter と同じ手順でスロットの絵を足元 foot（論理座標 logical を投影した点）に置き、画面での範囲を測る
        Rect ArtOnBoard(string slotId, Vector2 logical, Vector3 foot)
        {
            var board = Get<BoardView>();
            var catalog = Get<PresentationCatalog>();
            var slot = catalog.Slots[slotId];
            var projection = new StageProjection(catalog.Stage);
            var view = board.CreateEntity("W45_07." + slotId);
            view.Show(new EntityVisual(Get<ISpriteResolver>().GetSprite(slotId), slot.Scale,
                new Vector2(slot.Pivot.X, slot.Pivot.Y), slot.Elevation, SortingLayers.ForSlot(slotId), Color.white));
            view.transform.position = foot;
            view.SetDistortion(projection.Distortion(slotId, logical)); // 左の口は左右反転する
            var bounds = view.transform.Find($"{EntityView.VisualName}/{EntityView.ArtName}")
                .GetComponent<SpriteRenderer>().bounds;
            var area = ScreenRect(bounds.min, bounds.max);
            Assert.That(area.width * area.height, Is.Positive, $"{slotId} の絵の大きさ");
            board.Release(view);
            return area;
        }

        // 口の▼のパンチの動き（跳ね上がる最初から元に戻るまで）で絵が占める範囲の和。ArtOnBoard と同じく絵の四角で測る
        Rect ArrowOnBoard(Vector2 logical, Vector3 foot)
        {
            var board = Get<BoardView>();
            var catalog = Get<PresentationCatalog>();
            var projection = new StageProjection(catalog.Stage);
            var left = projection.IsLeftHalf(logical);
            var slotId = left ? GameSlotIds.PortMarkerLeft : GameSlotIds.PortMarker;
            var slot = catalog.Slots[slotId];
            var sprite = Get<ISpriteResolver>().GetSprite(slotId);
            var view = board.CreateEntity("W45_07." + slotId);
            view.Show(new EntityVisual(sprite, slot.Scale, new Vector2(slot.Pivot.X, slot.Pivot.Y), slot.Elevation,
                SortingLayers.ForSlot(slotId), Color.white));
            var depth = projection.Distortion(slotId, logical);
            var unitsPerPixel = slot.Scale / sprite.pixelsPerUnit;
            var axisOffset = Vector2.Scale(PortMarkerMotion.AxisUv(left) - new Vector2(slot.Pivot.X, slot.Pivot.Y),
                sprite.rect.size) * unitsPerPixel;
            var union = Rect.zero;
            for (float seconds = 0f; seconds < PortMarkerMotion.SettleSeconds + 0.001f; seconds += 0.018f)
            {
                var placement = PortMarkerMotion.Place(PortMarkerMotion.Evaluate(seconds), depth, axisOffset, unitsPerPixel);
                view.transform.position = foot + (Vector3)placement.FootShift;
                view.SetDistortion(placement.Distortion);
                var bounds = view.transform.Find($"{EntityView.VisualName}/{EntityView.ArtName}")
                    .GetComponent<SpriteRenderer>().bounds;
                var area = ScreenRect(bounds.min, bounds.max);
                union = union == Rect.zero ? area : Rect.MinMaxRect(Mathf.Min(union.xMin, area.xMin), Mathf.Min(union.yMin, area.yMin),
                    Mathf.Max(union.xMax, area.xMax), Mathf.Max(union.yMax, area.yMax));
            }
            board.Release(view);
            return union;
        }

        Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return ScreenRect(corners[0], corners[2]);
        }

        Rect ScreenRect(Vector3 min, Vector3 max)
        {
            Vector2 a = _measure.WorldToScreenPoint(min), b = _measure.WorldToScreenPoint(max);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        static bool Contains(Rect outer, Rect inner)
        {
            const float tolerance = 0.5f; // 座標の変換の丸め
            return inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance &&
                   inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;
        }

        static void AssertSameShape(HitShape actual, HitShape expected, string label)
        {
            Assert.That(actual.Type, Is.EqualTo(expected.Type), label);
            Assert.That(actual.Radius, Is.EqualTo(expected.Radius), label);
            Assert.That(actual.Size, Is.EqualTo(expected.Size), label);
            Assert.That(actual.Offset, Is.EqualTo(expected.Offset), label);
        }
    }
}
#endif
