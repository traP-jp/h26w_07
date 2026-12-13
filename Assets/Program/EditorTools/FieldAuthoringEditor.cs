using System.Linq;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 調理台の絵（FieldAuthoring）を選んだときに、四隅と作画の基準点のハンドルを出す（制作データ管理設計書 13.4・13.6）。
    // 値は visuals.json の stage に書き戻すが、すぐには保存しない（未保存の変更になる）。
    // 投影を作れない値（凸でない四隅、調理台の外の基準点など）は受け付けず、直前の有効値を保つ（12.1）
    [CustomEditor(typeof(FieldAuthoring))]
    public sealed class FieldAuthoringEditor : Editor
    {
        public enum Point { FrontLeft, FrontRight, BackRight, BackLeft, ArtAnchor }

        static readonly string[] Labels = { "手前左", "手前右", "奥右", "奥左", "作画の基準点" };
        static readonly Color CornerColor = Color.white;
        static readonly Color AnchorColor = new Color(0.8f, 0.4f, 1f);
        static readonly Color PendingColor = Color.yellow;
        static readonly Color GridColor = new Color(1f, 1f, 1f, 0.25f);

        void OnEnable() => ContentStore.Changed += Repaint;

        void OnDisable() => ContentStore.Changed -= Repaint;

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Scene ビューで四隅の点をドラッグし、調理台の絵の角に合わせる。紫の十字は作画の基準点。" +
                "変更は未保存の変更になり、調整ウィンドウか Scene ビュー左上のバーで保存する。", MessageType.Info);
            if (((FieldAuthoring)target).transform.position != Vector3.zero)
                EditorGUILayout.HelpBox("調理台の絵は原点 (0, 0, 0) に置く。四隅はワールド座標で保存する。", MessageType.Warning);
            var data = ContentStore.Current;
            if (data == null)
            {
                EditorGUILayout.HelpBox("制作データを読めない: " + ContentStore.LoadError, MessageType.Error);
                return;
            }

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                var points = Read(data.Visuals.Stage);
                for (int i = 0; i < points.Length; i++)
                {
                    EditorGUI.BeginChangeCheck();
                    var value = EditorGUILayout.Vector2Field(Labels[i], points[i]);
                    if (EditorGUI.EndChangeCheck())
                        TryMove((Point)i, value, out _);
                }
            }
        }

        void OnSceneGUI()
        {
            var data = ContentStore.Current;
            if (Application.isPlaying || data == null) return;
            var stage = data.Visuals.Stage;
            if (!EditorStage.TryCreate(data.Balance.Core.Board, stage, out var projection, out _)) return;
            var saved = ContentStore.ReadSaved()?.Visuals.Stage;
            var points = Read(stage);
            var savedPoints = saved != null ? Read(saved) : null;

            DrawGrid(projection);
            for (int i = 0; i < points.Length; i++)
            {
                var point = (Point)i;
                bool anchor = point == Point.ArtAnchor;
                Vector3 world = anchor ? projection.ToWorld(points[i]) : (Vector3)points[i];
                bool pending = savedPoints != null && savedPoints[i] != points[i];
                Handles.color = pending ? PendingColor : anchor ? AnchorColor : CornerColor;
                var size = HandleUtility.GetHandleSize(world) * (anchor ? 0.06f : 0.08f);
                Handles.Label(world + Vector3.up * size * 2f, Labels[i]);
                if (anchor)
                {
                    Handles.DrawLine(world + Vector3.left * size * 1.5f, world + Vector3.right * size * 1.5f);
                    Handles.DrawLine(world + Vector3.down * size * 1.5f, world + Vector3.up * size * 1.5f);
                }
                EditorGUI.BeginChangeCheck();
                var moved = Handles.FreeMoveHandle(world, size, Vector3.zero,
                    anchor ? Handles.RectangleHandleCap : Handles.CircleHandleCap);
                if (!EditorGUI.EndChangeCheck()) continue;
                if (anchor)
                {
                    if (StageLayoutEditor.TryToLogical(projection, moved, out var logical))
                        TryMove(point, logical, out _);
                }
                else
                {
                    TryMove(point, moved, out _);
                }
            }
        }

        static void DrawGrid(StageProjection projection)
        {
            Handles.color = GridColor;
            for (float x = 1f; x < projection.Board.x; x += 1f)
                Handles.DrawLine(projection.ToWorld(new Vector2(x, 0f)), projection.ToWorld(new Vector2(x, projection.Board.y)));
            for (float z = 1f; z < projection.Board.y; z += 1f)
                Handles.DrawLine(projection.ToWorld(new Vector2(0f, z)), projection.ToWorld(new Vector2(projection.Board.x, z)));
            Handles.color = CornerColor;
            Handles.DrawAAPolyLine(3f, projection.FrontLeft, projection.FrontRight, projection.BackRight,
                projection.BackLeft, projection.FrontLeft);
        }

        // 四隅（ワールド座標）と作画の基準点（論理座標）を、FrontLeft・FrontRight・BackRight・BackLeft・ArtAnchor の順で返す
        static Vector2[] Read(StageData stage)
        {
            var corners = stage.Corners;
            return new[] { corners.FrontLeft, corners.FrontRight, corners.BackRight, corners.BackLeft, stage.ArtAnchor }
                .Select(EditorStage.Pair).ToArray();
        }

        // 1点を 0.01 単位に丸めて書き換え、未保存の変更にする。投影を作れない値なら書き換えずに false
        public static bool TryMove(Point point, Vector2 value, out string error)
        {
            var data = ContentStore.Current;
            if (data == null)
            {
                error = ContentStore.LoadError;
                return false;
            }
            var rounded = new[] { EditorStage.Round(value.x), EditorStage.Round(value.y) };
            var stage = data.Visuals.Stage;
            var candidate = new StageData
            {
                Corners = new CornersData
                {
                    FrontLeft = point == Point.FrontLeft ? rounded : stage.Corners.FrontLeft,
                    FrontRight = point == Point.FrontRight ? rounded : stage.Corners.FrontRight,
                    BackRight = point == Point.BackRight ? rounded : stage.Corners.BackRight,
                    BackLeft = point == Point.BackLeft ? rounded : stage.Corners.BackLeft
                },
                ArtAnchor = point == Point.ArtAnchor ? rounded : stage.ArtAnchor
            };
            if (!EditorStage.TryCreate(data.Balance.Core.Board, candidate, out _, out error))
            {
                Debug.LogWarning($"[Content] {Labels[(int)point]} をその位置にすると投影を作れないため、元の値のままにしました: {error}");
                return false;
            }
            ContentStore.Edit(content =>
            {
                var target = content.Visuals.Stage;
                target.Corners.FrontLeft = candidate.Corners.FrontLeft;
                target.Corners.FrontRight = candidate.Corners.FrontRight;
                target.Corners.BackRight = candidate.Corners.BackRight;
                target.Corners.BackLeft = candidate.Corners.BackLeft;
                target.ArtAnchor = candidate.ArtAnchor;
            });
            return true;
        }
    }
}
