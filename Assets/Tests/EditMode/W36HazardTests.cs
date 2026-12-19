using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.Core;
using NUnit.Framework;

namespace Hackathon26Win07.Tests.EditMode
{
    [Category("W36")]
    public sealed class W36HazardTests
    {
        // 虫：Tick 1 の抽選は外れ、次（Tick 121）で当たり、出現する Tick 181 まで落下の予告が出ない。
        const int BugSeed = 33;
        // 氷・油：受取の次の Tick に予告が出る。
        const int IceSeed = 108;
        const int OilSeed = 582;
        const float Power = .2f;
        W36StageFixture stage;
        long appearTick; // 対照試行で観測した虫が出現する Tick

        [OneTimeSetUp]
        public void LoadStage() => stage = W36StageFixture.Reload();

        // 最初の妨害の予告を対照試行で観測する。落下物は受取の次の Tick に予告が出る。
        HazardState Observe(int seed, string kind)
        {
            var trial = new W36Trial(stage, seed);
            trial.Pickup();
            Assert.That(trial.State.Hazards, Is.Empty, trial.Context);
            var result = trial.Step();
            if (kind == HazardKinds.Bug)
                while (trial.State.Hazards.Count == 0 && trial.Tick <= stage.Rules.Bug.SpawnIntervalTicks)
                    result = trial.Step();

            var hazards = trial.State.Hazards;
            Assert.That(hazards.Count, Is.EqualTo(1), $"最初の妨害に {kind} を期待。{trial.Context}");
            var item = hazards[0];
            Assert.That(item.Kind, Is.EqualTo(kind), trial.Context);
            if (kind == HazardKinds.Bug)
            {
                Assert.That(item.State, Is.EqualTo(HazardStates.Warning), trial.Context);
                Assert.That(item.RemainingTicks, Is.EqualTo(stage.Rules.Bug.WarningTicks), trial.Context);
                Assert.That(result.Events, Is.Empty, trial.Context);
                appearTick = trial.Tick + item.RemainingTicks;
            }
            else CheckWarning(result, item, trial.Context);
            return item;
        }

        static string Describe(W36Trial trial, HazardState item, TransitionResult result) =>
            $"{trial.Context}, {item.Kind}#{item.Id}={W36Trial.Point(item.Position)}, " +
            $"事象={string.Join(", ", result.Events.Select(e => e.GetType().Name))}";

        void PositionForContact(W36Trial trial, HazardState item, float potGap, float fireGap,
            Action<TransitionResult> afterStep = null)
        {
            var shapes = stage.Shapes;
            var other = item.Kind == HazardKinds.Bug ? shapes.Bug
                : item.Kind == HazardKinds.Ice ? shapes.Ice : shapes.Oil;
            var pot = W36StageFixture.Beside(item.Position, other, shapes.Pot, -1, potGap);
            var fire = W36StageFixture.Beside(item.Position, other, shapes.Fire, -1, fireGap);
            trial.MoveTo(pot, afterStep: afterStep);
            trial.MoveTo(fire, fire: true, afterStep: afterStep);
            string context = $"{trial.Context}, {item.Kind}#{item.Id}={W36Trial.Point(item.Position)}, " +
                $"{other.Type} 寸法={W36Trial.Point(other.Size)}, ずれ={W36Trial.Point(other.Offset)}, " +
                $"鍋目標={W36Trial.Point(pot)}, 火目標={W36Trial.Point(fire)}";
            Assert.That(HitShape.Overlaps(other, item.Position, shapes.Pot, trial.State.Pot.Position),
                Is.EqualTo(potGap <= 0), context);
            Assert.That(HitShape.Overlaps(other, item.Position, shapes.Fire, trial.State.Fire.Position),
                Is.EqualTo(fireGap <= 0), context);
        }

