using System;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Hackathon26Win07.Tests.EditMode
{
    // W33-07。EditorTools を参照できる Editor 側で一時シーンを保存し、PlayMode にはパスだけを渡す。
    public sealed class PortSceneSetup : IPrebuildSetup, IPostBuildCleanup
    {
        const string Prefix = "Assets/Tests/EditMode/W33_Port_";

        internal static StageLayout CreateStage(Scene scene)
        {
            var go = new GameObject("Game");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.SetActive(false);
            var layout = go.AddComponent<StageLayout>();
            layout.PotSpawn = new Vector2(0.5f, 5);
            layout.PortShape = new HitShapeData { type = HitShapeType.Circle, radius = 0.35f };
            using var serialized = new SerializedObject(layout);
            foreach (string name in new[] { "pot", "fire", "bugPrefab", "icePrefab", "oilPrefab" })
            {
                var shape = new GameObject(name).AddComponent<HitShapeAuthoring>();
                SceneManager.MoveGameObjectToScene(shape.gameObject, scene);
                serialized.FindProperty(name).objectReferenceValue = shape;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return layout;
        }

        public void Setup()
        {
            var previous = SceneManager.GetActiveScene();
            bool empty = SceneManager.sceneCount == 1 && previous.path == "" && !previous.isDirty &&
                         previous.rootCount == 0;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                empty ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var layout = CreateStage(scene);
                if (layout.Ports[0] != new Vector2(0, 5)) throw new InvalidOperationException("旧受取口の位置が異なります");
                StageLayoutEditor.Move(layout, StageLayoutEditor.Point.Port, 0, new Vector2(0, 4));
                var path = Prefix + Guid.NewGuid().ToString("N") + ".unity";
                SessionState.SetString(typeof(PortSceneSetup).FullName, path);
                if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException(path);
            }
            finally
            {
                if (empty) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        public void Cleanup()
        {
            var key = typeof(PortSceneSetup).FullName;
            var path = SessionState.GetString(key, "");
            if (path.StartsWith(Prefix, StringComparison.Ordinal) && path.EndsWith(".unity", StringComparison.Ordinal))
            {
                if (!AssetDatabase.DeleteAsset(path)) throw new InvalidOperationException(path);
                SessionState.EraseString(key);
            }
        }
    }
}
