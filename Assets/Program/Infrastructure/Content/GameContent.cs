using System;
using System.Collections.Generic;
using System.Linq;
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
                BuildPresentation(data.Balance.Presentation, (float)rules.OvercookGrace, data.Balance.Core.Opening.Sec),
                BuildSlots(rules, data.Visuals),
                text.Names, text.Ui, text.Lines.ToDictionary(pair => pair.Key,
                    pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal),
                rules.BugBurnThreshold, data.Visuals.Customers);
        }

        public GameRules GetRules() => rules;

        static PresentationRules BuildPresentation(PresentationData data, float overheatDisplayThreshold,
            decimal openingSec)
        {
            var tiers = data.ReactionTiers;
            var chill = data.Chill;
            var falling = data.Falling;
            ContentValidator.CheckPresentation(data, openingSec);

            // 演出時間は秒のまま。Core の Tick に換算しない。
            return new PresentationRules(tiers.GreatPct / 100f, tiers.GoodPct / 100f, data.NearBurnSmokePct / 100f,
                chill.FlameScalePct / 100f, chill.FlameTint, falling.WarningOpacityPct / 100f,
                falling.DropSec, falling.DropElevation, data.Thermometer.MinTemp, data.Thermometer.MaxTemp,
                // 加熱しすぎの演出の境目は、Core の品質の境目（core.overcook.gracePct）と同じ値にする。
                overheatDisplayThreshold,
                bugWarningOpacity: data.Bug.WarningOpacityPct / 100f,
                startReadySeconds: (float)data.StartSignal.ReadySec, startGoSeconds: (float)data.StartSignal.GoSec,
                resultHappyScore: data.Result.HappyScore, resultSadScore: data.Result.SadScore,
                endFinishSeconds: (float)data.EndSignal.FinishSec);
        }

        static StageVisualRule BuildStage(GameRules rules, StageData stage)
        {
            var (anchor, points) = ContentValidator.CheckStage(rules, stage);
            return new StageVisualRule(rules, points[0], points[1], points[2], points[3],
                new Vec2(anchor.X, anchor.Y), stage.ShadowOpacity, stage.ShadowFadeElevation,
                distortionStrength: stage.DistortionPct / 100f);
        }

        static Dictionary<string, SlotVisual> BuildSlots(GameRules rules, VisualsData data)
        {
            var slots = new Dictionary<string, SlotVisual>(StringComparer.Ordinal);
            foreach (var pair in SlotCatalog.GetSlots(rules.Dishes.Keys, data))
            {
                var id = pair.Key;
                var (slot, width, height) = pair.Value;
                var pivot = ContentValidator.CheckSlot(id, slot);
                slots.Add(id, new SlotVisual(slot.Image, slot.Scale, pivot, slot.Order, slot.Elevation, slot.Shadow,
                    width, height));
            }
            return slots;
        }
    }
}