        [TestCase(.01f, 0f, true, true, false, TestName = "W36-03_虫_火の境界で焼却")]
        [TestCase(0f, .01f, true, false, true, TestName = "W36-03_虫_鍋の境界で混入")]
        [TestCase(0f, 0f, true, true, false, TestName = "W36-03_虫_同時接触は焼却優先")]
        [TestCase(0f, 0f, false, false, true, TestName = "W36-03_虫_最大未満では混入")]
        [TestCase(.01f, 0f, false, false, false, TestName = "W36-03_虫_最大未満の火だけ")]
        [TestCase(.01f, .01f, true, false, false, TestName = "W36-03_虫_両方の外側")]
        [Description("W36-03")]
        public void BugContactOnSpawn(float potGap, float fireGap, bool maximum, bool burned, bool mixed)
        {
            var bug = Observe(BugSeed, HazardKinds.Bug);
            var trial = new W36Trial(stage, BugSeed);
            trial.Pickup();
            PositionForContact(trial, bug, potGap, fireGap);
            Assert.That(trial.Tick, Is.LessThan(appearTick), trial.Context);
            while (trial.Tick < appearTick - 1) trial.Step();
            var before = trial.State;
            // 出現の1つ前の Tick まで、鍋と火が重なっていても予告のまま残る。
            var warned = new HazardState(bug.Id, bug.Kind, bug.Position, HazardStates.Warning, 1);
            Assert.That(before.Hazards, Is.EqualTo(new[] { warned }), trial.Context);
            Assert.That(before.Pot.HasOrder, Is.True, trial.Context);
            Assert.That(before.Order.Bugs, Is.Zero, trial.Context);
            var result = trial.Step(power: maximum ? 1 : stage.Rules.BugBurnThreshold / 2);
            string context = Describe(trial, bug, result);
            Assert.That(trial.State.Fire.FlameStage == stage.Rules.FlameStages.Count - 1, Is.EqualTo(maximum), context);
            var contact = new[] { (bug.Id, bug.Position, trial.Tick) };
            var none = Array.Empty<(int, Vec2, long)>();
            Assert.That(result.Events.OfType<BugBurned>().Select(e => (e.BugId, e.LogicalPosition, e.Tick)),
                Is.EqualTo(burned ? contact : none), context);
            Assert.That(result.Events.OfType<BugMixedIn>().Select(e => (e.BugId, e.Position, e.Tick)),
                Is.EqualTo(mixed ? contact : none), context);
            Assert.That(trial.State.Order.Bugs, Is.EqualTo(before.Order.Bugs + (mixed ? 1 : 0)), context);
            var appeared = new HazardState(bug.Id, bug.Kind, bug.Position, HazardStates.Moving, stage.Rules.Bug.LifetimeTicks);
            Assert.That(trial.State.Hazards,
                Is.EqualTo(burned || mixed ? Array.Empty<HazardState>() : new[] { appeared }), context);
        }

        void CheckWarning(TransitionResult result, HazardState expected, string context)
        {
            var warnings = result.Events.OfType<FallingWarned>().ToArray();
            Assert.That(warnings.Length, Is.EqualTo(1), context);
            var warning = warnings[0];
            Assert.That(warning.Tick, Is.EqualTo(result.State.Statistics.PlayedTicks), context);
            Assert.That(warning.Kind, Is.EqualTo(expected.Kind), context);
            Assert.That(warning.HazardId, Is.EqualTo(expected.Id), context);
            Assert.That(warning.Position, Is.EqualTo(expected.Position), context);
            Assert.That(expected.State, Is.EqualTo(HazardStates.Warning), context);
            Assert.That(expected.RemainingTicks, Is.EqualTo(stage.Rules.Difficulty.WarningTicks), context);
        }

        double NormalTemperature(WorldState state, float power)
        {
            double dx = (double)state.Pot.Position.X - state.Fire.Position.X;
            double dz = (double)state.Pot.Position.Z - state.Fire.Position.Z;
            double heat = power * Math.Max(0, 1 - Math.Sqrt(dx * dx + dz * dz) / stage.Rules.HeatingRange);
            double ambient = stage.Rules.AmbientTemperature;
            return ambient + (stage.Rules.MaximumTemperature - ambient) * heat;
        }

