using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.EditMode
{
    // W45：本番の Game.unity と虫・氷・油のプレハブに、保存された内容を確かめる。組み立てと操作は PlayMode の GameSceneTests。
    // 配置の数値は W36（#76）で調整するので、ここでは固定しない。
    public sealed class GameSceneLayoutTests
    {
        const string ScenePath = "Assets/Scenes/Game.unity";
        const string BugPath = "Assets/Prefabs/Game/Bug.prefab";
        const string IcePath = "Assets/Prefabs/Game/Ice.prefab";
        const string OilPath = "Assets/Prefabs/Game/Oil.prefab";

        // ルートの Transform の上書きのうち、許可する項目。シーン所有者が決めてよいのは位置・親・シーンの中の参照の接続だけ（team-development.md 6.1）。
        // 倍率・大きさ・アンカー・Pivot・回転も例外として許可するのは、ルートの Canvas が自動で決め、Unity が必ず上書きとして保存するため。
        // 手で値を書いても、シーンを開くと Canvas が決めた値に戻り、表示には効かない
        static readonly string[] AllowedRootTransformOverrides =
        {
            "m_LocalPosition", "m_LocalRotation", "m_LocalEulerAnglesHint", "m_LocalScale", "m_Pivot",
            "m_AnchorMin", "m_AnchorMax", "m_AnchoredPosition", "m_SizeDelta"
        };

        Scene _scene;

        [SetUp]
        public void SetUp() => _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        [TearDown]
        public void TearDown() => EditorSceneManager.CloseScene(_scene, true);

        [Test]
        public void W45_01_本番シーンの配置は調理台に収まり左右3口ずつある()
        {
            var stage = Only<StageLayout>();
            Assert.That(stage.GetComponent<GameLifetimeScope>() != null, Is.True,
                "StageLayout は GameLifetimeScope と同じ GameObject に置く");

            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            var rules = new GameContent(data, "normal").GetRules();
            var layout = stage.ToRule();
            Assert.That(layout.FindProblems(rules.BoardWidth, rules.BoardDepth), Is.Empty);

            // 口番号はこの一覧の添字。前半が左の受け取り口、後半が右の納品口で、各側は奥・中央・手前の順（D09 1章）
            Assert.That(layout.Ports, Has.Count.EqualTo(6));
            var left = layout.Ports.Take(3).ToArray();
            var right = layout.Ports.Skip(3).ToArray();
            Assert.That(left.Select(port => port.X), Is.All.LessThan(rules.BoardWidth / 2), "前半は左の受け取り口");
            Assert.That(right.Select(port => port.X), Is.All.GreaterThan(rules.BoardWidth / 2), "後半は右の納品口");
            foreach (var (side, ports) in new[] { ("左", left), ("右", right) })
            {
                Assert.That(ports.Select(port => port.Z), Is.Ordered.Descending, $"{side}は奥・中央・手前の順");
                Assert.That(ports.Select(port => port.Z), Is.Unique, $"{side}の口の列が重なっていない");
            }
        }

        [Test]
        public void W45_02_鍋と火はシーンに_虫と氷と油はプレハブに判定形状を持つ()
        {
            var stage = Only<StageLayout>();
            using var serialized = new SerializedObject(stage);
            HitShapeAuthoring Reference(string name)
            {
                var value = serialized.FindProperty(name).objectReferenceValue as HitShapeAuthoring;
                Assert.That(value != null, Is.True, $"StageLayout の {name} が未設定");
                return value;
            }

            foreach (var (field, objectName) in new[] { ("pot", "Pot"), ("fire", "Fire") })
            {
                var shape = Reference(field);
                Assert.That(shape.gameObject.scene, Is.EqualTo(_scene), field);
                Assert.That(shape.name, Is.EqualTo(objectName));
            }

            var shapes = stage.ToShapeSet();
            foreach (var (field, path, actual) in new[]
            {
                ("bugPrefab", BugPath, shapes.Bug), ("icePrefab", IcePath, shapes.Ice), ("oilPrefab", OilPath, shapes.Oil)
            })
            {
                Assert.That(AssetDatabase.GetAssetPath(Reference(field)), Is.EqualTo(path), field);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab.transform.childCount, Is.Zero, path);
                // 絵と輪郭を見比べる EntityView は、判定の部品と同じ GameObject に足してよい（content-editor.md 13.3）
                Assert.That(prefab.GetComponents<Component>().Select(c => c.GetType()).Where(t => t != typeof(EntityView)),
                    Is.EquivalentTo(new[] { typeof(Transform), typeof(HitShapeAuthoring) }), path);
                var expected = prefab.GetComponent<HitShapeAuthoring>().ToShape();
                Assert.That(actual.Type, Is.EqualTo(expected.Type), path);
                Assert.That(actual.Radius, Is.EqualTo(expected.Radius), path);
                Assert.That(actual.Size, Is.EqualTo(expected.Size), path);
                Assert.That(actual.Offset, Is.EqualTo(expected.Offset), path);
            }
        }

        // 本番の大きさは W36 で同じになってもよいので、入れ替わりは大きさを変えたテスト用の配置で確かめる
        [Test]
        public void W45_02_配置が渡す判定形状は部品どうしで入れ替わらない()
        {
            var created = new List<GameObject>();
            T Create<T>(string name) where T : Component
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave, typeof(T));
                created.Add(go);
                return go.GetComponent<T>();
            }

            try
            {
                var stage = Create<StageLayout>("StageLayout");
                stage.PortShape = new HitShapeData { radius = 0.5f };
                using (var serialized = new SerializedObject(stage))
                {
                    foreach (var (field, radius) in new[]
                    {
                        ("pot", 0.1f), ("fire", 0.2f), ("bugPrefab", 0.3f), ("icePrefab", 0.4f), ("oilPrefab", 0.6f)
                    })
                    {
                        var shape = Create<HitShapeAuthoring>(field);
                        shape.Shape = new HitShapeData { radius = radius };
                        serialized.FindProperty(field).objectReferenceValue = shape;
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                var shapes = stage.ToShapeSet();
                Assert.That(shapes.Pot.Radius, Is.EqualTo(0.1f), "鍋");
                Assert.That(shapes.Fire.Radius, Is.EqualTo(0.2f), "火");
                Assert.That(shapes.Bug.Radius, Is.EqualTo(0.3f), "虫");
                Assert.That(shapes.Ice.Radius, Is.EqualTo(0.4f), "氷");
                Assert.That(shapes.Oil.Radius, Is.EqualTo(0.6f), "油");
                Assert.That(shapes.Port.Radius, Is.EqualTo(0.5f), "受け渡し口");
            }
            finally
            {
                foreach (var go in created) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [TestCase("icePrefab", "氷のプレハブ", "油のプレハブ")]
        [TestCase("oilPrefab", "油のプレハブ", "氷のプレハブ")]
        [Description("W45-02")]
        public void W54_氷か油のプレハブが未設定ならどちらかが分かるエラーになる(string missing, string label, string other)
        {
            var created = new List<GameObject>();
            T Create<T>(string name) where T : Component
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave, typeof(T));
                created.Add(go);
                return go.GetComponent<T>();
            }

            try
            {
                var stage = Create<StageLayout>("StageLayout");
                using (var serialized = new SerializedObject(stage))
                {
                    foreach (var field in new[] { "pot", "fire", "bugPrefab", "icePrefab", "oilPrefab" })
                        serialized.FindProperty(field).objectReferenceValue =
                            field == missing ? null : Create<HitShapeAuthoring>(field);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                var error = Assert.Throws<System.InvalidOperationException>(() => stage.ToShapeSet());
                Assert.That(error.Message, Does.Contain(label));
                Assert.That(error.Message, Does.Not.Contain(other));
            }
            finally
            {
                foreach (var go in created) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void W45_03_画面の部品は一つずつでプレハブの値を上書きしない()
        {
            Only<BoardView>();
            Only<FieldAuthoring>();
            Only<LifetimeScope>();
            Assert.That(All<Camera>().Count(c => c.CompareTag("MainCamera")), Is.EqualTo(1));

            foreach (var (view, path) in new (Component, string)[]
            {
                (Only<HudView>(), "Assets/Prefabs/Game/Hud.prefab"),
                (Only<PauseMenuView>(), "Assets/Prefabs/Game/PauseMenu.prefab"),
                (Only<SettingsView>(), "Assets/Prefabs/Resources/SettingsView.prefab")
            })
            {
                var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(view.gameObject);
                Assert.That(instance != null, Is.True, $"{path} のインスタンスを置く");
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance), Is.EqualTo(path));
                var root = PrefabUtility.GetCorrespondingObjectFromSource(instance);
                var changed = PrefabUtility.GetPropertyModifications(instance).Where(m => !IsAllowed(m, root))
                    .Select(m => $"{(m.target != null ? m.target.name : "（参照なし）")}: {m.propertyPath}");
                Assert.That(changed, Is.Empty, path);
                Assert.That(PrefabUtility.GetAddedComponents(instance), Is.Empty, path);
                Assert.That(PrefabUtility.GetRemovedComponents(instance), Is.Empty, path);
                Assert.That(PrefabUtility.GetAddedGameObjects(instance), Is.Empty, path);
                Assert.That(PrefabUtility.GetRemovedGameObjects(instance), Is.Empty, path);
            }
        }

        [Test]
        public void W45_04_盤面は全Layerに光が当たり_UIは盤面より手前にある()
        {
            // ベルトと背景も fixedViews に登録するので（D07 5章）、調理台はスロットで選ぶ
            var boards = Only<BoardView>().FixedViews.Where(view => view.SlotId == GameSlotIds.Board).ToArray();
            Assert.That(boards, Has.Length.EqualTo(1), "調理台の絵を fixedViews に1つ登録する");
            var field = boards[0];
            Assert.That(field.gameObject, Is.SameAs(Only<FieldAuthoring>().gameObject));
            Assert.That(field.transform.position, Is.EqualTo(Vector3.zero));

            // URP 2D は、どのライトの対象でもない Sorting Layer を黒く描く
            var light = All<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "Light2D");
            using var serialized = new SerializedObject(light);
            var layers = serialized.FindProperty("m_ApplyToSortingLayers");
            Assert.That(Enumerable.Range(0, layers.arraySize).Select(i => layers.GetArrayElementAtIndex(i).intValue),
                Is.EquivalentTo(SortingLayer.layers.Select(layer => layer.id)));

            var canvases = new[]
            {
                Only<HudView>().Canvas, Only<PauseMenuView>().Canvas, Only<SettingsView>().GetComponent<Canvas>()
            };
            Assert.That(canvases.Select(c => c.sortingLayerName), Is.All.EqualTo(SortingLayers.UI));
            // 層の前後は名前ではなく、TagManager の並びで決まる
            foreach (var layer in new[] { SortingLayers.Field, SortingLayers.Entity, SortingLayers.Effect })
                Assert.That(SortingLayer.GetLayerValueFromName(SortingLayers.UI),
                    Is.GreaterThan(SortingLayer.GetLayerValueFromName(layer)), $"UI は {layer} より手前");
            Assert.That(canvases.Select(c => c.sortingOrder), Is.Ordered.Ascending);
            Assert.That(canvases.Select(c => c.sortingOrder), Is.Unique);

            var yaml = File.ReadAllText(ScenePath);
            foreach (var generated in new[]
            {
                EntityView.VisualName, EntityView.ArtName, EntityView.ContentName, EntityView.ShadowName
            })
                Assert.That(yaml, Does.Not.Contain(generated), "実行時に作る子をシーンに保存しない");
        }

        [Test]
        public void W48_固定の絵は背景_調理台_ベルトの順に重なり_口と強調はその手前に出る()
        {
            Assert.That(Only<BoardView>().FixedViews.Select(view => view.SlotId), Is.EquivalentTo(new[]
            {
                GameSlotIds.Backdrop, GameSlotIds.LeftBelt, GameSlotIds.RightBelt, GameSlotIds.Board
            }));

            var slots = Catalog().Slots;
            // どれも Field の Layer なので、前後は order だけで決まる。ベルトの口側の先端は調理台の上に出て、箱がその手前にある（W80）
            foreach (var belt in new[] { GameSlotIds.LeftBelt, GameSlotIds.RightBelt })
                Assert.That(new[] { GameSlotIds.Backdrop, GameSlotIds.Board, belt, GameSlotIds.Port, GameSlotIds.PortHighlight, GameSlotIds.PortMarker }
                    .Select(id => slots[id].Order), Is.Ordered.Ascending.And.Unique, belt);
            // 左の口の箱は右の箱と同じ重なり順。▼は強調の手前で、左右の口のどちらか一方だけが出るので、同じ重なり順でよい
            Assert.That(slots[GameSlotIds.PortLeft].Order, Is.EqualTo(slots[GameSlotIds.Port].Order));
            Assert.That(slots[GameSlotIds.PortMarkerLeft].Order, Is.EqualTo(slots[GameSlotIds.PortMarker].Order));
        }

        // カメラの Size・背景の位置のどれかを片方だけ変えると、画面の端に隙間ができる。
        // 画面は 16:9（3840×2160 で撮る基準）。固定の絵はスロットの接地点が置いた位置に来る。ベルトは口ごとに置くので W80_06 で確かめる
        [Test]
        public void W48_背景はカメラの範囲を覆う()
        {
            var camera = All<Camera>().Single(c => c.CompareTag("MainCamera"));
            Assert.That(camera.orthographic, Is.True);
            float halfHeight = camera.orthographicSize, halfWidth = halfHeight * 16f / 9f;
            Vector2 center = camera.transform.position;

            var slot = Catalog().Slots[GameSlotIds.Backdrop];
            var view = Only<BoardView>().FixedViews.Single(v => v.SlotId == GameSlotIds.Backdrop);
            var art = ReadArt(slot.Image);
            float width = art.Width * slot.Scale / 100f, height = art.Height * slot.Scale / 100f;
            Vector2 position = view.transform.position;
            var backdrop = new Rect(position.x - slot.Pivot.X * width, position.y - slot.Pivot.Y * height, width, height);

            const float tolerance = 0.05f; // 1ユニットは 100px。画面の端と数px の違いは許す
            Assert.That(backdrop.xMin, Is.LessThanOrEqualTo(center.x - halfWidth + tolerance), "背景の左端");
            Assert.That(backdrop.xMax, Is.GreaterThanOrEqualTo(center.x + halfWidth - tolerance), "背景の右端");
            Assert.That(backdrop.yMin, Is.LessThanOrEqualTo(center.y - halfHeight + tolerance), "背景の下端");
            Assert.That(backdrop.yMax, Is.GreaterThanOrEqualTo(center.y + halfHeight - tolerance), "背景の上端");
        }

        // ベルトは口ごとに、口の足元に絵の接地点（帯の中心線の口側の端）を合わせて置く（W80）。
        // 画面は常に 16:9 の範囲だけを映す（Letterbox）ので、ウィンドウの比率が変わっても端のすき間は出ない。残るのは焦げの揺れだけ
        [Test]
        public void W80_06_まっすぐなベルトは片側3本で_画面の端の外から口の箱まで届く()
        {
            const float shakeMax = 0.34f; // 焦げの揺れの最大の大きさ（ユニット）
            const float pivotTolerance = 0.001f;
            var camera = All<Camera>().Single(c => c.CompareTag("MainCamera"));
            Assert.That(camera.orthographic, Is.True);
            float halfWidth = camera.orthographicSize * 16f / 9f;
            Vector2 center = camera.transform.position;
            float leftEdge = center.x - halfWidth, rightEdge = center.x + halfWidth;

            var catalog = Catalog();
            var projection = new StageProjection(catalog.Stage);
            var ports = Only<StageLayout>().Ports;
            Assert.That(ports.Count(port => projection.IsLeftHalf(port)), Is.EqualTo(3), "左の口の数");
            Assert.That(ports.Count(port => !projection.IsLeftHalf(port)), Is.EqualTo(3), "右の口の数");

            // 絵の大きさと接地点は、BeltMotion の定数と同じ点を指す
            var left = catalog.Slots[GameSlotIds.LeftBelt];
            var right = catalog.Slots[GameSlotIds.RightBelt];
            var leftArt = ReadArt(left.Image);
            var rightArt = ReadArt(right.Image);
            foreach (var art in new[] { leftArt, rightArt })
            {
                Assert.That(art.Width, Is.EqualTo(BeltMotion.ImageWidthPx));
                Assert.That(art.Height, Is.EqualTo(BeltMotion.ImageHeightPx));
            }
            Assert.That(left.Pivot.X, Is.EqualTo(BeltMotion.PortPx / BeltMotion.ImageWidthPx).Within(pivotTolerance), "左の接地点 x");
            Assert.That(right.Pivot.X, Is.EqualTo(1f - BeltMotion.PortPx / BeltMotion.ImageWidthPx).Within(pivotTolerance), "右の接地点 x");
            foreach (var slot in new[] { left, right })
                Assert.That(slot.Pivot.Y, Is.EqualTo(1f - BeltMotion.TreadPx / BeltMotion.ImageHeightPx).Within(pivotTolerance), "接地点 y");

            // 帯の中心線の行（絵の上から TreadPx）。画素の y は下から数える
            int tread = (int)BeltMotion.ImageHeightPx - 1 - (int)BeltMotion.TreadPx;
            Assert.That(leftArt.IsOpaque(0, tread), Is.True, "左のベルトの外側の端に帯がある");
            Assert.That(rightArt.IsOpaque((int)BeltMotion.ImageWidthPx - 1, tread), Is.True, "右のベルトの外側の端に帯がある");
            Assert.That(leftArt.IsOpaque((int)BeltMotion.PortPx - 5, tread), Is.True, "左のベルトは口の足元まで帯が続く");
            Assert.That(rightArt.IsOpaque((int)(BeltMotion.ImageWidthPx - BeltMotion.PortPx) + 5, tread), Is.True,
                "右のベルトは口の足元まで帯が続く");

            for (int i = 0; i < ports.Count; i++)
            {
                bool isLeft = projection.IsLeftHalf(ports[i]);
                var belt = isLeft ? left : right;
                var foot = projection.ToWorld(ports[i]);
                float length = BeltMotion.PortPx / BeltMotion.PixelsPerUnit * belt.Scale;
                if (isLeft)
                    Assert.That(foot.x - length, Is.LessThanOrEqualTo(leftEdge - shakeMax), $"口{i} のベルトの外側の端が画面の左端より外");
                else
                    Assert.That(foot.x + length, Is.GreaterThanOrEqualTo(rightEdge + shakeMax), $"口{i} のベルトの外側の端が画面の右端より外");

                // 箱の外側の端は口の足元より外にあり、ベルトの口側の先端と重なる
                var box = catalog.Slots[isLeft ? GameSlotIds.PortLeft : GameSlotIds.Port];
                var boxArt = ReadArt(box.Image);
                float boxWidth = boxArt.Width * box.Scale / 100f;
                if (isLeft)
                    Assert.That(foot.x - box.Pivot.X * boxWidth, Is.LessThan(foot.x), $"口{i} の箱の外側の端");
                else
                    Assert.That(foot.x + (1f - box.Pivot.X) * boxWidth, Is.GreaterThan(foot.x), $"口{i} の箱の外側の端");

                // 運ぶ道すじの外側の端も画面の外。道すじは、ベルトの帯の高さへ持ち上げても、横の位置と長さは変わらない（W86）
                var lift = BeltMotion.Fit(catalog, projection, ports[i]).Lift;
                if (isLeft)
                    Assert.That(BeltMotion.Ingredient(belt.Scale, foot, lift).Start.x, Is.LessThan(leftEdge), $"口{i} の食材の始点");
                else
                    Assert.That(BeltMotion.Dish(belt.Scale, foot, lift).End.x, Is.GreaterThan(rightEdge), $"口{i} の料理の終点");
            }
        }

        // W86：まっすぐなベルトの太さを、つながる箱の口の幅に合わせる。
        // 絵の不透明な画素から、箱のベルト側の縦の辺の上下の幅（斜めの受け皿は含めない）とベルト全体の太さ（上の面・横の面・枠の線を含む）を測り、
        // 実際の倍率（スロットの倍率と、箱の奥行きによる拡大、ベルトの縦の倍率）をかけた画面上の長さを、6口それぞれで比べる。
        // 太さの差は箱の口の幅の 2% まで、中心の高さの差は 0.03 ユニット（3px）まで許す
        [Test]
        public void W86_01_ベルトの太さは6口とも箱の口の幅に合い_ベルトの中心は箱の口の中心にそろう()
        {
            const float widthTolerance = 0.02f;
            const float centerTolerance = 0.03f;
            const float minimumSquash = 0.6f; // 丸いローラーのつぶれ（縦÷横）の下限。これを下回るなら絵の描き直しを相談する
            const int faceSearchPx = 40; // 箱のベルト側の端から、縦の辺の下の端を探す横の幅

            var catalog = Catalog();
            var projection = new StageProjection(catalog.Stage);
            var ports = Only<StageLayout>().Ports;

            // 絵から測った値が、BeltMotion の定数と同じであること（絵を差し替えたらここで気づく）
            var beltArt = ReadArt(catalog.Slots[GameSlotIds.LeftBelt].Image);
            var beltRows = RowsOf(beltArt, 0, beltArt.Width);
            Assert.That(beltRows.Top, Is.EqualTo(BeltMotion.BeltTopPx), "ベルトの上の端");
            Assert.That(beltRows.Bottom, Is.EqualTo(BeltMotion.BeltBottomPx), "ベルトの下の端");
            foreach (var isLeft in new[] { true, false })
            {
                var art = ReadArt(catalog.Slots[isLeft ? GameSlotIds.PortLeft : GameSlotIds.Port].Image);
                Assert.That(art.Height, Is.EqualTo(BeltMotion.BoxImageHeightPx), "箱の絵の高さ");
                var face = FaceRows(art, isLeft, faceSearchPx);
                Assert.That(face.Top, Is.EqualTo(BeltMotion.BoxFaceTopPx), (isLeft ? "左" : "右") + "の箱の口の上の端");
                Assert.That(face.Bottom, Is.EqualTo(BeltMotion.BoxFaceBottomPx), (isLeft ? "左" : "右") + "の箱の口の下の端");
            }

            var report = new List<string>();
            for (int i = 0; i < ports.Count; i++)
            {
                var isLeft = projection.IsLeftHalf(ports[i]);
                var belt = catalog.Slots[isLeft ? GameSlotIds.LeftBelt : GameSlotIds.RightBelt];
                var boxId = isLeft ? GameSlotIds.PortLeft : GameSlotIds.Port;
                var box = catalog.Slots[boxId];
                var boxArt = ReadArt(box.Image);
                var face = FaceRows(boxArt, isLeft, faceSearchPx);
                var fit = BeltMotion.Fit(catalog, projection, ports[i]);
                var foot = projection.ToWorld(ports[i]);

                // 箱は左右の大きさの比だけを縦横同じにかけて描く
                float boxDraw = Mathf.Abs(projection.Distortion(boxId, ports[i]).M11);
                float faceHeight = (face.Bottom - face.Top) / 100f * box.Scale * boxDraw;
                float beltThickness = (beltRows.Bottom - beltRows.Top) / 100f * belt.Scale * fit.Squash;
                Assert.That(beltThickness, Is.EqualTo(faceHeight).Within(faceHeight * widthTolerance), $"口{i} のベルトの太さ");

                // 足元から上向きの高さ。箱の口の中心と、ベルト全体の中心（接地点は帯の中心線）
                float faceCenter = foot.y + (boxArt.Height * (1f - box.Pivot.Y) - (face.Top + face.Bottom) / 2f) / 100f * box.Scale * boxDraw;
                float tread = beltArt.Height * (1f - belt.Pivot.Y);
                float beltCenter = foot.y + fit.Lift - ((beltRows.Top + beltRows.Bottom) / 2f - tread) / 100f * belt.Scale * fit.Squash;
                Assert.That(beltCenter, Is.EqualTo(faceCenter).Within(centerTolerance), $"口{i} のベルトの中心");

                Assert.That(fit.Squash, Is.GreaterThanOrEqualTo(minimumSquash), $"口{i} のローラーのつぶれ（縦÷横）");
                report.Add($"口{i}: 箱の口 {faceHeight:0.000}、ベルト {beltThickness:0.000}、縦÷横 {fit.Squash:0.00}、持ち上げ {fit.Lift:0.000}");
            }
            TestContext.WriteLine(string.Join("\n", report));
        }

        // 絵のうち、x が [from, to) の列にある不透明な画素の、絵の上からの行の範囲（上の端と、下の端。その行は含まない）
        static (int Top, int Bottom) RowsOf((int Width, int Height, System.Func<int, int, bool> IsOpaque) art, int from, int to)
        {
            int top = int.MaxValue, bottom = -1;
            for (int row = 0; row < art.Height; row++)
            for (int x = from; x < to; x++)
            {
                if (!art.IsOpaque(x, art.Height - 1 - row)) continue;
                top = Mathf.Min(top, row);
                bottom = Mathf.Max(bottom, row + 1);
            }
            return (top, bottom);
        }

        // 箱の絵で、ベルトが入る側（左の箱は左端、右の箱は右端）の縦の辺の上下の幅。
        // 上の端は、いちばん外側の列の不透明な画素のいちばん上。下の端は、そこから searchPx 列の内側までの不透明な画素のいちばん下。
        // 箱の上の面は内側ほど高く、斜めの受け皿は反対側にあるので、含まない
        static (int Top, int Bottom) FaceRows((int Width, int Height, System.Func<int, int, bool> IsOpaque) art, bool beltOnLeft, int searchPx)
        {
            int edge = -1;
            for (int n = 0; n < art.Width && edge < 0; n++)
            {
                int x = beltOnLeft ? n : art.Width - 1 - n;
                for (int y = 0; y < art.Height; y++)
                    if (art.IsOpaque(x, y)) { edge = x; break; }
            }
            Assert.That(edge, Is.GreaterThanOrEqualTo(0), "箱の絵に不透明な画素がある");
            int top = -1;
            for (int row = 0; row < art.Height && top < 0; row++)
                if (art.IsOpaque(edge, art.Height - 1 - row)) top = row;
            var bottom = RowsOf(art, beltOnLeft ? edge : edge - searchPx + 1, beltOnLeft ? edge + searchPx : edge + 1).Bottom;
            return (top, bottom);
        }

        [Test]
        public void W48_割り当てた画像は分割も縮小もされず元の大きさの1枚の絵で読める()
        {
            var images = Catalog().Slots.Values.Select(slot => slot.Image).Where(path => path != null).Distinct().ToArray();
            Assert.That(images, Is.Not.Empty);
            foreach (var image in images)
            {
                var path = $"{ContentFiles.ResourcesDirectory}/art/{image}";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(importer != null, Is.True, path);
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                // 分割していた頃の矩形が .meta に残っていると、Multiple に戻したときに古い矩形が出る
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single), path);
                var meta = File.ReadAllText(path + ".meta");
                Assert.That(meta, Does.Contain("internalIDToNameTable: []"), $"{path} に分割した絵の名前が残っている");
                Assert.That(meta, Does.Contain("    sprites: []"), $"{path} に分割の矩形が残っている");

                var sprites = Resources.LoadAll<Sprite>("art/" + Path.ChangeExtension(image, null));
                Assert.That(sprites, Has.Length.EqualTo(1), $"{path} が分割されている");
                Assert.That(sprites[0].rect, Is.EqualTo(new Rect(0, 0, width, height)), $"{path} が縮小されている");
                Assert.That(sprites[0].pixelsPerUnit, Is.EqualTo(100f), path);
            }
        }

        // 強調や▼が隣の箱の上に出ると、どの口が指定されたのか分からなくなる。絵の不透明な画素どうしで確かめる。
        // ▼は動くので、パンチの動きの間の姿勢（上に跳ね上がる最初、沈む0.126秒、行き過ぎて戻る間）をすべて確かめる
        [Test]
        public void W48_口の強調と矢印は動いている間も隣の受け渡し口の箱に重ならない()
        {
            var catalog = Catalog();
            var projection = new StageProjection(catalog.Stage);
            // 箱は、左の口なら左用の絵（port_left）、右の口なら port。左用は初めから左向きなので裏返さない（W80）
            string BoxSlot(Vector2 port) => projection.IsLeftHalf(port) ? GameSlotIds.PortLeft : GameSlotIds.Port;
            var boxArts = new[] { GameSlotIds.Port, GameSlotIds.PortLeft }.ToDictionary(id => id, id => ReadArt(catalog.Slots[id].Image));
            var ports = Only<StageLayout>().Ports;
            var overlaps = new List<string>();
            for (int i = 0; i < ports.Count; i++)
            {
                bool left = projection.IsLeftHalf(ports[i]);
                var marker = left ? GameSlotIds.PortMarkerLeft : GameSlotIds.PortMarker;
                var drawings = new List<(string Name, string SlotId, float Seconds)> { ("強調", GameSlotIds.PortHighlight, -1f) };
                for (float seconds = 0f; seconds < PortMarkerMotion.SettleSeconds + 0.001f; seconds += 0.018f)
                    drawings.Add(($"▼({seconds:0.000}秒)", marker, seconds));

                foreach (var (name, slotId, seconds) in drawings)
                {
                    var slot = catalog.Slots[slotId];
                    var art = ReadArt(slot.Image);
                    var draw = projection.Distortion(slotId, ports[i]);
                    var shift = Vector2.zero;
                    if (seconds >= 0f)
                    {
                        var axisOffset = Vector2.Scale(PortMarkerMotion.AxisUv(left) - new Vector2(slot.Pivot.X, slot.Pivot.Y),
                            new Vector2(art.Width, art.Height)) * slot.Scale / 100f;
                        var placement = PortMarkerMotion.Place(PortMarkerMotion.Evaluate(seconds), draw, axisOffset, slot.Scale / 100f);
                        draw = placement.Distortion;
                        shift = placement.FootShift;
                    }
                    for (int j = 0; j < ports.Count; j++)
                    {
                        if (i == j) continue;
                        // 強調の画素 → ワールド座標 → 隣の箱の画素
                        Vector2 from = projection.ToWorld(ports[i]) + shift, to = projection.ToWorld(ports[j]);
                        var boxSlotId = BoxSlot(ports[j]);
                        var box = catalog.Slots[boxSlotId];
                        var boxArt = boxArts[boxSlotId];
                        var undraw = projection.Distortion(boxSlotId, ports[j]).Inverse();
                        int count = 0;
                        for (int y = 0; y < art.Height; y++)
                        for (int x = 0; x < art.Width; x++)
                        {
                            if (!art.IsOpaque(x, y)) continue;
                            var offset = new Vector2(x + 0.5f - slot.Pivot.X * art.Width,
                                y + 0.5f - slot.Pivot.Y * art.Height) * slot.Scale / 100f;
                            var pixel = undraw.Apply(from + draw.Apply(offset) - to) * 100f / box.Scale;
                            if (boxArt.IsOpaque(Mathf.FloorToInt(pixel.x + box.Pivot.X * boxArt.Width),
                                    Mathf.FloorToInt(pixel.y + box.Pivot.Y * boxArt.Height))) count++;
                        }
                        if (count > 0) overlaps.Add($"口{i} の{name}が口{j} の箱に {count} 画素重なる");
                    }
                }
            }
            Assert.That(overlaps, Is.Empty);
        }

        // 寸法は W36（#76）で調整するので固定せず、予告の絵と判定の輪郭の対応だけを確かめる（W36-03）
        [TestCase(GameSlotIds.WarningBand, HitShapeType.Box, TestName = "W48_落下物の判定の輪郭は予告の絵の幅と高さに合う_氷")]
        [TestCase(GameSlotIds.Warning, HitShapeType.Ellipse, TestName = "W48_落下物の判定の輪郭は予告の絵の幅と高さに合う_油")]
        public void W48_落下物の判定の輪郭は予告の絵の幅と高さに合う(string slotId, HitShapeType type)
        {
            var catalog = Catalog();
            var warning = catalog.Slots[slotId];
            var art = ReadArt(warning.Image);
            var projection = new StageProjection(catalog.Stage);
            var foot = projection.ToWorld(projection.ArtAnchor); // 絵が歪まない位置
            var shapes = Only<StageLayout>().ToShapeSet();
            var shape = slotId == GameSlotIds.WarningBand ? shapes.Ice : shapes.Oil;
            var outline = shape.Outline()
                .Select(point => projection.LocalToWorld(new Vector2(point.X, point.Z), foot, true)).ToArray();

            float width = art.Width * warning.Scale / 100f, height = art.Height * warning.Scale / 100f;
            Assert.That(outline.Max(point => point.x) - outline.Min(point => point.x), Is.EqualTo(width).Within(5).Percent, "幅");
            Assert.That(outline.Max(point => point.y) - outline.Min(point => point.y), Is.EqualTo(height).Within(5).Percent, "高さ");
            Assert.That(shape.Type, Is.EqualTo(type), "形の種類");
            // 投影した形の足元は、遠近で絵の中心より少し上に来る。絵の接地点も同じ比率の所に置く
            float minX = outline.Min(point => point.x), minY = outline.Min(point => point.y);
            float outlineWidth = outline.Max(point => point.x) - minX, outlineHeight = outline.Max(point => point.y) - minY;
            Assert.That((foot.x - minX) / outlineWidth, Is.EqualTo(warning.Pivot.X).Within(0.01f), "接地点の左右");
            Assert.That((foot.y - minY) / outlineHeight, Is.EqualTo(warning.Pivot.Y).Within(0.01f), "接地点の上下");
        }

        // 落ちる地点の奥行きは移動可能範囲の中央にそろうので、帯の奥行きが移動可能範囲と同じなら、奥にいても手前にいても当たる（仕様書 10.2）
        [Test]
        public void W35_奥行きいっぱいの帯は判定が移動可能範囲の奥行きを覆う()
        {
            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            var rules = new GameContent(data, "normal").GetRules();
            var stage = Only<StageLayout>();
            var shapes = stage.ToShapeSet();
            float areaDepth = stage.MovableArea.Max(vertex => vertex.y) - stage.MovableArea.Min(vertex => vertex.y);

            Assert.That(rules.IceFullDepth, Is.True, "試遊の値");
            Assert.That(shapes.Ice.Type, Is.EqualTo(HitShapeType.Box), "氷の形の種類");
            Assert.That(shapes.Ice.Offset, Is.EqualTo(new Vec2(0, 0)), "氷のずれ");
            Assert.That(shapes.Ice.Size.Z, Is.EqualTo(areaDepth).Within(0.001f), "氷の奥行き");
            Assert.That(shapes.Ice.Size.X, Is.EqualTo(4f).Within(0.001f), "氷の幅");

            // 油は帯にせず、引いた奥行きに落ちる円（楕円）
            Assert.That(rules.OilFullDepth, Is.False, "試遊の値");
            Assert.That(shapes.Oil.Type, Is.EqualTo(HitShapeType.Ellipse), "油の形の種類");
            Assert.That(shapes.Oil.Offset, Is.EqualTo(new Vec2(0, 0)), "油のずれ");
            Assert.That(shapes.Oil.Size.X, Is.EqualTo(3.915f).Within(0.001f), "油の幅");
            Assert.That(shapes.Oil.Size.Z, Is.EqualTo(2.31f).Within(0.001f), "油の奥行き");
        }

        // 本番の配置・判定・ルールで、抽選だけを必ず当たりにして営業を最後まで進める（仕様書 10.2）。
        // 落ちる範囲は移動可能範囲の中だけで、受け渡し口に掛からず、同じ Seed なら同じ地点に落ちる。
        [Test]
        public void W54_氷も油も移動可能範囲の中だけに落ちて受け渡し口に掛からない()
        {
            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            data.Balance.Core.Difficulty.EarlyFallChancePct = 100;
            data.Balance.Core.Difficulty.LateFallChancePct = 100;
            var rules = new GameContent(data, "normal").GetRules();
            var stage = Only<StageLayout>();
            var layout = stage.ToRule();
            var shapes = stage.ToShapeSet();
            var area = layout.MovableArea;

            List<FallingWarned> Play(int seed)
            {
                var game = new GameSimulation(rules, shapes, layout, seed);
                var warned = new List<FallingWarned>();
                while (game.Current.Status == GameStatus.Running)
                {
                    var world = game.Current;
                    // 皿がなければ受け取り口へ運んで受け取り、後は時間切れまで持っている
                    var port = layout.Ports[world.Order.PickupPortIndex];
                    var move = world.Pot.HasOrder ? default
                        : new Vector2F(port.X - world.Pot.Position.X, port.Z - world.Pot.Position.Z);
                    var step = game.Step(new InputFrame(new PotInput(move, !world.Pot.HasOrder && world.RemainingTicks % 2 == 0),
                        new FireInput(default, 0f, 0)));
                    warned.AddRange(step.Events.OfType<FallingWarned>());
                }
                return warned;
            }

            var problems = new List<string>();
            var counts = new Dictionary<string, int> { [HazardKinds.Ice] = 0, [HazardKinds.Oil] = 0 };
            for (int seed = 0; seed < 60; seed++)
            {
                var warned = Play(seed);
                if (seed < 3)
                    Assert.That(Play(seed).Select(fall => (fall.Tick, fall.HazardId, fall.Kind, fall.Position)),
                        Is.EqualTo(warned.Select(fall => (fall.Tick, fall.HazardId, fall.Kind, fall.Position))), $"Seed {seed}");
                foreach (var fall in warned)
                {
                    counts[fall.Kind]++;
                    var shape = fall.Kind == HazardKinds.Ice ? shapes.Ice : shapes.Oil;
                    string at = $"Seed {seed} の{fall.Kind} ({fall.Position.X}, {fall.Position.Z})";
                    foreach (var point in shape.Outline())
                    {
                        float x = fall.Position.X + point.X, z = fall.Position.Z + point.Z;
                        for (int i = 0; i < area.Count; i++)
                        {
                            Vec2 a = area[i], b = area[(i + 1) % area.Count];
                            float outside = ((b.Z - a.Z) * (x - a.X) - (b.X - a.X) * (z - a.Z))
                                / new Vector2(b.X - a.X, b.Z - a.Z).magnitude;
                            if (outside > 0.0001f) problems.Add($"{at} が辺 {i} の外へ {outside} はみ出す");
                        }
                    }
                    foreach (var port in layout.Ports)
                        if (HitShape.Overlaps(shape, fall.Position, shapes.Port, port)) problems.Add($"{at} が受け渡し口に掛かる");
                }
            }
            Assert.That(problems, Is.Empty);
            Assert.That(counts.Values, Is.All.GreaterThan(100), "氷と油の両方を十分に確かめる");
        }

        // 予告は (x, 移動可能範囲の奥行きの中央 = 3) に置かれ、歪み M = J(p)·J(artAnchor)⁻¹ がかかる（BoardPresenter・EntityView と同じ式で描く）。
        // 作画の基準位置で合っていても、四隅の手前と奥の辺が水平でない、または artAnchor.z が落ちる地点の奥行きと同じでないと、
        // 左右の端で斜線の縁と判定がずれる。左端・中央・右端で、帯の投影の各辺の内側 2 px が絵で、外側 2 px が透明であることを確かめる
        [Test]
        public void W35_帯の予告の絵は左右のどこに落ちても判定の帯の投影に重なる()
        {
            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            var content = new GameContent(data, "normal");
            var rules = content.GetRules();
            var warning = content.Catalog.Slots[GameSlotIds.WarningBand];
            var art = ReadArt(warning.Image);
            var projection = new StageProjection(content.Catalog.Stage);
            var shape = Only<StageLayout>().ToShapeSet().Ice;
            var pivot = new Vector2(warning.Pivot.X * art.Width, warning.Pivot.Y * art.Height);
            const float margin = 2f;

            var misses = new List<string>();
            foreach (var x in new[] { 1f, rules.BoardWidth / 2f, rules.BoardWidth - 1f })
            {
                var logical = new Vector2(x, rules.BoardDepth / 2f);
                var foot = projection.ToWorld(logical);
                var undraw = projection.Distortion(GameSlotIds.WarningBand, logical).Inverse();
                // 帯の四隅（ワールド座標）→ 絵の画素（原点は左下）
                var corners = shape.Outline()
                    .Select(point => projection.ToWorld(logical + new Vector2(point.X, point.Z)))
                    .Select(world => (undraw.Apply(world - foot) - Vector2.up * warning.Elevation) * 100f / warning.Scale + pivot)
                    .ToArray();
                var center = new Vector2(corners.Average(point => point.x), corners.Average(point => point.y));
                for (int i = 0; i < corners.Length; i++)
                {
                    Vector2 from = corners[i], to = corners[(i + 1) % corners.Length];
                    var normal = new Vector2(-(to - from).y, (to - from).x).normalized;
                    if (Vector2.Dot(center - from, normal) < 0f) normal = -normal; // 内向きにそろえる
                    for (float t = 0.1f; t < 0.95f; t += 0.2f)
                    {
                        var edge = Vector2.Lerp(from, to, t);
                        Vector2 inside = edge + normal * margin, outside = edge - normal * margin;
                        if (!art.IsOpaque(Mathf.FloorToInt(inside.x), Mathf.FloorToInt(inside.y)))
                            misses.Add($"x={x} 辺{i} の {t:0.0} の内側 {inside} が透明");
                        if (art.IsOpaque(Mathf.FloorToInt(outside.x), Mathf.FloorToInt(outside.y)))
                            misses.Add($"x={x} 辺{i} の {t:0.0} の外側 {outside} に絵がある");
                    }
                }
            }
            Assert.That(misses, Is.Empty);
        }

        // 油は奥行きも抽選のままなので、落ちる地点の左右と奥行きの端でも確かめる。描き方は上の帯と同じ。
        // 人が描いた円の縁は投影した楕円と少し違うので、許容差を 4 px にする
        [Test]
        public void W54_円の予告の絵はどこに落ちても判定の楕円の投影に重なる()
        {
            var catalog = Catalog();
            var warning = catalog.Slots[GameSlotIds.Warning];
            var art = ReadArt(warning.Image);
            var projection = new StageProjection(catalog.Stage);
            var outline = Only<StageLayout>().ToShapeSet().Oil.Outline();
            var pivot = new Vector2(warning.Pivot.X * art.Width, warning.Pivot.Y * art.Height);
            const float margin = 4f;

            var misses = new List<string>();
            foreach (var x in new[] { 2.4575f, 6f, 9.5425f })
            foreach (var z in new[] { 1.655f, 3f, 4.345f })
            {
                var logical = new Vector2(x, z);
                var foot = projection.ToWorld(logical);
                var undraw = projection.Distortion(GameSlotIds.Warning, logical).Inverse();
                foreach (var point in outline)
                {
                    var world = projection.ToWorld(logical + new Vector2(point.X, point.Z));
                    var edge = (undraw.Apply(world - foot) - Vector2.up * warning.Elevation) * 100f / warning.Scale + pivot;
                    var inward = (new Vector2(art.Width, art.Height) / 2f - edge).normalized;
                    Vector2 inside = edge + inward * margin, outside = edge - inward * margin;
                    if (!art.IsOpaque(Mathf.FloorToInt(inside.x), Mathf.FloorToInt(inside.y)))
                        misses.Add($"({x}, {z}) の内側 {inside} が透明");
                    if (art.IsOpaque(Mathf.FloorToInt(outside.x), Mathf.FloorToInt(outside.y)))
                        misses.Add($"({x}, {z}) の外側 {outside} に絵がある");
                }
            }
            Assert.That(misses, Is.Empty);
        }

        // この位置は Core に渡らないが、Edit モードで判定の輪郭を見る場所になる（content-editor.md 11.4）
        [Test]
        public void W48_シーンの鍋と火は初期位置を投影した場所にある()
        {
            var stage = Only<StageLayout>();
            var projection = new StageProjection(Catalog().Stage);
            foreach (var (name, spawn) in new[] { ("Pot", stage.PotSpawn), ("Fire", stage.FireSpawn) })
            {
                var authoring = All<HitShapeAuthoring>().Single(shape => shape.name == name);
                Assert.That(Vector2.Distance(authoring.transform.position, projection.ToWorld(spawn)),
                    Is.LessThan(0.01f), $"{name} の位置 {authoring.transform.position}");
            }
        }

        // 取り込み後の画像は画素を読めないので、元のファイルを読む。原点は左下
        static (int Width, int Height, System.Func<int, int, bool> IsOpaque) ReadArt(string image)
        {
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.That(texture.LoadImage(File.ReadAllBytes($"{ContentFiles.ResourcesDirectory}/art/{image}")), Is.True, image);
                int width = texture.width, height = texture.height;
                var pixels = texture.GetPixels32();
                return (width, height, (x, y) => x >= 0 && x < width && y >= 0 && y < height && pixels[y * width + x].a >= 128);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        static PresentationCatalog Catalog() => new GameContent(ContentData.Read(file =>
            Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes), "normal").Catalog;

        // 子の位置や大きさの上書きは、プレハブの担当の変更が届かなくなるので許可しない
        static bool IsAllowed(PropertyModification modification, GameObject root)
        {
            if (modification.target == root) return modification.propertyPath == "m_Name";
            return modification.target == root.transform && AllowedRootTransformOverrides.Any(allowed =>
                modification.propertyPath.StartsWith(allowed, System.StringComparison.Ordinal));
        }

        T Only<T>() where T : Component
        {
            var found = All<T>();
            Assert.That(found, Has.Count.EqualTo(1), $"{ScenePath} には {typeof(T).Name} を1つだけ置く");
            return found[0];
        }

        List<T> All<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true)).ToList();
    }
}
