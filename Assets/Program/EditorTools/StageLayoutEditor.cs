using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // StageLayout の配置を Scene ビューに描き、選んでいるあいだはハンドルで動かせるようにする（制作データ管理設計書 13.6、D09 4章）。
    // 値はシーンに保存する。制作データ（JSON）は通さないので、配置だけを変えても JSON に差分は出ない。
    // 動かした位置は逆投影で論理座標に戻し、調理台の範囲に収めて 0.01 単位に丸める
    [CustomEditor(typeof(StageLayout))]
    public sealed class StageLayoutEditor : Editor
    {
        public enum Point { AreaVertex, PotSpawn, FireSpawn, Port }

        // 受け渡し口の判定形状の大きさを動かすつまみ。円は Width で半径を動かす
        public enum Grip { Width, Depth }

        const string UndoLabel = "配置の変更";
        const float MarkerSize = 0.1f;
        static readonly Color AreaColor = new Color(0.3f, 0.85f, 1f);
        static readonly Color SpawnColor = new Color(1f, 0.6f, 0.2f);
        static readonly Color PortColor = new Color(0.65f, 0.6f, 1f);
        static readonly Color ProblemColor = new Color(1f, 0.25f, 0.25f);

        StageLayout Layout => (StageLayout)target;

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("値は論理座標（x が左右、y が奥行き。原点は調理台の手前左の角、単位はユニット）。" +
                "選んでいるあいだは Scene ビューで点をドラッグして動かせる。", MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                serializedObject.Update();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("movableArea"), new GUIContent("移動可能範囲"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("potSpawn"), new GUIContent("鍋の初期位置"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("fireSpawn"), new GUIContent("火の初期位置"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("ports"), new GUIContent("受け渡し口"));
                EditorGUILayout.LabelField("受け渡し口の判定形状", EditorStyles.boldLabel);
                var shape = serializedObject.FindProperty("portShape");
                var type = shape.FindPropertyRelative("type");
                EditorGUILayout.PropertyField(type, new GUIContent("形状"));
                if (type.enumValueIndex == (int)Game.Core.HitShapeType.Circle)
                    EditorGUILayout.PropertyField(shape.FindPropertyRelative("radius"), new GUIContent("半径"));
                else
                    EditorGUILayout.PropertyField(shape.FindPropertyRelative("size"), new GUIContent("幅・奥行き"));
                EditorGUILayout.PropertyField(shape.FindPropertyRelative("offset"), new GUIContent("ずれ (X, Z)"));
                EditorGUILayout.LabelField("判定形状の参照", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("pot"), new GUIContent("鍋"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("fire"), new GUIContent("火"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("bugPrefab"), new GUIContent("虫のプレハブ"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("icePrefab"), new GUIContent("氷のプレハブ"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("oilPrefab"), new GUIContent("油のプレハブ"));
                serializedObject.ApplyModifiedProperties();
            }

            var projection = EditorStage.Current(out var stageProblem);
            if (stageProblem != null) EditorGUILayout.HelpBox(stageProblem, MessageType.Warning);
            foreach (var problem in Problems(Layout, projection.Board))
                EditorGUILayout.HelpBox(problem, MessageType.Error);
        }

        void OnSceneGUI()
        {
            if (Application.isPlaying) return;
            var layout = Layout;
            var projection = EditorStage.Current(out _);
            Draw(layout, projection);

            for (int i = 0; i < layout.MovableArea.Count; i++)
                Handle(layout, projection, Point.AreaVertex, i, layout.MovableArea[i], Handles.DotHandleCap, AreaColor);
            Handle(layout, projection, Point.PotSpawn, 0, layout.PotSpawn, Handles.CircleHandleCap, SpawnColor);
            Handle(layout, projection, Point.FireSpawn, 0, layout.FireSpawn, Handles.CircleHandleCap, SpawnColor);
            for (int i = 0; i < layout.Ports.Count; i++)
                Handle(layout, projection, Point.Port, i, layout.Ports[i], Handles.RectangleHandleCap, PortColor);
            // どの受け渡し口のつまみを動かしても、共通の portShape が変わり、すべての口が同じ形になる
            for (int i = 0; i < layout.Ports.Count; i++)
                SizeHandles(layout, projection, layout.Ports[i]);
        }

        static void SizeHandles(StageLayout layout, StageProjection projection, Vector2 port)
        {
            var data = layout.PortShape;
            if (data.ToShape().FindProblem() != null) return;
            bool circle = data.type == Game.Core.HitShapeType.Circle;
            void SizeGrip(Grip grip, Vector2 local)
            {
                Vector3 world = projection.ToWorld(port + local);
                Handles.color = PortColor;
                EditorGUI.BeginChangeCheck();
                var moved = Handles.FreeMoveHandle(world, HandleUtility.GetHandleSize(world) * MarkerSize * 0.6f,
                    Vector3.zero, Handles.DotHandleCap);
                if (EditorGUI.EndChangeCheck())
                    ResizePort(layout, grip, projection.FromWorld(moved) - port);
            }

            SizeGrip(Grip.Width,
                data.offset + Vector2.right * (circle ? data.radius : data.size.x / 2));
            if (!circle)
                SizeGrip(Grip.Depth, data.offset + Vector2.up * (data.size.y / 2));
        }

        // 受け渡し口の中心からの論理座標のずれ local で、共通の判定形状の大きさを決める。0.01 単位に丸め、0.01 未満にしない
        public static void ResizePort(StageLayout layout, Grip grip, Vector2 local)
        {
            if (!float.IsFinite(local.x) || !float.IsFinite(local.y)) return;
            static float Length(float value) => Mathf.Max(0.01f, EditorStage.Round(value));
            var data = layout.PortShape;
            var relative = local - data.offset;
            if (data.type == Game.Core.HitShapeType.Circle)
                data.radius = Length(relative.magnitude);
            else if (grip == Grip.Width)
                data.size.x = Length(Mathf.Abs(relative.x) * 2);
            else
                data.size.y = Length(Mathf.Abs(relative.y) * 2);
            if (data.Equals(layout.PortShape)) return;
            Undo.RecordObject(layout, "受け渡し口の判定形状の変更");
            layout.PortShape = data;
            EditorUtility.SetDirty(layout);
        }

        static void Handle(StageLayout layout, StageProjection projection, Point point, int index, Vector2 logical,
            Handles.CapFunction cap, Color color)
        {
            Vector3 world = projection.ToWorld(logical);
            Handles.color = color;
            EditorGUI.BeginChangeCheck();
            var moved = Handles.FreeMoveHandle(world, HandleUtility.GetHandleSize(world) * MarkerSize, Vector3.zero, cap);
            if (EditorGUI.EndChangeCheck() && TryToLogical(projection, moved, out var value))
                Move(layout, point, index, value);
        }

        // 選んでいないときも、範囲と点を描く
        [DrawGizmo(GizmoType.NonSelected)]
        static void DrawGizmo(StageLayout layout, GizmoType gizmoType)
        {
            Draw(layout, EditorStage.Current(out _));
        }

        static void Draw(StageLayout layout, StageProjection projection)
        {
            bool hasProblems = Problems(layout, projection.Board).Count > 0;
            if (layout.MovableArea.Count >= 2)
            {
                var loop = layout.MovableArea.Select(p => (Vector3)projection.ToWorld(p)).ToList();
                loop.Add(loop[0]);
                Handles.color = hasProblems ? ProblemColor : AreaColor;
                Handles.DrawAAPolyLine(3f, loop.ToArray());
                Handles.Label(loop[0], "移動可能範囲");
            }
            Label(projection, layout.PotSpawn, "鍋の初期位置", SpawnColor);
            Label(projection, layout.FireSpawn, "火の初期位置", SpawnColor);

            var shape = layout.PortShape.ToShape();
            bool drawOutline = shape.FindProblem() == null;
            var outline = drawOutline ? shape.Outline() : null;
            for (int i = 0; i < layout.Ports.Count; i++)
            {
                var port = layout.Ports[i];
                Label(projection, port, $"受け渡し口 {i + 1}", PortColor);
                if (!drawOutline) continue;
                // 判定輪郭は点を1つずつ投影する（12.3）
                var points = outline.Select(p => (Vector3)projection.ToWorld(new Vector2(port.x + p.X, port.y + p.Z))).ToList();
                points.Add(points[0]);
                Handles.color = PortColor;
                Handles.DrawAAPolyLine(2f, points.ToArray());
            }
        }

        static void Label(StageProjection projection, Vector2 logical, string text, Color color)
        {
            Vector3 world = projection.ToWorld(logical);
            var size = HandleUtility.GetHandleSize(world) * MarkerSize;
            Handles.color = color;
            Handles.DrawSolidDisc(world, Vector3.forward, size * 0.4f);
            Handles.Label(world + Vector3.up * size * 2f, text);
        }

        // ハンドルのワールド座標を論理座標に逆投影し、調理台の範囲に収めて 0.01 単位に丸める。戻せない点（地平線より上）では false
        public static bool TryToLogical(StageProjection projection, Vector2 world, out Vector2 logical)
        {
            var raw = projection.FromWorld(world);
            if (!float.IsFinite(raw.x) || !float.IsFinite(raw.y))
            {
                logical = default;
                return false;
            }
            static float Snap(float value, float limit)
            {
                var rounded = EditorStage.Round(Mathf.Clamp(value, 0f, limit));
                return rounded <= limit ? rounded : (float)(System.Math.Floor((double)limit * 100) / 100);
            }
            logical = new Vector2(Snap(raw.x, projection.Board.x), Snap(raw.y, projection.Board.y));
            return true;
        }

        // 1つの点を動かす。Unity の Undo に記録し、シーンに保存される
        public static void Move(StageLayout layout, Point point, int index, Vector2 logical)
        {
            Undo.RecordObject(layout, UndoLabel);
            switch (point)
            {
                case Point.AreaVertex:
                    layout.SetAreaVertex(index, logical);
                    break;
                case Point.PotSpawn:
                    layout.PotSpawn = logical;
                    break;
                case Point.FireSpawn:
                    layout.FireSpawn = logical;
                    break;
                case Point.Port:
                    layout.SetPort(index, logical);
                    break;
            }
            EditorUtility.SetDirty(layout);
        }

        // Inspector に出す配置の誤り。board は調理台の幅と奥行き
        public static IReadOnlyList<string> Problems(StageLayout layout, Vector2 board)
        {
            var problems = layout.ToRule().FindProblems(board.x, board.y).ToList();
            var portProblem = layout.PortShape.ToShape().FindProblem();
            if (portProblem != null) problems.Add("受け渡し口の判定形状: " + portProblem);
            return problems;
        }
    }
}