        TransitionResult Land(int seed, string kind, float potGap, float fireGap, out WorldState before,
            out HazardState item, out string context, Action<InputFrame, TransitionResult> recordStep = null)
        {
            var expected = Observe(seed, kind);
            item = expected;
            var trial = new W36Trial(stage, seed, recordStep);
            trial.Pickup();
            var warning = trial.Step(power: Power);
            CheckWarning(warning, expected, trial.Context);
            Assert.That(trial.State.Hazards, Is.EqualTo(new[] { expected }), trial.Context);
            long impact = trial.Tick + expected.RemainingTicks;

            void Pending(TransitionResult step)
            {
                var state = step.State;
                Assert.That(trial.Tick, Is.LessThan(impact), trial.Context);
                Assert.That(state.Hazards.Single(h => h.Id == expected.Id).RemainingTicks,
                    Is.EqualTo(impact - trial.Tick), trial.Context);
                Assert.That(step.Events.Any(e => e is IceHit or OilHitFire or DishFailed), Is.False, trial.Context);
                Assert.That(state.Pot.HasOrder, Is.True, trial.Context);
                Assert.That(state.Fire.EffectivePower, Is.EqualTo(Power), trial.Context);
                Assert.That(state.Fire.Chilled, Is.False, trial.Context);
                Assert.That(state.Pot.Temperature, Is.EqualTo(NormalTemperature(state, Power)).Within(.0001), trial.Context);
            }

            Pending(warning);
            PositionForContact(trial, expected, potGap, fireGap, Pending);
            while (trial.Tick < impact - 1) Pending(trial.Step());
            before = trial.State;
            var result = trial.Step();
            context = Describe(trial, expected, result);
            Assert.That(trial.Tick, Is.EqualTo(impact), context);
            Assert.That(trial.State.Hazards.Any(h => h.Id == expected.Id), Is.False, context);
            Assert.That(result.Events.All(e => e.Tick == impact), Is.True, context);
            return result;
        }

        [Test, Description("W36-03")]
        public void ReplayingTheSameInputsReproducesImpactAndEffects()
        {
            var inputs = new List<InputFrame>();
            var changes = new List<TransitionResult>();
            var impact = Land(IceSeed, HazardKinds.Ice, 0, 0, out _, out _, out var context, (frame, result) =>
            {
                inputs.Add(frame);
                changes.Add(result);
            });
            Assert.That(impact.Events.OfType<IceHit>().Single().Tick, Is.EqualTo(inputs.Count), context);

            var replay = new GameSimulation(stage.Rules, stage.Shapes, stage.Layout, IceSeed);
            W36StageFixture.OpenShop(replay);
            for (int i = 0; i < inputs.Count; i++)
            {
                var expected = changes[i];
                var actual = replay.Step(inputs[i]);
                string at = $"Seed={IceSeed}, Tick={i + 1}";
                Assert.That(actual.State.Statistics.PlayedTicks, Is.EqualTo(i + 1), at);
                Assert.That(actual.Events.Count, Is.EqualTo(expected.Events.Count), at);
                for (int j = 0; j < expected.Events.Count; j++)
                    CheckPublicValues(expected.Events[j], actual.Events[j], at);
                Assert.That(actual.State.Status, Is.EqualTo(expected.State.Status), at);
                Assert.That(actual.State.RemainingTicks, Is.EqualTo(expected.State.RemainingTicks), at);
                Assert.That(actual.State.Pot, Is.EqualTo(expected.State.Pot), at);
                Assert.That(actual.State.Fire, Is.EqualTo(expected.State.Fire), at);
                Assert.That(actual.State.Customer, Is.EqualTo(expected.State.Customer), at);
                Assert.That(actual.State.Hazards, Is.EqualTo(expected.State.Hazards), at);
                CheckPublicValues(expected.State.Statistics, actual.State.Statistics, at);
                CheckPublicValues(expected.State.Order, actual.State.Order, at);
            }
        }

        // 派生事象の全項目と、注文の Steps を含む公開値を参照の同一性に依存せず比較する。
        static void CheckPublicValues(object expected, object actual, string context)
        {
            var type = expected.GetType();
            Assert.That(actual, Is.TypeOf(type), context);
            foreach (var property in type.GetProperties())
                Assert.That(property.GetValue(actual), Is.EqualTo(property.GetValue(expected)),
                    $"{context}, {type.Name}.{property.Name}");
        }

