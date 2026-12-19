using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // メニューカードの料理の状態。最終工程の 100% 到達で完成、猶予の境目（balance.json の
    // core.overcook.gracePct、既定は 100%）を超えたら加熱しすぎ（仕様書 6.4・12.2）。境目ちょうどは完成のまま。
    public enum DishCookState { Cooking, Completed, Overheated }

    // 鍋側キャラの表情の状態。焦げ警告（慌てる）→完成（喜ぶ）→通常 の優先順で1つに決める（#123）。
    // Burnt は鍋が空になった焦げ・加熱しすぎ・油の失敗の反応中だけで、警告・完成とは同時に起きない。
    // 台詞と音の1回だけの発火はここでは扱わない（W17）。
    public enum PotFace { Normal, Completed, NearBurnWarning, Burnt }

    // メニューカードの工程1行分。
    public readonly struct StepRowDisplay
    {
        public string StepId { get; }
        public string Name { get; }
        public HeatLevel Heat { get; }
        // 進捗バーの長さ（0〜1）。最終工程が 100% を超えても 1 で止める（D03 §3）。
        public float Bar { get; }
        public bool IsCurrent { get; }

        public StepRowDisplay(string stepId, string name, HeatLevel heat, float bar, bool isCurrent)
        {
            StepId = stepId;
            Name = name;
            Heat = heat;
            Bar = bar;
            IsCurrent = isCurrent;
        }
    }

    // メニューカード。客の反応中と注文なしの間は作らない（仕様書 12.1 の表）。
    public sealed class MenuCardDisplay
    {
        public string DishId { get; }
        public string DishName { get; }
        public IReadOnlyList<StepRowDisplay> Rows { get; }
        public int CurrentRow { get; }
        // 皿の残り時間（Tick）。受け取る前は表示しないので null。
        public long? DishRemainingTicks { get; }
        public DishCookState CookState { get; }

        public MenuCardDisplay(string dishId, string dishName, IEnumerable<StepRowDisplay> rows, int currentRow,
            long? dishRemainingTicks, DishCookState cookState)
        {
            DishId = dishId;
            DishName = dishName;
            Rows = new List<StepRowDisplay>(rows ?? throw new ArgumentNullException(nameof(rows))).AsReadOnly();
            CurrentRow = currentRow;
            DishRemainingTicks = dishRemainingTicks;
            CookState = cookState;
        }
    }

    // HUD に出す値の一式（W15）。公開状態の値をそのまま写し、温度・火力・成績を計算し直さない。
    public sealed class HudDisplay
    {
        // 営業の残り時間（Tick）と得点
        public long RemainingTicks { get; }
        public int Score { get; }

        // 温度計。範囲外の温度もそのまま渡し、目印を端に止めるのは View（D05-4）
        public float Temperature { get; }
        public float ThermometerMinTemperature { get; }
        public float ThermometerMaxTemperature { get; }
        // 今の工程の適温帯。注文のカードを出している間だけ
        public bool HasTargetBand { get; }
        public float TargetMinTemperature { get; }
        public float TargetMaxTemperature { get; }
        public PotFace Face { get; }

        // 火力のつまみ。設定と実効は別の部品に出す（W16-01）
        public float SetPower { get; }
        public float EffectivePower { get; }
        // 氷で火が弱っている間（Core の Chilled）。鍋だけの冷却では false
        public bool FireWeakened { get; }
        public int FlameStage { get; }
        // 虫を焼ける境目の目盛り（最大段階の下限、0〜1）
        public float BurnMark { get; }

        public MenuCardDisplay Card { get; }
        // 受け取り口と納品口の両方の強調
        public bool PortsHighlighted { get; }
        public int PickupPortIndex { get; }
        public int DeliveryPortIndex { get; }

        // 客の反応。反応なしは null（ReactionIds）
        public string ReactionId { get; }
        public float? ReactionQuality { get; }
        public bool ShowMixedBug { get; }
        public long ReactionRemainingTicks { get; }

        // 開店前か（Core の OpeningTicks が残っている間）。最初の注文をベルトで運ばない判定に使う（仕様書 12.3）
        public bool BeforeOpening { get; }

        // 今の客の見た目（PresentationCatalog.Customers の客 ID）。客がいなければ null
        public string CustomerId { get; }

        public HudDisplay(long remainingTicks, int score,
            float temperature, float thermometerMinTemperature, float thermometerMaxTemperature,
            bool hasTargetBand, float targetMinTemperature, float targetMaxTemperature, PotFace face,
            float setPower, float effectivePower, bool fireWeakened, int flameStage, float burnMark,
            MenuCardDisplay card, bool portsHighlighted, int pickupPortIndex, int deliveryPortIndex,
            string reactionId, float? reactionQuality, bool showMixedBug = false, long reactionRemainingTicks = 0,
            bool beforeOpening = false, string customerId = null)
        {
            RemainingTicks = remainingTicks;
            Score = score;
            Temperature = temperature;
            ThermometerMinTemperature = thermometerMinTemperature;
            ThermometerMaxTemperature = thermometerMaxTemperature;
            HasTargetBand = hasTargetBand;
            TargetMinTemperature = targetMinTemperature;
            TargetMaxTemperature = targetMaxTemperature;
            Face = face;
            SetPower = setPower;
            EffectivePower = effectivePower;
            FireWeakened = fireWeakened;
            FlameStage = flameStage;
            BurnMark = burnMark;
            Card = card;
            PortsHighlighted = portsHighlighted;
            PickupPortIndex = pickupPortIndex;
            DeliveryPortIndex = deliveryPortIndex;
            ReactionId = reactionId;
            ReactionQuality = reactionQuality;
            ShowMixedBug = showMixedBug;
            ReactionRemainingTicks = reactionRemainingTicks;
            BeforeOpening = beforeOpening;
            CustomerId = customerId;
        }
    }
}
