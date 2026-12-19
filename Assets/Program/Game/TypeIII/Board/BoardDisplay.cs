using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の表示一覧（W13 → W14）。ある時点の公開状態だけから作り、これだけで盤面を組み直せる。
    // 数が決まっているもの（鍋・火・受け渡し口）は専用の項目、数が変わるもの（妨害）は ID 付きの集合にする。
    // 画像はスロット ID で指定する。画像の取得と投影・倍率・重なり順は W14 の Presenter が行う。
    public sealed class BoardDisplay
    {
        public BoardDisplay(
            BoardItem pot,
            BoardItem? dish,
            BoardItem fire,
            bool fireChilled,
            BoardItem? ingredients,
            IEnumerable<PortDisplay> ports,
            IEnumerable<HazardDisplay> hazards)
        {
            Pot = pot;
            Dish = dish;
            Fire = fire;
            FireChilled = fireChilled;
            Ingredients = ingredients;
            Ports = (ports ?? throw new ArgumentNullException(nameof(ports))).ToArray();
            Hazards = (hazards ?? throw new ArgumentNullException(nameof(hazards))).ToArray();
        }

        public BoardItem Pot { get; }

        // 鍋に重ねる料理。鍋が空なら null。加熱しすぎ・焦げ間近なら煙を重ねる
        public BoardItem? Dish { get; }

        // 炎の段階の絵。弱体中は青い炎の絵。その絵が無ければ、弱体の絵を重ねる
        public BoardItem Fire { get; }

        // 火が弱体中か。View は PresentationRules の縮小を炎に当てる（色は弱体の絵を重ねるときだけ）。鍋だけの冷却では false
        public bool FireChilled { get; }

        // ベルトで届き、まだ受け取っていない食材。受け取り口の位置に置く。なければ null
        public BoardItem? Ingredients { get; }

        // LayoutRule.Ports と同じ順
        public IReadOnlyList<PortDisplay> Ports { get; }

        // 妨害は Core の妨害 ID ごとに1つ。予告から、落下または虫の出現・退場まで同じ ID のまま
        public IReadOnlyList<HazardDisplay> Hazards { get; }
    }

    public readonly struct BoardItem
    {
        public BoardItem(Vec2 position, string slotId, string overlaySlotId = null, float elevation = 0f, float opacity = 1f)
        {
            Position = position;
            SlotId = slotId ?? throw new ArgumentNullException(nameof(slotId));
            OverlaySlotId = overlaySlotId;
            Elevation = elevation;
            Opacity = opacity;
        }

        // 論理座標の足元
        public Vec2 Position { get; }

        public string SlotId { get; }

        // 同じ位置に重ねる絵（料理の煙、火の弱体）。なければ null
        public string OverlaySlotId { get; }

        // 足元からの高さ（ユニット）。落下物が落ちてくる間だけ正
        public float Elevation { get; }

        // 不透明度（0〜1）。落下の予告は PresentationRules.WarningOpacity、虫の予告は BugWarningOpacity、ほかは 1
        public float Opacity { get; }
    }

    public readonly struct PortDisplay
    {
        public PortDisplay(Vec2 position, bool isHighlighted, bool completedDish = false)
        {
            Position = position;
            IsHighlighted = isHighlighted;
            CompletedDish = completedDish;
        }

        public Vec2 Position { get; }

        // 受け渡し口の絵。どの口も同じ絵（D07 5章）
        public string SlotId => GameSlotIds.Port;

        // この口に案内の▼を表示するか。
        public bool IsHighlighted { get; }

        // この口が完成した料理の納品先か。完成前でも納品は可能。
        public bool CompletedDish { get; }
    }

    public readonly struct HazardDisplay
    {
        public HazardDisplay(int id, string kind, BoardItem item, BoardItem? falling = null)
        {
            Id = id;
            Kind = kind ?? throw new ArgumentNullException(nameof(kind));
            Item = item;
            Falling = falling;
        }

        // Core の妨害 ID。View の生成・更新・破棄はこの ID の集合の差分で決める（architecture.md 8.1）
        public int Id { get; }

        // 妨害の種類（Core の HazardKinds）。落下の予告の絵は氷も油も同じなので、落ちてくる前の予告でも種類はここで分かる
        public string Kind { get; }

        // 虫の体、虫の予告（薄い虫の体）、または落下の予告
        public BoardItem Item { get; }

        // 落ちる直前に、予告地点の上から落ちてくる落下物（D07 3章）。それ以外は null
        public BoardItem? Falling { get; }
    }
}
