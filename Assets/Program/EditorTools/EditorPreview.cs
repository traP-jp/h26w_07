using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.EditorTools
{
    // 再生しなくても、Scene ビューで盤面の画像（未納ならダミー）と受け渡し口の絵を見せる（制作データ管理設計書 12.4・12.5・13.2）。
    // 開いているシーンと Prefab Mode の EntityView に、編集中の制作データ（未保存の変更を含む）の見た目を渡す。
    // 作った子は保存されず、シーンも変更済みにしない。
    //
    //   通知 → Schedule() → 次の更新で Refresh() → UpdatePlacements()
    //   Refresh            まだ表示していない View にだけ Show を呼び、受け渡し口の絵を数に合わせる
    //   UpdatePlacements   位置・重なり順・歪み・影を、入力が変わったものだけ計算し直す
    //
    // 子を作るとまた階層の変更が通知される。次の更新まで遅らせることと、表示済みの View を飛ばすことで、繰り返しを止める
    [InitializeOnLoad]
    static class EditorPreview
    {
        internal const string PortPrefix = "__port";
        internal const HideFlags PreviewFlags = HideFlags.DontSave | HideFlags.NotEditable;

        static readonly SpriteResolver Sprites = new SpriteResolver();
        static readonly ShadowSprites Shadows = new ShadowSprites();
        static readonly Dictionary<EntityView, Shown> ShownViews = new Dictionary<EntityView, Shown>();
        static readonly Dictionary<StageLayout, EntityView[]> Ports = new Dictionary<StageLayout, EntityView[]>();
        static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);
        // 読めないことの警告。読めたら忘れ、次に読めなくなったときにまた知らせる
        static readonly HashSet<string> WarnedUnreadable = new HashSet<string>(StringComparer.Ordinal);

        // 最後にエラーなく読めた内容。読めないあいだも、これで描き続ける
        static PresentationCatalog catalog;
        static StageProjection projection;

        // 次の Refresh で内容を読み直し、表示済みの View にも Show を呼び直す
        static bool showAll = true;

        static EditorPreview()
        {
            EditorApplication.hierarchyChanged += Schedule;
            Undo.undoRedoPerformed += Schedule;
            EditorApplication.projectChanged += ScheduleAll;
            ContentStore.Changed += ScheduleAll;
            EditorSceneManager.sceneOpened += (scene, mode) => Schedule();
            // 複製と同じ更新で保存された場合も、保存先のシーンだけを先に掃除する。
            EditorSceneManager.sceneSaving += (scene, path) => BeforeSave(scene);
            PrefabStage.prefabSaving += root => BeforeSave(root.scene);
            EditorSceneManager.newSceneCreated += (scene, setup, mode) => Schedule();
            PrefabStage.prefabStageOpened += stage => Schedule();
            // 絵は親の GameObject と一緒に消えるが、記録ごと確実に片付けるため、閉じる前に消す。
            // 閉じるのを取りやめたシーンは、次の更新で描き直す
            EditorSceneManager.sceneClosing += (scene, removing) => ClearScene(scene);
            PrefabStage.prefabStageClosing += stage => ClearScene(stage.scene);
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            SceneView.duringSceneGui += OnSceneGUI;
            Schedule();
        }

        static bool Suspended => EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer;

        // 次の Editor の更新で Refresh を1回だけ呼ぶ。ほかのツールの処理が例外を出すと、delayCall の残りは呼ばれずに捨てられる。
        // 予約済みかを自分で覚えると、捨てられた後に予約できなくなるので、毎回登録し直す
        internal static void Schedule()
        {
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall += Refresh;
        }

        static void ScheduleAll()
        {
            showAll = true;
            Schedule();
        }

        internal static void Refresh()
        {
            if (Suspended) return;
            bool changed = Prune();
            var views = CollectViews();
            var layouts = CollectLayouts();
            if (views.Count == 0 && layouts.Count == 0)
            {
                if (changed) SceneView.RepaintAll();
                return;
            }

            bool all = showAll;
            if (all) ReadCatalog();
            if (catalog == null) return;

            foreach (var view in views)
            {
                if (!all && !NeedsShow(view)) continue;
                if (string.IsNullOrEmpty(view.SlotId))
                {
                    ShownViews.Remove(view);
                    RemoveChildren(view.transform);
                }
                else
                {
                    Show(view, new Shown());
                }
                changed = true;
            }
            foreach (var layout in layouts)
            {
                if (!HasAllPorts(layout)) CreatePorts(layout);
                else if (all)
                    foreach (var port in Ports[layout]) Show(port, ShownViews[port]);
                else continue;
                changed = true;
            }
            if (UpdatePlacements() || changed) SceneView.RepaintAll();
        }

        // 表示済みの View の位置・重なり順・歪み・影を、入力が変わったものだけ計算し直す。1つでも変えたら true
        internal static bool UpdatePlacements()
        {
            if (Suspended || catalog == null) return false;
            bool changed = false;
            foreach (var pair in ShownViews)
            {
                var (view, shown) = (pair.Key, pair.Value);
                if (view == null || !view.HasPreviewParts) continue;
                if (!shown.IsPort) changed |= PlaceView(view, shown);
                else if (shown.Layout != null && shown.PortIndex < shown.Layout.Ports.Count) changed |= PlacePort(view, shown);
            }
            return changed;
        }

        // プレビューの子・受け渡し口の絵・作った画像をすべて破棄する。最後に読めた内容は残す
        internal static void Clear()
        {
            ClearViews(view => true);
            Sprites.Dispose();
            Shadows.Dispose();
            showAll = true;
        }

        internal static void ResetForTests()
        {
            Clear();
            catalog = null;
            projection = null;
            Warned.Clear();
            WarnedUnreadable.Clear();
        }

        internal static IReadOnlyList<EntityView> PortsOf(StageLayout layout) =>
            Ports.TryGetValue(layout, out var ports) ? ports : Array.Empty<EntityView>();

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Clear();
            else if (change == PlayModeStateChange.EnteredEditMode) Schedule();
        }

        static void OnSceneGUI(SceneView sceneView)
        {
            if (Event.current.type != EventType.Repaint || Suspended) return;
            // Inspector でスロット ID や口の数を変えても、階層の変更は通知されないことがある。
            // 一度も読めていないあいだは、Refresh しても表示できず予約を繰り返すので、調べない
            if (catalog != null && IsStale()) Schedule();
            if (UpdatePlacements()) sceneView.Repaint();
        }

        internal static bool IsStale() =>
            ShownViews.Keys.Any(IsObsolete) || Ports.Any(pair => pair.Key == null) ||
            CollectViews().Any(NeedsShow) || CollectLayouts().Any(layout => !HasAllPorts(layout)) ||
            EditableParts().Any(IsStray);

        // Edit モードには DI のコンテナが無いので、開いているシーンから集める（13.1）。Prefab Mode の中は別に集める
        static IEnumerable<T> EditableComponents<T>() where T : Component
        {
            var components = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(component => !EditorSceneManager.IsPreviewScene(component.gameObject.scene));
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
                return components.Concat(stage.prefabContentsRoot.GetComponentsInChildren<T>(true));
            return components;
        }

        // FindObjectsByType は DontSave の複製を見落とす。アセットや別のプレビューには触れず、
        // 開いているシーンと編集中の Prefab の階層だけを調べる。
        static IEnumerable<PreviewPart> EditableParts()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            foreach (var part in Resources.FindObjectsOfTypeAll<PreviewPart>())
            {
                var scene = part.gameObject.scene;
                if (!scene.isLoaded || EditorUtility.IsPersistent(part)) continue;
                if (EditorSceneManager.IsPreviewScene(scene) &&
                    (stage == null || stage.prefabContentsRoot == null ||
                     part.gameObject == stage.prefabContentsRoot || !part.transform.IsChildOf(stage.prefabContentsRoot.transform))) continue;

                yield return part;
            }
        }

        static bool IsStray(PreviewPart part) =>
            (part.gameObject.hideFlags & HideFlags.DontSaveInEditor) == 0 || !HasOwner(part);

        // 名前やフラグ、親まで同じ複製もある。生成時の部品と親の組だけを正規の絵として扱う。
        // 破棄された部品をこの記録のために残さない。
        static readonly ConditionalWeakTable<PreviewPart, Transform> Owners = new();

        static bool HasOwner(PreviewPart part) =>
            Owners.TryGetValue(part, out var parent) && parent != null && part.transform.parent == parent;

        static void RememberParts(Transform parent)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (!child.TryGetComponent<PreviewPart>(out var part) || part.IsPort) continue;
                Owners.Add(part, parent);
                RememberParts(child);
            }
        }

        static List<EntityView> CollectViews()
        {
            var views = EditableComponents<EntityView>();
            // 生成した口だけを除外する。手配置の名前には制約を設けない。
            // 同じ親に複数の View があると絵を消し合うので、先頭の部品だけがプレビューを持つ。
            return views.Where(view => (!view.TryGetComponent<PreviewPart>(out var part) || !part.IsPort) &&
                view.GetComponent<EntityView>() == view).ToList();
        }

        // Prefab Mode の中の StageLayout には、受け渡し口の絵を作らない
        static List<StageLayout> CollectLayouts() =>
            Object.FindObjectsByType<StageLayout>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(layout => !EditorSceneManager.IsPreviewScene(layout.gameObject.scene)).ToList();

        static bool NeedsShow(EntityView view)
        {
            bool known = ShownViews.TryGetValue(view, out var shown);
            if (string.IsNullOrEmpty(view.SlotId))
                return known || !HasExpectedChildren(view.transform, 0, ports: false);
            return !known || shown.SlotId != view.SlotId || !HasAllParts(view);
        }

        // 絵や影だけを複製すると、表示中の参照は正しいまま余分な生成物が残る。
        static bool HasAllParts(EntityView view) =>
            view.HasPreviewParts && HasExpectedChildren(view.transform, 2, ports: false);

        static bool HasAllPorts(StageLayout layout) =>
            Ports.TryGetValue(layout, out var ports) && ports.Length == layout.Ports.Count &&
            ports.All(port => port != null && HasAllParts(port)) &&
            HasExpectedChildren(layout.transform, ports.Length, ports: true);

        static bool HasExpectedChildren(Transform parent, int expected, bool ports)
        {
            if (parent.childCount == expected) return true;
            int generated = 0;
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).TryGetComponent<PreviewPart>(out var part) && part.IsPort == ports) generated++;
            return generated == expected;
        }

        // 編集中の内容を、実行時と同じ検証と変換に通す。読めなければ、最後に読めた内容を使い続ける
        static void ReadCatalog()
        {
            showAll = false;
            var data = ContentStore.Current;
            if (data == null)
            {
                WarnUnreadable(ContentStore.LoadError);
                return;
            }
            try
            {
                var next = new GameContent(data, "normal").Catalog;
                projection = new StageProjection(next.Stage);
                catalog = next;
                Sprites.Catalog = next;
                WarnedUnreadable.Clear();
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                WarnUnreadable(e.Message);
            }
        }

        static void WarnUnreadable(string reason) => Warn(WarnedUnreadable, catalog == null
            ? $"制作データを読めないので、画像を表示できません: {reason}"
            : $"制作データを読めないので、最後に読めた内容で表示しています: {reason}");

        // 同じ文は1回だけ出す
        static void Warn(HashSet<string> warned, string message)
        {
            if (warned.Add(message)) Debug.LogWarning("[Preview] " + message);
        }

        static void Show(EntityView view, Shown shown)
        {
            // 片方だけ残っていると EntityView が作り直せないので、そろえて作り直させる
            bool rebuild = !HasAllParts(view);
            if (rebuild) RemoveChildren(view.transform);
            var slotId = view.SlotId;
            var layer = SortingLayers.ForSlot(slotId);
            if (catalog.Slots.TryGetValue(slotId, out var slot))
            {
                view.Show(new EntityVisual(Sprites.GetSprite(slotId), slot.Scale,
                    new Vector2(slot.Pivot.X, slot.Pivot.Y), slot.Elevation, layer));
            }
            else
            {
                Warn(Warned, $"{view.name}: visuals.json にスロット {slotId} がありません");
                view.Show(new EntityVisual(null, 1f, Vector2.zero, 0f, layer));
            }
            if (rebuild) RememberParts(view.transform);
            shown.Transform = view.transform;
            shown.SlotId = slotId;
            shown.Placed = false;
            ShownViews[view] = shown;
        }

        // 受け渡し口の絵を、今の数で作り直す。複製で残った、記録に無い絵もここで消す
        static void CreatePorts(StageLayout layout)
        {
            RemovePorts(layout);
            RemoveChildren(layout.transform, portsOnly: true);

            var ports = new EntityView[layout.Ports.Count];
            for (int i = 0; i < ports.Length; i++)
            {
                var instance = EditorUtility.CreateGameObjectWithHideFlags(PortPrefix + i, PreviewFlags, typeof(EntityView));
                var part = instance.AddComponent<PreviewPart>();
                part.IsPort = true;
                instance.transform.SetParent(layout.transform, false);
                Owners.Add(part, layout.transform);
                ports[i] = instance.GetComponent<EntityView>();
                ports[i].SlotId = GameSlotIds.Port;
                Show(ports[i], new Shown { Layout = layout, PortIndex = i });
            }
            Ports[layout] = ports;
            try
            {
                DisablePicking(ports);
            }
            catch
            {
                // 選択禁止が途中までしか設定されなかった口を、次の更新で再利用しない。
                RemovePorts(layout);
                throw;
            }
        }

        // Unity 6000.3.18f1 の DisablePicking は SceneVisibilityState を Undo に記録する。
        // 直前の編集の Undo・Redo を妨げないように、この呼び出し中の表示設定だけを除く。
        // Unity 更新時は内部型名と B14-36 を確認する。
        static void DisablePicking(EntityView[] ports)
        {
            if (ports.Length == 0) return;
            Undo.FlushUndoRecordObjects();
            Undo.postprocessModifications += OmitPicking;
            try
            {
                foreach (var port in ports) SceneVisibilityManager.instance.DisablePicking(port.gameObject, true);
                Undo.FlushUndoRecordObjects();
            }
            finally
            {
                Undo.postprocessModifications -= OmitPicking;
            }
        }

        static UndoPropertyModification[] OmitPicking(UndoPropertyModification[] changes) =>
            changes.Where(change => change.currentValue?.target?.GetType().FullName != "UnityEditor.SceneVisibilityState").ToArray();

        static void RemovePorts(StageLayout layout)
        {
            if (!Ports.TryGetValue(layout, out var ports)) return;
            Ports.Remove(layout);
            foreach (var port in ports)
            {
                ShownViews.Remove(port);
                if (port != null) DestroyGenerated(port.transform);
            }
        }

        // シーンに置いた View。GameObject の位置は変えない
        static bool PlaceView(EntityView view, Shown shown)
        {
            var position = view.transform.position;
            var shape = view.TryGetComponent<HitShapeAuthoring>(out var authoring) ? authoring.Shape : (HitShapeData?)null;
            bool prefab = EditorSceneManager.IsPreviewScene(view.gameObject.scene);
            if (shown.Placed && shown.Catalog == catalog && SamePosition(shown.Position, position) && shown.Prefab == prefab &&
                SameShape(shown.Shape, shape)) return false;
            shown.Placed = true;
            shown.Catalog = catalog;
            shown.Position = position;
            shown.Prefab = prefab;
            shown.Shape = shape;

            if (!catalog.Slots.TryGetValue(shown.SlotId, out var slot))
            {
                view.HideShadow();
                return true;
            }
            var layer = SortingLayers.ForSlot(shown.SlotId);
            // 調理台などの固定の絵と UI は歪めず、影も落とさない（12.2、BoardPresenter の固定の絵と同じ）。
            // Prefab Mode では、作画の基準点に置いた見え方にする
            var logical = prefab ? projection.ArtAnchor : projection.FromWorld(position);
            bool onBoard = layer != SortingLayers.Field && layer != SortingLayers.UI &&
                float.IsFinite(logical.x) && float.IsFinite(logical.y) && projection.CanProject(logical);

            view.SetDistortion(onBoard && !prefab ? projection.Distortion(logical) : Linear2.Identity);
            view.SetSortingOrder(SortingLayers.OrderFor(layer, onBoard ? logical.y : 0f, slot.Elevation, slot.Order));
            var hitShape = onBoard && slot.Shadow ? shape?.ToShape() : null;
            if (hitShape?.FindProblem() != null) hitShape = null;
            BoardShadow.Draw(view, Shadows, catalog.Stage, projection, hitShape, logical, position, slot.Elevation, prefab);
            return true;
        }

        // Vector3 の == は非有限の値どうし、Equals は NaN どうしを違う値とみなし、描き直しが止まらない
        static bool SamePosition(Vector3 a, Vector3 b) => a.x.Equals(b.x) && a.y.Equals(b.y) && a.z.Equals(b.z);

        // Nullable.Equals は、比べるたびに View ごとのメモリを確保するので使わない。HitShapeData の項目を増やしたら、ここにも足す
        static bool SameShape(HitShapeData? a, HitShapeData? b)
        {
            if (!(a is HitShapeData x) || !(b is HitShapeData y)) return a.HasValue == b.HasValue;
            // 大きさとずれは、口の座標（PlacePort）と同じ理由で、成分ごとに float.Equals で比べる
            return x.type == y.type && x.radius.Equals(y.radius) &&
                x.size.x.Equals(y.size.x) && x.size.y.Equals(y.size.y) &&
                x.offset.x.Equals(y.offset.x) && x.offset.y.Equals(y.offset.y);
        }

        // 受け渡し口の絵。実行時の Presenter と同じく、論理座標の位置を投影して歪みをかける。StageLayout の位置は使わない
        static bool PlacePort(EntityView view, Shown shown)
        {
            var logical = shown.Layout.Ports[shown.PortIndex];
            // 置いた後の実際の位置と比べる。StageLayout を動かすと子も動くので、元の位置に直す。
            // 口の座標は成分ごとに float.Equals で比べる。Vector2 の == と Equals は、NaN どうしを違う値とみなし、描き直しが止まらない
            if (shown.Placed && shown.Catalog == catalog &&
                shown.Port.x.Equals(logical.x) && shown.Port.y.Equals(logical.y) &&
                SamePosition(shown.Position, view.transform.position)) return false;
            var slot = catalog.Slots[shown.SlotId];
            var world = projection.ToWorld(logical);
            if (float.IsFinite(world.x) && float.IsFinite(world.y))
            {
                view.transform.SetPositionAndRotation(
                    new Vector3(world.x, world.y, shown.Layout.transform.position.z), Quaternion.identity);
                view.SetDistortion(projection.Distortion(shown.SlotId, logical));
            }
            view.SetSortingOrder(SortingLayers.OrderFor(SortingLayers.ForSlot(shown.SlotId), logical.y, slot.Elevation, slot.Order));
            shown.Placed = true;
            shown.Catalog = catalog;
            shown.Port = logical;
            shown.Position = view.transform.position;
            return true;
        }

        // 部品の並べ替えで先頭でなくなった View も、表示の担当から外す。
        static bool IsObsolete(EntityView view) => view == null || view.GetComponent<EntityView>() != view;

        static void BeforeSave(Scene scene)
        {
            if (Suspended) return;
            var parts = EditableParts().Where(part => part.gameObject.scene == scene).ToList();
            if (RemoveStrayParts(parts.Where(IsStray))) Schedule();

            // 複製がなくても正規の絵の下は丸ごと保存から外れる。生成物の各ルートから手配置の枝だけを戻す。
            foreach (var part in parts)
            {
                if (part == null) continue;
                var parent = part.transform.parent;
                if (parent != null && !parent.TryGetComponent<PreviewPart>(out _))
                    PreserveManualChildren(part.transform, parent);
            }
        }

        static bool RemoveStrayParts(IEnumerable<PreviewPart> parts)
        {
            // 親を先に消すと子も消える。列挙を終えてから残っている生成物だけを回収する。
            var copies = parts.ToList();
            foreach (var part in copies)
                if (part != null) DestroyGenerated(part.transform);
            return copies.Count > 0;
        }

        // 消えた View と StageLayout の分を片付ける。部品だけが消えたときは、絵が残っている
        static bool Prune()
        {
            bool removed = RemoveStrayParts(EditableParts().Where(IsStray));
            var layouts = Ports.Keys.Where(layout => layout == null).ToList();
            foreach (var layout in layouts) RemovePorts(layout);
            var views = ShownViews.Keys.Where(IsObsolete).ToList();
            foreach (var view in views) Forget(view);
            return removed || layouts.Count > 0 || views.Count > 0;
        }

        static void ClearScene(Scene scene)
        {
            ClearViews(target => target.gameObject.scene == scene);
            Schedule();
        }

        static void ClearViews(Predicate<Component> match)
        {
            foreach (var layout in Ports.Keys.Where(layout => layout == null || match(layout)).ToList()) RemovePorts(layout);
            foreach (var view in ShownViews.Keys.Where(view => view == null || match(view)).ToList()) Forget(view);
        }

        // 記録から外し、絵を消す。View の部品が先に消えていても、GameObject が残っていれば消す
        static void Forget(EntityView view)
        {
            var target = ShownViews[view].Transform;
            ShownViews.Remove(view);
            if (target != null) RemoveChildren(target);
        }

        static void RemoveChildren(Transform target, bool portsOnly = false)
        {
            for (int i = target.childCount - 1; i >= 0; i--)
            {
                var child = target.GetChild(i);
                if (child.TryGetComponent<PreviewPart>(out var part) && part.IsPort == portsOnly)
                    DestroyGenerated(child);
            }
        }

        static Transform ManualParent(Transform child)
        {
            var parent = child.parent;
            while (parent != null && parent.TryGetComponent<PreviewPart>(out _))
                parent = parent.parent;
            return parent;
        }

        static void DestroyGenerated(Transform root)
        {
            // 手配置のグループ自体が正規の絵の下にあると、子を戻しても枝ごと保存から外れる。
            // 生成物との境界だけをつなぎ直し、手配置どうしの親子関係とワールド位置を保つ。
            var destination = ManualParent(root);
            for (var branch = destination; branch != null; branch = branch.parent)
            {
                var parent = ManualParent(branch);
                if (parent != branch.parent) MoveManualBranch(branch, parent);
            }
            PreserveManualChildren(root, destination);
            Object.DestroyImmediate(root.gameObject);
        }

        static void PreserveManualChildren(Transform generated, Transform destination)
        {
            for (int i = generated.childCount - 1; i >= 0; i--)
            {
                var child = generated.GetChild(i);
                if (child.TryGetComponent<PreviewPart>(out _))
                    PreserveManualChildren(child, destination);
                else
                    MoveManualBranch(child, destination);
            }
        }

        static void MoveManualBranch(Transform branch, Transform parent)
        {
            // 絵に非一様な拡縮と回転があると、SetParent で枝の根元を保っても子孫の位置がずれる。
            // 手配置の子孫だけを親から順に元の位置へ戻す。
            var positions = branch.GetComponentsInChildren<Transform>(true)
                .Where(t => t != branch && !t.TryGetComponent<PreviewPart>(out _))
                .Select(t => (Target: t, Position: t.position)).ToArray();
            branch.SetParent(parent, worldPositionStays: true);
            foreach (var item in positions) item.Target.position = item.Position;
        }

        // 表示済みの View と、前回の配置の計算に使った入力
        sealed class Shown
        {
            // View の部品だけが消えても、残った絵をたどれるように持つ
            public Transform Transform;
            public string SlotId;
            // 受け渡し口の絵のときだけ入る。StageLayout が先に消えても、口の絵だったことは変わらない
            public StageLayout Layout;
            public int PortIndex;
            public bool IsPort => !ReferenceEquals(Layout, null);

            public bool Placed;
            public PresentationCatalog Catalog;
            public Vector3 Position;
            public HitShapeData? Shape;
            public bool Prefab;
            public Vector2 Port;
        }
    }
}
