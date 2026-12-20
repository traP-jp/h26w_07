using System;
using System.IO;
using System.Linq;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.EditMode
{
    // W36 の検証例だけを生成する。#196 統合後は、開いた本番 Scene をそのまま Inspect に渡せる。
    internal sealed class W36StageFixture
    {
        public GameRules Rules { get; }
        public LayoutRule Layout { get; }
        public HitShapeSet Shapes { get; }

        W36StageFixture(GameRules rules, LayoutRule layout, HitShapeSet shapes)
        {
            Rules = rules;
            Layout = layout;
            Shapes = shapes;
        }

        // opening が false なら、開店前のない営業（opening.sec が 0）にする。
        static GameRules ReadRules(bool opening = true)
        {
            var production = ContentFiles.ReadFrom(ContentFiles.ResourcesDirectory);
            var sample = ContentFiles.ReadFrom("Assets/Tests/Editor/Resources/W38");
            var data = ContentData.Read(file => file == ContentFiles.Balance ? production(file) : sample(file));
            if (!opening) data.Balance.Core.Opening.Sec = 0m;
            var rules = RulesBuilder.Build(data.Balance.Core, "normal");
            Assert.That(rules.Dishes.Count, Is.Positive);
            Assert.That(rules.Difficulty, Is.Not.Null);
            Assert.That(rules.PotSpeedPerTick, Is.Positive);
            Assert.That(rules.FireSpeedPerTick, Is.Positive);
            return rules;
        }

        // 本番の値には開店前がある（W56、仕様書 12.3）。営業の Tick だけを数えるよう、先に開店させる。
        internal static void OpenShop(GameSimulation game)
        {
            for (long left = game.Current.OpeningTicks; left > 0; left--) game.Step(default);
            Assert.That(game.Current.OpeningTicks, Is.Zero);
            Assert.That(game.Current.Statistics.PlayedTicks, Is.Zero);
        }

        static StageLayout FindLayout(Scene scene)
        {
            var layouts = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<StageLayout>(true)).ToArray();
            Assert.That(layouts.Length, Is.EqualTo(1), scene.path);
            return layouts[0];
        }

        static HitShapeAuthoring Reference(SerializedObject layout, string field)
        {
            var item = layout.FindProperty(field).objectReferenceValue as HitShapeAuthoring;
            if (item == null) throw new InvalidOperationException($"{field} の参照が未設定");
            return item;
        }

        public static W36StageFixture Inspect(Scene scene, bool opening = true)
        {
            var rules = ReadRules(opening);
            var layout = FindLayout(scene);
            var rule = layout.ToRule();
            var board = new Vector2(rules.BoardWidth, rules.BoardDepth);
            var problems = StageLayoutEditor.Problems(layout, board);
            if (problems.Count != 0) throw new InvalidOperationException(string.Join("\n", problems));
            Assert.That(rule.FindProblems(board.x, board.y), Is.Empty);
            Assert.That(rule.Spawns.Keys, Is.EquivalentTo(new[] { SpawnIds.Pot, SpawnIds.Fire }));
            Assert.That(rule.Spawns[SpawnIds.Pot], Is.EqualTo(StageLayout.ToVec2(layout.PotSpawn)));
            Assert.That(rule.Spawns[SpawnIds.Fire], Is.EqualTo(StageLayout.ToVec2(layout.FireSpawn)));
            Assert.That(rule.MovableArea, Is.EqualTo(layout.MovableArea.Select(StageLayout.ToVec2)));
            Assert.That(rule.Ports, Is.EqualTo(layout.Ports.Select(StageLayout.ToVec2)));

            var ports = rule.Ports;
            if (ports.Count != 6 || ports.Distinct().Count() != 6)
                throw new InvalidOperationException("受け渡し口は重複のない6か所が必要");
            if (ports.Take(3).Max(p => p.X) >= ports.Skip(3).Min(p => p.X))
                throw new InvalidOperationException("受け渡し口の左右が逆転");
            foreach (int i in new[] { 0, 3 })
                if (!(ports[i].Z > ports[i + 1].Z && ports[i + 1].Z > ports[i + 2].Z))
                    throw new InvalidOperationException("受け渡し口は奥・中央・手前の順");

            using var serialized = new SerializedObject(layout);
            var pot = Reference(serialized, "pot");
            var fire = Reference(serialized, "fire");
            var bug = Reference(serialized, "bugPrefab");
            var ice = Reference(serialized, "icePrefab");
            var oil = Reference(serialized, "oilPrefab");
            if (pot == fire || pot.gameObject.scene != scene || fire.gameObject.scene != scene)
                throw new InvalidOperationException("鍋と火は同じ Scene の別の実体を参照する");
            var prefabs = new[] { bug, ice, oil };
            if (!prefabs.All(p => PrefabUtility.IsPartOfPrefabAsset(p)) ||
                prefabs.Select(p => AssetDatabase.GetAssetPath(p)).Distinct().Count() != prefabs.Length)
                throw new InvalidOperationException("虫・氷・油はそれぞれ別の Prefab アセットを参照する");

            var shapes = layout.ToShapeSet();
            CheckShape(pot.Shape, shapes.Pot, "鍋");
            CheckShape(fire.Shape, shapes.Fire, "火");
            CheckShape(bug.Shape, shapes.Bug, "虫");
            CheckShape(ice.Shape, shapes.Ice, "氷");
            CheckShape(oil.Shape, shapes.Oil, "油");
            CheckShape(layout.PortShape, shapes.Port, "口");
            return new W36StageFixture(rules, rule, shapes);
        }

        static void CheckShape(HitShapeData source, HitShape shape, string label)
        {
            Assert.That(shape.FindProblem(), Is.Null, label);
            Assert.That(shape.Type, Is.EqualTo(source.type), label);
            Assert.That(shape.Offset, Is.EqualTo(StageLayout.ToVec2(source.offset)), label);
            if (source.type == HitShapeType.Circle)
                Assert.That(shape.Radius, Is.EqualTo(source.radius), label);
            else
                Assert.That(shape.Size, Is.EqualTo(StageLayout.ToVec2(source.size)), label);
        }

        public static W36StageFixture Reload(Action<StageLayout> edit = null, Action<Scene> afterReload = null,
            bool opening = true)
        {
            const string parent = "Assets/Tests/EditMode";
            string name = "W36_" + Guid.NewGuid().ToString("N");
            string folder = parent + "/" + name;
            var original = SceneManager.GetActiveScene();
            // batchmode の無題 Scene は既定のカメラ等があっても Additive で開けない。
            bool single = SceneManager.sceneCount == 1 && original.path == "" && !original.isDirty;
            var restoreSetup = single && original.rootCount > 0
                ? NewSceneSetup.DefaultGameObjects : NewSceneSetup.EmptyScene;
            Scene scene = default;
            var id = AssetDatabase.CreateFolder(parent, name);
            Assert.That(AssetDatabase.GUIDToAssetPath(id), Is.EqualTo(folder));
            try
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                    single ? NewSceneMode.Single : NewSceneMode.Additive);
                // new GameObject の時点から元の Scene に触れず、未変更の Scene を dirty にしない。
                if (SceneManager.GetActiveScene() != scene) Assert.That(SceneManager.SetActiveScene(scene), Is.True);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(scene));
                var layout = Place<StageLayout>(scene, "StageLayout");
                // D09 2章の配置。火・虫・氷・油の値はずれと形状の取り違えを検出する検証専用値。
                var area = new[] { new Vector2(.5f, .5f), new Vector2(11.5f, .5f),
                    new Vector2(11.5f, 5.5f), new Vector2(.5f, 5.5f) };
                for (int i = 0; i < area.Length; i++) layout.SetAreaVertex(i, area[i]);
                layout.PotSpawn = new Vector2(5, 3);
                layout.FireSpawn = new Vector2(7, 3);
                for (int i = 0; i < 6; i++) layout.SetPort(i, new Vector2(i < 3 ? 0 : 12, 5 - 2 * (i % 3)));
                layout.PortShape = new HitShapeData { type = HitShapeType.Circle, radius = .25f, size = Vector2.one };
                var pot = Place<HitShapeAuthoring>(scene, "pot");
                var fire = Place<HitShapeAuthoring>(scene, "fire");
                var bug = Place<HitShapeAuthoring>(scene, "bug");
                var ice = Place<HitShapeAuthoring>(scene, "ice");
                var oil = Place<HitShapeAuthoring>(scene, "oil");
                pot.Shape = new HitShapeData { type = HitShapeType.Circle, radius = .5f, size = new Vector2(2, 1) };
                fire.Shape = new HitShapeData { type = HitShapeType.Box, radius = .125f,
                    size = new Vector2(1, .75f), offset = new Vector2(0, .25f) };
                bug.Shape = new HitShapeData { type = HitShapeType.Ellipse, radius = .25f,
                    size = new Vector2(.5f, .25f), offset = new Vector2(0, .25f) };
                ice.Shape = new HitShapeData { type = HitShapeType.Box, radius = .375f,
                    size = new Vector2(.5f, .5f), offset = new Vector2(.25f, 0) };
                oil.Shape = new HitShapeData { type = HitShapeType.Box, radius = .4375f,
                    size = new Vector2(.5f, .25f), offset = new Vector2(.25f, .25f) };

                // Prefab 化で元の実体を破棄する前に、未使用の寸法も含めて退避する。
                var expectedBug = bug.Shape;
                var expectedIce = ice.Shape;
                var expectedOil = oil.Shape;
                string bugPath = folder + "/bug.prefab";
                string icePath = folder + "/ice.prefab";
                string oilPath = folder + "/oil.prefab";
                var bugPrefab = SavePrefab(bug, bugPath);
                var icePrefab = SavePrefab(ice, icePath);
                var oilPrefab = SavePrefab(oil, oilPath);
                using (var serialized = new SerializedObject(layout))
                {
                    serialized.FindProperty("pot").objectReferenceValue = pot;
                    serialized.FindProperty("fire").objectReferenceValue = fire;
                    serialized.FindProperty("bugPrefab").objectReferenceValue = bugPrefab;
                    serialized.FindProperty("icePrefab").objectReferenceValue = icePrefab;
                    serialized.FindProperty("oilPrefab").objectReferenceValue = oilPrefab;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                edit?.Invoke(layout);
                var before = layout.ToRule();
                var expected = new[] { pot.Shape, fire.Shape, expectedBug, expectedIce, expectedOil, layout.PortShape };
                string path = folder + "/stage.unity";
                Assert.That(EditorSceneManager.SaveScene(scene, path), Is.True);
                if (!single) Assert.That(EditorSceneManager.CloseScene(scene, true), Is.True);
                scene = EditorSceneManager.OpenScene(path, single ? OpenSceneMode.Single : OpenSceneMode.Additive);
                var reloaded = Inspect(scene, opening);
                Assert.That(reloaded.Layout.MovableArea, Is.EqualTo(before.MovableArea));
                Assert.That(reloaded.Layout.Ports, Is.EqualTo(before.Ports));
                foreach (var pair in before.Spawns)
                    Assert.That(reloaded.Layout.Spawns[pair.Key], Is.EqualTo(pair.Value), pair.Key);

                var saved = FindLayout(scene);
                using var refs = new SerializedObject(saved);
                var savedPot = Reference(refs, "pot");
                var savedFire = Reference(refs, "fire");
                var savedBug = Reference(refs, "bugPrefab");
                var savedIce = Reference(refs, "icePrefab");
                var savedOil = Reference(refs, "oilPrefab");
                Assert.That(savedPot.name, Is.EqualTo("pot"));
                Assert.That(savedFire.name, Is.EqualTo("fire"));
                Assert.That(savedBug, Is.EqualTo(LoadPrefab(bugPath)));
                Assert.That(savedIce, Is.EqualTo(LoadPrefab(icePath)));
                Assert.That(savedOil, Is.EqualTo(LoadPrefab(oilPath)));
                Assert.That(new[] { savedPot.Shape, savedFire.Shape, savedBug.Shape, savedIce.Shape, savedOil.Shape,
                    saved.PortShape }, Is.EqualTo(expected));
                afterReload?.Invoke(scene);
                return reloaded;
            }
            finally
            {
                try
                {
                    if (scene.IsValid() && scene.isLoaded)
                    {
                        if (single) EditorSceneManager.NewScene(restoreSetup, NewSceneMode.Single);
                        else Assert.That(EditorSceneManager.CloseScene(scene, true), Is.True);
                    }
                    if (!single && original.IsValid() && original.isLoaded && SceneManager.GetActiveScene() != original)
                    {
                        SceneManager.SetActiveScene(original);
                        Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(original));
                    }
                }
                finally
                {
                    Assert.That(AssetDatabase.DeleteAsset(folder), Is.True, folder);
                    Assert.That(Directory.Exists(folder) || File.Exists(folder + ".meta"), Is.False, folder);
                }
            }
        }

        static T Place<T>(Scene scene, string name) where T : Component
        {
            var item = new GameObject(name);
            SceneManager.MoveGameObjectToScene(item, scene);
            return item.AddComponent<T>();
        }

        static HitShapeAuthoring SavePrefab(HitShapeAuthoring source, string path)
        {
            Assert.That(PrefabUtility.SaveAsPrefabAsset(source.gameObject, path), Is.Not.Null, path);
            Object.DestroyImmediate(source.gameObject);
            return LoadPrefab(path);
        }

        static HitShapeAuthoring LoadPrefab(string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<HitShapeAuthoring>();

        static float HalfWidth(HitShape shape) =>
            shape.Type == HitShapeType.Circle ? shape.Radius : shape.Size.X / 2;

        // 2つの中心の Z をそろえ、相手の左右どちらかに接する足元を求める。
        public static Vec2 Beside(Vec2 position, HitShape other, HitShape moving, int side, float gap = 0) =>
            new Vec2(position.X + (other.Offset.X - moving.Offset.X) + side * (HalfWidth(other) + HalfWidth(moving) + gap),
                position.Z + (other.Offset.Z - moving.Offset.Z));

        public Vec2 AtPort(int index, float gap = 0) =>
            Beside(Layout.Ports[index], Shapes.Port, Shapes.Pot, index < 3 ? 1 : -1, gap);
    }

    // 各試行で営業を開始し、公開入力だけで配置する。乱数・内部状態の差し替えは行わない。
    internal sealed class W36Trial
    {
        readonly W36StageFixture stage;
        readonly int seed;
        readonly GameSimulation game;
        readonly Action<InputFrame, TransitionResult> recordStep;
        public WorldState State => game.Current;
        public long Tick => State.Statistics.PlayedTicks;
        public string Context => $"Seed={seed}, Tick={Tick}, 口={State.Order.PickupPortIndex}→{State.Order.DeliveryPortIndex}, " +
            $"鍋={Point(State.Pot.Position)}, 火={Point(State.Fire.Position)}";

        public W36Trial(W36StageFixture stage, int seed, Action<InputFrame, TransitionResult> recordStep = null)
        {
            this.stage = stage;
            this.seed = seed;
            this.recordStep = recordStep;
            game = new GameSimulation(stage.Rules, stage.Shapes, stage.Layout, seed);
            W36StageFixture.OpenShop(game);
        }

        public static string Point(Vec2 p) => $"({p.X:R}, {p.Z:R})";

        public TransitionResult Step(Vector2F pot = default, Vector2F fire = default, bool interact = false,
            float? power = null)
        {
            long next = Tick + 1;
            var frame = new InputFrame(new PotInput(pot, interact), new FireInput(fire, power, 0));
            var result = game.Step(frame);
            recordStep?.Invoke(frame, result);
            if (Tick != next) Assert.Fail($"営業が進まない。{Context}");
            CheckPosition(State.Pot.Position);
            CheckPosition(State.Fire.Position);
            return result;
        }

        void CheckPosition(Vec2 point)
        {
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Z)) Assert.Fail(Context);
            var area = stage.Layout.MovableArea;
            for (int i = 0; i < area.Count; i++)
            {
                var a = area[i];
                var b = area[(i + 1) % area.Count];
                double cross = ((double)b.X - a.X) * (point.Z - (double)a.Z) -
                    ((double)b.Z - a.Z) * (point.X - (double)a.X);
                if (cross < 0) Assert.Fail($"辺 {i} の外へ移動。{Context}");
            }
        }

        public void Pickup()
        {
            int port = State.Order.PickupPortIndex;
            MoveTo(stage.AtPort(port));
            TakeDish();
        }

        public void TakeDish()
        {
            // 最初の注文は開店前から届いているが、Seed と妨害の時刻の組を変えないため、受け取る Tick はそろえる。
            while (Tick < stage.Rules.Difficulty.ArrivalTicks) Step();
            Assert.That(State.Order.Arrived, Is.True, Context);
            var result = Step(interact: true);
            Assert.That(result.Events.OfType<DishPickedUp>().Count(), Is.EqualTo(1), Context);
            Assert.That(State.Pot.HasOrder, Is.True, Context);
            Assert.That(State.Order.Progress, Is.Zero, Context);
        }

        // Core は入力の長さによらず毎回1歩進む。目標の1歩手前までは、残りを
        // 半径1歩の2円の交点経由で合わせる。最後に Z 方向へ進んで接触軸 X の丸めを補正する。
        public void MoveTo(Vec2 target, bool fire = false, Action<TransitionResult> afterStep = null)
        {
            const int limit = 200;
            long start = Tick;
            Vec2 Position() => fire ? State.Fire.Position : State.Pot.Position;
            float speed = fire ? stage.Rules.FireSpeedPerTick : stage.Rules.PotSpeedPerTick;
            void Move(double x, double z)
            {
                if (Tick - start >= limit)
                    Assert.Fail($"{limit} Tick 以内に目標={Point(target)} へ到達できない。{Context}");
                var input = new Vector2F((float)x, (float)z);
                var result = fire ? Step(fire: input) : Step(pot: input);
                afterStep?.Invoke(result);
            }

            double approachZ = target.Z + (target.Z < stage.Rules.BoardDepth / 2 ? (double)speed : -speed);
            while (true)
            {
                double x = (double)target.X - Position().X;
                double z = approachZ - Position().Z;
                double distance = Math.Sqrt(x * x + z * z);
                if (distance > 1.5 * speed)
                {
                    Move(x, z);
                    continue;
                }
                if (distance > 0)
                {
                    double height = Math.Sqrt((double)speed * speed - distance * distance / 4);
                    Move(x / 2 - z * height / distance, z / 2 + x * height / distance);
                    Move((double)target.X - Position().X, approachZ - Position().Z);
                }
                Move((double)target.X - Position().X, (double)target.Z - Position().Z);
                // Z に1 ulp の差が残ると円同士は接しない。横に1歩出てから目標へ戻す。
                if (Position().Z != target.Z)
                {
                    Move(target.X < stage.Rules.BoardWidth / 2 ? 1 : -1, 0);
                    Move((double)target.X - Position().X, (double)target.Z - Position().Z);
                }
                Assert.That(Position(), Is.EqualTo(target), $"目標={Point(target)}, {Context}");
                return;
            }
        }
    }
}
