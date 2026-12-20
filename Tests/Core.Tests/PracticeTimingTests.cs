using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class PracticeTimingTests
    {
        readonly WorldState world = new WorldState(GameStatus.Running,
            new GameStatistics(0, 0, 0, null, 0), 10800, default, default, default, default,
            Array.Empty<HazardState>());

        // 操作時間だけを切り分けるため、同じ操作課題を2回並べる。
        PracticeLesson BeginLesson()
        {
            var step = new PracticeStep { Pages = new[] { "intro" }, Action = new PracticeAction() };
            var lesson = new PracticeLesson(new[] { step, step },
                new Dictionary<string, string> { ["intro"] = "練習" });
            for (int i = 0; i < 96; i++) lesson.Accept(world, default, true);
            Assert.That(lesson.Phase, Is.EqualTo(PracticePhase.Action));
            Assert.That(lesson.TotalTicks, Is.Zero);
            return lesson;
        }

        [TestCase(600)]
        [TestCase(1200)]
        [TestCase(1800)]
        public void RetryAndMissingInputDoNotMoveTheHintBoundary(int threshold)
        {
            var lesson = BeginLesson();
            for (int i = 1; i < threshold; i++) lesson.Accept(world, default, true);
            int previous = threshold / 600 - 1;
            Assert.That(lesson.Assistance, Is.EqualTo(previous));
            lesson.Resolve(false, default);
            for (int i = 0; i < 60; i++) lesson.Accept(world, default, true);
            Assert.That(lesson.Phase, Is.EqualTo(PracticePhase.Action));
            Assert.That(lesson.ActionTicks, Is.Zero);
            lesson.Suspend();
            Assert.That(lesson.Accept(world, default, false), Is.False);
            Assert.That(lesson.TotalTicks, Is.EqualTo(threshold - 1));
            Assert.That(lesson.Assistance, Is.EqualTo(previous));
            Assert.That(lesson.Accept(world, default, true), Is.True);
            Assert.That(lesson.ActionTicks, Is.EqualTo(1));
            Assert.That(lesson.TotalTicks, Is.EqualTo(threshold));
            Assert.That(lesson.Assistance, Is.EqualTo(previous + 1));
        }

        [TestCase(600)]
        [TestCase(1200)]
        [TestCase(1800)]
        public void SuccessOnTheBoundaryClearsHelpBeforePraiseAndTheNextTask(int threshold)
        {
            var lesson = BeginLesson();
            for (int i = 0; i < threshold; i++) lesson.Accept(world, default, true);
            lesson.Resolve(true, default);
            Assert.That(lesson.Phase, Is.EqualTo(PracticePhase.Praise));
            Assert.That(lesson.Assistance, Is.Zero);
            Assert.That(lesson.TotalTicks, Is.Zero);
            for (int i = 0; i < 54; i++) lesson.Accept(world, default, true);
            Assert.That(lesson.Number, Is.EqualTo(2));
            Assert.That(lesson.Phase, Is.EqualTo(PracticePhase.Dialogue));
            Assert.That(lesson.ActionTicks, Is.Zero);
            Assert.That(lesson.TotalTicks, Is.Zero);
        }
    }
}
