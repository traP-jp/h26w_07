using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hackathon26Win07.Game.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    // 奥行きいっぱいの帯（仕様書 10.2）。balance.json の core.falling.iceFullDepth・oilFullDepth が true なら、
    // その種類の落ちる地点の奥行きを移動可能範囲の奥行きの中央にそろえ、左右だけを抽選する。省略時はどちらも false。
    [Category("B06")]
    public sealed class FallingFullDepthTests
    {
        const string IceKey = "core.falling.iceFullDepth";
        const string OilKey = "core.falling.oilFullDepth";

        static string W38Directory => Path.Combine(TestContext.CurrentContext.TestDirectory, "W38");

        static string ProductionDirectory => Path.Combine(TestContext.CurrentContext.TestDirectory, "Production");

        static JObject ReadBalance(string directory) =>
            JObject.Parse(Encoding.UTF8.GetString(ContentFiles.ReadFrom(directory)(ContentFiles.Balance)));

        static System.Func<string, byte[]> With(JObject balance, string directory)
        {
            var read = ContentFiles.ReadFrom(directory);
            return file => file == ContentFiles.Balance ? Encoding.UTF8.GetBytes(balance.ToString()) : read(file);
        }

        static ContentIssue[] Validate(JObject balance, string directory = null) =>
            ContentValidator.ValidateCatalog(With(balance, directory ?? W38Directory)).ToArray();

        // 読み込んだデータと、Core のルールの両方を見る。
        static (bool Ice, bool Oil) FullDepth(ContentData data)
        {
            var read = (data.Balance.Core.Falling.IceFullDepth, data.Balance.Core.Falling.OilFullDepth);
            var rules = new GameContent(data, "normal").GetRules();
            Assert.That((rules.IceFullDepth, rules.OilFullDepth), Is.EqualTo(read), "Core のルールに同じ値が届く");
            return read;
        }

        // 試遊の値（#75・#312）。氷だけを帯にする。
        [Test, Category("W35-01")]
        public void ProductionCentersOnlyIce()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory));

            Assert.That(FullDepth(data), Is.EqualTo((true, false)));
            Assert.That(data.Balance.Core.Difficulty.FallIntervalSec, Is.EqualTo(1.5m));
            Assert.That(new GameContent(data, "normal").GetRules().Difficulty.FallIntervalTicks, Is.EqualTo(90));
        }

        // 本番の間隔・予告の長さ・油の割合のまま、抽選を必ず当たりにして営業を最後まで進める（仕様書 10.2）。
        [Test, Category("W35"), Category("D10-8")]
        public void SameKindIsNeverWarnedTwiceWhileDifferentKindsMayOverlap()
        {
            var data = ContentData.Read(ContentFiles.ReadFrom(ProductionDirectory));
            data.Balance.Core.Difficulty.EarlyFallChancePct = 100;
            data.Balance.Core.Difficulty.LateFallChancePct = 100;
            var rules = new GameContent(data, "normal").GetRules();

            // 鍋は受け取り口に置いたままにする。納品口には触れないので、皿は制限時間で終わり、次の注文を受け取る。
            float width = rules.BoardWidth, depth = rules.BoardDepth;
            var small = HitShape.Circle(0.1f);
            var layout = new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(width, 0), new Vec2(width, depth), new Vec2(0, depth) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(0, 0), [SpawnIds.Fire] = new Vec2(width, 0) },
                new[] { new Vec2(0, 0), new Vec2(width, depth) });
            var game = new GameSimulation(rules, new HitShapeSet(small, small, small, small, small, small), layout, 0);
            var input = new InputFrame(new PotInput(default, true), new FireInput(default, 0f, 0));

            // 同じ皿の中の、種類ごとの前の予告。皿が終わると予告も消えるので、受け取りで忘れる
            var previous = new Dictionary<string, long>();
            var depths = new Dictionary<string, HashSet<float>>
                { [HazardKinds.Ice] = new HashSet<float>(), [HazardKinds.Oil] = new HashSet<float>() };
            int intervals = 0, overlaps = 0;
            while (game.Current.Status == GameStatus.Running)
            {
                var step = game.Step(input);
                long tick = step.State.Statistics.PlayedTicks;
                int ice = step.State.Hazards.Count(h => h.Kind == HazardKinds.Ice);
                int oil = step.State.Hazards.Count(h => h.Kind == HazardKinds.Oil);
                Assert.That((ice, oil), Is.EqualTo((System.Math.Min(ice, 1), System.Math.Min(oil, 1))),
                    $"{tick} Tick で同じ種類の予告が重なる");
                if (ice + oil == 2) overlaps++;
                if (step.Events.OfType<DishPickedUp>().Any()) previous.Clear();
                foreach (var warned in step.Events.OfType<FallingWarned>())
                {
                    depths[warned.Kind].Add(warned.Position.Z);
                    if (previous.TryGetValue(warned.Kind, out long last))
                    {
                        Assert.That(tick - last, Is.GreaterThan(rules.Difficulty.WarningTicks),
                            $"{tick} Tick の{warned.Kind}の予告が早すぎる");
                        intervals++;
                    }
                    previous[warned.Kind] = tick;
                }
            }
            Assert.That(intervals, Is.GreaterThan(10), "続けて落ちる場面を確かめられていない");
            Assert.That(overlaps, Is.Positive, "違う種類は同時に予告してよい");
            Assert.That(depths[HazardKinds.Ice], Is.EqualTo(new[] { depth / 2f }), "氷は中央だけ");
            Assert.That(depths[HazardKinds.Oil].Count, Is.GreaterThan(1), "油の奥行きは抽選のまま");
        }

        [Test]
        public void W38SampleWritesFalse()
        {
            var balance = ReadBalance(W38Directory);
            Assert.That(Validate(balance), Is.Empty);
            Assert.That(balance.SelectToken(IceKey)?.Type, Is.EqualTo(JTokenType.Boolean));
            Assert.That(balance.SelectToken(OilKey)?.Type, Is.EqualTo(JTokenType.Boolean));
            Assert.That(FullDepth(ContentData.Read(ContentFiles.ReadFrom(W38Directory))), Is.EqualTo((false, false)));
        }

        [TestCase("core.falling", "iceFullDepth", false, true, TestName = "iceFullDepthを書かなければ氷だけfalse")]
        [TestCase("core.falling", "oilFullDepth", true, false, TestName = "oilFullDepthを書かなければ油だけfalse")]
        [TestCase("core", "falling", false, false, TestName = "fallingごと書かなければどちらもfalse")]
        public void MissingValueDefaultsToFalse(string parent, string key, bool ice, bool oil)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(IceKey).Replace(new JValue(true));
            balance.SelectToken(OilKey).Replace(new JValue(true));
            ((JObject)balance.SelectToken(parent)).Remove(key);

            Assert.That(Validate(balance), Is.Empty);
            var data = ContentData.Read(With(balance, W38Directory));
            Assert.That(FullDepth(data), Is.EqualTo((ice, oil)));
            // 整形は省いたキーも既定の値で書き出す。
            var formatted = JObject.Parse(ContentJson.Format(data.Balance));
            foreach (var (path, value) in new[] { (IceKey, ice), (OilKey, oil) })
            {
                Assert.That(formatted.SelectToken(path).Type, Is.EqualTo(JTokenType.Boolean), path);
                Assert.That((bool)formatted.SelectToken(path), Is.EqualTo(value), path);
            }
        }

        [TestCase(IceKey, true, false)]
        [TestCase(OilKey, false, true)]
        public void EachValueIsReadSeparately(string key, bool ice, bool oil)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(key).Replace(new JValue(true));

            Assert.That(Validate(balance), Is.Empty);
            Assert.That(FullDepth(ContentData.Read(With(balance, W38Directory))), Is.EqualTo((ice, oil)));
        }

        // 真偽だけを通す。文字列・数値を真偽に変換しない。null は「書かない（false）」とは別で、エラーにする。
        [Test]
        public void WrongTypeIsRejected([Values(IceKey, OilKey)] string key, [Values("true", 1, 0, null)] object value)
        {
            var balance = ReadBalance(W38Directory);
            balance.SelectToken(key).Replace(value == null ? JValue.CreateNull() : new JValue(value));

            AssertSingleError(balance, key);
        }

        // 種類ごとに分ける前のキー。黙って無視せず、知らないキーとしてエラーにする。
        [TestCase(true)]
        [TestCase(false)]
        public void OldFullDepthKeyIsRejected(bool value)
        {
            var balance = ReadBalance(W38Directory);
            ((JObject)balance.SelectToken("core.falling")).Add("fullDepth", value);

            AssertSingleError(balance, "core.falling.fullDepth");
        }

        [TestCase(true, "core.falling", TestName = "fallingがnullなら弾く")]
        [TestCase(false, "core.falling.depthPct", TestName = "fallingの知らないキーは弾く")]
        public void NullFallingAndUnknownKeyAreRejected(bool nullFalling, string expectedKey)
        {
            var balance = ReadBalance(W38Directory);
            if (nullFalling)
                balance.SelectToken("core.falling").Replace(JValue.CreateNull());
            else
                ((JObject)balance.SelectToken("core.falling")).Add("depthPct", 1);

            AssertSingleError(balance, expectedKey);
        }

        static void AssertSingleError(JObject balance, string key)
        {
            var issues = Validate(balance);

            Assert.That(issues, Has.Length.EqualTo(1));
            Assert.That(issues[0].File, Is.EqualTo(ContentFiles.Balance));
            Assert.That(issues[0].Severity, Is.EqualTo(ContentSeverity.Error));
            Assert.That(issues[0].Key, Is.EqualTo(key));
        }
    }
}
