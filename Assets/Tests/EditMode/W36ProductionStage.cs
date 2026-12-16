using System;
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

        // Single は batchmode 起動直後の未編集の無題 Scene だけ。保存済みの Scene は
        // dirty でも開いたままにし、既に開いていた Game は借りるだけにする。
        internal static void WithGame(Action<Scene> inspect)
        {
            var original = SceneManager.GetActiveScene();
            var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Select(s => (Scene: s, Path: s.path, Dirty: s.isDirty, Loaded: s.isLoaded)).ToArray();
            bool single = scenes.Length == 1 && original.path == "" && !original.isDirty;
            int roots = original.rootCount;
            var game = SceneManager.GetSceneByPath(GamePath);
            bool borrowed = game.IsValid();
            if (borrowed)
                Assert.That(game.isLoaded && !game.isDirty, Is.True, $"{GamePath} が未ロードまたは未保存です");

            var paths = new[] { GamePath, BugPath, FallingPath }
                .Concat(ContentFiles.All.Select(name => $"{ContentFiles.ResourcesDirectory}/{name}"));
            var files = paths.SelectMany(p => new[] { p, p + ".meta" }).ToDictionary(p => p, File.ReadAllBytes);
            CheckCleanPrefabs();
            try
            {
                if (!borrowed)
                    game = EditorSceneManager.OpenScene(GamePath, single ? OpenSceneMode.Single : OpenSceneMode.Additive);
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
                    if (single && (!original.IsValid() || !original.isLoaded))
                    {
                        var setup = roots == 0 ? NewSceneSetup.EmptyScene : NewSceneSetup.DefaultGameObjects;
                        EditorSceneManager.NewScene(setup, NewSceneMode.Single);
                    }
                    else if (!single)
                    {
                        if (!borrowed && game.IsValid() && game.isLoaded && game.path == GamePath)
                            Assert.That(EditorSceneManager.CloseScene(game, true), Is.True);
                        if (SceneManager.GetActiveScene() != original)
                            Assert.That(SceneManager.SetActiveScene(original), Is.True);
                    }
                }
                Assert.That(SceneManager.sceneCount, Is.EqualTo(scenes.Length));
                if (single) Assert.That(SceneManager.GetActiveScene().rootCount, Is.EqualTo(roots));
                else Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
                for (int i = 0; i < scenes.Length; i++)
                {
                    var current = SceneManager.GetSceneAt(i);
                    if (!single) Assert.That(current, Is.EqualTo(scenes[i].Scene));
                    Assert.That(current.path, Is.EqualTo(scenes[i].Path));
                    Assert.That(current.isDirty, Is.EqualTo(scenes[i].Dirty), current.path);
                    Assert.That(current.isLoaded, Is.EqualTo(scenes[i].Loaded), current.path);
                }
                CheckCleanPrefabs();
                foreach (var file in files)
                    Assert.That(File.ReadAllBytes(file.Key).SequenceEqual(file.Value), Is.True, file.Key);
            }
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
                        // 借用中の Game も開いたままにするため、複製の Light2D が有効になるたびに
                        // URP が報告する同一ブレンドスタイルの重複だけを、レイヤー順に検証する。
                        foreach (var layer in new[] { "Default", "Field", "Entity", "Effect", "UI" })
                            LogAssert.Expect(LogType.Error,
                                $"More than one global light on layer {layer} for light blend style index 0");
                        copy = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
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
