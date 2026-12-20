using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 注文ごとに来る客の見た目を、営業の Seed だけから選ぶ（W66、仕様書 12.1）。
    [Category("W66")]
    public sealed class CustomerSequenceTests
    {
        static string[] Customers(int count) => Enumerable.Range(1, count).Select(i => "c" + i).ToArray();

        static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

        static string[] Line(CustomerSequence sequence, int length) =>
            Enumerable.Range(1, length).Select(i => sequence.For(Number(i))).ToArray();

        [Test, Description("W66-10")]
        public void W66_10_同じSeedなら同じ客の並びになり違うSeedでは変わりうる()
        {
            var customers = Customers(3);
            var lines = new HashSet<string>(StringComparer.Ordinal);
            var first = new HashSet<string>(StringComparer.Ordinal);
            for (int seed = 0; seed < 100; seed++)
            {
                var line = Line(new CustomerSequence(customers, seed), 50);
                Assert.That(Line(new CustomerSequence(customers, seed), 50), Is.EqualTo(line), $"Seed {seed}");
                lines.Add(string.Join(",", line));
                first.Add(line[0]);
            }
            Assert.That(lines, Has.Count.GreaterThan(1), "Seed で並びが変わる");
            Assert.That(first, Is.EquivalentTo(customers), "1人目はどの客にもなりうる");

            foreach (var seed in new[] { -1, int.MinValue, int.MaxValue })
                Assert.That(Line(new CustomerSequence(customers, seed), 50).Distinct(), Is.EquivalentTo(customers), $"Seed {seed}");
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        [Description("W66-11")]
        public void W66_11_同じ客は2回続かない(int count)
        {
            var customers = Customers(count);
            for (int seed = 0; seed < 100; seed++)
            {
                var line = Line(new CustomerSequence(customers, seed), 200);
                for (int i = 1; i < line.Length; i++)
                    Assert.That(line[i], Is.Not.EqualTo(line[i - 1]), $"Seed {seed} の {i + 1} 人目");
                Assert.That(line.Distinct(), Is.EquivalentTo(customers), $"Seed {seed} で全種類が来る");
                // 順番に回すだけなら、何人目かだけで客が決まる
                if (count > 2)
                    Assert.That(Enumerable.Range(0, line.Length - count).Any(i => line[i] != line[i + count]), Is.True,
                        $"Seed {seed} が決まった順の繰り返しになっている");
            }
        }

        [Test, Description("W66-12")]
        public void W66_12_1種類なら毎回その客で0種類や番号なしなら客なし()
        {
            Assert.That(Line(new CustomerSequence(Customers(1), 7), 20), Is.All.EqualTo("c1"));
            Assert.That(Line(new CustomerSequence(Array.Empty<string>(), 7), 20), Is.All.Null);

            var sequence = new CustomerSequence(Customers(2), 7);
            foreach (var number in new[] { null, "", "0", "-1", "c1", "1.5", "99999999999" })
                Assert.That(sequence.For(number), Is.Null, number ?? "null");
            Assert.That(sequence.For("1"), Is.Not.Null);
        }

        [Test, Description("W66-13")]
        public void W66_13_途中の番号から求めても何度求めても同じ客になる()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var line = Line(new CustomerSequence(Customers(3), seed), 30);
                var late = new CustomerSequence(Customers(3), seed);
                foreach (int number in new[] { 30, 5, 30, 1 })
                    Assert.That(late.For(Number(number)), Is.EqualTo(line[number - 1]), $"Seed {seed} の {number} 人目");
            }
        }

        static GameRules Rules(int customers)
        {
            var read = ContentFiles.ReadFrom(Path.Combine(TestContext.CurrentContext.TestDirectory, "Production"));
            var visuals = JObject.Parse(Encoding.UTF8.GetString(read(ContentFiles.Visuals)));
            var shipped = visuals["customers"].Values<string>().ToArray();
            visuals["customers"] = new JArray(Customers(customers));
            foreach (var unused in shipped.Except(Customers(customers)))
            foreach (var face in new[] { "calm", "happy", "meh", "angry" })
                ((JObject)visuals["customer"]).Remove($"{unused}.{face}");
            var content = new GameContent(ContentData.Read(file => file == ContentFiles.Visuals
                ? Encoding.UTF8.GetBytes(visuals.ToString()) : read(file)), "normal");
            Assert.That(content.Catalog.Customers, Has.Count.EqualTo(customers));
            return content.GetRules();
        }

        static GameSimulation Game(GameRules rules, int seed)
        {
            float w = rules.BoardWidth, d = rules.BoardDepth;
            var circle = HitShape.Circle(0.5f);
            var layout = new LayoutRule(
                new[] { new Vec2(0.5f, 0.5f), new Vec2(w - 0.5f, 0.5f), new Vec2(w - 0.5f, d - 0.5f), new Vec2(0.5f, d - 0.5f) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(w * 0.4f, d / 2), [SpawnIds.Fire] = new Vec2(w * 0.6f, d / 2) },
                new[] { new Vec2(0, d - 1), new Vec2(0, d / 2), new Vec2(0, 1),
                    new Vec2(w, d - 1), new Vec2(w, d / 2), new Vec2(w, 1) });
            return new GameSimulation(rules, new HitShapeSet(circle, circle, HitShape.Circle(0.2f), circle, circle,
                HitShape.Circle(0.5f)), layout, seed);
        }

        // 食材を受け取り、火を当てて完成させてから納品する。見えている状態だけで決まる
        static InputFrame Play(WorldState world, float width, float depth)
        {
            var pot = world.Pot.Position;
            var order = world.Order;
            int port = world.Pot.HasOrder ? order.DeliveryPortIndex : order.PickupPortIndex;
            var target = new Vec2(port < 3 ? 0.5f : width - 0.5f, port % 3 == 0 ? depth - 1 : port % 3 == 1 ? depth / 2 : 1);
            bool cooking = world.Pot.HasOrder && order.Progress < 1f;
            var potMove = cooking ? default : Toward(pot, target);
            // 温度は火との距離で決まる。適温より熱ければ離れ、冷たければ近づく
            var fire = world.Fire.Position;
            var fireMove = world.Pot.Temperature > order.MaxTemperature ? Toward(pot, fire)
                : world.Pot.Temperature < order.MinTemperature ? Toward(fire, pot) : default;
            return new InputFrame(new PotInput(potMove, !cooking && world.Statistics.PlayedTicks % 2 == 0),
                new FireInput(fireMove, 1f, 0f));
        }

        static Vector2F Toward(Vec2 from, Vec2 to)
        {
            float x = to.X - from.X, z = to.Z - from.Z, length = MathF.Sqrt(x * x + z * z);
            return length < 0.2f ? default : new Vector2F(x / length, z / length);
        }

        static string Describe(TransitionResult result) => JsonConvert.SerializeObject(new
        {
            result.State,
            Events = result.Events.Select(e => new { Type = e.GetType().Name, Event = (object)e }),
            result.Result
        });

        [TestCase(3)]
        [TestCase(-20)]
        [Description("W66-14")]
        public void W66_14_客の種類を変えても営業の状態と事象と結果は同じ(int seed)
        {
            var games = new[] { 0, 1, 2 }.Select(count => Game(Rules(count), seed)).ToArray();
            var sequences = new[] { 0, 1, 2 }.Select(count => new CustomerSequence(Customers(count), seed)).ToArray();
            var rules = Rules(0);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            TransitionResult last = null;
            // 開店前の Tick も含めて、営業が終わるまで同じ入力で進める
            for (long tick = 0; games[0].Current.Status == GameStatus.Running; tick++)
            {
                Assert.That(tick, Is.LessThanOrEqualTo(rules.OpeningTicks + rules.DurationTicks), "営業が終わらない");
                var input = Play(games[0].Current, rules.BoardWidth, rules.BoardDepth);
                string expected = null;
                for (int i = 0; i < games.Length; i++)
                {
                    sequences[i].For(games[i].Current.Customer.CustomerId);
                    var result = games[i].Step(input);
                    var actual = Describe(result);
                    expected ??= actual;
                    if (actual != expected) Assert.That(actual, Is.EqualTo(expected), $"客 {i} 種類、{tick} Tick");
                    last = result;
                }
                if (games[0].Current.Customer.CustomerId != null) seen.Add(games[0].Current.Customer.CustomerId);
            }
            Assert.That(last.Result, Is.Not.Null);
            Assert.That(last.Result.Statistics.SuccessCount, Is.GreaterThan(2), "前提：納品まで進む営業");
            Assert.That(seen, Has.Count.GreaterThan(3), "前提：客が何度も替わる営業");
        }
    }
}
