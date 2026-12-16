using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.U2D;

namespace Hackathon26Win07.Tests.EditMode
{
    internal static class W36ProductionStage
    {
        const string GamePath = "Assets/Scenes/Game.unity";
        const string BugPath = "Assets/Prefabs/Game/Bug.prefab";
        const string FallingPath = "Assets/Prefabs/Game/Falling.prefab";

        public static W36StageFixture Read()
        {
            W36StageFixture stage = null;
            WithGame(scene => stage = Inspect(scene, W36StageFixture.ReadRules(), BugPath, FallingPath).Stage);
            return stage;
        }

        static (W36StageFixture Stage, HitShapeData[] Data) Inspect(Scene scene, GameRules rules,
            string bugPath, string fallingPath)
        {
            var stage = W36StageFixture.Inspect(scene, rules);
            var layout = W36StageFixture.FindLayout(scene);
            using var refs = new SerializedObject(layout);
            var pot = W36StageFixture.Reference(refs, "pot");
            var fire = W36StageFixture.Reference(refs, "fire");
            Assert.That(pot.name, Is.EqualTo("Pot"));
            Assert.That(fire.name, Is.EqualTo("Fire"));
            HitShapeData Prefab(string field, string path)
            {
                var authoring = W36StageFixture.Reference(refs, field);
                Assert.That(AssetDatabase.GetAssetPath(authoring), Is.EqualTo(path), field);
                Assert.That(authoring, Is.SameAs(W36StageFixture.LoadPrefab(path)), field);
                return authoring.Shape;
            }
            return (stage, new[] { pot.Shape, fire.Shape, Prefab("bugPrefab", bugPath),
                Prefab("fallingPrefab", fallingPath), layout.PortShape });
        }

        // 無題で dirty でなくても、スクリプトで変更したオブジェクトがあり得る。
        // 元の Scene はすべて開いたままにし、既に開いていた Game は借りるだけにする。
        internal static void WithGame(Action<Scene> inspect)
        {
            var original = SceneManager.GetActiveScene();
            var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Select(s => (Scene: s, Path: s.path, Dirty: s.isDirty, Loaded: s.isLoaded,
                    Roots: s.isLoaded ? s.GetRootGameObjects().Select(r => (Root: r, Name: r.name)).ToArray() : null))
                .ToArray();
            var game = SceneManager.GetSceneByPath(GamePath);
            bool borrowed = game.IsValid();
            if (borrowed)
                Assert.That(game.isLoaded && !game.isDirty, Is.True, $"{GamePath} が未ロードまたは未保存です");

            var paths = new[] { GamePath, BugPath, FallingPath }
                .Concat(ContentFiles.All.Select(name => $"{ContentFiles.ResourcesDirectory}/{name}"));
            var files = paths.SelectMany(p => new[] { p, p + ".meta" })
                .Concat(scenes.Select(s => s.Path).Where(File.Exists)).Distinct()
                .ToDictionary(p => p, File.ReadAllBytes);
            CheckCleanPrefabs();
            try
            {
                if (!borrowed) game = OpenGameOrCopy(GamePath);
                Assert.That(game.path, Is.EqualTo(GamePath));
                Assert.That(game.isDirty, Is.False, GamePath);
                inspect(game);
            }
            finally
            {
                try
                {
                    if (game.IsValid() && game.isLoaded) Assert.That(game.isDirty, Is.False, GamePath);
                }
                finally
                {
                    if (!borrowed && game.IsValid() && game.isLoaded && game.path == GamePath)
                        Assert.That(EditorSceneManager.CloseScene(game, true), Is.True);
                    if (SceneManager.GetActiveScene() != original)
                        Assert.That(SceneManager.SetActiveScene(original), Is.True);
                }
                Assert.That(SceneManager.sceneCount, Is.EqualTo(scenes.Length));
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
                for (int i = 0; i < scenes.Length; i++)
                {
                    var current = SceneManager.GetSceneAt(i);
                    Assert.That(current, Is.EqualTo(scenes[i].Scene));
                    Assert.That(current.path, Is.EqualTo(scenes[i].Path));
                    Assert.That(current.isDirty, Is.EqualTo(scenes[i].Dirty), current.path);
                    Assert.That(current.isLoaded, Is.EqualTo(scenes[i].Loaded), current.path);
                    if (!current.isLoaded) continue;
                    var roots = current.GetRootGameObjects();
                    Assert.That(roots.Length, Is.EqualTo(scenes[i].Roots.Length), current.path);
                    for (int j = 0; j < roots.Length; j++)
                    {
                        var expected = scenes[i].Roots[j];
                        Assert.That(roots[j], Is.SameAs(expected.Root), expected.Name);
                        Assert.That(roots[j].name, Is.EqualTo(expected.Name), current.path);
                    }
                }
                CheckCleanPrefabs();
                foreach (var file in files)
                    Assert.That(File.ReadAllBytes(file.Key).SequenceEqual(file.Value), Is.True, file.Key);
            }
        }

