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
            var text = data.Text;
            CheckText(rules, text);
            Catalog = new PresentationCatalog(
                BuildStage(rules, data.Visuals.Stage),
                BuildPresentation(data.Balance.Presentation),
                BuildSlots(rules, data.Visuals),
                text.Names, text.Ui, text.Lines.ToDictionary(pair => pair.Key,
                    pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal));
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
                falling.DropSec, falling.DropElevation);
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
            var sizes = SlotCatalog.GetDummySizes(rules.Dishes.Keys);
            var slots = new Dictionary<string, SlotVisual>(StringComparer.Ordinal);
            void Add(string category, OrdinalMap<SlotData> group)
            {
                foreach (var pair in group)
                {
                    var id = $"{category}.{pair.Key}";
                    var slot = pair.Value;
                    if (!sizes.TryGetValue(id, out var size) || slot == null)
                        throw new InvalidDataException($"visuals.json: スロット {id} が不正です");
                    var pivot = Pair(slot.Pivot, $"{id}.pivot");
                    if (!(slot.Scale > 0 && slot.Scale <= 20 && slot.Order >= -1000 && slot.Order <= 1000 &&
                        slot.Elevation >= -10 && slot.Elevation <= 10 && pivot.X >= 0 && pivot.X <= 1 &&
                        pivot.Y >= 0 && pivot.Y <= 1))
                        throw new InvalidDataException($"visuals.json: {id} の表示設定が範囲外です");
                    slots.Add(id, new SlotVisual(slot.Image, slot.Scale, pivot, slot.Order, slot.Elevation, slot.Shadow,
                        size.Width, size.Height));
                }
            }

            Add("field", data.Field);
            Add("kitchen", data.Kitchen);
            Add("hazard", data.Hazard);
            Add("effect", data.Effect);
            Add("character", data.Character);
            Add("customer", data.Customer);
            Add("ui", data.Ui);
            Add("title", data.Title);
            foreach (var dish in data.Dish)
            {
                if (!rules.Dishes.ContainsKey(dish.Key) || dish.Value == null)
                    throw new InvalidDataException($"visuals.json: dish.{dish.Key} の料理が不正です");
                Add($"dish.{dish.Key}", dish.Value);
            }
            foreach (var id in sizes.Keys)
                if (!slots.ContainsKey(id))
                    throw new InvalidDataException($"visuals.json: スロット {id} がありません");
            return slots;
        }

        static void CheckText(GameRules rules, TextData text)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var dish in rules.Dishes.Values)
            {
                names.Add(dish.Id);
                foreach (var step in dish.Steps)
                    names.Add($"{dish.Id}.{step.Id}");
            }
            foreach (var id in names)
                if (!text.Names.TryGetValue(id, out var name) || string.IsNullOrWhiteSpace(name))
                    throw new InvalidDataException($"text.json: names.{id} がありません");
            foreach (var id in text.Names.Keys)
                if (!names.Contains(id))
                    throw new InvalidDataException($"text.json: names.{id} に対応する料理や工程がありません");
            if (text.Ui.Count == 0 || text.Ui.Any(p =>
                !p.Key.StartsWith("ui.", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(p.Value)))
                throw new InvalidDataException("text.json: ui のキーまたは文言が不正です");
            if (text.Lines.Count == 0 || text.Lines.Any(p => !p.Key.StartsWith("line.", StringComparison.Ordinal) ||
                p.Value == null || p.Value.Length == 0 || p.Value.Any(string.IsNullOrWhiteSpace)))
                throw new InvalidDataException("text.json: lines のキーまたは台詞が不正です");
        }
    }
}