        [TestCase(.01f, 0f, TestName = "W36-03_氷_火だけ境界")]
        [TestCase(0f, .01f, TestName = "W36-03_氷_鍋だけ境界")]
        [TestCase(0f, 0f, TestName = "W36-03_氷_両方の境界")]
        [TestCase(.01f, .01f, TestName = "W36-03_氷_両方の外側")]
        [Description("W36-03")]
        public void IceAffectsOnlyTheTargetsItTouches(float potGap, float fireGap)
        {
            var result = Land(IceSeed, HazardKinds.Ice, potGap, fireGap, out _, out var item, out var context);
            bool pot = potGap <= 0;
            bool fire = fireGap <= 0;
            var hits = result.Events.OfType<IceHit>().ToArray();
            Assert.That(hits.Length, Is.EqualTo(pot || fire ? 1 : 0), context);
            if (pot || fire)
            {
                Assert.That(hits[0].HazardId, Is.EqualTo(item.Id), context);
                Assert.That(hits[0].Position, Is.EqualTo(item.Position), context);
                Assert.That(hits[0].HitFire, Is.EqualTo(fire), context);
                Assert.That(hits[0].HitPot, Is.EqualTo(pot), context);
            }
            var ice = stage.Rules.Difficulty.Ice;
            var state = result.State;
            float multiplier = fire ? ice.PowerMultiplier : 1;
            Assert.That(state.Fire.Power, Is.EqualTo(Power), context);
            Assert.That(state.Fire.EffectivePower, Is.EqualTo(Power * multiplier), context);
            Assert.That(state.Fire.Chilled, Is.EqualTo(fire), context);
            double heated = NormalTemperature(state, Power * multiplier);
            Assert.That(state.Pot.Temperature, Is.EqualTo(heated - (pot ? ice.Cooling : 0)).Within(.0001f), context);
            Assert.That(state.Pot.HasOrder, Is.True, context);
            Assert.That(result.Events.OfType<DishFailed>(), Is.Empty, context);
            Assert.That(result.Events.OfType<OilHitFire>(), Is.Empty, context);
        }

        [TestCase(.01f, 0f, TestName = "W36-03_油_火の境界")]
        [TestCase(.01f, -.01f, TestName = "W36-03_油_火と重なる")]
        [TestCase(.01f, .01f, TestName = "W36-03_油_両方の外側")]
        [TestCase(0f, .01f, TestName = "W36-03_油_鍋だけ境界")]
        [Description("W36-03")]
        public void OilFailsTheDishOnlyOnFireContact(float potGap, float fireGap)
        {
            var result = Land(OilSeed, HazardKinds.Oil, potGap, fireGap, out var before, out var item, out var context);
            bool fire = fireGap <= 0;
            Assert.That(result.Events.OfType<IceHit>(), Is.Empty, context);
            var events = result.Events.Where(e => e is OilHitFire or DishFailed).ToArray();
            Assert.That(events.Length, Is.EqualTo(fire ? 2 : 0), context);
            if (fire)
            {
                Assert.That(events[0], Is.TypeOf<OilHitFire>(), context);
                Assert.That(((OilHitFire)events[0]).HazardId, Is.EqualTo(item.Id), context);
                Assert.That(((OilHitFire)events[0]).Position, Is.EqualTo(item.Position), context);
                Assert.That(events[1], Is.TypeOf<DishFailed>(), context);
                Assert.That(((DishFailed)events[1]).Reason, Is.EqualTo(DishFailureReason.Oil), context);
            }
            var after = result.State;
            Assert.That(after.Pot.HasOrder, Is.EqualTo(!fire), context);
            Assert.That(after.Statistics.Score, Is.EqualTo(before.Statistics.Score), context);
            Assert.That(after.Statistics.SuccessCount, Is.EqualTo(before.Statistics.SuccessCount), context);
            Assert.That(after.Statistics.FailureCount, Is.EqualTo(before.Statistics.FailureCount + (fire ? 1 : 0)), context);
        }
    }
}
