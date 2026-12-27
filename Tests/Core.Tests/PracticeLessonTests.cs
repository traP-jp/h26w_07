using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class PracticeLessonTests
    {
        GameSimulation game;
        GameRules rules;
        int deliveries;
        PracticeLesson Lesson => game.Lesson;

        [SetUp]
        public void Setup() => StartPractice(.5f);

        void StartPractice(float potSpeed, CookingToleranceRule tolerance = default)
        {
            const string dish = "hamburg_steak";
            var stages = new[] { new FlameStageRule(0,false), new FlameStageRule(.25f,false),
                new FlameStageRule(.5f,false), new FlameStageRule(.75f,true) };
            var difficulty = new DifficultyRule(new[]{ new DishWeight(dish,1,1) },
                .75f,.25f,2,.3f,.6f,.9f,.5f,.9f,.25f,.25f,10,5,2,new IceRule(.5f,4,15,6));
            var recipe = new DishRule(dish,100,70,new[] { new StepRule("sear",10,150,195),
                new StepRule("steam",15,60,100) });
            deliveries = 0;
            rules = new GameRules(10800,"normal",12,6,potSpeed,.5f,25,225,4,new[]{recipe},stages,
                10,.5f,1.8f,.1m,3,new BugRule(8,14,.2f,warningTicks:3),difficulty, cookingTolerance: tolerance);
            var c = HitShape.Circle(.5f);
            var shapes = new HitShapeSet(c,c,HitShape.Circle(.2f),HitShape.Box(new Vec2(1,5)),c,HitShape.Circle(.25f));
            var layout = new LayoutRule(new[]{new Vec2(.5f,.5f),new Vec2(11.5f,.5f),new Vec2(11.5f,5.5f),new Vec2(.5f,5.5f)},
                new Dictionary<string, Vec2>{{SpawnIds.Pot,new Vec2(5,3)},{SpawnIds.Fire,new Vec2(7,3)}},
                new[]{new Vec2(0,5),new Vec2(0,3),new Vec2(0,1),new Vec2(12,5),new Vec2(12,3),new Vec2(12,1)});
            game = new GameSimulation(rules,shapes,layout,1);
            string Read(string name) => File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, name+".json"));
            using var json = JsonDocument.Parse(Read("scenario"));
            var steps = JsonSerializer.Deserialize<PracticeStep[]>(json.RootElement.GetProperty("steps").GetRawText(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            game.BeginPractice(new PracticeLesson(steps, JsonSerializer.Deserialize<Dictionary<string,string>>(Read("lines.ja"))));
        }

        void Tick(float pot=0, float fire=0, float? power=null, bool press=false)
        {
            var change = game.PracticeTick(new InputFrame(new PotInput(new Vector2F(pot,0),press),
                new FireInput(new Vector2F(fire,0),power,0)),true);
            if (change != null)
                foreach (var item in change.Events)
                    if (item is DeliverySucceeded delivery)
                    {
                        Assert.That(delivery.Score, Is.Zero);
                        Assert.That(delivery.Tick, Is.EqualTo(change.State.Statistics.PlayedTicks));
                        deliveries++;
                    }
            if (change?.Result != null) Assert.Fail("Practice submitted a result");
        }

        void ToAction(int number)
        {
            for(int i=0;i<1200 && Lesson.Phase != PracticePhase.Action;i++) Tick();
            Assert.That(Lesson.Number, Is.EqualTo(number));
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Action));
        }

        [TestCase(false, "ホイール", "上", "下")]
        [TestCase(true, "つまみ", "時計回り", "反時計回り")]
        public void PowerGuideFollowsDeviceAndWaitsForAction(bool dial, string device, string up, string down)
        {
            ToAction(2);
            Tick(-1);
            ToAction(3);
            Tick(fire: -1);
            float? target = dial ? .5f : (float?)null;
            for (int i = 0; i < 60 && Lesson.Number == 3; i++) Tick(power: target);

            Assert.That(Lesson.Number, Is.EqualTo(4));
            string page = Lesson.Caption(game.Current);
            Assert.That(page, Does.Contain("2P").And.Contain(device).And.Contain(up));
            Assert.That(Lesson.Line("help_wheel"), Does.Contain(device).And.Contain(down));
            int full = page.Length * 3;
            for (int i = 0; i < full; i++) Tick(power: target);
            Assert.That(Lesson.Visible, Is.EqualTo(page.Length));
            for (int i = 0; i < 89; i++) Tick(power: target);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Dialogue));
            Tick(power: target);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Action));
            Assert.That(Lesson.Caption(game.Current), Does.Contain(device));
            Tick(power: target);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Action));
            game.PracticeTick(new InputFrame(default, new FireInput(default,
                dial ? .65f : (float?)null, dial ? 0f : .15f)), true);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));
        }

        void PrepareSear(int page, int elapsed)
        {
            ToAction(2); Tick(-1);
            ToAction(3); Tick(fire: -1);
            ToAction(4); Tick(power: 0); Tick(power: .5f);
            ToAction(6);
            for (int i = 0; i < 8; i++) Tick(-1);
            Tick(press: true);
            for (int i = 0; i < 900 && !(Lesson.LiveCoaching && Lesson.Page == page); i++) Tick();
            Assert.That(Lesson.LiveCoaching, Is.True);
            Assert.That(Lesson.Page, Is.EqualTo(page));
            for (int i = 0; i < elapsed; i++) Tick(power: 0);
            for (int i = 0; i < 12; i++) Tick(fire: -1, power: 0);
        }

        // 各字幕の最終 Tick と成功を重ねる。手動連打でも自動送りでも次の字幕を飛ばさない。
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        public void SearAndPageEndOnSameTickAdvanceOnce(int page, bool manual)
        {
            string caption = new[] { "temperature", "sear", "burn" }[page];
            PrepareSear(page, Lesson.Line(caption).Length * 3 + 90 - 22);
            for (int i = 0; i < 9; i++) Tick(power: .7f);
            Assert.That(Lesson.Page, Is.EqualTo(page));
            if (manual) { Lesson.Next(); Lesson.Next(); }
            var change = game.PracticeTick(new InputFrame(default, new FireInput(default, .7f, 0)), true);
            Assert.That(change.Events, Has.Exactly(1).TypeOf<StepAdvanced>());
            Assert.That(game.Current.Order.Heating, Is.False);
            long tick = game.Current.Statistics.PlayedTicks;
            if (page != 2)
            {
                Assert.That(Lesson.Caption(game.Current), Is.EqualTo(Lesson.Line("burn")));
                Assert.That(Lesson.Clock, Is.Zero);
                Lesson.Next();
                game.PracticeTick(default, false);
                Assert.That(Lesson.Visible, Is.EqualTo(Lesson.Line("burn").Length));
                Lesson.Next();
                Tick();
            }
            for (int i = 0; i < 54; i++)
            {
                Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));
                Lesson.Next();
                Tick(1, 1, .3f, true);
            }
            Assert.That(Lesson.Number, Is.EqualTo(9));
            Assert.That(Lesson.Clock, Is.Zero);
            Assert.That(game.Current.Statistics.PlayedTicks, Is.EqualTo(tick));
            Assert.That(game.Current.Order.Progress, Is.EqualTo(.4f).Within(.0001f));
        }

        // S08 のどの説明中に焼き上がっても、焦げの案内を一度だけ読み終えてから達成を表示する。
        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(2, 0)]
        [TestCase(2, 70)]
        public void EarlySearKeepsBurnPageAndFreezesCooking(int page, int elapsed)
        {
            PrepareSear(page, elapsed);
            for (int i = 0; i < 10; i++) Tick(power: .7f);

            Assert.That(Lesson.Caption(game.Current), Is.EqualTo(Lesson.Line("burn")));
            Assert.That(Lesson.LiveCoaching, Is.False);
            Assert.That(game.Current.Order.Heating, Is.False);
            Assert.That(game.Current.Order.Progress, Is.EqualTo(.4f).Within(.0001f));
            int start = page == 2 ? elapsed + 22 : 0;
            Assert.That(Lesson.Clock, Is.EqualTo(start));
            var position = game.Current.Pot.Position;
            long tick = game.Current.Statistics.PlayedTicks;
            game.Apply(ControlRequest.Pause);
            Tick();
            game.Apply(ControlRequest.Resume);
            Assert.That(Lesson.Clock, Is.EqualTo(start));
            int full = Lesson.Line("burn").Length * 3;
            for (int i = start; i < full + 90; i++)
            {
                Assert.That(Lesson.Caption(game.Current), Is.EqualTo(Lesson.Line("burn")));
                if (i >= full) Assert.That(Lesson.Visible, Is.GreaterThanOrEqualTo(full / 3));
                if (i % 2 == 0) Tick(1, 1, .3f, true);
                else game.PracticeTick(default, false);
            }
            Assert.That(game.Current.Statistics.PlayedTicks, Is.EqualTo(tick));
            Assert.That(game.Current.Order.Progress, Is.EqualTo(.4f).Within(.0001f));
            Assert.That(Lesson.TotalTicks, Is.Zero);
            Assert.That(Lesson.Impact, Is.EqualTo(position));
            for (int i = 0; i < 54; i++)
            {
                Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));
                Lesson.Next();
                Tick();
            }
            Assert.That(Lesson.Number, Is.EqualTo(9));
            Assert.That(Lesson.Caption(game.Current), Is.EqualTo(Lesson.Line("steam")));
        }

        [TestCase(149, 0, 1)]
        [TestCase(150, 2, 2)]
        [TestCase(195, 2, 2)]
        [TestCase(196, 0, 2)]
        public void PracticeRequiresExactBandButBusinessKeepsTolerance(int temperature, int practice, int business)
        {
            StartPractice(.5f, new CookingToleranceRule(15, .5m, 10));
            ToAction(2); Tick(-1);
            ToAction(3); Tick(fire: -1);
            ToAction(4); Tick(power: 0); Tick(power: .5f);
            ToAction(6);
            for (int i = 0; i < 8; i++) Tick(-1);
            Tick(press: true);
            ToAction(8);
            for (int i = 0; i < 12; i++) Tick(fire: -1, power: 0);

            var dish = rules.Dishes["hamburg_steak"];
            long heated = 0;
            decimal credit = 0;
            for (int i = 0; i < 2; i++)
            {
                Tick(power: (temperature - 25f) / 200f);
                Assert.That(game.Current.Pot.Temperature, Is.EqualTo(temperature).Within(.001f));
                var normal = Cooking.CookingDispatcher.Advance(dish, heated, credit, 0m, temperature, rules);
                heated = normal.HeatedTicks;
                credit = normal.HeatCredit;
            }
            Assert.That(heated, Is.EqualTo(business));
            Assert.That(game.Current.Order.Progress, Is.EqualTo(practice / 25f).Within(.0001f));
            Assert.That(game.Current.Order.Heating, Is.EqualTo(practice != 0));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PortHintMatchesInteractionAfterTwentySeconds(bool delivery)
        {
            // Move in tenths to straddle the scene's 0.5 + 0.25 contact distance.
            StartPractice(.1f);
            ToAction(2);
            for (int i = 0; i < 5; i++) Tick(-1);
            ToAction(3); Tick(fire: -1);
            ToAction(4); Tick(power: 0); Tick(power: .5f);
            ToAction(6);
            for (int i = 0; i < 37; i++) Tick(-1);
            if (delivery)
            {
                Tick(-1, press: true);
                ToAction(8);
                for (int i = 0; i < 12; i++) Tick(fire: -1, power: 0);
                for (int i = 0; i < 10; i++) Tick(power: .7f);
                ToAction(9);
                for (int i = 0; i < 8; i++) Tick(power: .3f);
                // Isolate the port check from the three hazard exercises.
                for (int n = 10; n <= 12; n++)
                {
                    ToAction(n);
                    Lesson.Resolve(true, default);
                }
                ToAction(13);
                for (int i = 0; i < 8; i++) Tick(power: .3f);
                ToAction(14);
                for (int i = 0; i < 105; i++) Tick(1);
                for (int i = 0; i < 20; i++)
                    game.PracticeTick(new InputFrame(new PotInput(new Vector2F(0, -1), false), default), true);
            }

            var port = delivery ? new Vec2(12, 1) : new Vec2(0, 3);
            Assert.That(PracticeLesson.Distance(game.Current.Pot.Position, port), Is.EqualTo(.8).Within(.0001));
            for (int i = Lesson.TotalTicks; i < 1199; i++) Tick();
            Assert.That(Lesson.Caption(game.Current), Is.EqualTo(Lesson.Line(Lesson.Step.Action.Hint)));
            Tick(press: true);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Action));
            string approach = Lesson.Line(delivery ? "deliver" : "help_port");
            Assert.That(Lesson.Caption(game.Current), Is.EqualTo(approach));

            int toward = delivery ? 1 : -1;
            Tick(toward);
            Assert.That(Lesson.Caption(game.Current), Is.EqualTo(Lesson.Line("help_press")));
            Tick(-toward);
            Assert.That(Lesson.Caption(game.Current), Is.EqualTo(approach));
            int previousPort = game.Current.Order.DeliveryPortIndex;
            Tick(toward, press: true);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));
            Assert.That(game.Current.Pot.HasOrder, Is.EqualTo(!delivery));
            if (!delivery) return;
            Assert.That(previousPort, Is.EqualTo(5));
            Assert.That(Lesson.Impact, Is.EqualTo(port));
            Assert.That(deliveries, Is.EqualTo(1), "S14 must notify at the delivery tick");
            for (int i = 0; i < 80; i++) Tick(press: true);
            Assert.That(deliveries, Is.EqualTo(1));
            Assert.That(game.Current.Statistics.Score, Is.Zero);
            Assert.That(game.Current.Statistics.SuccessCount, Is.Zero);
        }

        [Test]
        public void HeatingStopsAtHalfUntilCookingResumes()
        {
            ToAction(2); Tick(-1);
            ToAction(3); Tick(fire: -1);
            ToAction(4); Tick(power: 0); Tick(power: .5f);
            ToAction(6);
            for (int i = 0; i < 8; i++) Tick(-1);
            Tick(press: true);
            ToAction(8);
            for (int i = 0; i < 12; i++) Tick(fire: -1, power: 0);
            for (int i = 0; i < 10; i++) Tick(power: .7f);
            ToAction(9);
            for (int i = 0; i < 7; i++) Tick(power: .3f);
            Assert.That(game.Current.Order.Heating, Is.True);

            Tick(power: .3f);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));
            var frozen = game.Current.Order.Progress;
            Assert.That(frozen, Is.EqualTo(.70f).Within(.0001));
            int explanationTicks = 0;
            int heatingTicks = 0;
            for (int i = 0; i < 1200 && !Lesson.Previewing; i++)
            {
                Assert.That(game.Current.Order.Progress, Is.EqualTo(frozen));
                if (game.Current.Order.Heating) heatingTicks++;
                if (Lesson.Number == 10) explanationTicks++;
                Tick(power: .3f);
            }
            Assert.That(Lesson.Previewing, Is.True);
            Assert.That(explanationTicks, Is.EqualTo(Lesson.Line("pause").Length * 3 + 90));
            Assert.That(heatingTicks, Is.Zero, "Heating must stop on the S09 checkpoint tick");

            // Isolate the cooking checkpoint. PlayMode covers the three actual hazards.
            for (int n = 10; n <= 12; n++)
            {
                ToAction(n);
                Assert.That(game.Current.Order.Heating, Is.False);
                Lesson.Resolve(true, default);
            }
            ToAction(13);
            Assert.That(game.Current.Order.Progress, Is.EqualTo(frozen));
            Assert.That(game.Current.Order.Heating, Is.False);
            Tick(power: .3f);
            Assert.That(game.Current.Order.Heating, Is.True);
            Assert.That(game.Current.Order.Progress, Is.GreaterThan(frozen));
        }

        [Test]
        public void DialogueAutoAdvancePauseAndNoInput()
        {
            int duration = Lesson.Line("intro").Length*3 + 90;
            for (int i=1;i<duration;i++) game.PracticeTick(default,false);
            Assert.That(Lesson.Number, Is.EqualTo(1));
            game.Apply(ControlRequest.Pause);
            for(int i=0;i<120;i++) Tick(1);
            Assert.That(Lesson.Clock, Is.EqualTo(duration-1));
            game.Apply(ControlRequest.Resume);
            Tick();
            Assert.That(Lesson.Number, Is.EqualTo(2));
            Lesson.Next(); Lesson.Next(); Tick();
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Dialogue));
            Lesson.Next(); Tick();
            for(int i=1;i<=11000;i++)
            {
                Tick(fire:1,press:true);
                if (i==599 || i==600 || i==1199 || i==1200 || i==1799 || i==1800)
                    Assert.That(Lesson.Assistance, Is.EqualTo(i/600));
            }
            Assert.That(game.Current.Fire.Position.X,Is.EqualTo(7));
            Assert.That(game.Current.Status,Is.EqualTo(GameStatus.Running));
            Tick(1);
            Assert.That(Lesson.TotalTicks,Is.Zero);
            for(int i=0;i<53;i++) Tick(1,1);
            Assert.That(Lesson.Phase,Is.EqualTo(PracticePhase.Praise));
            Tick();
            Assert.That(Lesson.Number,Is.EqualTo(3));
        }

        [Test]
        public void PickupBeforeLiveHeatingAndFrozenPreview()
        {
            ToAction(2); Tick(-1);
            ToAction(3); Tick(fire:-1);
            ToAction(4); Tick(power:0); Tick(power:.5f);
            ToAction(6);
            Assert.That(Lesson.Step.Action.Condition, Is.EqualTo("pickedUp"));
            for (int i=0;i<8;i++) Tick(-1);
            Tick(press:true);
            for (int i=0;i<300 && Lesson.Number!=7;i++) Tick();
            Assert.That(game.Current.Pot.HasOrder, Is.True);
            Assert.That(Lesson.Caption(game.Current), Is.EqualTo(Lesson.Line("band")));
            for (int i=0;i<300 && !Lesson.LiveCoaching;i++) Tick();
            for (int i=0;i<12;i++) Tick(fire:-1,power:0);
            Tick(power:.7f);
            Assert.That(Lesson.LiveCoaching,Is.True);
            Assert.That(game.Current.Order.Progress,Is.GreaterThan(0));
            Assert.That(Lesson.TotalTicks,Is.Zero);
            for(int i=0;i<9;i++) Tick(power:.7f);
            ToAction(9);
            for(int i=0;i<8;i++) Tick(power:.3f);
            for(int i=0;i<300 && !Lesson.CookingPaused;i++) Tick();
            Assert.That(Lesson.Caption(game.Current),Is.EqualTo(Lesson.Line("pause")));
            Assert.That(game.Current.Hazards.Count,Is.Zero);
            for(int i=0;i<300 && !Lesson.Previewing;i++) Tick();
            var original = game.Current.Hazards[0];
            long t = game.Current.Statistics.PlayedTicks;
            for(int i=0;i<60;i++) Tick(fire:1,power:1);
            Assert.That(game.Current.Hazards[0],Is.EqualTo(original));
            Assert.That(game.Current.Statistics.PlayedTicks,Is.EqualTo(t));
            Assert.That(Lesson.TotalTicks,Is.Zero);
            ToAction(10);
            Assert.That(game.Current.Hazards[0],Is.EqualTo(original));
            Tick();
            Assert.That(game.Current.Hazards[0].Id,Is.EqualTo(original.Id));
            Assert.That(game.Current.Hazards[0].RemainingTicks,Is.EqualTo(original.RemainingTicks-1));
        }

        [Test]
        public void ReconnectBurnRecoveryOddHalfAndRetry()
        {
            ToAction(2); Tick(-1);
            ToAction(3); Tick(fire:-1);
            ToAction(4); Tick(power:1); Tick(power:1); Tick(); Tick(power:.5f);
            Assert.That(Lesson.Phase,Is.EqualTo(PracticePhase.Action));
            Tick(power:.4f);
            ToAction(6); Tick(press:true);
            Assert.That(game.Current.Pot.HasOrder,Is.False);
            for(int i=0;i<8;i++) Tick(-1);
            Tick(press:true);
            ToAction(8);
            for(int i=0;i<12;i++) Tick(fire:-1,power:0);
            for(int i=0;i<100;i++) Tick(power:1,press:true);
            Assert.That(game.Current.Order.BurnPoints, Is.EqualTo(10));
            for(int i=0;i<10;i++) Tick(power:.7f);
            Assert.That(game.Current.Order.BurnPoints, Is.EqualTo(5));
            ToAction(9);
            for(int i=0;i<7;i++) Tick(power:.3f);
            Assert.That(Lesson.Phase,Is.EqualTo(PracticePhase.Action));
            Tick(power:.3f);
            Assert.That(Lesson.Phase,Is.EqualTo(PracticePhase.Praise));
            ToAction(10);
            for(int i=0;i<6000;i++) Tick(press:true);
            Assert.That(Lesson.Number,Is.EqualTo(10));
            Assert.That(Lesson.TotalTicks, Is.GreaterThan(600));
            Assert.That(game.Current.Pot.HasOrder,Is.True);
            Assert.That(game.Current.Order.BurnPoints, Is.EqualTo(1));
            Assert.That(game.Current.Order.Progress,Is.EqualTo(.70f).Within(.0001));
        }

        void AdvanceToStep10()
        {
            ToAction(2); Tick(-1);
            ToAction(3); Tick(fire: -1);
            ToAction(4); Tick(power: 0); Tick(power: .5f);
            ToAction(6);
            for (int i = 0; i < 8; i++) Tick(-1);
            Tick(press: true);
            ToAction(8);
            for (int i = 0; i < 12; i++) Tick(fire: -1, power: 0);
            for (int i = 0; i < 10; i++) Tick(power: .7f);
            ToAction(9);
            for (int i = 0; i < 8; i++) Tick(power: .3f);
            ToAction(10);
        }

        void BurnCurrentBug()
        {
            for (int attempt = 0; attempt < 4 && Lesson.Phase != PracticePhase.Praise; attempt++)
            {
                if (Lesson.Phase == PracticePhase.Retry) ToAction(10);
                for (int i = 0; i < 300 && Lesson.Phase == PracticePhase.Action; i++)
                {
                    var bug = game.Current.Hazards[0].Position;
                    var fire = game.Current.Fire.Position;
                    var move = new Vector2F(Math.Sign(bug.X - fire.X), Math.Sign(bug.Z - fire.Z));
                    game.PracticeTick(new InputFrame(default, new FireInput(move, 1f, 0)), true);
                }
            }
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));
        }

        [Test]
        public void StalePageNextRequestDoesNotSkipNewlyShownPage()
        {
            Assert.That(Lesson.Number, Is.EqualTo(1));
            Assert.That(Lesson.Page, Is.Zero);
            // 別の段階・ページの要求は無視される。
            Lesson.Next(2, 0);
            Lesson.Next(1, 1);
            Tick();
            Assert.That(Lesson.Number, Is.EqualTo(1));
            Assert.That(Lesson.Clock, Is.EqualTo(1));

            // 現在のページに一致する要求なら全文表示→次ページへ進む。
            Lesson.Next(1, 0);
            Tick();
            Assert.That(Lesson.Visible, Is.EqualTo(Lesson.Line("intro").Length));
            Lesson.Next(1, 0);
            Tick();
            Assert.That(Lesson.Number, Is.EqualTo(2));
            Assert.That(Lesson.Clock, Is.Zero);

            // ページ遷移直後に旧ページの ID で届いた「次へ」は新ページを飛ばさない。
            Lesson.Next(1, 0);
            Tick();
            Assert.That(Lesson.Number, Is.EqualTo(2));
            Assert.That(Lesson.Clock, Is.EqualTo(1));
        }

        [Test]
        public void BeginPracticeRejectsUnplaceableAndUnescapableWarningLayouts()
        {
            string Read(string name) => File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, name + ".json"));
            using var json = JsonDocument.Parse(Read("scenario"));
            var steps = JsonSerializer.Deserialize<PracticeStep[]>(json.RootElement.GetProperty("steps").GetRawText(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            var lines = JsonSerializer.Deserialize<Dictionary<string, string>>(Read("lines.ja"));
            var ports = new[] { new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1), new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1) };
            var c = HitShape.Circle(.5f);
            var shapes = new HitShapeSet(c, c, HitShape.Circle(.2f), HitShape.Box(new Vec2(1, 5)), c, HitShape.Circle(.25f));

            // 移動範囲が氷の帯より狭く予告を置けない配置。
            var tooSmall = new LayoutRule(
                new[] { new Vec2(5, 2), new Vec2(5.5f, 2), new Vec2(5.5f, 4), new Vec2(5, 4) },
                new Dictionary<string, Vec2> { { SpawnIds.Pot, new Vec2(5.2f, 3) }, { SpawnIds.Fire, new Vec2(5.3f, 3) } },
                ports);
            var simSmall = new GameSimulation(rules, shapes, tooSmall, 1);
            Assert.Throws<InvalidOperationException>(() => simSmall.BeginPractice(new PracticeLesson(steps, lines)));

            // 氷の帯は収まるが、帯の横幅＋鍋の半径より狭く逃げ場がない配置。
            var unescapable = new LayoutRule(
                new[] { new Vec2(4.5f, .5f), new Vec2(5.5f, .5f), new Vec2(5.5f, 5.5f), new Vec2(4.5f, 5.5f) },
                new Dictionary<string, Vec2> { { SpawnIds.Pot, new Vec2(5, 3) }, { SpawnIds.Fire, new Vec2(5, 3) } },
                ports);
            var simTrapped = new GameSimulation(rules, shapes, unescapable, 1);
            Assert.Throws<InvalidOperationException>(() => simTrapped.BeginPractice(new PracticeLesson(steps, lines)));
        }

        [Test]
        public void S10_BugMustBeBurnedAtMaxPowerAndUnburnedBugRetriesKeepingDish()
        {
            AdvanceToStep10();
            float frozenProgress = game.Current.Order.Progress;
            Assert.That(game.Current.Hazards, Has.Count.EqualTo(1));

            // 弱〜中火力（最大火力未満）で近づいても焼けず、消滅すると再挑戦になる。料理は保持される。
            bool retried = false;
            for (int i = 0; i < 600 && !retried; i++)
            {
                var bug = game.Current.Hazards.Count > 0 ? game.Current.Hazards[0].Position : game.Current.Fire.Position;
                var fire = game.Current.Fire.Position;
                var move = new Vector2F(Math.Sign(bug.X - fire.X), Math.Sign(bug.Z - fire.Z));
                game.PracticeTick(new InputFrame(default, new FireInput(move, 0.5f, 0)), true);
                if (Lesson.Phase == PracticePhase.Retry) retried = true;
            }
            Assert.That(retried, Is.True);
            Assert.That(game.Current.Pot.HasOrder, Is.True);
            Assert.That(game.Current.Order.Progress, Is.EqualTo(frozenProgress).Within(.0001f));

            // 再挑戦で新しい虫が出現し、最大火力で焼くと成功（Impact が虫の位置）になる。
            ToAction(10);
            Assert.That(game.Current.Hazards, Has.Count.EqualTo(1));
            BugBurned burnedEvent = null;
            for (int i = 0; i < 300 && Lesson.Phase == PracticePhase.Action; i++)
            {
                var bug = game.Current.Hazards[0].Position;
                var fire = game.Current.Fire.Position;
                var move = new Vector2F(Math.Sign(bug.X - fire.X), Math.Sign(bug.Z - fire.Z));
                var change = game.PracticeTick(new InputFrame(default, new FireInput(move, 1f, 0)), true);
                if (change != null)
                    foreach (var e in change.Events)
                        if (e is BugBurned burned) burnedEvent = burned;
            }
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));
            Assert.That(burnedEvent, Is.Not.Null);
            Assert.That(Lesson.Impact, Is.EqualTo(burnedEvent.LogicalPosition));
            Assert.That(game.Current.Order.Progress, Is.EqualTo(frozenProgress).Within(.0001f));
        }

        void AlignFireOntoPotInStep11()
        {
            // S10 後の火は虫の焼却位置にいるため、鍋は帯内に留めたまま火だけを鍋の位置へ寄せて揃える。
            for (int attempt = 0; attempt < 15; attempt++)
            {
                if (PracticeLesson.Distance(game.Current.Pot.Position, game.Current.Fire.Position) < 0.35)
                    break;
                for (int i = 0; i < 60 && Lesson.Phase == PracticePhase.Action; i++)
                {
                    var pot = game.Current.Pot.Position;
                    var fire = game.Current.Fire.Position;
                    var fireMove = new Vector2F(Math.Abs(pot.X - fire.X) < 0.26f ? 0 : Math.Sign(pot.X - fire.X),
                        Math.Abs(pot.Z - fire.Z) < 0.26f ? 0 : Math.Sign(pot.Z - fire.Z));
                    game.PracticeTick(new InputFrame(default, new FireInput(fireMove, null, 0)), true);
                }
                if (Lesson.Phase == PracticePhase.Retry) ToAction(11);
            }
            Assert.That(Lesson.Number, Is.EqualTo(11));
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Action));
        }

        [TestCase(false, false, false)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, true, true)]
        public void S11_IceRequiresBothPotAndFireToEscapeWarningBand(bool movePot, bool moveFire, bool expectSuccess)
        {
            AdvanceToStep10();
            BurnCurrentBug();
            ToAction(11);
            AlignFireOntoPotInStep11();

            Assert.That(game.Current.Hazards, Has.Count.EqualTo(1));
            float warningX = game.Current.Hazards[0].Position.X;
            Assert.That(Math.Abs(game.Current.Pot.Position.X - warningX), Is.LessThanOrEqualTo(0.6f));
            Assert.That(Math.Abs(game.Current.Fire.Position.X - warningX), Is.LessThanOrEqualTo(0.6f));

            for (int i = 0; i < 60 && Lesson.Phase == PracticePhase.Action; i++)
                Tick(pot: movePot ? 1f : 0f, fire: moveFire ? 1f : 0f);

            Assert.That(Lesson.Phase, Is.EqualTo(expectSuccess ? PracticePhase.Praise : PracticePhase.Retry));
        }

        [TestCase(false, false)]
        [TestCase(true, true)]
        public void S12_OilRequiresOnlyFireToEscapeEvenWhenPotRemainsInside(bool moveFire, bool expectSuccess)
        {
            AdvanceToStep10();
            BurnCurrentBug();
            ToAction(11);
            AlignFireOntoPotInStep11();

            // 同じ位置から同じ速さで右へ逃がし、S12 開始時に鍋と火が油の予告円内で重なる状態にする。
            for (int i = 0; i < 60 && Lesson.Phase == PracticePhase.Action; i++)
                Tick(pot: 1f, fire: 1f);
            Assert.That(Lesson.Phase, Is.EqualTo(PracticePhase.Praise));

            ToAction(12);
            Assert.That(game.Current.Hazards, Has.Count.EqualTo(1));
            var oil = game.Current.Hazards[0].Position;
            Assert.That(PracticeLesson.Distance(game.Current.Pot.Position, oil), Is.LessThanOrEqualTo(0.6));
            var potStart = game.Current.Pot.Position;

            for (int i = 0; i < 60 && Lesson.Phase == PracticePhase.Action; i++)
                Tick(pot: 1f, fire: moveFire ? 1f : 0f);

            // S12 では鍋操作は禁止なので鍋は動かず油円内に留まるが、火さえ逃げれば成功する。
            Assert.That(game.Current.Pot.Position, Is.EqualTo(potStart));
            Assert.That(Lesson.Phase, Is.EqualTo(expectSuccess ? PracticePhase.Praise : PracticePhase.Retry));
        }
    }
}
