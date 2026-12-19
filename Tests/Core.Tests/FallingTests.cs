using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;
using Hackathon26Win07.Game.Core.Random;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class FallingTests
    {
        private static readonly Vec2 Target = new Vec2(2, 2);
        private static readonly Vec2 Away = new Vec2(7, 2);
        private static readonly HitShape Circle = HitShape.Circle(0.5f);
        private static readonly HitShapeSet Shapes = new HitShapeSet(Circle, Circle, Circle, Circle, Circle, Circle);
        private static readonly IceRule Ice = new IceRule(0.5f, 2, 30, 3);

        private static GameRules Board(float width, float depth, bool iceFullDepth = false, bool oilFullDepth = false) =>
            new GameRules(120, "normal", width, depth, 0, 0, 0, 0, 0,
                System.Array.Empty<DishRule>(), System.Array.Empty<FlameStageRule>(), 0, 0, 0, 0, 0, default,
                iceFullDepth: iceFullDepth, oilFullDepth: oilFullDepth);

        private static readonly Vec2[] Ports = { new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1),
            new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1) };

        private static LayoutRule Layout(params Vec2[] area) => new LayoutRule(area,
            new System.Collections.Generic.Dictionary<string, Vec2>(), Ports);

        // 本番の移動可能範囲（幅 11・奥行き 5）
        private static readonly LayoutRule Production =
            Layout(new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f), new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f));

        private static HitShapeSet Falls(HitShape ice, HitShape oil) =>
            new HitShapeSet(Circle, Circle, Circle, ice, oil, Circle);

        // 奥へ狭まる台形・下向きの三角形・六角形。どれも軸に平行でない辺を含む
        private static readonly Vec2[][] Areas =
        {
            new[] { new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f), new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f) },
            new[] { new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f), new Vec2(9f, 5.5f), new Vec2(3f, 5.5f) },
            new[] { new Vec2(6f, 0f), new Vec2(12f, 6f), new Vec2(0f, 6f) },
            new[] { new Vec2(3f, 0f), new Vec2(9f, 0f), new Vec2(12f, 3f), new Vec2(9f, 6f), new Vec2(3f, 6f), new Vec2(0f, 3f) }
        };

        private static readonly HitShape[] FallShapes =
        {
            HitShape.Ellipse(new Vec2(3.915f, 2.31f)), HitShape.Circle(0.75f), HitShape.Box(new Vec2(2f, 1f)),
            HitShape.Box(new Vec2(1f, 1.5f), new Vec2(0.25f, -0.5f)), HitShape.Circle(0.5f, new Vec2(-0.5f, 0.25f))
        };

        // Areas（行）と FallShapes（列）の組で、落ちる地点の Z の手前の端と奥の端。手で計算した値。
        // 三角形の手前の端は、45度の2辺にはさまれた角に形が収まる所（例: 半径 0.75 の円なら 0.75×√2）。
        private static readonly (double Front, double Back)[][] DepthRanges =
        {
            new[] { (1.655, 4.345), (1.25, 4.75), (1.0, 5.0), (1.75, 5.25), (0.75, 4.75) },
            new[] { (1.655, 4.345), (1.25, 4.75), (1.0, 5.0), (1.75, 5.25), (0.75, 4.75) },
            new[] { (2.273, 4.845), (1.061, 5.25), (1.5, 5.5), (1.75, 5.75), (0.457, 5.25) },
            new[] { (1.155, 4.845), (0.75, 5.25), (0.5, 5.5), (1.25, 5.75), (0.25, 5.25) }
        };

        // 反時計回りの凸多角形の辺 i の外へ、at に置いた形の輪郭が出た距離。内側なら負で、辺に接すれば 0
        private static double OutsideEdge(LayoutRule layout, int i, HitShape shape, Vec2 at)
        {
            var area = layout.MovableArea;
            var a = area[i];
            var b = area[(i + 1) % area.Count];
            double dx = (double)b.X - a.X, dz = (double)b.Z - a.Z, length = System.Math.Sqrt(dx * dx + dz * dz);
            double worst = double.NegativeInfinity;
            foreach (var point in shape.Outline())
                worst = System.Math.Max(worst,
                    (dz * ((double)at.X + point.X - a.X) - dx * ((double)at.Z + point.Z - a.Z)) / length);
            return worst;
        }

        private static double Outside(LayoutRule layout, HitShape shape, Vec2 at)
        {
            double worst = double.NegativeInfinity;
            for (int i = 0; i < layout.MovableArea.Count; ++i)
                worst = System.Math.Max(worst, OutsideEdge(layout, i, shape, at));
            return worst;
        }

        [Test, Category("C07-08")]
        public void FallsNeverLeaveTheMovableAreaAndReachItsEdges([Range(0, 3)] int area, [Range(0, 4)] int shape,
            [Values] bool oil)
        {
            // 移動可能範囲は調理台と同じとは限らない。形のずれも含めて、輪郭が範囲の中に収まる（仕様書 10.2）。
            var rules = Board(12f, 6f);
            var layout = Layout(Areas[area]);
            var falling = FallShapes[shape];
            var shapes = oil ? Falls(Circle, falling) : Falls(falling, Circle);
            var kind = oil ? FallingKind.Oil : FallingKind.Ice;
            // どれか1辺に届くだけでは足りないので、辺ごとに一番近づいた値を残す
            var nearest = new double[Areas[area].Length];
            System.Array.Fill(nearest, double.NegativeInfinity);
            double front = double.MaxValue, back = double.MinValue;
            for (ulong seed = 0; seed < 3000; ++seed)
            {
                var random = new RandomState(seed);
                var fall = BoardDispatcher.ChooseFallPosition(rules, kind, layout, shapes, random);
                Assert.That(fall.Position.HasValue, Is.True, $"Seed {seed}");
                var at = fall.Position.Value;
                for (int i = 0; i < nearest.Length; ++i)
                {
                    double outside = OutsideEdge(layout, i, falling, at);
                    Assert.That(outside, Is.LessThan(0.00001), $"Seed {seed}、辺 {i}");
                    nearest[i] = System.Math.Max(nearest[i], outside);
                }
                front = System.Math.Min(front, at.Z);
                back = System.Math.Max(back, at.Z);
                Assert.That(fall.Next.State, Is.EqualTo(BoardDispatcher.ChoosePosition(rules, random).Next.State));
            }
            Assert.Multiple(() =>
            {
                for (int i = 0; i < nearest.Length; ++i)
                    Assert.That(nearest[i], Is.GreaterThan(-0.02), $"辺 {i} の際まで落ちる（必要以上に狭めない）");
                // いつも同じ奥行きに落ちても、三角形ではすべての辺に届いてしまう。奥行きの両端も確かめる
                Assert.That(front, Is.EqualTo(DepthRanges[area][shape].Front).Within(0.02), "手前の端まで落ちる");
                Assert.That(back, Is.EqualTo(DepthRanges[area][shape].Back).Within(0.02), "奥の端まで落ちる");
            });
        }

        [Test, Category("C07-08")]
        public void FullDepthBandFillsTheMovableDepthAndOnlyMovesSideways([Values] bool ice)
        {
            // 奥行きいっぱいの帯は中央にそろえ、左右だけを範囲の端から端まで使う。もう片方の種類は奥行きも抽選のまま。
            var band = HitShape.Box(new Vec2(4f, 5f));
            var free = HitShape.Ellipse(new Vec2(3.915f, 2.31f));
            var rules = Board(12f, 6f, iceFullDepth: ice, oilFullDepth: !ice);
            var shapes = ice ? Falls(band, free) : Falls(free, band);
            var centered = ice ? FallingKind.Ice : FallingKind.Oil;
            var other = ice ? FallingKind.Oil : FallingKind.Ice;
            float left = float.MaxValue, right = float.MinValue, front = float.MaxValue, back = float.MinValue;
            for (ulong seed = 0; seed < 3000; ++seed)
            {
                var random = new RandomState(seed);
                var (sample, _) = random.Draw();
                var two = BoardDispatcher.ChoosePosition(rules, random).Next.State;
                var fall = BoardDispatcher.ChooseFallPosition(rules, centered, Production, shapes, random);
                Assert.That(fall.Position.Value.Z, Is.EqualTo(3f), $"Seed {seed}");
                Assert.That(fall.Position.Value.X, Is.EqualTo(2.5 + sample * 7).Within(0.00001), $"Seed {seed}");
                Assert.That(Outside(Production, band, fall.Position.Value), Is.LessThan(0.00001), $"Seed {seed}");
                Assert.That(fall.Next.State, Is.EqualTo(two), $"Seed {seed}");
                var loose = BoardDispatcher.ChooseFallPosition(rules, other, Production, shapes, random);
                Assert.That(loose.Next.State, Is.EqualTo(two), $"Seed {seed}");
                left = System.Math.Min(left, fall.Position.Value.X);
                right = System.Math.Max(right, fall.Position.Value.X);
                front = System.Math.Min(front, loose.Position.Value.Z);
                back = System.Math.Max(back, loose.Position.Value.Z);
            }
            Assert.That((left, right), Is.EqualTo((2.5f, 9.5f)).Using<(float, float)>((a, b) =>
                System.Math.Abs(a.Item1 - b.Item1) < 0.02f && System.Math.Abs(a.Item2 - b.Item2) < 0.02f ? 0 : 1));
            Assert.That(front, Is.EqualTo(1.655f).Within(0.01f));
            Assert.That(back, Is.EqualTo(4.345f).Within(0.01f));
        }

        [Test, Category("C07-08")]
        public void FullDepthCentersOnTheMovableAreaNotOnTheBoard()
        {
            var layout = Layout(new Vec2(1, 1), new Vec2(11, 1), new Vec2(11, 4), new Vec2(1, 4));
            var fall = BoardDispatcher.ChooseFallPosition(Board(12f, 6f, iceFullDepth: true), FallingKind.Ice, layout,
                Falls(HitShape.Box(new Vec2(2f, 3f)), Circle), new RandomState(5));
            Assert.That(fall.Position.Value.Z, Is.EqualTo(2.5f), "調理台の中央は 3");
        }

        [TestCase(true, 4f, 5.01f, TestName = "帯が移動可能範囲より深ければ落とす地点がない")]
        [TestCase(true, 11.01f, 5f, TestName = "帯が移動可能範囲より広ければ落とす地点がない")]
        [TestCase(false, 4f, 5.01f, TestName = "帯でない種類も収まらなければ落とす地点がない")]
        [Category("C07-08")]
        public void NoPositionWhenTheShapeDoesNotFit(bool fullDepth, float width, float depth)
        {
            var rules = Board(12f, 6f, iceFullDepth: fullDepth);
            var shapes = Falls(HitShape.Box(new Vec2(width, depth)), Circle);
            for (ulong seed = 0; seed < 100; ++seed)
            {
                var random = new RandomState(seed);
                var fall = BoardDispatcher.ChooseFallPosition(rules, FallingKind.Ice, Production, shapes, random);
                Assert.That(fall.Position, Is.Null);
                Assert.That(fall.Next.State, Is.EqualTo(BoardDispatcher.ChoosePosition(rules, random).Next.State),
                    "落とせなくても乱数は同じだけ引く");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("C07-08")]
        public void ShapeExactlyAsLargeAsTheAreaHasOnePosition(bool fullDepth)
        {
            var fall = BoardDispatcher.ChooseFallPosition(Board(12f, 6f, iceFullDepth: fullDepth), FallingKind.Ice,
                Production, Falls(HitShape.Box(new Vec2(11f, 5f)), Circle), new RandomState(9));
            Assert.That(fall.Position.Value.X, Is.EqualTo(6f).Within(0.0001f));
            Assert.That(fall.Position.Value.Z, Is.EqualTo(3f).Within(0.0001f));
        }

        [Test, Category("C07-08")]
        public void ProductionSizedFallsNeverTouchThePorts()
        {
            var band = HitShape.Box(new Vec2(4f, 5f));
            var oval = HitShape.Ellipse(new Vec2(3.915f, 2.31f));
            var port = HitShape.Circle(0.25f);
            var rules = Board(12f, 6f, iceFullDepth: true);
            var shapes = Falls(band, oval);
            for (ulong seed = 0; seed < 3000; ++seed)
                foreach (var (kind, shape) in new[] { (FallingKind.Ice, band), (FallingKind.Oil, oval) })
                {
                    var fall = BoardDispatcher.ChooseFallPosition(rules, kind, Production, shapes, new RandomState(seed));
                    foreach (var at in Ports)
                        Assert.That(HitShape.Overlaps(shape, fall.Position.Value, port, at), Is.False, $"Seed {seed} {kind}");
                }
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("C05-01")]
        public void IceAndOilLandWithTheirOwnShapes(bool swapped)
        {
            // 落下地点から左右に 2 離れた鍋と火は、帯（幅 4）だけが届く。
            var band = HitShape.Box(new Vec2(4, 6));
            var shapes = new HitShapeSet(Circle, Circle, Circle, swapped ? Circle : band, swapped ? band : Circle, Circle);
            var target = new Vec2(4, 2);
            (bool Fire, bool Pot) Land(FallingKind kind)
            {
                var result = BoardDispatcher.AdvanceFall(HazardMotion.Schedule(1, kind, Target, 0, 1), 1,
                    target, target, shapes);
                return (result.HitFire, result.HitPot);
            }

            Assert.That(Land(FallingKind.Ice), Is.EqualTo(swapped ? (false, false) : (true, true)), "氷");
            // 油は火だけに当たり、形が届いても鍋には当たらない。
            Assert.That(Land(FallingKind.Oil), Is.EqualTo(swapped ? (true, false) : (false, false)), "油");
        }

        [TestCase(0)]
        [TestCase(-1)]
        [Category("C05-01")]
        public void ScheduleRequiresPositiveWarningTime(long ticks)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                HazardMotion.Schedule(1, FallingKind.Ice, Target, 0, ticks));
        }

        [Test, Category("C05-02")]
        public void AOneTickEffectOnlyChangesTheImpactTick()
        {
            var rule = new IceRule(0.5f, 1, 30, 1);
            var hit = Heating.AdvanceIce(default, true, true, rule);
            Assert.That(Heating.EffectivePower(0.8f, hit, rule), Is.EqualTo(0.4f));
            Assert.That(Heating.Cool(100, hit, rule), Is.EqualTo(70));
            var after = Heating.AdvanceIce(hit, false, false, rule);
            Assert.That(Heating.EffectivePower(0.8f, after, rule), Is.EqualTo(0.8f));
            Assert.That(Heating.Cool(180, after, rule), Is.EqualTo(180));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        [Category("C05-01")]
        public void FixedWarningChecksOnlyTheImpactPositionsAndExpiresEvenOnMiss(bool oil, bool hit)
        {
            var kind = oil ? FallingKind.Oil : FallingKind.Ice;
            var warning = HazardMotion.Schedule(17, kind, Target, 10, 120);
            var early = BoardDispatcher.AdvanceFall(warning, 129, Target, Target, Shapes);
            Assert.That(early.Pending.Value.Position, Is.EqualTo(Target));
            Assert.That(early.Pending.Value.Id, Is.EqualTo(17));
            Assert.That(early.Pending.Value.Kind, Is.EqualTo(kind));
            Assert.That(early.Pending.Value.ImpactTick, Is.EqualTo(130));
            Assert.That(early.HitFire || early.HitPot, Is.False);

            // 火と鍋は予告地点から移動。円の境界同士の接触も有効。
            var position = hit ? new Vec2(3, 2) : Away;
            var end = BoardDispatcher.AdvanceFall(early.Pending.Value, 130, position, position, Shapes);
            Assert.That(end.Pending, Is.Null);
            Assert.That(end.HitFire, Is.EqualTo(hit));
            Assert.That(end.HitPot, Is.EqualTo(!oil && hit));
        }

        [Test, Category("C05-01")]
        public void WarningCanBeDodgedByOneAndHitTheOtherAfterMoving()
        {
            var ice = HazardMotion.Schedule(3, FallingKind.Ice, Target, 0, 2);
            var first = BoardDispatcher.AdvanceFall(ice, 1, Target, Away, Shapes);
            var ended = BoardDispatcher.AdvanceFall(first.Pending.Value, 2, Away, Target, Shapes);
            Assert.That(ended.HitFire, Is.True);
            Assert.That(ended.HitPot, Is.False);
        }

        private static HeatResult Heat(IceEffects previous = default, bool fire = false, bool pot = false)
        {
            var input = new HeatInput(Target, Target, 0.8f, previous, fire, pot);
            return CookingDispatcher.Heat(input, Ice, 20, 220, 5);
        }

        [TestCase(true, false, 0.4f, 100f)]
        [TestCase(false, true, 0.8f, 150f)]
        [TestCase(true, true, 0.4f, 70f)]
        [TestCase(false, false, 0.8f, 180f)]
        [Category("C05-02")]
        public void BothHitsActOnImpactWithoutChangingSetPower(bool fire, bool pot, float power, float temperature)
        {
            var result = Heat(fire: fire, pot: pot);
            Assert.That(result.SetPower, Is.EqualTo(0.8f));
            Assert.That(result.EffectivePower, Is.EqualTo(power));
            Assert.That(result.Temperature, Is.EqualTo(temperature).Within(0.0001f));
        }

        [Test, Category("C05-03")]
        public void CoolingRefreshesWithoutStackingOrExtendingFirePenalty()
        {
            var first = Heat(fire: true, pot: true);
            var second = Heat(first.Effects, pot: true);
            Assert.That(second.Temperature, Is.EqualTo(70).Within(0.0001f));
            var third = Heat(second.Effects);
            Assert.That(third.Temperature, Is.EqualTo(150).Within(0.0001f));
            Assert.That(third.EffectivePower, Is.EqualTo(0.8f));
            var fourth = Heat(third.Effects);
            Assert.That(fourth.Temperature, Is.EqualTo(150).Within(0.0001f));
            var fifth = Heat(fourth.Effects);
            Assert.That(fifth.Temperature, Is.EqualTo(180).Within(0.0001f));
        }

        [Test, Category("C05-03")]
        public void CoolingUsesCurrentBaseTemperatureAfterMovingAway()
        {
            var cooled = Heat(pot: true);
            var input = new HeatInput(Target, Away, 0.3f, cooled.Effects, false, false);
            var result = CookingDispatcher.Heat(input, Ice, 20, 220, 5);
            Assert.That(result.Temperature, Is.EqualTo(-10f));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("C05-04")]
        public void RepeatedAbsoluteTargetsNeverCompoundTheMultiplier(bool refresh)
        {
            var effects = default(IceEffects);
            float setting = 0.1f;
            for (int i = 0; i < 4; ++i)
            {
                setting = Heating.UpdateSetPower(setting, new FireInput(default, 0.8f, 0));
                var input = new HeatInput(Target, Target, setting, effects, i == 0 || (i == 1 && refresh), false);
                var result = CookingDispatcher.Heat(input, Ice, 20, 220, 5);
                Assert.That(result.SetPower, Is.EqualTo(0.8f));
                Assert.That(result.EffectivePower, Is.EqualTo(i < (refresh ? 3 : 2) ? 0.4f : 0.8f));
                setting = result.SetPower;
                effects = result.Effects;
            }
        }

        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        [TestCase(true, true, true)]
        [TestCase(false, false, false)]
        [Category("C05-05")]
        public void OnlyOilTouchingFireForcesFailureEvenOnAValidDelivery(bool pot, bool fire, bool failed)
        {
            var oil = HazardMotion.Schedule(9, FallingKind.Oil, Target, 20, 120);
            var landed = BoardDispatcher.AdvanceFall(oil, 140, pot ? Target : Away, fire ? Target : Away, Shapes);
            var ignited = HazardResolution.IgnitesOil(oil.Kind, landed.HitFire);
            Assert.That(ignited, Is.EqualTo(failed));
            Assert.That(HazardResolution.IgnitesOil(FallingKind.Ice, landed.HitFire), Is.False);

            var held = OrderManagement.AwaitPickup(0, true, true, 1);
            var update = new DishUpdate(10, 0, 0, ignited ? DishFailure.Oil : DishFailure.None);
            var input = new OrderInput(held, default, true, true, update);
            var order = OrderDispatcher.Step(input, 1, 10, 100, 0, 2);
            Assert.That(order.Completed.Value.Score, Is.EqualTo(failed ? 0 : 100));
            Assert.That(order.Completed.Value.Failure, Is.EqualTo(failed ? DishFailure.Oil : DishFailure.None));
        }
    }
}
