using System;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W87（#218）：営業中の操作の案内の Model・動き・位置。
    [Category("W87")]
    public sealed class InputHintModelTests
    {
        const float Tolerance = 1e-3f;

        static WorldState World(long played, long opening = 0, GameStatus status = GameStatus.Running) =>
            new WorldState(status, new GameStatistics(0, 0, 0, null, played), 6000, default, default, default, default,
                Array.Empty<HazardState>(), opening);

        static InputHintModel Opened(long played = 0)
        {
            var model = new InputHintModel();
            model.Apply(World(played));
            return model;
        }

        static (bool Pot, bool Fire) Shown(InputHintModel model) => (model.ShowPot, model.ShowFire);

        [Test]
        public void MoveHintsAppearRightAfterOpening()
        {
            var model = new InputHintModel();
            Assert.That((model.Visible, Shown(model)), Is.EqualTo((false, (false, false))));
            model.Apply(World(0, opening: 2));
            // 開店前に終えた操作は数えない
            model.SetPotMoving(true);
            model.SetPotMoving(false);
            model.SetFireMoving(true);
            model.SetFireMoving(false);
            model.OperatePower();
            model.Apply(World(0, opening: 1));
            Assert.That((model.Visible, Shown(model)), Is.EqualTo((false, (false, false))));
            model.Apply(World(0));
            Assert.That((model.Visible, Shown(model)), Is.EqualTo((true, (true, true))));
        }

        [Test]
        public void KeysHeldThroughTheOpeningCountAsOperating()
        {
            var model = new InputHintModel();
            model.Apply(World(0, opening: 1));
            model.SetPotMoving(true);
            model.Apply(World(0));
            Assert.That(Shown(model), Is.EqualTo((false, true)));
        }

        [Test]
        public void MoveHintReturnsFiveSecondsAfterTheLastOperation()
        {
            var model = Opened();
            model.Apply(World(10));
            model.SetPotMoving(true);
            Assert.That(model.ShowPot, Is.False, "押した瞬間");
            model.Apply(World(310));
            model.Apply(World(610));
            Assert.That(model.ShowPot, Is.False, "押し続けている間は出さない");
            model.Apply(World(1000));
            model.SetPotMoving(false);
            foreach (long idle in new[] { 0L, 294L, 299L })
            {
                model.Apply(World(1000 + idle));
                Assert.That(model.ShowPot, Is.False, $"離してから {idle} Tick");
            }
            model.Apply(World(1300));
            Assert.That(model.ShowPot, Is.True, "離してから 300 Tick（5.0 秒）");

            // 途中で操作すると数え直す
            model.SetPotMoving(true);
            model.SetPotMoving(false);
            model.Apply(World(1500));
            model.SetPotMoving(true);
            model.SetPotMoving(false);
            model.Apply(World(1799));
            Assert.That(model.ShowPot, Is.False);
            model.Apply(World(1800));
            Assert.That(model.ShowPot, Is.True);
        }

        [Test]
        public void OperationsHideOnlyTheirOwnHints()
        {
            var model = Opened(5);
            model.SetPotMoving(true);
            Assert.That(Shown(model), Is.EqualTo((false, true)), "鍋の移動");

            model = Opened(5);
            model.SetFireMoving(true);
            Assert.That(Shown(model), Is.EqualTo((true, false)), "火の移動");

            model = Opened(5);
            model.OperatePower();
            Assert.That(Shown(model), Is.EqualTo((true, false)), "火力");
            model.Apply(World(304));
            Assert.That(model.ShowFire, Is.False);
            model.Apply(World(305));
            Assert.That(model.ShowFire, Is.True);
        }

        [Test]
        public void PauseKeepsTheRemainingIdleTime()
        {
            var model = Opened();
            model.SetPotMoving(true);
            model.SetPotMoving(false);
            model.OperatePower();
            model.Apply(World(100));
            model.Apply(World(100, status: GameStatus.Paused));
            Assert.That((model.Visible, Shown(model)), Is.EqualTo((false, (false, false))));
            model.OperatePower();
            model.SetPotMoving(true);
            model.SetPotMoving(false);
            model.Apply(World(100));
            model.Apply(World(299));
            Assert.That(Shown(model), Is.EqualTo((false, false)));
            model.Apply(World(300));
            Assert.That(Shown(model), Is.EqualTo((true, true)), "停止中の操作では数え直さない");
            model.Apply(World(301, status: GameStatus.Finished));
            Assert.That((model.Visible, Shown(model)), Is.EqualTo((false, (false, false))));
        }

        [Test]
        public void PortFollowsThePublishedStateOnly()
        {
            WorldState At(bool canInteract, bool hasOrder, GameStatus status = GameStatus.Running) =>
                new WorldState(status, new GameStatistics(0, 0, 0, null, 0), 6000,
                    new PotState(default, hasOrder, 20), default, new OrderState("rice", "fry", 0, 0, 0, 0, 2, 4), default,
                    Array.Empty<HazardState>(), canInteract: canInteract);

            var model = new InputHintModel();
            Assert.That((model.Port, model.PortIndex), Is.EqualTo((InputHintPort.None, -1)));
            model.Apply(At(true, false));
            Assert.That((model.Port, model.PortIndex), Is.EqualTo((InputHintPort.Pickup, 2)));
            model.Apply(At(true, true));
            Assert.That((model.Port, model.PortIndex), Is.EqualTo((InputHintPort.Delivery, 4)));
            model.Apply(At(false, true));
            Assert.That((model.Port, model.PortIndex), Is.EqualTo((InputHintPort.None, -1)));
            model.Apply(At(true, true, GameStatus.Paused));
            Assert.That((model.Port, model.PortIndex), Is.EqualTo((InputHintPort.None, -1)));
        }

        [TestCase(0f, 0f)]
        [TestCase(0.02f, -18f)]
        [TestCase(0.04f, -24f)]
        [TestCase(0.10f, 0f)]
        [TestCase(0.35f, 0f)]
        [TestCase(0.70f, 0f)]
        [TestCase(0.74f, -24f)]
        public void BounceFollowsTheSpecifiedTimes(float seconds, float expected)
        {
            Assert.That(InputHintMotion.Bounce(seconds), Is.EqualTo(expected).Within(0.01f));
        }

        [Test]
        public void BounceAndFadeFollowTheSpecifiedTimes()
        {
            float highest = float.MinValue, lowest = float.MaxValue;
            for (int i = 0; i <= 60; i++)
            {
                float y = InputHintMotion.Bounce(0.04f + i * 0.001f);
                highest = Mathf.Max(highest, y);
                lowest = Mathf.Min(lowest, y);
            }
            Assert.That(highest, Is.GreaterThan(0f).And.LessThan(2f), "戻りの行き過ぎは小さく");
            Assert.That(lowest, Is.GreaterThanOrEqualTo(-24f - Tolerance));

            Assert.That(InputHintMotion.FadeAlpha(0f), Is.Zero);
            Assert.That(InputHintMotion.FadeAlpha(0.25f), Is.EqualTo(0.3f).Within(Tolerance));
            Assert.That(InputHintMotion.FadeAlpha(0.5f), Is.EqualTo(0.6f).Within(Tolerance));
            Assert.That(InputHintMotion.FadeAlpha(1f), Is.EqualTo(0.6f).Within(Tolerance));
        }

        static Rect Box(Vector2 center, Vector2 size) => new Rect(center - size / 2f, size);

        static void AssertInside(Rect box, float left, float right, float bottom, float top, string name)
        {
            Assert.That(box.xMin, Is.GreaterThanOrEqualTo(left - Tolerance), name);
            Assert.That(box.xMax, Is.LessThanOrEqualTo(right + Tolerance), name);
            Assert.That(box.yMin, Is.GreaterThanOrEqualTo(bottom - Tolerance), name);
            Assert.That(box.yMax, Is.LessThanOrEqualTo(top + Tolerance), name);
        }

        // 足元の座標と倍率は、本番の配置を 3840×2160 の Canvas に写した値
        [Test]
        public void HintsStayOnTheScreenAndClearOfTheOrderCard()
        {
            var portSize = new Vector2(500f, 72f);
            foreach (var (name, x, y, scale, left) in new[]
            {
                ("左奥", 850f, 1282f, 0.894f, true), ("左中", 723f, 1021f, 1f, true), ("左手前", 562f, 691f, 1.135f, true),
                ("右奥", 2989f, 1282f, 0.894f, false), ("右中", 3117f, 1021f, 1f, false), ("右手前", 3278f, 691f, 1.135f, false)
            })
            {
                var box = Box(InputHintLayout.Port(new Vector2(x, y), scale, left, portSize), portSize);
                AssertInside(box, 394f, 3786f, 40f, 1616f, name);
                // 注文カード（x 1389〜2468、y 1458〜2106）と重ならない
                Assert.That(box.Overlaps(Rect.MinMaxRect(1389f, 1458f, 2468f, 2106f)), Is.False, name);
                Assert.That(box.yMin, Is.GreaterThan(y), name + " の口の上に出る");
            }
            var middle = InputHintLayout.Port(new Vector2(3117f, 1021f), 1f, false, portSize);
            Assert.That(middle, Is.EqualTo(new Vector2(3174f, 1387f)), "右の口は右へ 57、下端は足元から 330 上");
            Assert.That(InputHintLayout.Port(new Vector2(723f, 1021f), 1f, true, portSize).x, Is.EqualTo(666f), "左の口は左へ 57");

            Vector2 potSize = new Vector2(400f, 72f), fireSize = new Vector2(620f, 144f);
            foreach (var (name, x, y, scale) in new[]
            {
                ("左手前", 631f, 594f, 1.174f), ("左奥", 964f, 1338f, 0.871f),
                ("右奥", 2875f, 1338f, 0.871f), ("右手前", 3209f, 594f, 1.174f),
                ("鍋の初期位置", 1720f, 1021f, 1f), ("火の初期位置", 2119f, 1021f, 1f)
            })
            {
                var foot = new Vector2(x, y);
                var pot = Box(InputHintLayout.Pot(foot, scale, potSize), potSize);
                var fire = Box(InputHintLayout.Fire(foot, scale, fireSize), fireSize);
                AssertInside(pot, 394f, 3070f, 420f, 1440f, name + " の鍋の案内");
                AssertInside(fire, 394f, 3070f, 420f, 1440f, name + " の火の案内");
                Assert.That(pot.Overlaps(fire), Is.False, name + " で鍋と火が重なっても、案内は重ならない");
            }
            Assert.That(InputHintLayout.Pot(new Vector2(1720f, 1021f), 1f, potSize), Is.EqualTo(new Vector2(1720f, 1257f)));
            Assert.That(InputHintLayout.Fire(new Vector2(2119f, 1021f), 1f, fireSize), Is.EqualTo(new Vector2(2119f, 899f)));
        }
    }
}
