using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Infrastructure.Content
{
    public sealed class GameContent : IGameRulesProvider
    {
        readonly GameRules rules;
        public PresentationCatalog Catalog { get; }

        public GameContent(ContentData data, string randomEventPolicyId, Action<string> warn = null)
        {
            rules = RulesBuilder.Build(data.Balance.Core, randomEventPolicyId, warn);
            RulesBuilder.ValidateThermometer(data.Balance.Presentation.Thermometer, rules);
            var text = data.Text;
            TextCatalog.Validate(data.Balance.Core.Dishes, text);
            Catalog = new PresentationCatalog(
                BuildStage(rules, data.Visuals.Stage),
                BuildPresentation(data.Balance.Presentation),
                BuildSlots(rules, data.Visuals),
                text.Names, text.Ui, text.Lines.ToDictionary(pair => pair.Key,
                    pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal),
                rules.BugBurnThreshold);
        }

        public GameRules GetRules() => rules;

        static PresentationRules BuildPresentation(PresentationData data)
        {
            var tiers = data.ReactionTiers;
            var chill = data.Chill;
            var falling = data.Falling;
            if (!(tiers.GreatPct <= 100 && tiers.GreatPct > tiers.GoodPct && tiers.GoodPct >= 0))
                throw new InvalidDataException("balance.json: presentation.reactionTiers の範囲が不正です");
            if (!(data.NearBurnSmokePct >= 0 && data.NearBurnSmokePct <= 100))
                throw new InvalidDataException("balance.json: presentation.nearBurnSmokePct の範囲が不正です");
            if (!(chill.FlameScalePct > 0 && chill.FlameScalePct <= 100) ||
                !Regex.IsMatch(chill.FlameTint, @"\A#[0-9A-Fa-f]{6}\z"))
                throw new InvalidDataException("balance.json: presentation.chill が不正です");
            if (!(falling.WarningOpacityPct > 0 && falling.WarningOpacityPct <= 100 &&
                falling.DropSec > 0 && falling.DropSec <= 10 && falling.DropElevation > 0 && falling.DropElevation <= 100))
                throw new InvalidDataException("balance.json: presentation.falling の範囲が不正です");

            // 演出時間は秒のまま。Core の Tick に換算しない。
            return new PresentationRules(tiers.GreatPct / 100f, tiers.GoodPct / 100f, data.NearBurnSmokePct / 100f,
                chill.FlameScalePct / 100f, chill.FlameTint, falling.WarningOpacityPct / 100f,
                falling.DropSec, falling.DropElevation, data.Thermometer.MinTemp, data.Thermometer.MaxTemp);
        }

        static StageVisualRule BuildStage(GameRules rules, StageData stage)
        {
            var anchor = Pair(stage.ArtAnchor, "stage.artAnchor");
            if (!(anchor.X >= 0 && anchor.X <= rules.BoardWidth && anchor.Y >= 0 && anchor.Y <= rules.BoardDepth))
                throw new InvalidDataException("visuals.json: stage.artAnchor が調理台の外です");
            if (!(stage.ShadowOpacity >= 0 && stage.ShadowOpacity <= 1 &&
                stage.ShadowFadeElevation > 0 && stage.ShadowFadeElevation <= 100))
                throw new InvalidDataException("visuals.json: stage の影の設定が不正です");

            var c = stage.Corners;
            var points = new[] { Pair(c.FrontLeft, "frontLeft"), Pair(c.FrontRight, "frontRight"),
                Pair(c.BackRight, "backRight"), Pair(c.BackLeft, "backLeft") };
            for (int i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % 4];
                var next = points[(i + 2) % 4];
                if (!((b.X - a.X) * (next.Y - b.Y) > (b.Y - a.Y) * (next.X - b.X)))
                    throw new InvalidDataException("visuals.json: stage.corners は手前左から反時計回りの凸四角形にします");
            }
            return new StageVisualRule(rules, points[0], points[1], points[2], points[3],
                new Vec2(anchor.X, anchor.Y), stage.ShadowOpacity, stage.ShadowFadeElevation);
        }

        static Vector2F Pair(float[] values, string key)
        {
            if (values.Length != 2 || float.IsInfinity(values[0]) || float.IsInfinity(values[1]))
                throw new InvalidDataException($"visuals.json: {key} は2要素の座標で指定します");
            return new Vector2F(values[0], values[1]);
        }

        static Dictionary<string, SlotVisual> BuildSlots(GameRules rules, VisualsData data)
        {
            var slots = new Dictionary<string, SlotVisual>(StringComparer.Ordinal);
            foreach (var pair in SlotCatalog.GetSlots(rules.Dishes.Keys, data))
            {
                var id = pair.Key;
                var (slot, width, height) = pair.Value;
                var pivot = Pair(slot.Pivot, $"{id}.pivot");
                if (!(slot.Scale > 0 && slot.Scale <= 20 && slot.Order >= -1000 && slot.Order <= 1000 &&
                    slot.Elevation >= -10 && slot.Elevation <= 10 && pivot.X >= 0 && pivot.X <= 1 &&
                    pivot.Y >= 0 && pivot.Y <= 1))
                    throw new InvalidDataException($"visuals.json: {id} の表示設定が範囲外です");
                slots.Add(id, new SlotVisual(slot.Image, slot.Scale, pivot, slot.Order, slot.Elevation, slot.Shadow,
                    width, height));
            }
            return slots;
        }
    }
}
