using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using AllocatingGCMemoryConstraint = UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.EditMode
{
    // B14（#134）。Edit モードで画像と受け渡し口の絵をプレビューする（制作データ管理設計書 12.4・12.5・13.2・14）
    [Category("B14")]
    public sealed class EditorPreviewTests
    {
        const string FolderPrefix = "Assets/Tests/EditMode/B14_";
        const string Fixture = "Assets/Tests/Editor/Resources/W38";
        const float Tolerance = 1e-4f;
        // 階層の変更の通知と delayCall は、フレームではなく時間で間引かれる。バッチモードでは1フレームが1ミリ秒もかからないので、秒で待つ
        const double MaxWaitSeconds = 15;
        const double QuietSeconds = 3;

        // W38 の見本の調理台（幅12・奥行き6）と四隅
        static readonly StageProjection Sample = new StageProjection(new Vector2(12f, 6f),
            new Vector2(0f, 0f), new Vector2(16f, 0f), new Vector2(13.6f, 3.6f), new Vector2(2.4f, 3.6f), new Vector2(6f, 3f));

        Scene scene;
        string folder;
        string contentDirectory;
        IDisposable store;

        [SetUp]
        public void SetUp()
        {
            contentDirectory = Path.Combine(Path.GetTempPath(), "B14_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(contentDirectory);
            foreach (var file in ContentFiles.All)
                File.Copy(Path.Combine(Fixture, file), Path.Combine(contentDirectory, file));
            store = ContentStore.UseDirectoryForTests(contentDirectory);

            var id = AssetDatabase.CreateFolder("Assets/Tests/EditMode", "B14_" + Guid.NewGuid().ToString("N"));
            folder = AssetDatabase.GUIDToAssetPath(id);
            Assert.That(folder, Does.StartWith(FolderPrefix));
            // Test Runner が用意する空の無題シーンでは Additive で新規作成できない
            var active = SceneManager.GetActiveScene();
            bool empty = SceneManager.sceneCount == 1 && active.path == "" && !active.isDirty;
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                empty ? NewSceneMode.Single : NewSceneMode.Additive);
            EditorPreview.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                EditorPreview.ResetForTests();
                if (scene.IsValid() && scene.isLoaded) CloseScene();
                if (folder != null && folder.StartsWith(FolderPrefix, StringComparison.Ordinal))
                    AssetDatabase.DeleteAsset(folder);
            }
            finally
            {
                // 途中で失敗しても、ContentStore が一時フォルダを指したままにしない
                store?.Dispose();
                Directory.Delete(contentDirectory, true);
            }
        }

        void CloseScene()
        {
            if (SceneManager.sceneCount == 1)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else
                EditorSceneManager.CloseScene(scene, true);
        }

        static double After(double seconds) => EditorApplication.timeSinceStartup + seconds;
        static bool Before(double time) => EditorApplication.timeSinceStartup < time;

        GameObject Create(string name)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(instance, scene);
            return instance;
        }

        // 論理座標 logical に足元を置く
        EntityView Place(string slotId, Vector2 logical)
        {
            var instance = Create("B14_" + slotId);
            instance.transform.position = Sample.ToWorld(logical);
            var view = instance.AddComponent<EntityView>();
            view.SlotId = slotId;
            instance.AddComponent<HitShapeAuthoring>().Shape = new HitShapeData { type = HitShapeType.Circle, radius = 0.5f };
            return view;
        }

        StageLayout PlaceLayout() => Create("StageLayout").AddComponent<StageLayout>();

        static void SetPortCount(StageLayout layout, int count)
        {
            using var serialized = new SerializedObject(layout);
            serialized.FindProperty("ports").arraySize = count;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Visual(EntityView view) => view.transform.Find(EntityView.VisualName);
        static SpriteRenderer Art(EntityView view) => Visual(view).Find(EntityView.ArtName).GetComponent<SpriteRenderer>();
        static SpriteRenderer Shadow(EntityView view) => view.transform.Find(EntityView.ShadowName).GetComponent<SpriteRenderer>();

        static List<Transform> Children(Component parent, string prefix) => parent.transform.Cast<Transform>()
            .Where(child => child.name.StartsWith(prefix, StringComparison.Ordinal)).ToList();

        // 描かれている歪み M = 回転 φ × 拡大 (sx, sy) × 回転 θ（12.2）
        static void AssertDistortion(EntityView view, Linear2 expected)
        {
            var visual = Visual(view);
            var actual = Linear2.Rotation(visual.localEulerAngles.z * Mathf.Deg2Rad)
                * Linear2.Scale(visual.localScale.x, visual.localScale.y)
                * Linear2.Rotation(Art(view).transform.localEulerAngles.z * Mathf.Deg2Rad);
            Assert.That(actual.M00, Is.EqualTo(expected.M00).Within(1e-3f));
            Assert.That(actual.M01, Is.EqualTo(expected.M01).Within(1e-3f));
            Assert.That(actual.M10, Is.EqualTo(expected.M10).Within(1e-3f));
            Assert.That(actual.M11, Is.EqualTo(expected.M11).Within(1e-3f));
        }

        static void AssertNoDistortion(EntityView view)
        {
            Assert.That(Quaternion.Angle(Visual(view).localRotation, Quaternion.identity), Is.LessThan(0.01f));
            Assert.That(Visual(view).localScale.x, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(Visual(view).localScale.y, Is.EqualTo(1f).Within(Tolerance));
        }

        static void AssertShadow(EntityView view, float radius, Vector2 foot, bool prefab = false) =>
            AssertShadow(view, HitShape.Circle(radius, new Vec2(0f, 0f)), foot, prefab);

        // 影は、足元 foot に置いた判定形状の輪郭を投影し、囲む四角に描く（12.3・12.5）
        static void AssertShadow(EntityView view, HitShape shape, Vector2 foot, bool prefab = false)
        {
            var outline = shape.Outline()
                .Select(point => Sample.LocalToWorld(new Vector2(point.X, point.Z), foot, prefab)).ToList();
            var min = new Vector2(outline.Min(p => p.x), outline.Min(p => p.y));
            var max = new Vector2(outline.Max(p => p.x), outline.Max(p => p.y));
            Assert.That(Shadow(view).enabled, Is.True);
            var bounds = Shadow(view).bounds;
            Assert.That(bounds.size.x, Is.EqualTo(max.x - min.x).Within(1e-3f));
            Assert.That(bounds.size.y, Is.EqualTo(max.y - min.y).Within(1e-3f));
            Assert.That(bounds.center.x, Is.EqualTo((min.x + max.x) / 2f).Within(1e-3f));
            Assert.That(bounds.center.y, Is.EqualTo((min.y + max.y) / 2f).Within(1e-3f));
        }

        static void AssertAt(EntityView view, Vector2 expected)
        {
            Assert.That(view.transform.position.x, Is.EqualTo(expected.x).Within(Tolerance));
            Assert.That(view.transform.position.y, Is.EqualTo(expected.y).Within(Tolerance));
        }

        [Test, Description("B14-02")]
        public void 未表示のViewに画像と影が付く()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var board = Place(GameSlotIds.Board, new Vector2(1f, 5f));
            var position = pot.transform.position;

            EditorPreview.Refresh();

            Assert.That(Art(pot).sprite.name, Is.EqualTo(GameSlotIds.Pot));
            Assert.That(Art(pot).sprite.rect.size, Is.EqualTo(new Vector2(650, 260)));
            Assert.That(Art(pot).enabled, Is.True);
            Assert.That(Art(pot).sortingLayerName, Is.EqualTo(SortingLayers.Entity));
            // 奥行き 2、高さ 0、補正 0 → round(−2 × 100)
            Assert.That(Art(pot).sortingOrder, Is.EqualTo(-200));
            AssertDistortion(pot, Sample.Distortion(new Vector2(3f, 2f)));
            Assert.That(Shadow(pot).enabled, Is.True);
            Assert.That(Shadow(pot).color.a, Is.EqualTo(0.35f).Within(Tolerance));
            Assert.That(pot.transform.position, Is.EqualTo(position), "置いた位置は変えない");

            Assert.That(Art(board).sprite.name, Is.EqualTo(GameSlotIds.Board));
            Assert.That(Art(board).sortingOrder, Is.EqualTo(0));
            AssertNoDistortion(board);
            Assert.That(Shadow(board).enabled, Is.False);
        }

        [Test, Description("B14-03")]
        public void 表示済みのViewにはShowを呼び直さない()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            var children = Visual(pot).childCount;
            Art(pot).color = Color.red;

            EditorPreview.Refresh();

            Assert.That(Art(pot).color, Is.EqualTo(Color.red));
            Assert.That(Visual(pot).childCount, Is.EqualTo(children));
        }

        [Test, Description("B14-04")]
        public void スロットIDを変えたViewは出し直す()
        {
            var view = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();

            view.SlotId = GameSlotIds.Bug;
            EditorPreview.Refresh();
            Assert.That(Art(view).sprite.name, Is.EqualTo(GameSlotIds.Bug));
            Assert.That(Art(view).sprite.rect.size, Is.EqualTo(new Vector2(80, 70)));

            view.SlotId = "";
            EditorPreview.Refresh();
            Assert.That(Visual(view) == null, Is.True);
            Assert.That(view.transform.Find(EntityView.ShadowName) == null, Is.True);

            view.SlotId = "kitchen.unknown";
            var other = Place(GameSlotIds.Ice, new Vector2(5f, 3f));
            Assert.DoesNotThrow(EditorPreview.Refresh);
            Assert.That(Art(view).enabled, Is.False);
            Assert.That(Art(other).sprite.name, Is.EqualTo(GameSlotIds.Ice), "ほかの View は表示する");
        }

        [UnityTest, Description("B14-05")]
        public IEnumerator 階層の変更だけで自動で表示し通知を繰り返さない()
        {
            // シーンを作ったときの予約を先に済ませ、階層の変更だけで表示されることを確かめる
            bool drained = false;
            EditorApplication.delayCall += () => drained = true;
            for (var limit = After(MaxWaitSeconds); !drained && Before(limit);) yield return null;
            Assert.That(drained, Is.True);

            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            for (var limit = After(MaxWaitSeconds);
                (Visual(pot) == null || EditorPreview.PortsOf(layout).Count == 0) && Before(limit);) yield return null;
            Assert.That(Visual(pot) != null && Art(pot).sprite != null, Is.True);
            Assert.That(EditorPreview.PortsOf(layout).Count, Is.EqualTo(6));

            // プレビューの子を作ったことによる通知が済むのを待ってから数える
            for (var limit = After(QuietSeconds); Before(limit);) yield return null;
            int count = 0;
            void Count() => count++;
            EditorApplication.hierarchyChanged += Count;
            try
            {
                for (var limit = After(QuietSeconds); Before(limit);) yield return null;
            }
            finally
            {
                EditorApplication.hierarchyChanged -= Count;
            }
            Assert.That(count, Is.Zero);
        }

        // delayCall は、途中の処理が例外を出すと、残りを呼ばずに捨てる。捨てられても、次の通知で予約し直す
        [UnityTest, Description("B14-29")]
        public IEnumerator ほかの処理の例外で予約が捨てられても次の通知で表示する()
        {
            LogAssert.Expect(LogType.Exception, new Regex("B14-29"));
            bool thrown = false;
            // 前から残っている予約を済ませてから、例外を出す処理を EditorPreview より先に登録する
            EditorApplication.delayCall += () =>
            {
                EditorApplication.delayCall += () =>
                {
                    thrown = true;
                    throw new InvalidOperationException("B14-29");
                };
                EditorPreview.Schedule();
            };
            for (double end = After(MaxWaitSeconds); !thrown && Before(end);) yield return null;
            Assert.That(thrown, Is.True, "前提: 例外を出した");

            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            for (double end = After(MaxWaitSeconds); Visual(pot) == null && Before(end);) yield return null;

            Assert.That(Visual(pot) != null, Is.True, "例外の後に置いた View");
        }

        [UnityTest, Description("B14-06")]
        public IEnumerator PrefabModeの中のViewも歪みなしで表示する()
        {
            var source = Place(GameSlotIds.Bug, new Vector2(1f, 1f));
            source.transform.position = Vector3.zero;
            var path = $"{folder}/bug.prefab";
            Assert.That(PrefabUtility.SaveAsPrefabAsset(source.gameObject, path), Is.Not.Null);
            Object.DestroyImmediate(source.gameObject);
            try
            {
                var stage = PrefabStageUtility.OpenPrefab(path);
                var view = stage.prefabContentsRoot.GetComponentInChildren<EntityView>(true);
                var deadline = After(MaxWaitSeconds);
                while (Visual(view) == null && Before(deadline)) yield return null;
                Assert.That(Visual(view) != null, Is.True, "Prefab Mode を開くだけで自動表示する");
                Assert.That(Art(view).sprite.name, Is.EqualTo(GameSlotIds.Bug));
                AssertNoDistortion(view);
                // 作画の基準点 (6, 3) の奥行き 3 → −300
                Assert.That(Art(view).sortingOrder, Is.EqualTo(-300));
                // 影も、根元の (0, 0) ではなく作画の基準点に置いたときの形にする
                AssertShadow(view, 0.5f, Vector2.zero, prefab: true);
                Assert.That(stage.scene.isDirty, Is.False, "Prefab を変更済みにしない");
            }
            finally
            {
                StageUtility.GoToMainStage();
            }
            // 記録が残っていると、消えた View を片付けるための更新が要る（IsStale が真になる）
            Assert.That(EditorPreview.IsStale(), Is.False, "Prefab Mode を閉じるときに記録も片付ける");
        }

        [Test, Description("B14-07")]
        public void 未保存の編集で倍率と重なり順と歪みが変わる()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(1f, 5f));
            EditorPreview.Refresh();
            Assert.That(Art(pot).sortingOrder, Is.EqualTo(-500));

            ContentStore.Edit(data =>
            {
                data.Visuals.Kitchen["pot"].Scale = 2f;
                data.Visuals.Kitchen["pot"].Order = 7;
                data.Visuals.Stage.Corners.BackRight = new[] { 14f, 3.2f };
            });
            EditorPreview.Refresh();

            var moved = new StageProjection(new Vector2(12f, 6f), new Vector2(0f, 0f), new Vector2(16f, 0f),
                new Vector2(14f, 3.2f), new Vector2(2.4f, 3.6f), new Vector2(6f, 3f));
            var logical = moved.FromWorld(pot.transform.position);
            Assert.That(Art(pot).transform.localScale.x, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(Art(pot).sortingOrder, Is.EqualTo(SortingLayers.OrderFor(SortingLayers.Entity, logical.y, 0f, 7)));
            var expected = moved.Distortion(logical).Decompose();
            Assert.That(Visual(pot).localScale.x, Is.EqualTo(expected.ScaleX).Within(Tolerance));
            Assert.That(Visual(pot).localScale.y, Is.EqualTo(expected.ScaleY).Within(Tolerance));
            AssertDistortion(pot, moved.Distortion(logical));
            Assert.That(ContentStore.AnyDirty, Is.True, "保存はしない");

            // 影の濃さ = 0.8 × (1 − 高さ 1 ÷ 消える高さ 4) = 0.6（12.5）
            ContentStore.Edit(data =>
            {
                data.Visuals.Kitchen["pot"].Elevation = 1f;
                data.Visuals.Stage.ShadowOpacity = 0.8f;
                data.Visuals.Stage.ShadowFadeElevation = 4f;
            });
            EditorPreview.Refresh();
            Assert.That(Shadow(pot).enabled, Is.True);
            Assert.That(Shadow(pot).color.a, Is.EqualTo(0.6f).Within(Tolerance));

            ContentStore.Edit(data => data.Visuals.Stage.ShadowOpacity = 0f);
            EditorPreview.Refresh();
            Assert.That(Shadow(pot).enabled, Is.False);
        }

        [UnityTest, Description("B14-08")]
        public IEnumerator 読み直しですべてのViewを表示し直す()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var bug = Place(GameSlotIds.Bug, new Vector2(5f, 3f));
            EditorPreview.Refresh();

            WriteScales(1.5f, 2.5f);
            ContentStore.Reload();
            for (var limit = After(MaxWaitSeconds); Art(bug).transform.localScale.x < 2f && Before(limit);) yield return null;

            Assert.That(Art(pot).transform.localScale.x, Is.EqualTo(1.5f).Within(Tolerance));
            Assert.That(Art(bug).transform.localScale.x, Is.EqualTo(2.5f).Within(Tolerance));
        }

        // ContentStore を通さず、外のツールと同じようにファイルだけを変える
        void WriteScales(float pot, float bug)
        {
            var document = new ContentDocument(contentDirectory);
            document.Current.Visuals.Kitchen["pot"].Scale = pot;
            document.Current.Visuals.Hazard["bug"].Scale = bug;
            document.MarkEdited();
            document.SaveAll();
        }

        [Test, Description("B14-09")]
        public void 読めない内容になったら最後に読めた内容で描く()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            WriteScales(1.5f, 2.5f);
            ContentStore.Reload();
            EditorPreview.Refresh();

            var path = Path.Combine(contentDirectory, ContentFiles.Visuals);
            var valid = File.ReadAllText(path);
            File.WriteAllText(path, "{");
            ContentStore.Reload();
            Assert.That(ContentStore.Current, Is.Null);
            var bug = Place(GameSlotIds.Bug, new Vector2(5f, 3f));
            EditorPreview.Refresh();

            Assert.That(Art(pot).sprite.name, Is.EqualTo(GameSlotIds.Pot));
            Assert.That(Art(pot).transform.localScale.x, Is.EqualTo(1.5f).Within(Tolerance));
            Assert.That(Art(pot).sortingOrder, Is.EqualTo(-200));
            AssertDistortion(pot, Sample.Distortion(new Vector2(3f, 2f)));
            Assert.That(Art(bug).transform.localScale.x, Is.EqualTo(2.5f).Within(Tolerance), "新しい View も前の内容で表示する");

            File.WriteAllText(path, valid);
            WriteScales(3f, 2.5f);
            ContentStore.Reload();
            EditorPreview.Refresh();
            Assert.That(Art(pot).transform.localScale.x, Is.EqualTo(3f).Within(Tolerance));
        }

        [Test, Description("B14-10")]
        public void 受け渡し口の数だけ絵を作り投影した位置に置く()
        {
            var layout = PlaceLayout();
            EditorPreview.Refresh();

            var ports = EditorPreview.PortsOf(layout);
            Assert.That(ports.Select(p => p.name), Is.EqualTo(Enumerable.Range(0, 6).Select(i => "__port" + i)));
            for (int i = 0; i < ports.Count; i++)
            {
                Assert.That(ports[i].transform.parent, Is.SameAs(layout.transform));
                Assert.That(ports[i].SlotId, Is.EqualTo(GameSlotIds.Port));
                Assert.That(Art(ports[i]).sprite.name, Is.EqualTo(GameSlotIds.Port));
                AssertAt(ports[i], EditorStage.Current(out _).ToWorld(layout.Ports[i]));
                AssertDistortion(ports[i], Sample.Distortion(GameSlotIds.Port, layout.Ports[i]));
            }

            var before = ports.Select(p => (Vector2)p.transform.position).ToList();
            layout.transform.position = new Vector3(100f, 100f, 0f);
            EditorPreview.UpdatePlacements();
            for (int i = 0; i < ports.Count; i++) AssertAt(ports[i], before[i]);
        }

        [Test]
        public void 口を左手前から右奥に動かすと接地点を保って反転と倍率が切り替わる()
        {
            var layout = PlaceLayout();
            EditorPreview.Refresh();
            var port = EditorPreview.PortsOf(layout)[0];

            float MoveAndCheck(Vector2 logical, float direction)
            {
                StageLayoutEditor.Move(layout, StageLayoutEditor.Point.Port, 0, logical);
                EditorPreview.UpdatePlacements();
                AssertAt(port, Sample.ToWorld(logical));
                AssertDistortion(port, Sample.Distortion(GameSlotIds.Port, logical));

                var art = Art(port).transform;
                var right = art.TransformVector(Vector3.right);
                var up = art.TransformVector(Vector3.up);
                Assert.That(up.y, Is.GreaterThan(0f));
                Assert.That(right.x, Is.EqualTo(direction * up.y).Within(Tolerance));
                Assert.That(right.y, Is.EqualTo(0f).Within(Tolerance));
                Assert.That(up.x, Is.EqualTo(0f).Within(Tolerance));
                return up.y;
            }

            var near = MoveAndCheck(new Vector2(1f, 1f), -1f);
            var far = MoveAndCheck(new Vector2(11f, 5f), 1f);
            Assert.That(far, Is.LessThan(near));
        }

        [Test, Description("B14-11")]
        public void 口を動かすと同じ絵が付いてきて1回のUndoで戻る()
        {
            var layout = PlaceLayout();
            EditorPreview.Refresh();
            var before = EditorPreview.PortsOf(layout).ToList();
            var original = layout.Ports[1];
            Undo.IncrementCurrentGroup();

            StageLayoutEditor.Move(layout, StageLayoutEditor.Point.Port, 1, new Vector2(1f, 2.5f));
            Assert.That(EditorPreview.UpdatePlacements(), Is.True);
            AssertAt(before[1], Sample.ToWorld(new Vector2(1f, 2.5f)));
            Assert.That(EditorPreview.UpdatePlacements(), Is.False, "変わっていなければ描き直さない");
            EditorPreview.Refresh();
            Assert.That(EditorPreview.PortsOf(layout), Is.EqualTo(before));

            Undo.PerformUndo();
            Assert.That(layout.Ports[1], Is.EqualTo(original));
        }

        [Test, Description("B14-12")]
        public void 口の数が変わったら作り直す()
        {
            var layout = PlaceLayout();
            EditorPreview.Refresh();

            foreach (int count in new[] { 4, 8 })
            {
                SetPortCount(layout, count);
                EditorPreview.Refresh();
                Assert.That(EditorPreview.PortsOf(layout).Count, Is.EqualTo(count));
                Assert.That(Children(layout, "__port").Select(c => c.name),
                    Is.EquivalentTo(Enumerable.Range(0, count).Select(i => "__port" + i)));
            }

            var parent = layout.transform;
            Object.DestroyImmediate(layout);
            EditorPreview.Refresh();
            Assert.That(Children(parent, "__port"), Is.Empty);
        }

        [Test, Description("B14-13")]
        public void 口の絵はクリックの対象から外れる()
        {
            var layout = PlaceLayout();
            EditorPreview.Refresh();

            Assert.That(EditorPreview.PortsOf(layout).Count, Is.EqualTo(6));
            foreach (var port in EditorPreview.PortsOf(layout))
            {
                // 絵を持つのは子なので、根元だけでなく子も1つずつ確かめる
                var targets = port.GetComponentsInChildren<Transform>(true);
                Assert.That(targets.Select(t => t.name), Is.EquivalentTo(new[]
                {
                    port.name, EntityView.VisualName, EntityView.ArtName, EntityView.ContentName, EntityView.ShadowName
                }));
                foreach (var target in targets)
                    Assert.That(SceneVisibilityManager.instance.IsPickingDisabled(target.gameObject, false), Is.True,
                        $"{port.name}/{target.name}");
            }
            Assert.That(SceneVisibilityManager.instance.IsPickingDisabled(layout.gameObject, false), Is.False);
        }

        [UnityTest, Description("B14-36")]
        public IEnumerator 口数をUndoしても次の更新やRedoまで口の絵を選択できない()
        {
            var layout = PlaceLayout();
            void AssertPicking(int count, string step)
            {
                var ports = EditorPreview.PortsOf(layout);
                Assert.That(ports.Count, Is.EqualTo(count), step);
                var targets = ports.SelectMany(port => port.GetComponentsInChildren<Transform>(true)).ToArray();
                Assert.That(targets.Length, Is.EqualTo(count * 5), step);
                foreach (var t in targets)
                    Assert.That(SceneVisibilityManager.instance.IsPickingDisabled(t.gameObject, false), Is.True,
                        $"{step}: {t.name}");
            }

            EditorPreview.Refresh();
            AssertPicking(6, "初回");
            Undo.IncrementCurrentGroup();
            using var serialized = new SerializedObject(layout);
            serialized.FindProperty("ports").arraySize = 4;
            serialized.ApplyModifiedProperties();
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            EditorPreview.Refresh();
            AssertPicking(4, "口数変更後");
            // 口の作り直しで予約された更新を先に消化する。
            yield return null;
            yield return null;

            Undo.PerformUndo();
            AssertPicking(4, "Undo 直後");
            Assert.That(layout.Ports.Count, Is.EqualTo(6));
            var deadline = After(MaxWaitSeconds);
            while (EditorPreview.PortsOf(layout).Count != 6 && Before(deadline)) yield return null;
            AssertPicking(6, "Undo の次の更新後");
            yield return null;
            yield return null;

            Undo.PerformRedo();
            AssertPicking(6, "Redo 直後");
            Assert.That(layout.Ports.Count, Is.EqualTo(4));
            deadline = After(MaxWaitSeconds);
            while (EditorPreview.PortsOf(layout).Count != 4 && Before(deadline)) yield return null;
            AssertPicking(4, "Redo の次の更新後");
        }

        [Test, Description("B14-14")]
        public void プレビューの子は保存されない()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            EditorPreview.Refresh();

            var preview = pot.GetComponentsInChildren<Transform>(true).Where(t => t != pot.transform)
                .Concat(layout.GetComponentsInChildren<Transform>(true).Where(t => t != layout.transform)).ToList();
            Assert.That(preview.Select(t => t.name), Is.SupersetOf(new[]
            {
                EntityView.VisualName, EntityView.ArtName, EntityView.ContentName, EntityView.ShadowName, "__port0"
            }));
            const HideFlags flags = HideFlags.DontSave | HideFlags.NotEditable;
            foreach (var child in preview)
                Assert.That(child.gameObject.hideFlags & flags, Is.EqualTo(flags), child.name);

            var scenePath = $"{folder}/preview.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            var prefabPath = $"{folder}/preview.prefab";
            Assert.That(PrefabUtility.SaveAsPrefabAsset(pot.gameObject, prefabPath), Is.Not.Null);
            Assert.That(File.ReadAllText(scenePath), Does.Contain(pot.name));
            Assert.That(File.ReadAllText(prefabPath), Does.Contain("slotId: " + GameSlotIds.Pot));
            foreach (var path in new[] { scenePath, prefabPath })
            {
                var text = File.ReadAllText(path);
                foreach (var name in new[] { "__visual", "__art", "__content", "__shadow", "__port" })
                    Assert.That(text, Does.Not.Contain(name), path);
                Assert.That(PreviewSaveCheck.FindNames(text), Is.Empty, path);
            }
        }

        [Test, Description("B14-37")]
        public void 手で置いた同名の子孫はプレビューを消しても保存して開き直しても残る()
        {
            var view = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var shadow = Create("__shadow");
            shadow.transform.SetParent(view.transform, false);
            shadow.AddComponent<SpriteRenderer>().color = Color.magenta;
            var decoration = Create("Decoration");
            decoration.transform.SetParent(view.transform, false);
            var content = Create("__content");
            content.transform.SetParent(decoration.transform, false);

            void CheckManualChildren()
            {
                Assert.That(shadow != null && content != null, Is.True);
                Assert.That(shadow.hideFlags, Is.EqualTo(HideFlags.None));
                Assert.That(content.hideFlags, Is.EqualTo(HideFlags.None));
                Assert.That(shadow.GetComponent<SpriteRenderer>().color, Is.EqualTo(Color.magenta));
            }

            EditorPreview.Refresh();
            view.transform.position += Vector3.right;
            EditorPreview.UpdatePlacements();
            CheckManualChildren();
            EditorPreview.Clear();
            CheckManualChildren();
            Assert.That(view.transform.childCount, Is.EqualTo(2));
            EditorPreview.Refresh();
            var path = $"{folder}/manual.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
            bool onlyScene = SceneManager.sceneCount == 1;
            if (!onlyScene) CloseScene();
            scene = EditorSceneManager.OpenScene(path, onlyScene ? OpenSceneMode.Single : OpenSceneMode.Additive);
            var root = scene.GetRootGameObjects().Single().transform;
            Assert.That(root.childCount, Is.EqualTo(2), "生成物だけ保存しない");
            shadow = root.Find("__shadow").gameObject;
            content = root.Find("Decoration/__content").gameObject;
            CheckManualChildren();
        }

        [TestCase("__visual/__art")]
        [TestCase("__visual/__art/__content")]
        [TestCase("__shadow")]
        [Description("B14-38")]
        public void Rendererだけを失ったら配置を保留して次の更新で直す(string path)
        {
            var view = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            Object.DestroyImmediate(view.transform.Find(path).GetComponent<SpriteRenderer>());
            view.transform.position += Vector3.right;
            Assert.That(EditorPreview.IsStale(), Is.True);
            Assert.That(EditorPreview.UpdatePlacements(), Is.False);
            EditorPreview.Refresh();
            Assert.That(view.transform.Find(path).GetComponent<SpriteRenderer>() != null, Is.True);
            Assert.That(EditorPreview.IsStale(), Is.False);
            Assert.That(Art(view).sprite.name, Is.EqualTo(GameSlotIds.Pot));
        }

        [TestCase(EntityView.VisualName)]
        [TestCase(EntityView.ShadowName)]
        [Description("B14-39")]
        public void 絵だけを複製しても手配置の同名の子は残り複製は保存されない(string name)
        {
            var view = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            var copy = Object.Instantiate(view.transform.Find(name).gameObject, view.transform);
            copy.name = name + " (1)";
            copy.hideFlags = HideFlags.None;
            var manual = Create(name);
            manual.transform.SetParent(view.transform, false);

            var nested = Create("ManualDecoration");
            nested.transform.SetParent(copy.GetComponentsInChildren<Transform>(true).Last(), false);
            var position = nested.transform.position;

            bool stale = EditorPreview.IsStale();
            EditorPreview.Refresh();

            Assert.That(manual != null, Is.True);
            Assert.That(manual.hideFlags, Is.EqualTo(HideFlags.None));
            Assert.That(view.HasPreviewParts, Is.True);
            Assert.That(EditorPreview.IsStale(), Is.False);
            var path = $"{folder}/duplicate.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("m_Name: " + name));
            Assert.That(text, Does.Not.Contain(name + " (1)"));
            Assert.That(stale, Is.True);
            Assert.That(copy == null, Is.True);
            Assert.That(nested != null, Is.True);
            Assert.That(nested.transform.parent, Is.EqualTo(view.transform));
            Assert.That(Vector3.Distance(nested.transform.position, position), Is.LessThan(Tolerance));
            Assert.That(text, Does.Contain("m_Name: ManualDecoration"));

            var asset = PrefabUtility.SaveAsPrefabAsset(view.gameObject, $"{folder}/duplicate.prefab");
            Assert.That(asset.transform.Find("ManualDecoration"), Is.Not.Null);
            Assert.That(asset.transform.Find(name), Is.Not.Null);
            Assert.That(asset.GetComponentsInChildren<PreviewPart>(true), Is.Empty);
            bool onlyScene = SceneManager.sceneCount == 1;
            if (!onlyScene) CloseScene();
            scene = EditorSceneManager.OpenScene(path, onlyScene ? OpenSceneMode.Single : OpenSceneMode.Additive);
            Assert.That(scene.GetRootGameObjects().Single().transform.Find("ManualDecoration"), Is.Not.Null);
        }

        [TestCase(EntityView.ShadowName)]
        [TestCase(EntityView.VisualName)]
        [Description("B14-39")]
        public void 手配置の枝に複製した絵もシーンとPrefabに残さない(string name)
        {
            var view = Place(GameSlotIds.Pot, Vector2.zero);
            var manual = Create("Manual");
            manual.transform.SetParent(view.transform, false);
            EditorPreview.Refresh();
            var original = view.transform.Find(name);
            var copy = Object.Instantiate(original.gameObject, manual.transform);
            copy.name = name + "Orphan";
            copy.hideFlags = HideFlags.None;
            var child = Create("Decoration");
            child.transform.SetParent(copy.transform, false);

            bool stale = EditorPreview.IsStale();
            EditorPreview.Refresh();

            var path = $"{folder}/manual-branch.unity";
            var prefab = $"{folder}/manual-branch.prefab";
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
            var asset = PrefabUtility.SaveAsPrefabAsset(view.gameObject, prefab);
            AssertNotSaved(path);
            AssertNotSaved(prefab);
            Assert.That(asset.transform.Find("Manual/Decoration"), Is.Not.Null);
            Assert.That(child.transform.parent, Is.EqualTo(manual.transform));
            Assert.That(original != null && copy == null, Is.True);
            Assert.That(stale, Is.True);
            Assert.That(EditorPreview.IsStale(), Is.False);
        }

        [TestCase(EntityView.VisualName, true, false)]
        [TestCase(EntityView.ShadowName, true, false)]
        [TestCase(EntityView.VisualName, false, false)]
        [TestCase(EntityView.ShadowName, false, false)]
        [TestCase(EntityView.ShadowName, true, true)]
        [Description("B14-42")]
        public void 更新で複製の子を退避してからPrefabを直接保存する(string name, bool keepFlags, bool nested)
        {
            var view = Place(GameSlotIds.Pot, Vector2.zero);
            var group = Create("ManualGroup");
            group.transform.SetParent(view.transform, false);
            var keep = Create("KeepDecoration");
            keep.transform.SetParent(group.transform, false);
            var position = new Vector3(1f, 2f, 0f);
            EditorPreview.Refresh();
            var original = view.transform.Find(name);
            var copy = GameObjectUtility.DuplicateGameObject(original.gameObject);
            Assert.That(copy.hideFlags & HideFlags.DontSaveInEditor, Is.EqualTo(HideFlags.DontSaveInEditor));
            if (!keepFlags) copy.hideFlags = HideFlags.None;
            if (nested) group.transform.SetParent(view.transform.Find(EntityView.VisualName), true);
            copy.transform.SetParent(group.transform, true);
            // 手作業で階層を組み替えた後のワールド位置を、回収と保存の前後で比べる。
            keep.transform.position = position;
            keep.transform.SetParent(copy.transform, true);
            Assert.That(Vector3.Distance(keep.transform.position, position), Is.LessThan(Tolerance), "回収直前");

            bool stale = EditorPreview.IsStale();
            EditorPreview.Refresh();
            EditorPreview.Refresh();

            Assert.That(keep.transform.parent, Is.EqualTo(group.transform), "保存を待たず更新で退避する");
            Assert.That(Vector3.Distance(keep.transform.position, position), Is.LessThan(Tolerance), "回収直後");
            Assert.That(original != null && copy == null, Is.True);
            // SaveAsPrefabAsset は保存前通知を通らない。先に Refresh で回収し、シーン保存の助けなしで検査する。
            var prefab = $"{folder}/keep.prefab";
            Assert.That(PrefabUtility.SaveAsPrefabAsset(view.gameObject, prefab), Is.Not.Null);
            AssertSavedDecoration(prefab, position);
            var path = $"{folder}/keep.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
            AssertNotSaved(path);
            Assert.That(File.ReadAllText(path), Does.Contain("m_Name: KeepDecoration"));
            Assert.That(keep.transform.parent, Is.EqualTo(group.transform));
            Assert.That(Vector3.Distance(keep.transform.position, position), Is.LessThan(Tolerance));
            Assert.That(stale, Is.True);
            Assert.That(EditorPreview.IsStale(), Is.False);

            bool onlyScene = SceneManager.sceneCount == 1;
            if (!onlyScene) CloseScene();
            scene = EditorSceneManager.OpenScene(path, onlyScene ? OpenSceneMode.Single : OpenSceneMode.Additive);
            AssertSingleDecoration(scene.GetRootGameObjects().Single(), position);
        }

        [TestCase(EntityView.VisualName, true, false)]
        [TestCase(EntityView.ShadowName, true, false)]
        [TestCase(EntityView.VisualName, false, false)]
        [TestCase(EntityView.ShadowName, false, false)]
        [TestCase(EntityView.ShadowName, true, true)]
        [TestCase(null, true, true)]
        [Description("B14-45")]
        public void PrefabStageの即時保存でも生成物だけを除く(string name, bool keepFlags, bool nested)
        {
            var view = Place(GameSlotIds.Pot, Vector2.zero);
            var path = $"{folder}/immediate.prefab";
            Assert.That(PrefabUtility.SaveAsPrefabAsset(view.gameObject, path), Is.Not.Null);
            Object.DestroyImmediate(view.gameObject);
            var position = new Vector3(1f, 2f, 0f);
            try
            {
                var stage = PrefabStageUtility.OpenPrefab(path);
                var root = stage.prefabContentsRoot.transform;
                EditorPreview.Refresh();
                var group = new GameObject("ManualGroup").transform;
                group.SetParent(root, false);
                var keep = new GameObject("KeepDecoration").transform;
                keep.SetParent(group, false);
                keep.position = position;
                if (nested) group.SetParent(root.Find(EntityView.VisualName), true);
                GameObject copy = null;
                if (name != null)
                {
                    copy = GameObjectUtility.DuplicateGameObject(root.Find(name).gameObject);
                    Assert.That(copy.hideFlags & HideFlags.DontSaveInEditor, Is.EqualTo(HideFlags.DontSaveInEditor));
                    if (!keepFlags) copy.hideFlags = HideFlags.None;
                    copy.transform.SetParent(group, true);
                    keep.SetParent(copy.transform, true);
                }

                // Unity 6000.3 では Prefab Stage の保存操作は非公開。テストだけで通常の保存経路を呼ぶ。
                var save = typeof(PrefabStage).GetMethod("SavePrefab",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null);
                Assert.That(save, Is.Not.Null);
                save.Invoke(stage, null);
                Assert.That(copy == null, Is.True);
                Assert.That(keep.parent, Is.EqualTo(group));
            }
            finally
            {
                StageUtility.GoToMainStage();
            }
            AssertSavedDecoration(path, position);
        }

        static void AssertSavedDecoration(string path, Vector3 position)
        {
            AssertNotSaved(path);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                AssertSingleDecoration(root, position);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void AssertSingleDecoration(GameObject root, Vector3 position)
        {
            var saved = root.transform.Find("ManualGroup/KeepDecoration");
            Assert.That(saved, Is.Not.Null);
            var children = root.GetComponentsInChildren<Transform>(true);
            Assert.That(children.Count(t => t.name == "ManualGroup"), Is.EqualTo(1));
            Assert.That(children.Count(t => t.name == "KeepDecoration"), Is.EqualTo(1));
            Assert.That(Vector3.Distance(saved.position, position), Is.LessThan(Tolerance));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Description("B14-46")]
        public void 正規の絵の下の手配置グループを即時保存する(bool duplicate)
        {
            var view = Place(GameSlotIds.Pot, Vector2.zero);
            EditorPreview.Refresh();
            var group = Create("ManualGroup").transform;
            group.SetParent(view.transform.Find(EntityView.VisualName), true);
            var parent = group;
            if (duplicate)
            {
                parent = GameObjectUtility.DuplicateGameObject(view.transform.Find(EntityView.ShadowName).gameObject).transform;
                parent.SetParent(group, true);
            }
            var keep = Create("KeepDecoration").transform;
            keep.SetParent(parent, true);
            var position = new Vector3(1f, 2f, 0f);
            keep.position = position;
            Assert.That(Vector3.Distance(keep.position, position), Is.LessThan(Tolerance), "保存直前");

            var path = $"{folder}/nested.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
            AssertNotSaved(path);
            Assert.That(File.ReadAllText(path), Does.Contain("m_Name: KeepDecoration"));
            Assert.That(group.parent, Is.EqualTo(view.transform));
            Assert.That(keep.parent, Is.EqualTo(group));
            Assert.That(Vector3.Distance(keep.position, position), Is.LessThan(Tolerance), "保存直後");
            bool onlyScene = SceneManager.sceneCount == 1;
            if (!onlyScene) CloseScene();
            scene = EditorSceneManager.OpenScene(path, onlyScene ? OpenSceneMode.Single : OpenSceneMode.Additive);
            AssertSingleDecoration(scene.GetRootGameObjects().Single(), position);
        }

        [Test, Description("B14-47")]
        public void 保存したシーンだけ手配置を戻し正規の絵と影は作り直さない()
        {
            var path = $"{folder}/target.unity";
            var target = Place(GameSlotIds.Pot, Vector2.zero);
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
            var other = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var untouched = Place(GameSlotIds.Pot, Vector2.zero);
                SceneManager.MoveGameObjectToScene(untouched.gameObject, other);
                EditorPreview.Refresh();
                var visual = Visual(target);
                var shadow = Shadow(target);
                var otherVisual = Visual(untouched);
                Assert.That(visual != null && shadow != null && otherVisual != null, Is.True);
                var saved = Create("KeepDecoration").transform;
                saved.SetParent(visual, false);
                var manual = Create("KeepDecoration").transform;
                SceneManager.MoveGameObjectToScene(manual.gameObject, other);
                manual.SetParent(otherVisual, false);
                manual.position = new Vector3(1f, 2f, 0f);
                var position = manual.position;
                bool dirty = other.isDirty;

                Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);

                AssertNotSaved(path);
                Assert.That(File.ReadAllText(path), Does.Contain("m_Name: KeepDecoration"));
                Assert.That(saved.parent, Is.SameAs(target.transform));
                Assert.That(Visual(target), Is.SameAs(visual));
                Assert.That(Shadow(target), Is.SameAs(shadow));
                Assert.That(manual.parent, Is.SameAs(otherVisual));
                Assert.That(Vector3.Distance(manual.position, position), Is.LessThan(Tolerance));
                Assert.That(other.isDirty, Is.EqualTo(dirty));
            }
            finally
            {
                EditorSceneManager.CloseScene(other, true);
            }
        }

        [TestCase(EntityView.VisualName, HideFlags.None, "ManualGroup")]
        [TestCase(EntityView.ShadowName, HideFlags.None, "ManualGroup")]
        [TestCase(EntityView.ShadowName, HideFlags.DontSave | HideFlags.NotEditable, "ManualGroup")]
        [TestCase(EntityView.ShadowName, HideFlags.DontSave | HideFlags.NotEditable, "")]
        [TestCase(EntityView.ShadowName, HideFlags.DontSave | HideFlags.NotEditable, EntityView.VisualName)]
        [Description("B14-43")]
        public void 複製直後のシーン保存でも生成物だけを除く(string name, HideFlags flags, string parent)
        {
            var view = Place(GameSlotIds.Pot, Vector2.zero);
            var group = Create("ManualGroup");
            group.transform.SetParent(view.transform, false);
            EditorPreview.Refresh();
            var target = parent == "" ? view.transform : view.transform.Find(parent);
            var original = view.transform.Find(name);
            var copy = Object.Instantiate(original.gameObject, target);
            copy.hideFlags = flags;
            var keep = Create("KeepDecoration");
            keep.transform.SetParent(copy.transform, false);

            var path = $"{folder}/immediate.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
            AssertNotSaved(path);
            Assert.That(File.ReadAllText(path), Does.Contain("m_Name: KeepDecoration"));
            Assert.That(keep.transform.parent, Is.EqualTo(parent == "ManualGroup" ? group.transform : view.transform));
            Assert.That(original != null && copy == null, Is.True);
            Assert.That(view.HasPreviewParts, Is.True);
        }

        [TestCase(EntityView.VisualName)]
        [TestCase(EntityView.ShadowName)]
        [Description("B14-44")]
        public void 元の絵を別の親に移しても元のViewの絵と影が復旧する(string name)
        {
            var view = Place(GameSlotIds.Pot, Vector2.zero);
            var other = Create("OtherRoot");
            EditorPreview.Refresh();
            var moved = view.transform.Find(name);
            moved.SetParent(other.transform, true);
            Assert.That(EditorPreview.IsStale(), Is.True);

            EditorPreview.Refresh();

            Assert.That(moved == null, Is.True);
            Assert.That(other.transform.childCount, Is.Zero);
            Assert.That(view.HasPreviewParts, Is.True);
            Assert.That(view.transform.Find(EntityView.VisualName), Is.Not.Null);
            Assert.That(view.transform.Find(EntityView.ShadowName), Is.Not.Null);
            Assert.That(EditorPreview.IsStale(), Is.False);
        }

        [Test, Description("B14-40")]
        public void 口と同じ接頭辞の手配置Viewにも絵が付きスロット変更に追従する()
        {
            var view = Place(GameSlotIds.Pot, Vector2.zero);
            view.name = "__portGuide";
            EditorPreview.Refresh();
            Assert.That(view.HasPreviewParts, Is.True);
            view.SlotId = "";
            EditorPreview.Refresh();
            Assert.That(view.HasPreviewParts, Is.False);
            Assert.That(view != null, Is.True);
        }

        [Test, Description("B14-41")]
        public void 同じ物体にViewが二つあっても再生成を繰り返さない()
        {
            var view = Create("B14_multiple").AddComponent<EntityView>();
            view.SlotId = GameSlotIds.Pot;
            var second = view.gameObject.AddComponent<EntityView>();
            second.SlotId = GameSlotIds.Port;
            EditorPreview.Refresh();
            Assert.That(EditorPreview.IsStale(), Is.False);
            var visual = Visual(view);
            Assert.That(visual, Is.Not.Null);
            EditorPreview.Refresh();
            Assert.That(Visual(view), Is.SameAs(visual));

            second.SlotId = "";
            Assert.That(UnityEditorInternal.ComponentUtility.MoveComponentUp(second), Is.True);
            Assert.That(view.GetComponent<EntityView>(), Is.SameAs(second));
            EditorPreview.Refresh();
            Assert.That(view.HasPreviewParts, Is.False);
            Assert.That(EditorPreview.IsStale(), Is.False);
            Assert.That(UnityEditorInternal.ComponentUtility.MoveComponentUp(view), Is.True);
            second.SlotId = GameSlotIds.Port;
            EditorPreview.Refresh();
            Assert.That(view.HasPreviewParts, Is.True);
            Object.DestroyImmediate(view);
            EditorPreview.Refresh();
            Assert.That(second.HasPreviewParts, Is.True);
            Assert.That(EditorPreview.IsStale(), Is.False);
        }

        // 複製で DontSave が落ちても、手動の子に影響を与えずにプレビューを復旧する
        [TestCase(false)]
        [TestCase(true)]
        [Description("B14-32")]
        public void 複製で目印が落ちた子にも保存除けの目印を付け直す(bool clearSlot)
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            var copy = Object.Instantiate(pot.gameObject);
            SceneManager.MoveGameObjectToScene(copy, scene);
            copy.name = "B14_copy";
            var children = copy.GetComponentsInChildren<Transform>(true).Where(t => t != copy.transform).ToList();
            Assert.That(children.Select(t => t.name), Is.SupersetOf(new[]
            {
                EntityView.VisualName, EntityView.ArtName, EntityView.ContentName, EntityView.ShadowName
            }), "前提: 複製に画像と影の子が付いてくる");
            foreach (var child in children) child.gameObject.hideFlags = HideFlags.None;
            if (clearSlot) copy.GetComponent<EntityView>().SlotId = "";

            EditorPreview.Refresh();

            Assert.That(copy.transform.childCount, Is.EqualTo(clearSlot ? 0 : 2));
            Assert.That(EditorPreview.IsStale(), Is.False);
            const HideFlags flags = HideFlags.DontSave | HideFlags.NotEditable;
            foreach (var child in copy.GetComponentsInChildren<Transform>(true).Where(t => t != copy.transform))
                Assert.That(child.gameObject.hideFlags & flags, Is.EqualTo(flags), child.name);

            var scenePath = $"{folder}/copied.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            var text = File.ReadAllText(scenePath);
            Assert.That(text, Does.Contain("B14_copy"));
            foreach (var name in new[] { "__visual", "__art", "__content", "__shadow", "__port" })
                Assert.That(text, Does.Not.Contain(name));
            Assert.That(PreviewSaveCheck.FindNames(text), Is.Empty);
        }

        // 影を落とすかはスロットの shadow で決める（12.5）。判定形状があり、調理台の上の足元でも、shadow が false なら出さない
        [Test, Description("B14-33")]
        public void 影を落とさないスロットには判定形状があっても影を出さない()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var ice = Place(GameSlotIds.Ice, new Vector2(5f, 3f));
            var oil = Place(GameSlotIds.Oil, new Vector2(7f, 2f));

            EditorPreview.Refresh();

            AssertShadow(pot, 0.5f, pot.transform.position);
            Assert.That(Shadow(ice).enabled, Is.False);
            Assert.That(Shadow(oil).enabled, Is.False);
        }

        // 絵の SpriteRenderer は __visual の下の __art にある。__art だけが消えても「表示済み」のままにしない
        [Test, Description("B14-34")]
        public void 絵の部品だけが消えたViewは更新で作り直す()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            Assert.That(EditorPreview.IsStale(), Is.False, "前提: 表示した直後は更新の必要が無い");
            Object.DestroyImmediate(Visual(pot).Find(EntityView.ArtName).gameObject);

            Assert.That(EditorPreview.IsStale(), Is.True);
            EditorPreview.Refresh();

            Assert.That(EditorPreview.IsStale(), Is.False);
            Assert.That(Art(pot).sprite, Is.Not.Null);
            pot.transform.position = Sample.ToWorld(new Vector2(1f, 5f));
            Assert.DoesNotThrow(() => EditorPreview.UpdatePlacements());
            AssertDistortion(pot, Sample.Distortion(new Vector2(1f, 5f)));
        }

        // __content は __art の下にある。これだけが消えても「表示済み」のままにせず、ほかの View の更新も止めない
        [Test, Description("B14-35")]
        public void 中身の部品だけが消えたViewは更新で作り直し他のViewの更新を止めない()
        {
            var broken = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var other = Place(GameSlotIds.Pot, new Vector2(1f, 5f));
            EditorPreview.Refresh();
            Assert.That(EditorPreview.IsStale(), Is.False, "前提: 表示した直後は更新の必要が無い");
            Object.DestroyImmediate(Art(broken).transform.Find(EntityView.ContentName).gameObject);

            Assert.That(EditorPreview.IsStale(), Is.True);
            ContentStore.Edit(data => data.Visuals.Kitchen["pot"].Scale = 2f);
            Assert.DoesNotThrow(() => EditorPreview.Refresh());

            Assert.That(EditorPreview.IsStale(), Is.False);
            Assert.That(Art(broken).transform.Find(EntityView.ContentName), Is.Not.Null);
            Assert.That(Art(broken).transform.localScale.x, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(Art(other).transform.localScale.x, Is.EqualTo(2f).Within(Tolerance));
            broken.transform.position = Sample.ToWorld(new Vector2(1f, 4f));
            Assert.DoesNotThrow(() => EditorPreview.UpdatePlacements());
            AssertDistortion(broken, Sample.Distortion(new Vector2(1f, 4f)));
        }

        [Test, Description("B14-25")]
        public void Prefabのインスタンスの変更点にプレビューの子が混ざらない()
        {
            var source = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var path = $"{folder}/pot.prefab";
            var asset = PrefabUtility.SaveAsPrefabAsset(source.gameObject, path);
            Assert.That(asset, Is.Not.Null);
            Object.DestroyImmediate(source.gameObject);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            Assert.That(EditorSceneManager.SaveScene(scene, $"{folder}/instance.unity"), Is.True);

            EditorPreview.Refresh();

            Assert.That(Children(instance.transform, "__").Count, Is.EqualTo(2));
            Assert.That(PrefabUtility.GetAddedGameObjects(instance), Is.Empty);
            Assert.That(PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false), Is.False);
            Assert.That(scene.isDirty, Is.False);

            // Overrides の Apply All と同じ操作をしても、Prefab に書かれない
            PrefabUtility.ApplyPrefabInstance(instance, InteractionMode.AutomatedAction);
            AssertNotSaved(path);
        }

        [UnityTest, Description("B14-26")]
        public IEnumerator PrefabModeで保存してもプレビューの子が混ざらない()
        {
            var source = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var path = $"{folder}/pot.prefab";
            Assert.That(PrefabUtility.SaveAsPrefabAsset(source.gameObject, path), Is.Not.Null);
            Object.DestroyImmediate(source.gameObject);
            try
            {
                var root = PrefabStageUtility.OpenPrefab(path).prefabContentsRoot;
                yield return null;
                EditorPreview.Refresh();
                Assert.That(Children(root.transform, "__").Count, Is.EqualTo(2));

                var manual = new GameObject("Manual");
                manual.transform.SetParent(root.transform, false);
                manual.SetActive(false);
                var shadow = Object.Instantiate(root.transform.Find(EntityView.ShadowName).gameObject, manual.transform);
                shadow.hideFlags = HideFlags.None;
                EditorPreview.Refresh();
                Assert.That(shadow == null && manual != null, Is.True);
                root.GetComponent<HitShapeAuthoring>().Shape = new HitShapeData { type = HitShapeType.Circle, radius = 0.75f };
                Assert.That(PrefabUtility.SaveAsPrefabAsset(root, path), Is.Not.Null);
                Assert.That(File.ReadAllText(path), Does.Contain("radius: 0.75"), "編集した内容は保存される");
                AssertNotSaved(path);
            }
            finally
            {
                StageUtility.GoToMainStage();
            }
        }

        static void AssertNotSaved(string path)
        {
            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("slotId: " + GameSlotIds.Pot), path);
            foreach (var name in new[] { "__visual", "__art", "__content", "__shadow", "__port" })
                Assert.That(text, Does.Not.Contain(name), path);
            Assert.That(PreviewSaveCheck.FindNames(text), Is.Empty, path);
        }

        [UnityTest, Description("B14-17")]
        public IEnumerator プレビューを出してもシーンは変更済みにならない()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            Assert.That(EditorSceneManager.SaveScene(scene, $"{folder}/clean.unity"), Is.True);
            Assert.That(scene.isDirty, Is.False);

            EditorPreview.Refresh();
            EditorPreview.UpdatePlacements();
            for (int i = 0; i < 3; i++) yield return null;
            Assert.That(Visual(pot) != null && EditorPreview.PortsOf(layout).Count == 6, Is.True);
            Assert.That(scene.isDirty, Is.False);

            EditorPreview.Clear();
            Assert.That(scene.isDirty, Is.False);
        }

        [Test, Description("B14-18")]
        public void 後始末ですべて消え作り直しても二重にならない()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            EditorPreview.Refresh();
            var ports = EditorPreview.PortsOf(layout).ToList();
            Assert.That(ports.Count, Is.EqualTo(6));
            var textures = new[] { Art(pot).sprite.texture, Art(ports[0]).sprite.texture, Shadow(pot).sprite.texture };

            EditorPreview.Clear();
            Assert.That(Children(pot, "__"), Is.Empty);
            Assert.That(Children(layout, "__"), Is.Empty);
            Assert.That(ports.All(p => p == null), Is.True);
            Assert.That(textures.All(t => t == null), Is.True, "作った画像を残さない");

            void AssertOnce()
            {
                EditorPreview.Refresh();
                EditorPreview.Refresh();
                Assert.That(Children(pot, "__").Select(c => c.name),
                    Is.EquivalentTo(new[] { EntityView.VisualName, EntityView.ShadowName }));
                Assert.That(Children(layout, "__").Count, Is.EqualTo(6));
            }
            AssertOnce();

            var duplicate = Object.Instantiate(EditorPreview.PortsOf(layout)[0].gameObject, layout.transform);
            duplicate.name = "__port0 (1)";
            duplicate.hideFlags = HideFlags.None;
            AssertOnce();
            Assert.That(duplicate == null, Is.True);

            // 複製で残った、記録に無い口の絵
            var leftover = Object.Instantiate(EditorPreview.PortsOf(layout)[0].gameObject, layout.transform);
            leftover.name = "__port0";
            EditorPreview.Clear();
            Assert.That(leftover != null, Is.True, "前提: 記録に無い絵は後始末では消えない");
            AssertOnce();
            Assert.That(leftover == null, Is.True);

            // StageLayout ごと複製すると、口の絵も一緒に複製される。複製の方法によっては hideFlags が外れる
            var copy = Object.Instantiate(layout);
            Assert.That(Children(copy, "__").Count, Is.EqualTo(6), "前提");
            foreach (var child in Children(copy, "__")) child.gameObject.hideFlags = HideFlags.None;
            Object.DestroyImmediate(copy.transform.Find("__port0/__visual/__art/__content").gameObject);
            AssertOnce();
            Assert.That(Children(copy, "__").Count, Is.EqualTo(6));
            EditorPreview.Clear();
            Assert.That(Children(copy, "__"), Is.Empty);
        }

        // 名前・スロット・画像と影の子のどれか1つでもプレビューの口の絵と違えば、消さない
        [TestCase("__portal", null, false)]
        [TestCase("__portGuide", null, false)]
        [TestCase("__port0", null, false)]
        [TestCase("__port0", GameSlotIds.Port, false)]
        [TestCase("__port0", GameSlotIds.Port, true)]
        [TestCase("__port0", null, true)]
        [TestCase("__port0", GameSlotIds.Pot, true)]
        [TestCase("__port", GameSlotIds.Port, true)]
        [TestCase("__port0a", GameSlotIds.Port, true)]
        [Description("B14-31")]
        public void 管理外の子は作り直しても後始末をしても残る(string name, string slotId, bool hasPicture)
        {
            var layout = PlaceLayout();
            var own = Create(name);
            if (slotId != null) own.AddComponent<EntityView>().SlotId = slotId;
            own.transform.SetParent(layout.transform, false);
            if (hasPicture)
                foreach (var child in new[] { EntityView.VisualName, EntityView.ShadowName })
                    Create(child).transform.SetParent(own.transform, false);

            void AssertKept(string step, int ports)
            {
                Assert.That(own != null, Is.True, step);
                Assert.That(EditorPreview.PortsOf(layout).Count, Is.EqualTo(ports), step);
                Assert.That(layout.transform.childCount, Is.EqualTo(ports + 1), step);
            }
            EditorPreview.Refresh();
            AssertKept("最初の作成", 6);
            SetPortCount(layout, 4);
            EditorPreview.Refresh();
            AssertKept("口の数を変えた作り直し", 4);
            EditorPreview.Clear();
            AssertKept("後始末", 0);
            EditorPreview.Refresh();
            AssertKept("後始末の後の作り直し", 4);
        }

        // 別の名前のあいだに表示した View は、画像と影の子を持ったまま、口の絵と同じ名前になることがある
        [Test, Description("B14-31")]
        public void 表示した後に口の絵と同じ名前へ変えたViewは作り直しても残る()
        {
            var layout = PlaceLayout();
            var own = Place(GameSlotIds.Port, new Vector2(3f, 2f));
            own.transform.SetParent(layout.transform, true);
            EditorPreview.Refresh();
            Assert.That(Children(own, "__").Count, Is.EqualTo(2), "前提: 画像と影の子が付いている");

            own.name = "__port7";
            SetPortCount(layout, 4);
            EditorPreview.Refresh();
            Assert.That(own != null, Is.True, "口の数を変えた作り直し");
            Assert.That(EditorPreview.PortsOf(layout).Count, Is.EqualTo(4));
            Assert.That(layout.transform.childCount, Is.EqualTo(5));

            EditorPreview.Clear();
            EditorPreview.Refresh();
            Assert.That(own != null, Is.True, "後始末の後の作り直し");
            Assert.That(layout.transform.childCount, Is.EqualTo(5));
        }

        [Test, Description("B14-19")]
        public void シーンを閉じると口の絵が残らない()
        {
            var layout = PlaceLayout();
            Assert.That(EditorSceneManager.SaveScene(scene, $"{folder}/closing.unity"), Is.True);
            EditorPreview.Refresh();
            var ports = EditorPreview.PortsOf(layout).ToList();
            Assert.That(ports.Count, Is.EqualTo(6));

            CloseScene();

            // 絵は閉じたシーンと一緒に Unity が消す。閉じる前の後始末が無いと、このテストでは記録だけが残る
            Assert.That(EditorPreview.PortsOf(layout), Is.Empty, "閉じるときに記録も片付ける");
            Assert.That(ports.All(p => p == null), Is.True);
            Assert.That(Resources.FindObjectsOfTypeAll<EntityView>()
                .Where(v => v.name.StartsWith("__port", StringComparison.Ordinal)), Is.Empty);
        }

        [Test, Description("B14-20")]
        public void EntityViewの部品だけを外しても画像と影が残らない()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var bug = Place(GameSlotIds.Bug, new Vector2(5f, 3f));
            var (potObject, bugObject) = (pot.transform, bug.transform);
            EditorPreview.Refresh();
            Assert.That(Children(potObject, "__").Count, Is.EqualTo(2));
            Assert.That(Children(bugObject, "__").Count, Is.EqualTo(2));

            Object.DestroyImmediate(pot);
            EditorPreview.Refresh();
            Assert.That(Children(potObject, "__"), Is.Empty);
            Assert.That(Children(bugObject, "__").Count, Is.EqualTo(2), "ほかの View の絵は残す");

            // 次の更新の前に後始末が来ても残さない
            Object.DestroyImmediate(bug);
            EditorPreview.Clear();
            Assert.That(Children(bugObject, "__"), Is.Empty);
        }

        [Test, Description("B14-21")]
        public void Viewを動かすと重なり順と歪みと影が付いてくる()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            AssertShadow(pot, 0.5f, pot.transform.position);

            pot.transform.position = Sample.ToWorld(new Vector2(1f, 5f));
            Assert.That(EditorPreview.UpdatePlacements(), Is.True);

            Assert.That(Art(pot).sortingOrder, Is.EqualTo(-500));
            AssertDistortion(pot, Sample.Distortion(new Vector2(1f, 5f)));
            AssertShadow(pot, 0.5f, pot.transform.position);
            Assert.That(EditorPreview.UpdatePlacements(), Is.False, "変わっていなければ描き直さない");
        }

        // W64：歪みの強さ（stage.distortionPct）の未保存の編集も、実行時と同じ歪みで表示に効く。影と足元は変わらない
        [Test, Description("B14-07")]
        public void 未保存の歪みの強さの編集が実行時と同じ歪みで表示に反映される()
        {
            var logical = new Vector2(1f, 5f);
            var pot = Place(GameSlotIds.Pot, logical);
            EditorPreview.Refresh();
            var position = pot.transform.position;
            AssertDistortion(pot, Sample.Distortion(logical));

            ContentStore.Edit(data => data.Visuals.Stage.DistortionPct = 50f);
            EditorPreview.Refresh();

            var half = new StageProjection(new Vector2(12f, 6f), new Vector2(0f, 0f), new Vector2(16f, 0f),
                new Vector2(13.6f, 3.6f), new Vector2(2.4f, 3.6f), new Vector2(6f, 3f), 0.5f);
            var expected = half.Distortion(logical);
            Assert.That(expected, Is.Not.EqualTo(Sample.Distortion(logical)), "前提: 強さを変えると歪みが変わる");
            AssertDistortion(pot, expected);
            AssertDistortion(pot, EditorStage.Current(out _).Distortion(logical));
            AssertDistortion(pot, new StageProjection(new GameContent(ContentStore.Current, "normal").Catalog.Stage).Distortion(logical));
            Assert.That(pot.transform.position, Is.EqualTo(position), "足元は変えない");
            AssertShadow(pot, 0.5f, pot.transform.position);
            Assert.That(ContentStore.AnyDirty, Is.True, "保存はしない");
        }

        // W64：氷と油の予告の絵は落ちる範囲を示すので、強さを下げても実行時と同じく計算どおり（100%）の歪みのまま
        [Test, Description("B14-07")]
        [TestCase(GameSlotIds.Warning, 1f, 5f)]
        [TestCase(GameSlotIds.WarningBand, 11f, 3f)]
        public void 歪みの強さを下げても氷と油の予告の絵は計算どおりの歪みのまま(string slotId, float x, float z)
        {
            var logical = new Vector2(x, z);
            var view = Place(slotId, logical);
            EditorPreview.Refresh();
            AssertDistortion(view, Sample.Distortion(logical));

            ContentStore.Edit(data => data.Visuals.Stage.DistortionPct = 50f);
            EditorPreview.Refresh();

            AssertDistortion(view, Sample.Distortion(logical));
            Assert.That(EditorStage.Current(out _).DistortionStrength, Is.EqualTo(0.5f), "前提: 強さの編集が効いている");
        }

        [Test, Description("B14-22")]
        public void 判定形状を変えると影が付いてくる()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var authoring = pot.GetComponent<HitShapeAuthoring>();
            EditorPreview.Refresh();

            void AssertFollows(HitShapeData shape, HitShape expected, string change)
            {
                authoring.Shape = shape;
                Assert.That(EditorPreview.UpdatePlacements(), Is.True, change);
                AssertShadow(pot, expected, pot.transform.position);
                Assert.That(EditorPreview.UpdatePlacements(), Is.False, "変わっていなければ描き直さない: " + change);
            }

            // 1回に1つの項目だけを変え、どの項目の変更にも気づくことを確かめる
            var size = new Vector2(1f, 0.5f);
            authoring.Shape = new HitShapeData { type = HitShapeType.Circle, radius = 0.5f, size = size };
            EditorPreview.UpdatePlacements();
            AssertFollows(new HitShapeData { type = HitShapeType.Circle, radius = 1f, size = size },
                HitShape.Circle(1f, new Vec2(0f, 0f)), "半径");
            AssertFollows(new HitShapeData { type = HitShapeType.Box, radius = 1f, size = size },
                HitShape.Box(new Vec2(1f, 0.5f), new Vec2(0f, 0f)), "形の種類");
            size = new Vector2(1.6f, 0.8f);
            AssertFollows(new HitShapeData { type = HitShapeType.Box, radius = 1f, size = size },
                HitShape.Box(new Vec2(1.6f, 0.8f), new Vec2(0f, 0f)), "大きさ");
            AssertFollows(new HitShapeData { type = HitShapeType.Box, radius = 1f, size = size, offset = new Vector2(0.4f, 0.3f) },
                HitShape.Box(new Vec2(1.6f, 0.8f), new Vec2(0.4f, 0.3f)), "ずれ");

            Object.DestroyImmediate(authoring);
            Assert.That(EditorPreview.UpdatePlacements(), Is.True);
            Assert.That(Shadow(pot).enabled, Is.False);
        }

        // Vector2 の == は非有限の値どうし、Equals は NaN どうしを違う値とみなすので、
        // それで比べると毎回「変わった」になり、Scene ビューの描き直しが止まらない
        [TestCase(float.NaN, 0f)]
        [TestCase(float.PositiveInfinity, 0f)]
        [TestCase(0f, float.NegativeInfinity)]
        [Description("B14-28")]
        public void 口の座標が非有限でも描き直しが続かない(float x, float y)
        {
            var layout = PlaceLayout();
            EditorPreview.Refresh();
            var port = EditorPreview.PortsOf(layout)[0];
            var before = (Vector2)port.transform.position;

            layout.SetPort(0, new Vector2(x, y));
            EditorPreview.UpdatePlacements();
            AssertAt(port, before);
            Assert.That(EditorPreview.UpdatePlacements(), Is.False, "変わっていなければ描き直さない");

            layout.SetPort(0, new Vector2(1f, 2.5f));
            Assert.That(EditorPreview.UpdatePlacements(), Is.True);
            AssertAt(port, Sample.ToWorld(new Vector2(1f, 2.5f)));
        }

        // 1つの成分だけを NaN にし、どの成分の変更にも気づくことと、そのあと描き直しが止まることを確かめる
        [TestCase(float.NaN, 0.8f, 0.4f, 0.3f)]
        [TestCase(1.6f, float.NaN, 0.4f, 0.3f)]
        [TestCase(1.6f, 0.8f, float.NaN, 0.3f)]
        [TestCase(1.6f, 0.8f, 0.4f, float.NaN)]
        [Description("B14-28")]
        public void 判定形状がNaNでも描き直しが続かない(float width, float height, float offsetX, float offsetY)
        {
            AssertNoShadowFor(new HitShapeData
                { type = HitShapeType.Box, size = new Vector2(width, height), offset = new Vector2(offsetX, offsetY) });
        }

        [Test, Description("B14-28")]
        public void 判定形状の半径がNaNでも描き直しが続かない() =>
            AssertNoShadowFor(new HitShapeData { type = HitShapeType.Circle, radius = float.NaN });

        // NaN の形は、輪郭を投影できないことでも影が消える。輪郭が有限な形で、形の検査そのものを確かめる
        [Test, Description("B14-30")]
        public void 大きさが負の判定形状には影を出さない() =>
            AssertNoShadowFor(new HitShapeData { type = HitShapeType.Box, size = new Vector2(-1.6f, 0.8f) });

        // 正しい形 → 不正な形 → 正しい形と変え、不正なあいだだけ影が消えることと、描き直しが止まることを確かめる
        void AssertNoShadowFor(HitShapeData invalid)
        {
            var valid = new HitShapeData
                { type = HitShapeType.Box, size = new Vector2(1.6f, 0.8f), offset = new Vector2(0.4f, 0.3f) };
            var expected = HitShape.Box(new Vec2(1.6f, 0.8f), new Vec2(0.4f, 0.3f));
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var authoring = pot.GetComponent<HitShapeAuthoring>();
            authoring.Shape = valid;
            EditorPreview.Refresh();
            AssertShadow(pot, expected, pot.transform.position);

            authoring.Shape = invalid;
            Assert.That(EditorPreview.UpdatePlacements(), Is.True);
            Assert.That(Shadow(pot).enabled, Is.False, "不正な形の影は出さない");
            Assert.That(EditorPreview.UpdatePlacements(), Is.False, "変わっていなければ描き直さない");

            authoring.Shape = valid;
            Assert.That(EditorPreview.UpdatePlacements(), Is.True);
            AssertShadow(pot, expected, pot.transform.position);
        }

        // 親の拡大と子の位置がどちらも有限でも、掛け合わせて float の範囲を超えると、ワールド座標は NaN になる
        [Test, Description("B14-28")]
        public void ワールド座標がNaNでも描き直しが続かない()
        {
            void Overflow(Component target)
            {
                var parent = Create("B14_Parent").transform;
                target.transform.SetParent(parent, false);
                target.transform.localPosition = new Vector3(1e30f, 1e30f, 0f);
                parent.localScale = new Vector3(1e30f, 1e30f, 1f);
            }
            void AssertNaN(Component target) =>
                Assert.That(float.IsNaN(target.transform.position.x), Is.True, "前提: " + target.name);

            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            Overflow(pot);
            Overflow(layout);
            EditorPreview.Refresh();

            AssertNaN(pot);
            AssertNaN(EditorPreview.PortsOf(layout)[0]);
            Assert.That(Shadow(pot).enabled, Is.False);
            Assert.That(EditorPreview.UpdatePlacements(), Is.False, "変わっていなければ描き直さない");
        }

        // Scene ビューを描くたびに全員の Editor で動くので、変わっていないときはメモリを確保しない
        [Test, Description("B14-27")]
        public void 変わっていない配置の確認ではメモリを確保しない()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            EditorPreview.Refresh();
            Assert.That(Visual(pot) != null && EditorPreview.PortsOf(layout).Count == 6, Is.True);
            Assert.That(EditorPreview.UpdatePlacements(), Is.False);

            Assert.That(() => { EditorPreview.UpdatePlacements(); },
                new NotConstraint(new AllocatingGCMemoryConstraint()));
        }

        // Scene ビューの描画は、IsStale が真のあいだ Refresh を予約し続ける。1回の Refresh で必ず偽に戻す
        [Test, Description("B14-23")]
        public void 一度更新すれば描画からの作り直しが続かない()
        {
            void AssertSettles(string change)
            {
                Assert.That(EditorPreview.IsStale(), Is.True, change);
                EditorPreview.Refresh();
                Assert.That(EditorPreview.IsStale(), Is.False, change);
            }

            var view = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            AssertSettles("新しい View");
            view.SlotId = "kitchen.unknown";
            AssertSettles("visuals.json に無いスロット");
            view.SlotId = "";
            AssertSettles("空のスロット ID");
            Place(GameSlotIds.Bug, new Vector2(5f, 3f)).gameObject.SetActive(false);
            AssertSettles("非アクティブな View");
            var layout = PlaceLayout();
            AssertSettles("新しい StageLayout");
            SetPortCount(layout, 4);
            AssertSettles("口の数");
            Object.DestroyImmediate(view);
            Object.DestroyImmediate(layout);
            EditorPreview.Refresh();
            Assert.That(EditorPreview.IsStale(), Is.False, "部品を外した");
        }

        [Test, Description("B14-24")]
        public void 検証に通らない編集中は最後に読めた内容で描き壊れるたびに警告する()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            var dish = ContentStore.Current.Text.Names["fried_rice"];

            int warnings = 0;
            void Count(string message, string stackTrace, LogType type)
            {
                if (type == LogType.Warning && message.StartsWith("[Preview]", StringComparison.Ordinal)) warnings++;
            }
            Application.logMessageReceived += Count;
            try
            {
                // 四隅とは関係のない誤りがあると、四隅を動かしても絵は動かない。輪郭は編集中の四隅で描く
                ContentStore.Edit(data =>
                {
                    data.Text.Names.Remove("fried_rice");
                    data.Visuals.Stage.Corners.BackRight = new[] { 14f, 3.2f };
                });
                EditorPreview.Refresh();
                Assert.That(EditorStage.Current(out _).BackRight, Is.EqualTo(new Vector2(14f, 3.2f)));
                AssertDistortion(pot, Sample.Distortion(new Vector2(3f, 2f)));
                Assert.That(warnings, Is.EqualTo(1));

                ContentStore.Edit(data => data.Visuals.Kitchen["pot"].Scale = 2f);
                EditorPreview.Refresh();
                Assert.That(warnings, Is.EqualTo(1), "読めないあいだは同じ警告を繰り返さない");

                ContentStore.Edit(data => data.Text.Names["fried_rice"] = dish);
                EditorPreview.Refresh();
                Assert.That(Art(pot).transform.localScale.x, Is.EqualTo(2f).Within(Tolerance));
                Assert.That(warnings, Is.EqualTo(1));

                ContentStore.Edit(data => data.Text.Names.Remove("fried_rice"));
                EditorPreview.Refresh();
                Assert.That(warnings, Is.EqualTo(2), "直した後にまた壊れたら、もう一度知らせる");
            }
            finally
            {
                Application.logMessageReceived -= Count;
            }
        }

        // W38 の見本の奥右を (14, 3.2) に動かした投影
        static readonly StageProjection MovedBackRight = new StageProjection(new Vector2(12f, 6f),
            new Vector2(0f, 0f), new Vector2(16f, 0f), new Vector2(14f, 3.2f), new Vector2(2.4f, 3.6f), new Vector2(6f, 3f));

        static void MoveBackRight() =>
            Assert.That(FieldAuthoringEditor.TryMove(FieldAuthoringEditor.Point.BackRight, new Vector2(14f, 3.2f), out _),
                Is.True);

        // 絵・口・判定輪郭・ハンドルが、W38 の見本の投影に戻っている
        static void AssertBackToSample(EntityView pot, StageLayout layout)
        {
            Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(13.6f, 3.6f)));
            Assert.That(HitShapeStage.Current, Is.SameAs(EditorContent.Projection));
            AssertDistortion(pot, Sample.Distortion(new Vector2(3f, 2f)));
            var ports = EditorPreview.PortsOf(layout);
            Assert.That(ports, Is.Not.Empty);
            for (int i = 0; i < ports.Count; i++) AssertAt(ports[i], Sample.ToWorld(layout.Ports[i]));
            Assert.That(ContentStore.AnyDirty, Is.False);
        }

        [Test, Description("B14-48")]
        public void 未保存の四隅の変更で絵と口と判定輪郭とハンドルが同じ投影を使う()
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            EditorPreview.Refresh();

            MoveBackRight();
            EditorPreview.Refresh();

            var moved = MovedBackRight;
            Assert.That(HitShapeStage.Current, Is.SameAs(EditorContent.Projection));
            Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(14f, 3.2f)));
            AssertDistortion(pot, moved.Distortion(moved.FromWorld(pot.transform.position)));
            var ports = EditorPreview.PortsOf(layout);
            Assert.That(ports, Is.Not.Empty);
            for (int i = 0; i < ports.Count; i++) AssertAt(ports[i], moved.ToWorld(layout.Ports[i]));
            // ハンドルと輪郭の足元の逆投影
            Assert.That((HitShapeStage.Current.FromWorld(pot.transform.position) - moved.FromWorld(pot.transform.position)).magnitude,
                Is.LessThan(Tolerance));
            Assert.That(ContentStore.AnyDirty, Is.True, "保存はしない");
        }

        [Test, Description("B14-49")]
        public void 四隅の変更をUndoすると絵と口と判定輪郭とハンドルが元の投影に戻る()
        {
            using var history = ContentStore.UseDirectoryForTests(contentDirectory, recordUndo: true);
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            EditorPreview.Refresh();

            Undo.IncrementCurrentGroup();
            MoveBackRight();
            Undo.FlushUndoRecordObjects();
            EditorPreview.Refresh();
            Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(14f, 3.2f)));

            Undo.PerformUndo();
            EditorPreview.Refresh();
            AssertBackToSample(pot, layout);
        }

        [TestCase(true)]
        [TestCase(false)]
        [Description("B14-50")]
        public void 四隅の変更を破棄すると絵と口と判定輪郭とハンドルが元の投影に戻る(bool all)
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            var layout = PlaceLayout();
            EditorPreview.Refresh();

            MoveBackRight();
            EditorPreview.Refresh();
            Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(14f, 3.2f)));

            if (all) ContentStore.Reload();
            else ContentStore.RevertChange(ContentStore.PendingChanges.Single());
            EditorPreview.Refresh();
            AssertBackToSample(pot, layout);
        }

        [TestCase("text")]
        [TestCase("board")]
        [Description("B14-51")]
        public void 検証に通らない編集中は判定輪郭も絵と同じ直前の投影を使う(string problem)
        {
            var pot = Place(GameSlotIds.Pot, new Vector2(3f, 2f));
            EditorPreview.Refresh();
            var previous = HitShapeStage.Current;

            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Preview\] 制作データを読めないので、最後に読めた内容で表示しています"));
            ContentStore.Edit(data =>
            {
                data.Visuals.Stage.Corners.BackRight = new[] { 14f, 3.2f };
                if (problem == "text") data.Text.Names.Remove("fried_rice");
                else data.Balance.Core.Board.Width = 200f;
            });
            EditorPreview.Refresh();

            Assert.That(HitShapeStage.Current, Is.SameAs(previous));
            Assert.That(HitShapeStage.Current.BackRight, Is.EqualTo(new Vector2(13.6f, 3.6f)));
            AssertDistortion(pot, Sample.Distortion(new Vector2(3f, 2f)));
        }
    }
}