        static Scene OpenGameOrCopy(string path)
        {
            // URP 17.3 の Light2DManager は、登録時に同じスタイルの Global が
            // 重なるレイヤーごとに一度だけ報告する。複製を開く時点では Game も登録済み。
            var occupied = new HashSet<int>();
            var lights = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Where(s => s.isLoaded).SelectMany(s => s.GetRootGameObjects())
                .SelectMany(root => root.GetComponentsInChildren<Light2DBase>());
            foreach (var light in lights)
            {
                if (!light.isActiveAndEnabled ||
                    PrefabStageUtility.GetPrefabStage(light.gameObject) != PrefabStageUtility.GetCurrentPrefabStage())
                    continue;
                using var data = new SerializedObject(light);
                const int global = 4;
                if (data.FindProperty("m_LightType").intValue != global ||
                    data.FindProperty("m_BlendStyleIndex").intValue != 0) continue;
                var layers = data.FindProperty("m_ApplyToSortingLayers");
                for (int i = 0; i < layers.arraySize; i++)
                    occupied.Add(layers.GetArrayElementAtIndex(i).intValue);
            }

            // Game.unity の Global Light 2D の対象順。既存の 3D Light は重複に含めない。
            foreach (var layer in new[] { "Default", "Field", "Entity", "Effect", "UI" })
                if (occupied.Contains(SortingLayer.NameToID(layer)))
                    LogAssert.Expect(LogType.Error,
                        $"More than one global light on layer {layer} for light blend style index 0");
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        static void CheckCleanPrefabs()
        {
            foreach (var path in new[] { BugPath, FallingPath })
            {
                var component = W36StageFixture.LoadPrefab(path);
                Assert.That(EditorUtility.IsDirty(component) || EditorUtility.IsDirty(component.gameObject), Is.False, path);
            }
        }

        public static void CheckRoundTrip(Action<Scene> beforeSave = null)
        {
            WithGame(game =>
            {
                var rules = W36StageFixture.ReadRules();
                var original = Inspect(game, rules, BugPath, FallingPath);
                const string parent = "Assets/Tests/EditMode";
                string name = "W36_Production_" + Guid.NewGuid().ToString("N");
                string folder = parent + "/" + name;
                string scenePath = folder + "/StageCopy.unity";
                string id = AssetDatabase.CreateFolder(parent, name);
                Assert.That(AssetDatabase.GUIDToAssetPath(id), Is.EqualTo(folder));
                Scene copy = default;
                try
                {
                    string CopyPrefab(string source)
                    {
                        string target = folder + "/" + Path.GetFileName(source);
                        Assert.That(AssetDatabase.CopyAsset(source, target), Is.True, target);
                        var root = PrefabUtility.LoadPrefabContents(target);
                        try
                        {
                            Assert.That(PrefabUtility.SaveAsPrefabAsset(root, target), Is.Not.Null, target);
                        }
                        finally
                        {
                            PrefabUtility.UnloadPrefabContents(root);
                        }
                        return target;
                    }

                    void OpenCopy()
                    {
                        copy = OpenGameOrCopy(scenePath);
                        Assert.That(copy.path, Is.EqualTo(scenePath));
                        Assert.That(copy, Is.Not.EqualTo(game));
                    }

                    Assert.That(AssetDatabase.CopyAsset(GamePath, scenePath), Is.True, scenePath);
                    string bugPath = CopyPrefab(BugPath);
                    string fallingPath = CopyPrefab(FallingPath);
                    OpenCopy();
                    using (var refs = new SerializedObject(W36StageFixture.FindLayout(copy)))
                    {
                        refs.FindProperty("bugPrefab").objectReferenceValue = W36StageFixture.LoadPrefab(bugPath);
                        refs.FindProperty("fallingPrefab").objectReferenceValue = W36StageFixture.LoadPrefab(fallingPath);
                        refs.ApplyModifiedPropertiesWithoutUndo();
                    }
                    beforeSave?.Invoke(copy);
                    Assert.That(copy.path, Is.EqualTo(scenePath));
                    Assert.That(EditorSceneManager.SaveScene(copy, scenePath), Is.True, scenePath);
                    Assert.That(EditorSceneManager.CloseScene(copy, true), Is.True);
                    OpenCopy();
                    var saved = Inspect(copy, rules, bugPath, fallingPath);
                    // 未使用の半径・寸法も含め、変換前の制作データと Core の両方で比較する。
                    Assert.That(saved.Data, Is.EqualTo(original.Data));
                    var before = original.Stage.Layout;
                    var after = saved.Stage.Layout;
                    Assert.That(after.Spawns, Is.EqualTo(before.Spawns));
                    Assert.That(after.MovableArea, Is.EqualTo(before.MovableArea));
                    Assert.That(after.Ports, Is.EqualTo(before.Ports));
                    var shapes = saved.Stage.Shapes;
                    var actual = new[] { shapes.Pot, shapes.Fire, shapes.Bug, shapes.Falling, shapes.Port };
                    for (int i = 0; i < actual.Length; i++)
                    {
                        var expected = original.Data[i].ToShape();
                        Assert.That(actual[i].Type, Is.EqualTo(expected.Type));
                        Assert.That(actual[i].Radius, Is.EqualTo(expected.Radius));
                        Assert.That(actual[i].Size, Is.EqualTo(expected.Size));
                        Assert.That(actual[i].Offset, Is.EqualTo(expected.Offset));
                    }
                }
                finally
                {
                    try
                    {
                        if (copy.IsValid() && copy.isLoaded && copy.path == scenePath)
                            Assert.That(EditorSceneManager.CloseScene(copy, true), Is.True);
                    }
                    finally
                    {
                        Assert.That(AssetDatabase.GUIDToAssetPath(id), Is.EqualTo(folder));
                        Assert.That(AssetDatabase.DeleteAsset(folder), Is.True, folder);
                        Assert.That(Directory.Exists(folder) || File.Exists(folder + ".meta"), Is.False, folder);
                    }
                }
            });
        }
    }
}
