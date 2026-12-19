using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W14-01：論理座標とワールド座標の投影・逆投影（制作データ管理設計書 12.1）、判定の輪郭の投影（12.3）、
    // 置いた位置に応じた画像の歪み（12.2）。
    public sealed class StageProjectionTests
    {
        // 座標の許容差（ユニット）。#124 の受け入れ条件どおり、丸め前の誤差の大きさを 1e-5 未満にする
        const float Tolerance = 1e-5f;

        // 歪みの行列の許容差。回転と拡大への分解は float の三角関数を通すので、座標より緩くする
        const float MatrixTolerance = 1e-4f;

        // 左右対称な台形。四隅は制作データ管理設計書 8.4 の例、大きさは D09 2章の検証用の値（幅12、奥行き6）
        static readonly Vector2 Board = new Vector2(12f, 6f);
        static readonly Vector2 FrontLeft = new Vector2(0f, 0f);
        static readonly Vector2 FrontRight = new Vector2(16f, 0f);
        static readonly Vector2 BackRight = new Vector2(13.6f, 3.6f);
        static readonly Vector2 BackLeft = new Vector2(2.4f, 3.6f);
        static readonly Vector2 Center = new Vector2(6f, 3f);

        static StageProjection Trapezoid() => Trapezoid(Center);

        static StageProjection Trapezoid(Vector2 artAnchor)
        {
            return new StageProjection(Board, FrontLeft, FrontRight, BackRight, BackLeft, artAnchor);
        }

        // 左右非対称な四隅（#115 の HitShapeProjectionTests と同じ値）
        static StageProjection Asymmetric()
        {
            return new StageProjection(Board, new Vector2(-6f, -3f), new Vector2(6f, -3f),
                new Vector2(4f, 4f), new Vector2(-5f, 2f), Center);
        }

        [Test]
        public void W14_01_論理四隅が表示四隅に一致し逆投影で戻る()
        {
            var projection = Trapezoid();

            AssertCornerMapsBothWays(projection, Vector2.zero, FrontLeft);
            AssertCornerMapsBothWays(projection, new Vector2(12f, 0f), FrontRight);
            AssertCornerMapsBothWays(projection, new Vector2(12f, 6f), BackRight);
            AssertCornerMapsBothWays(projection, new Vector2(0f, 6f), BackLeft);
        }

        [Test]
        public void W14_01_左右非対称な四隅でも四隅が一致し逆投影で戻る()
        {
            var projection = Asymmetric();

            AssertCornerMapsBothWays(projection, Vector2.zero, new Vector2(-6f, -3f));
            AssertCornerMapsBothWays(projection, new Vector2(12f, 0f), new Vector2(6f, -3f));
            AssertCornerMapsBothWays(projection, new Vector2(12f, 6f), new Vector2(4f, 4f));
            AssertCornerMapsBothWays(projection, new Vector2(0f, 6f), new Vector2(-5f, 2f));
        }

        [TestCase(6f, 3f)]
        [TestCase(0.5f, 5.5f)]
        [TestCase(11.5f, 0.5f)]
        [TestCase(3.25f, 4.75f)]
        public void W14_01_調理台の中の点はワールド座標から論理座標に戻る(float x, float z)
        {
            var logical = new Vector2(x, z);

            foreach (var projection in new[] { Trapezoid(), Asymmetric() })
            {
                AssertClose(logical, projection.FromWorld(projection.ToWorld(logical)));
            }
        }

        [Test]
        public void W14_01_左右対称な台形では奥行きの中央が画面の中央より奥に来る()
        {
            // 辺の中点は辺の中点に来る（左右対称）。射影変換では奥ほど1ユニットが画面上で短いので、
            // 手前の半分が画面の高さの半分より広くなり、奥行きの中央（z = 3）は画面の高さの中央（y = 1.8）より奥（上）に来る
            var projection = Trapezoid();

            AssertClose(new Vector2(8f, 3.6f), projection.ToWorld(new Vector2(6f, 6f)));
            AssertClose(new Vector2(8f, 0f), projection.ToWorld(new Vector2(6f, 0f)));
            Assert.That(projection.ToWorld(Center).y, Is.GreaterThan(1.8f + Tolerance));
        }

        [Test]
        public void W14_01_基準位置artAnchorでは倍率1で歪まない()
        {
            AssertIdentity(Trapezoid().Distortion(Center));
            AssertIdentity(Asymmetric().Distortion(Center));

            // 基準位置を中央以外にしても、その位置で単位行列になる
            var shifted = new Vector2(3f, 1.5f);
            AssertIdentity(Trapezoid(shifted).Distortion(shifted));
        }

        [Test]
        public void W14_01_同じ物体は奥で手前より小さい()
        {
            var projection = Trapezoid();

            var front = projection.Distortion(new Vector2(6f, 0.5f));
            var back = projection.Distortion(new Vector2(6f, 5.5f));

            Assert.That(Mathf.Abs(back.Determinant), Is.LessThan(Mathf.Abs(front.Determinant)));
            Assert.That(back.Decompose().ScaleX, Is.LessThan(1f));
            Assert.That(front.Decompose().ScaleX, Is.GreaterThan(1f));
        }

        [Test]
        public void W14_01_左右の端では消失点の方へ傾く()
        {
            // 台形の左右の辺は奥へ向かって中央に寄る。奥へ動いたときの画面上の移動（M の列1）が、
            // 左の端では右へ、右の端では左へ傾く
            var projection = Trapezoid();

            var left = projection.Distortion(new Vector2(0.5f, 3f));
            var right = projection.Distortion(new Vector2(11.5f, 3f));

            Assert.That(left.M01, Is.GreaterThan(MatrixTolerance));
            Assert.That(right.M01, Is.LessThan(-MatrixTolerance));
        }

        [Test]
        public void W14_01_平行四辺形ならどこに置いても歪まない()
        {
            var projection = new StageProjection(Board,
                new Vector2(0f, 0f), new Vector2(16f, 0f), new Vector2(18f, 4f), new Vector2(2f, 4f), Center);

            AssertIdentity(projection.Distortion(new Vector2(0.5f, 0.5f)));
            AssertIdentity(projection.Distortion(new Vector2(11.5f, 5.5f)));
        }

        // W48：受け渡し口の箱と強調は、人間の絵が最初から斜めの立体として描いてあるので、位置の歪み（傾き・せん断）をかけない。
        // 奥ほど小さくなる拡大率だけを、縦横同じ値でかける。左半分の口だけ、接地点を軸に横に裏返す（M × diag(−1, 1)）
        [TestCase(GameSlotIds.Port, 11f, 5f)]
        [TestCase(GameSlotIds.Port, 11f, 1f)]
        [TestCase(GameSlotIds.Port, 1f, 5f)]
        [TestCase(GameSlotIds.PortHighlight, 11f, 3f)]
        [TestCase(GameSlotIds.PortHighlight, 1f, 1f)]
        public void W48_口の絵と強調は回転もせん断もせず縦横同じ倍率だけをかける(string slotId, float x, float z)
        {
            foreach (var projection in new[] { Trapezoid(), Asymmetric() })
            {
                var m = projection.Distortion(slotId, new Vector2(x, z));
                var left = x < Board.x / 2f;

                Assert.That(m.M01, Is.EqualTo(0f).Within(MatrixTolerance), "せん断（M01）");
                Assert.That(m.M10, Is.EqualTo(0f).Within(MatrixTolerance), "回転（M10）");
                Assert.That(m.M11, Is.GreaterThan(0f), "上下は裏返らない");
                Assert.That(Mathf.Abs(m.M00), Is.EqualTo(m.M11).Within(MatrixTolerance), "縦横の倍率");
                Assert.That(m.M00 < 0f, Is.EqualTo(left), "左の口だけ左右に裏返る");
            }
        }

        // ▼だけの絵は、左右で別の絵を描いてある（左の絵は初めから左向き）ので、左の口でも裏返さない。倍率は口の箱・強調と同じ
        [TestCase(GameSlotIds.PortMarker, 11f, 5f)]
        [TestCase(GameSlotIds.PortMarker, 11f, 1f)]
        [TestCase(GameSlotIds.PortMarkerLeft, 1f, 5f)]
        [TestCase(GameSlotIds.PortMarkerLeft, 1f, 1f)]
        [TestCase(GameSlotIds.PortMarker, 1f, 3f)]
        public void W48_口の矢印は傾けず裏返さず口の箱と同じ倍率だけをかける(string slotId, float x, float z)
        {
            foreach (var projection in new[] { Trapezoid(), Asymmetric() })
            {
                var logical = new Vector2(x, z);
                var m = projection.Distortion(slotId, logical);
                var port = projection.Distortion(GameSlotIds.Port, logical);

                Assert.That(m.M01, Is.EqualTo(0f).Within(MatrixTolerance), "せん断（M01）");
                Assert.That(m.M10, Is.EqualTo(0f).Within(MatrixTolerance), "回転（M10）");
                Assert.That(m.M00, Is.GreaterThan(0f), "どちらの側でも左右に裏返らない");
                Assert.That(m.M11, Is.GreaterThan(0f), "上下は裏返らない");
                Assert.That(m.M00, Is.EqualTo(m.M11).Within(MatrixTolerance), "縦横の倍率");
                Assert.That(m.M11, Is.EqualTo(Mathf.Abs(port.M00)).Within(MatrixTolerance), "口の箱と同じ倍率");
            }
        }

        [Test]
        public void W48_口の側は盤面の左半分か右半分かで決まる()
        {
            var projection = Trapezoid();

            Assert.That(projection.IsLeftHalf(new Vector2(0f, 5f)), Is.True);
            Assert.That(projection.IsLeftHalf(new Vector2(5.9f, 1f)), Is.True);
            Assert.That(projection.IsLeftHalf(new Vector2(6f, 1f)), Is.False);
            Assert.That(projection.IsLeftHalf(new Vector2(12f, 3f)), Is.False);
        }

        [TestCase(GameSlotIds.Port)]
        [TestCase(GameSlotIds.PortHighlight)]
        public void W48_口の絵は作画の基準位置と同じ奥行きでは倍率1で奥ほど小さい(string slotId)
        {
            var projection = Trapezoid();

            var front = projection.Distortion(slotId, new Vector2(11f, 1f)).M11;
            var middle = projection.Distortion(slotId, new Vector2(11f, 3f)).M11;
            var back = projection.Distortion(slotId, new Vector2(11f, 5f)).M11;

            Assert.That(middle, Is.EqualTo(1f).Within(MatrixTolerance), "基準位置 (6, 3) と同じ奥行き");
            Assert.That(back, Is.LessThan(middle));
            Assert.That(middle, Is.LessThan(front));
            // 倍率は左右方向の大きさの変化に合わせる（基準位置の1ユニットの幅との比）
            var width = projection.ToWorld(new Vector2(11f, 5f)) - projection.ToWorld(new Vector2(10f, 5f));
            var anchorWidth = projection.ToWorld(new Vector2(7f, 3f)) - projection.ToWorld(new Vector2(6f, 3f));
            Assert.That(back, Is.EqualTo(width.magnitude / anchorWidth.magnitude).Within(0.01f));
        }

        [Test]
        public void W48_口以外の絵は今までどおり位置に応じて傾き_裏返らない()
        {
            var projection = Trapezoid();
            foreach (var slotId in new[] { GameSlotIds.Pot, GameSlotIds.Bug, GameSlotIds.Warning, GameSlotIds.WarningBand, GameSlotIds.Fire(0) })
            {
                foreach (var logical in new[] { new Vector2(0.5f, 3f), new Vector2(11.5f, 3f), new Vector2(6f, 5.5f) })
                {
                    Assert.That(projection.Distortion(slotId, logical), Is.EqualTo(projection.Distortion(logical)), $"{slotId} {logical}");
                }
            }
            Assert.That(projection.Distortion(GameSlotIds.Pot, new Vector2(0.5f, 3f)).M01, Is.GreaterThan(MatrixTolerance), "左の端で傾く");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void W14_01_判定の輪郭とハンドルの位置が非対称な四隅で往復する(bool prefab)
        {
            // シーンでは足元の論理座標、Prefab Mode では artAnchor を基準に、形状のずれを含む輪郭の点を1点ずつ投影する
            var projection = Asymmetric();
            var foot = projection.ToWorld(new Vector2(2f, 4.5f));

            foreach (var point in EllipseOutline(new Vector2(2f, 1f), new Vector2(0.25f, -0.4f)))
            {
                var world = projection.LocalToWorld(point, foot, prefab);
                AssertClose(point, projection.WorldToLocal(world, foot, prefab));
            }
        }

        [Test]
        public void W14_01_輪郭はシーンでは足元を_Prefab_Modeでは基準位置を基準に投影する()
        {
            // #115 の HitShapeProjectionTests と同じ値。手前の辺では1ユニットが1、
            // 奥行きの中央（artAnchor の行）では手前より短い 0.8 になる
            var projection = new StageProjection(Board, new Vector2(-6f, -3f), new Vector2(6f, -3f),
                new Vector2(4f, 2f), new Vector2(-4f, 2f), Center);
            var foot = new Vector2(-6f, -3f);

            AssertClose(Vector2.zero, projection.ToWorld(Center));
            Assert.That(projection.LocalToWorld(Vector2.right, foot, false).x, Is.EqualTo(-5f).Within(Tolerance));
            Assert.That(projection.LocalToWorld(Vector2.right, foot, true).x, Is.EqualTo(-5.2f).Within(Tolerance));
        }

        [TestCase(1f, 1f)]
        [TestCase(10.5f, 5f)]
        public void W14_01_シーンに置いた輪郭は判定の位置をそのまま投影した形になる(float x, float z)
        {
            // 影と判定の輪郭が一致すること：足元に置いた輪郭の点は、論理座標で足した位置を投影した点と同じ
            var projection = Asymmetric();
            var position = new Vector2(x, z);
            var foot = projection.ToWorld(position);

            foreach (var point in EllipseOutline(new Vector2(1.5f, 0.8f), new Vector2(0.1f, 0.2f)))
            {
                AssertClose(projection.ToWorld(position + point), projection.LocalToWorld(point, foot, false));
            }
        }

        [TestCase("幅が無限大")]
        [TestCase("幅が0")]
        [TestCase("奥行きが負")]
        [TestCase("基準位置がNaN")]
        [TestCase("基準位置が調理台の外")]
        [TestCase("四隅が無限大")]
        [TestCase("3点が一直線")]
        [TestCase("奥が極端に遠い")]
        [TestCase("時計回り")]
        [TestCase("へこんでいる")]
        [TestCase("ねじれている")]
        public void W14_01_不正な寸法_基準位置_四隅を拒否する(string problem)
        {
            var board = new Vector2(12f, 6f);
            var anchor = Center;
            Vector2 p0 = new Vector2(-6f, -3f), p1 = new Vector2(6f, -3f), p2 = new Vector2(4f, 2f), p3 = new Vector2(-4f, 2f);
            switch (problem)
            {
                case "幅が無限大": board.x = float.PositiveInfinity; break;
                case "幅が0": board.x = 0f; break;
                case "奥行きが負": board.y = -6f; break;
                case "基準位置がNaN": anchor.y = float.NaN; break;
                case "基準位置が調理台の外": anchor.x = 12.5f; break;
                case "四隅が無限大": p2.x = float.NegativeInfinity; break;
                case "3点が一直線": p2.y = -3f; break;
                case "奥が極端に遠い": p2.y = float.MaxValue; break;
                case "時計回り": (p1, p3) = (p3, p1); break;
                case "へこんでいる": p2 = new Vector2(0f, -2f); break;
                case "ねじれている": (p2, p3) = (p3, p2); break;
            }

            Assert.Throws<ArgumentException>(() => new StageProjection(board, p0, p1, p2, p3, anchor));
        }

        [Test]
        public void W14_01_制作データの表示定義から同じ投影を作る()
        {
            var stage = new StageVisualRule(new GameRules(1, "none", 12f, 6f),
                new Vector2F(-6f, -3f), new Vector2F(6f, -3f), new Vector2F(4f, 4f), new Vector2F(-5f, 2f),
                new Vec2(6f, 3f), 0.35f, 3f);

            var fromStage = new StageProjection(stage);
            var direct = Asymmetric();

            Assert.That(fromStage.Board, Is.EqualTo(Board));
            Assert.That(fromStage.ArtAnchor, Is.EqualTo(Center));
            foreach (var point in new[] { Vector2.zero, new Vector2(12f, 6f), new Vector2(3.5f, 1.25f) })
            {
                AssertClose(direct.ToWorld(point), fromStage.ToWorld(point));
            }
            Assert.Throws<ArgumentNullException>(() => new StageProjection(null));
        }

        [TestCase(-1.1f, false)]  // 地平線の向こう（分母が負）
        [TestCase(-1f, false)]    // 地平線の上（分母が 0）
        [TestCase(-0.9f, true)]   // 地平線のすぐ手前
        [TestCase(0f, true)]
        [TestCase(6f, true)]
        public void 地平線の手前にある論理座標だけを投影できるとする(float z, bool expected)
        {
            // 奥ほど狭い台形。x=6 の列では、論理座標 z=-1 が地平線になる
            var projection = new StageProjection(Board, new Vector2(0f, 0f), new Vector2(14f, 0f),
                new Vector2(8f, 9f), new Vector2(6f, 9f), Center);

            Assert.That(projection.CanProject(new Vector2(6f, z)), Is.EqualTo(expected));
        }

        [Test]
        public void 調理台の中の点はすべて投影できる()
        {
            var projection = Asymmetric();
            foreach (var point in new[] { Vector2.zero, new Vector2(12f, 0f), new Vector2(12f, 6f), new Vector2(0f, 6f), Center })
            {
                Assert.That(projection.CanProject(point), Is.True, point.ToString());
            }
            Assert.That(projection.CanProject(new Vector2(float.NaN, 0f)), Is.False);
        }

        [TestCase(1.2f, 0.3f, -0.2f, 0.8f)]
        [TestCase(0.9f, -0.15f, 0f, 0.7f)]
        [TestCase(1f, 0f, 0f, 1f)]
        [TestCase(-1f, 0.2f, 0.1f, 1f)]   // 裏返し（行列式が負）
        [TestCase(0.5f, 0.5f, -0.5f, 0.5f)] // 回転と縮小だけ
        public void 歪みを回転と拡大に分けても元の変換に戻る(float m00, float m01, float m10, float m11)
        {
            var composed = new Linear2(m00, m01, m10, m11).Decompose().Compose();

            Assert.That(composed.M00, Is.EqualTo(m00).Within(MatrixTolerance));
            Assert.That(composed.M01, Is.EqualTo(m01).Within(MatrixTolerance));
            Assert.That(composed.M10, Is.EqualTo(m10).Within(MatrixTolerance));
            Assert.That(composed.M11, Is.EqualTo(m11).Within(MatrixTolerance));
        }

        // W64：歪みの強さ k（stage.distortionPct / 100）。M' = I + k × (M − I)（12.2）
        static readonly Vector2[] DistortionPoints =
        {
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 3f), new Vector2(11.5f, 3f), new Vector2(3f, 5.5f)
        };

        static StageProjection TrapezoidWith(float strength)
        {
            return new StageProjection(Board, FrontLeft, FrontRight, BackRight, BackLeft, Center, strength);
        }

        static StageProjection AsymmetricWith(float strength)
        {
            return new StageProjection(Board, new Vector2(-6f, -3f), new Vector2(6f, -3f),
                new Vector2(4f, 4f), new Vector2(-5f, 2f), Center, strength);
        }

        static void AssertSame(Linear2 expected, Linear2 actual, string message)
        {
            Assert.That(actual.M00, Is.EqualTo(expected.M00).Within(MatrixTolerance), message + " M00");
            Assert.That(actual.M01, Is.EqualTo(expected.M01).Within(MatrixTolerance), message + " M01");
            Assert.That(actual.M10, Is.EqualTo(expected.M10).Within(MatrixTolerance), message + " M10");
            Assert.That(actual.M11, Is.EqualTo(expected.M11).Within(MatrixTolerance), message + " M11");
        }

        [Test]
        public void W14_01_歪みの強さを省略すると計算どおりの歪みになる()
        {
            foreach (var (omitted, full) in new[]
                     {
                         (Trapezoid(), TrapezoidWith(1f)),
                         (Asymmetric(), AsymmetricWith(1f))
                     })
            {
                Assert.That(omitted.DistortionStrength, Is.EqualTo(1f));
                Assert.That(full.DistortionStrength, Is.EqualTo(1f));
                var anchorInverse = omitted.Jacobian(Center).Inverse();
                foreach (var point in DistortionPoints)
                {
                    var expected = omitted.Jacobian(point) * anchorInverse;
                    AssertSame(expected, omitted.Distortion(point), $"省略 {point}");
                    AssertSame(expected, full.Distortion(point), $"強さ1 {point}");
                }
            }
        }

        [Test]
        public void W14_01_歪みの強さが0ならどこに置いても単位行列になる()
        {
            foreach (var projection in new[] { TrapezoidWith(0f), AsymmetricWith(0f) })
            {
                Assert.That(projection.DistortionStrength, Is.EqualTo(0f));
                foreach (var point in DistortionPoints)
                {
                    AssertIdentity(projection.Distortion(point));
                }
            }
        }

        [Test]
        public void W14_01_歪みの強さが半分なら単位行列からの差も半分になる()
        {
            foreach (var (half, full) in new[]
                     {
                         (TrapezoidWith(0.5f), TrapezoidWith(1f)),
                         (AsymmetricWith(0.5f), AsymmetricWith(1f))
                     })
            {
                // 前提：1 のとき、左手前の隅は単位行列から十分に離れている（半分にしたことが数値で見分けられる）
                var corner = full.Distortion(new Vector2(0.5f, 0.5f));
                var distance = Mathf.Max(Mathf.Abs(corner.M00 - 1f), Mathf.Abs(corner.M01),
                    Mathf.Abs(corner.M10), Mathf.Abs(corner.M11 - 1f));
                Assert.That(distance, Is.GreaterThan(0.1f));

                foreach (var point in DistortionPoints)
                {
                    var m = full.Distortion(point);
                    var halved = half.Distortion(point);
                    Assert.That(halved.M00 - 1f, Is.EqualTo((m.M00 - 1f) / 2f).Within(MatrixTolerance), $"M00 {point}");
                    Assert.That(halved.M01, Is.EqualTo(m.M01 / 2f).Within(MatrixTolerance), $"M01 {point}");
                    Assert.That(halved.M10, Is.EqualTo(m.M10 / 2f).Within(MatrixTolerance), $"M10 {point}");
                    Assert.That(halved.M11 - 1f, Is.EqualTo((m.M11 - 1f) / 2f).Within(MatrixTolerance), $"M11 {point}");

                    // 口と予告のほかの絵は、どれも同じ M' になる（落下中の氷と油・虫・煙・炎・料理も含む）
                    foreach (var slotId in new[]
                             {
                                 GameSlotIds.Pot, GameSlotIds.Bug, GameSlotIds.Ice, GameSlotIds.Oil,
                                 GameSlotIds.Smoke, GameSlotIds.Fire(0), GameSlotIds.DishDone("fried_rice")
                             })
                    {
                        AssertSame(halved, half.Distortion(slotId, point), $"{slotId} {point}");
                    }
                }
            }
        }

        // 氷と油の予告は落ちる範囲を示す絵なので、強さによらず M = J(p) × J(artAnchor)⁻¹ で歪める（判定の投影と重ねる）
        [Test]
        public void W64_氷と油の予告の絵は歪みの強さによらず計算どおりに歪む()
        {
            foreach (var strength in new[] { 0f, 0.5f, 1f })
            {
                foreach (var projection in new[] { TrapezoidWith(strength), AsymmetricWith(strength) })
                {
                    var anchorInverse = projection.Jacobian(Center).Inverse();
                    foreach (var point in DistortionPoints)
                    {
                        var expected = projection.Jacobian(point) * anchorInverse;
                        foreach (var slotId in new[] { GameSlotIds.Warning, GameSlotIds.WarningBand })
                        {
                            AssertSame(expected, projection.Distortion(slotId, point), $"{slotId} 強さ{strength} {point}");
                        }
                    }
                }
            }

            // 前提：強さ 0.5 の台形の (0.5, 0.5) では、M と M' が見分けられるほど違う
            var half = TrapezoidWith(0.5f);
            var corner = new Vector2(0.5f, 0.5f);
            Assert.That(Mathf.Abs(half.Distortion(GameSlotIds.Warning, corner).M01 - half.Distortion(corner).M01),
                Is.GreaterThan(0.01f));
        }

        [Test]
        public void W14_01_歪みの強さは投影と判定の輪郭と口の絵を変えない()
        {
            var outline = new List<Vector2>(EllipseOutline(new Vector2(2f, 1f), new Vector2(0.25f, -0.4f)));
            var slots = new[] { GameSlotIds.Port, GameSlotIds.PortHighlight, GameSlotIds.PortMarker, GameSlotIds.PortMarkerLeft };

            var reference = AsymmetricWith(1f);
            foreach (var strength in new[] { 0f, 0.5f })
            {
                var projection = AsymmetricWith(strength);
                foreach (var point in DistortionPoints)
                {
                    Assert.That(projection.ToWorld(point), Is.EqualTo(reference.ToWorld(point)), $"ToWorld {strength} {point}");
                    var world = reference.ToWorld(point);
                    Assert.That(projection.FromWorld(world), Is.EqualTo(reference.FromWorld(world)), $"FromWorld {strength} {point}");
                    foreach (var slotId in slots)
                    {
                        Assert.That(projection.Distortion(slotId, point), Is.EqualTo(reference.Distortion(slotId, point)),
                            $"口 {slotId} {strength} {point}");
                    }
                }
                var foot = reference.ToWorld(new Vector2(2f, 4.5f));
                foreach (var prefab in new[] { false, true })
                {
                    foreach (var point in outline)
                    {
                        var expected = reference.LocalToWorld(point, foot, prefab);
                        Assert.That(projection.LocalToWorld(point, foot, prefab), Is.EqualTo(expected), $"LocalToWorld {strength} {prefab}");
                        Assert.That(projection.WorldToLocal(expected, foot, prefab),
                            Is.EqualTo(reference.WorldToLocal(expected, foot, prefab)), $"WorldToLocal {strength} {prefab}");
                    }
                }
            }
        }

        [TestCase(-0.01f)]
        [TestCase(1.01f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void W14_01_不正な歪みの強さを拒否する(float strength)
        {
            Assert.Throws<ArgumentException>(() => TrapezoidWith(strength));
        }

        [Test]
        public void W14_01_制作データの表示定義の歪みの強さを使う()
        {
            var stage = new StageVisualRule(new GameRules(1, "none", 12f, 6f),
                new Vector2F(-6f, -3f), new Vector2F(6f, -3f), new Vector2F(4f, 4f), new Vector2F(-5f, 2f),
                new Vec2(6f, 3f), 0.35f, 3f, distortionStrength: 0.5f);

            var fromStage = new StageProjection(stage);
            var direct = AsymmetricWith(0.5f);

            Assert.That(fromStage.DistortionStrength, Is.EqualTo(0.5f));
            foreach (var point in DistortionPoints)
            {
                AssertSame(direct.Distortion(point), fromStage.Distortion(point), $"{point}");
            }
        }

        // 判定に使う楕円の24角形と同じ点の取り方で、ずれを含む輪郭の点を作る
        static IEnumerable<Vector2> EllipseOutline(Vector2 size, Vector2 offset)
        {
            for (var i = 0; i < HitShape.EllipseSegments; i++)
            {
                var angle = 2d * Math.PI * i / HitShape.EllipseSegments;
                yield return offset + new Vector2((float)(Math.Cos(angle) * size.x / 2d), (float)(Math.Sin(angle) * size.y / 2d));
            }
        }

        static void AssertCornerMapsBothWays(StageProjection projection, Vector2 logical, Vector2 world)
        {
            AssertClose(world, projection.ToWorld(logical));
            AssertClose(logical, projection.FromWorld(world));
        }

        static void AssertClose(Vector2 expected, Vector2 actual)
        {
            Assert.That((actual - expected).magnitude, Is.LessThan(Tolerance), $"expected {expected:F6}, actual {actual:F6}");
        }

        static void AssertIdentity(Linear2 m)
        {
            Assert.That(m.M00, Is.EqualTo(1f).Within(MatrixTolerance), "M00");
            Assert.That(m.M01, Is.EqualTo(0f).Within(MatrixTolerance), "M01");
            Assert.That(m.M10, Is.EqualTo(0f).Within(MatrixTolerance), "M10");
            Assert.That(m.M11, Is.EqualTo(1f).Within(MatrixTolerance), "M11");
        }
    }
}
