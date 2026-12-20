using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    [CustomEditor(typeof(HitShapeAuthoring))]
    public sealed class HitShapeAuthoringEditor : Editor
    {
        public enum Grip { Center, Width, Depth }

        HitShapeAuthoring Authoring => (HitShapeAuthoring)target;
        public string Problem => Authoring.Shape.ToShape().FindProblem();

        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                serializedObject.Update();
                var shape = serializedObject.FindProperty("shape");
                var type = shape.FindPropertyRelative("type");
                EditorGUILayout.PropertyField(type, new GUIContent("形状"));
                if (type.enumValueIndex == (int)HitShapeType.Circle)
                    EditorGUILayout.PropertyField(shape.FindPropertyRelative("radius"), new GUIContent("半径"));
                else
                    EditorGUILayout.PropertyField(shape.FindPropertyRelative("size"), new GUIContent("幅・奥行き"));
                EditorGUILayout.PropertyField(shape.FindPropertyRelative("offset"), new GUIContent("ずれ (X, Z)"));
                serializedObject.ApplyModifiedProperties();
            }
            if (Problem != null) EditorGUILayout.HelpBox(Problem, MessageType.Error);
        }

        void OnSceneGUI()
        {
            if (Application.isPlaying || Problem != null) return;
            var data = Authoring.Shape;
            var projection = HitShapeStage.Current;
            var foot = Authoring.transform.position;
            bool prefab = PrefabStageUtility.GetPrefabStage(Authoring.gameObject) != null;
            bool circle = data.type == HitShapeType.Circle;

            void Handle(Grip grip, Vector2 point, Handles.CapFunction cap)
            {
                Vector2 world = projection.LocalToWorld(point, foot, prefab);
                if (!Finite(world)) return;
                var position = new Vector3(world.x, world.y, foot.z);
                EditorGUI.BeginChangeCheck();
                var moved = Handles.Slider2D(position, Vector3.forward, Vector3.right, Vector3.up,
                    HandleUtility.GetHandleSize(position) * 0.07f, cap, Vector2.zero, false);
                if (EditorGUI.EndChangeCheck())
                    Move(Authoring, grip, projection.WorldToLocal(moved, foot, prefab));
            }

            Handle(Grip.Center, data.offset, Handles.RectangleHandleCap);
            Handle(Grip.Width, data.offset + Vector2.right * (circle ? data.radius : data.size.x / 2), Handles.DotHandleCap);
            if (!circle)
                Handle(Grip.Depth, data.offset + Vector2.up * (data.size.y / 2), Handles.DotHandleCap);
        }

        static bool Finite(Vector2 value) => float.IsFinite(value.x) && float.IsFinite(value.y);

        public static void Move(HitShapeAuthoring authoring, Grip grip, Vector2 local)
        {
            if (!Finite(local)) return;
            static float Round(float v) => Mathf.Round(v * 100f) / 100f;
            static float Length(float v) => Mathf.Max(0.01f, Round(v));
            var data = authoring.Shape;
            var relative = local - data.offset;
            if (grip == Grip.Center)
                data.offset = new Vector2(Round(local.x), Round(local.y));
            else if (data.type == HitShapeType.Circle)
                data.radius = Length(relative.magnitude);
            else if (grip == Grip.Width)
                data.size.x = Length(Mathf.Abs(relative.x) * 2);
            else
                data.size.y = Length(Mathf.Abs(relative.y) * 2);

            if (data.ToShape().FindProblem() != null || data.Equals(authoring.Shape)) return;
            Undo.RecordObject(authoring, "判定形状を編集");
            authoring.Shape = data;
            if (PrefabUtility.IsPartOfPrefabInstance(authoring))
                PrefabUtility.RecordPrefabInstancePropertyModifications(authoring);
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        static void DrawOutline(HitShapeAuthoring item, GizmoType gizmoType)
        {
            if (Application.isPlaying) return;
            var shape = item.Shape.ToShape();
            if (shape.FindProblem() != null) return;
            var projection = HitShapeStage.Current;
            bool prefab = PrefabStageUtility.GetPrefabStage(item.gameObject) != null;
            var foot = item.transform.position;
            var outline = shape.Outline();
            Vector2 World(Vec2 p) => projection.LocalToWorld(new Vector2(p.X, p.Z), foot, prefab);
            var previous = World(outline[outline.Length - 1]);
            var original = Gizmos.color;
            Gizmos.color = !prefab && HasContact(item, shape, projection) ? Color.red : Color.green;
            foreach (var point in outline)
            {
                Vector2 next = World(point);
                if (Finite(previous) && Finite(next))
                    Gizmos.DrawLine(new Vector3(previous.x, previous.y, foot.z), new Vector3(next.x, next.y, foot.z));
                previous = next;
            }
            Gizmos.color = original;
        }

        static bool HasContact(HitShapeAuthoring item, HitShape shape, StageProjection projection)
        {
            Vec2 Position(HitShapeAuthoring value)
            {
                Vector2 point = projection.FromWorld(value.transform.position);
                return new Vec2(point.x, point.y);
            }
            var position = Position(item);
            foreach (var other in Object.FindObjectsByType<HitShapeAuthoring>(FindObjectsSortMode.None))
            {
                if (other == item || item.gameObject.scene != other.gameObject.scene) continue;
                var candidate = other.Shape.ToShape();
                if (candidate.FindProblem() == null && HitShape.Overlaps(shape, position, candidate, Position(other)))
                    return true;
            }
            return false;
        }
    }
}
