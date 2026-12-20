using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // 公開状態（WorldState）から盤面の表示一覧を作る（W13）。
    // 毎回その時点の状態だけから作り、過去の状態や事象に依存しない。
    // ゲームルールは再計算せず、Core が公開した値（炎の段階・弱体・焦げの割合など）をそのまま使う（D05-4、#121）。
    public sealed class BoardUseCase
    {
        readonly LayoutRule _layout;
        readonly PresentationRules _rules;
        readonly IReadOnlyDictionary<string, SlotVisual> _slots;

        public BoardUseCase(LayoutRule layout, PresentationCatalog catalog)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _rules = (catalog ?? throw new ArgumentNullException(nameof(catalog))).Rules;
            _slots = catalog.Slots;
        }

        public BoardDisplay Build(WorldState world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }
            var order = world.Order;
            // 客の反応中は、注文の表示（指定口の強調・食材）を出さない（仕様書 12.1 の表）
            var activeOrder = order.DishId != null && world.Customer.ReactionId == null;

            return new BoardDisplay(
                new BoardItem(world.Pot.Position, GameSlotIds.Pot),
                Dish(world.Pot, order),
                Flame(world.Fire),
                world.Fire.Chilled,
                Ingredients(world.Pot, order, activeOrder),
                Ports(order, activeOrder, world.Pot.HasOrder),
                Hazards(world.Hazards));
        }

        // 氷で火が弱っている間は、その段階の青い炎に差し替える（仕様書 12.2）。絵が無いときだけ、弱体の絵を重ねる。
        // 省略したスロットも既定値で補われるので、有無ではなく画像が割り当ててあるかで決める
        BoardItem Flame(FireState fire)
        {
            if (!fire.Chilled)
            {
                return new BoardItem(fire.Position, GameSlotIds.Fire(fire.FlameStage));
            }
            var ice = GameSlotIds.FireIce(fire.FlameStage);
            return _slots.TryGetValue(ice, out var slot) && slot.Image != null
                ? new BoardItem(fire.Position, ice)
                : new BoardItem(fire.Position, GameSlotIds.Fire(fire.FlameStage), GameSlotIds.Chill);
        }

        // 鍋に料理が入っている間だけ、進捗が 100% 未満なら調理中、以上なら完成の絵を重ねる。
        // 焦げた料理の絵は失敗の事象から W18 が出す（#123）
        BoardItem? Dish(PotState pot, OrderState order)
        {
            if (!pot.HasOrder || order.DishId == null)
            {
                return null;
            }
            var slotId = order.Progress >= 1f ? GameSlotIds.DishDone(order.DishId) : GameSlotIds.DishCooking(order.DishId);
            return new BoardItem(pot.Position, slotId, IsSmoking(order) ? GameSlotIds.Smoke : null);
        }

        // 加熱しすぎ（全体の進捗が境目を超えた。HUD と同じ値）か、焦げ間近（焦げの割合がしきい値を超えた）なら煙を出す（W13-05、#123）
        bool IsSmoking(OrderState order)
        {
            return order.Progress > _rules.OverheatDisplayThreshold || order.BurnRatio > _rules.NearBurnSmokeThreshold;
        }

        // 食材は、届いていて鍋が空の間だけ、受け取り口に鍋とは別の絵で置く（D03、D07）
        BoardItem? Ingredients(PotState pot, OrderState order, bool activeOrder)
        {
            if (!activeOrder || !order.Arrived || pot.HasOrder || !IsPort(order.PickupPortIndex))
            {
                return null;
            }
            return new BoardItem(_layout.Ports[order.PickupPortIndex], GameSlotIds.DishIngredients(order.DishId));
        }

        // 食材到着で両方の▼を出し、受け取り後は納品先だけを案内する。
        IEnumerable<PortDisplay> Ports(OrderState order, bool activeOrder, bool hasOrder)
        {
            var ports = _layout.Ports;
            var highlight = activeOrder && order.Arrived;
            var result = new PortDisplay[ports.Count];
            for (var i = 0; i < ports.Count; i++)
            {
                bool delivery = highlight && i == order.DeliveryPortIndex;
                bool pickup = highlight && !hasOrder && i == order.PickupPortIndex;
                result[i] = new PortDisplay(ports[i], pickup || delivery,
                    completedDish: delivery && hasOrder && order.Progress >= 1f);
            }
            return result;
        }

        IEnumerable<HazardDisplay> Hazards(IReadOnlyList<HazardState> hazards)
        {
            var result = new HazardDisplay[hazards.Count];
            for (var i = 0; i < hazards.Count; i++)
            {
                result[i] = Hazard(hazards[i]);
            }
            return result;
        }

        HazardDisplay Hazard(HazardState hazard)
        {
            if (hazard.State != HazardStates.Warning)
            {
                return new HazardDisplay(hazard.Id, hazard.Kind, new BoardItem(hazard.Position, HazardSlotId(hazard.Kind)));
            }
            // 虫の予告は、出現する地点に虫の絵を薄く描くだけ（仕様書 10.1）。落下の斜線と落下中の絵は出さない
            if (hazard.Kind == HazardKinds.Bug)
            {
                return new HazardDisplay(hazard.Id, hazard.Kind,
                    new BoardItem(hazard.Position, GameSlotIds.Bug, opacity: _rules.BugWarningOpacity));
            }
            return new HazardDisplay(hazard.Id, hazard.Kind,
                new BoardItem(hazard.Position, WarningSlotId(hazard.Kind), opacity: _rules.WarningOpacity), Falling(hazard));
        }

        // 落ちる前の DropSeconds 秒の間、落下物を DropElevation から 0 まで下げて描く（制作データ管理設計書 12、D07 3章）。
        // 表示だけの動きで、判定には使わない
        BoardItem? Falling(HazardState hazard)
        {
            var remainingSeconds = hazard.RemainingTicks / (float)GameRules.TicksPerSecond;
            if (!(_rules.DropSeconds > 0f) || remainingSeconds > _rules.DropSeconds)
            {
                return null;
            }
            var elevation = _rules.DropElevation * Math.Max(0f, remainingSeconds) / _rules.DropSeconds;
            return new BoardItem(hazard.Position, HazardSlotId(hazard.Kind), elevation: elevation);
        }

        // 落下の予告の絵は種類ごとの落ちる範囲に合わせる（仕様書 10.2）。氷は奥行きいっぱいの帯、油は円。割り当てはここだけに置く
        static string WarningSlotId(string kind)
        {
            switch (kind)
            {
                case HazardKinds.Ice: return GameSlotIds.WarningBand;
                case HazardKinds.Oil: return GameSlotIds.Warning;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "落下の予告の絵が決まっていない種類");
            }
        }

        static string HazardSlotId(string kind)
        {
            switch (kind)
            {
                case HazardKinds.Bug: return GameSlotIds.Bug;
                case HazardKinds.Ice: return GameSlotIds.Ice;
                case HazardKinds.Oil: return GameSlotIds.Oil;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "表示の決まっていない妨害の種類");
            }
        }

        bool IsPort(int index) => index >= 0 && index < _layout.Ports.Count;
    }
}
