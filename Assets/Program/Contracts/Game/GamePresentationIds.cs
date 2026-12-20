using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hackathon26Win07.Contracts.Game
{
    public static class GameSlotIds
    {
        public const string Board = "field.board";
        public const string LeftBelt = "field.belt.left";
        public const string RightBelt = "field.belt.right";
        public const string Port = "field.port";
        public const string PortHighlight = "field.port_highlight";
        public const string PortMarker = "field.port_marker";
        public const string PortMarkerLeft = "field.port_marker_left";
        public const string PortLeft = "field.port_left";
        public const string Backdrop = "field.backdrop";
        public const string Pot = "kitchen.pot";
        public const string Bug = "hazard.bug";
        public const string Ice = "hazard.ice";
        public const string Oil = "hazard.oil";
        public const string Warning = "hazard.warning";
        public const string WarningBand = "hazard.warning.band";
        public const string Smoke = "effect.smoke";
        public const string Flare = "effect.flare";
        public const string Chill = "effect.chill";
        public const string PotCalm = "character.pot.calm";
        public const string PotHappy = "character.pot.happy";
        public const string PotPanic = "character.pot.panic";
        public const string ReactionGreat = "customer.reaction.great";
        public const string ReactionGood = "customer.reaction.good";
        public const string ReactionMeh = "customer.reaction.meh";
        public const string ReactionAngry = "customer.reaction.angry";
        // 表示では使わない。客は見た目ごとの4枚（CustomerCalm など）で出す（W66）
        public const string CustomerBody = "customer.body";
        public const string Thermometer = "ui.thermometer";
        public const string Knob = "ui.knob";
        public const string HeatLow = "ui.heat_icon.low";
        public const string HeatMid = "ui.heat_icon.mid";
        public const string HeatHigh = "ui.heat_icon.high";
        public const string MenuCard = "ui.menu_card";
        public const string Balloon = "ui.balloon";
        public const string PanelScore = "ui.panel.score";
        public const string PanelCustomer = "ui.panel.customer";
        public const string BalloonWide = "ui.balloon.wide";
        public const string StepRow = "ui.step_row";
        public const string GaugeFrame = "ui.gauge.frame";
        public const string GaugeFill = "ui.gauge.fill";
        public const string GaugeFillDone = "ui.gauge.fill_done";
        public const string KnobGripSide = "ui.knob.grip_side";
        public const string KnobGrip = "ui.knob.grip";
        public const string Check = "ui.check";
        public const string Star = "ui.star";
        public const string LabelTime = "ui.label.time";
        public const string LabelScore = "ui.label.score";
        public const string StepRowDone = "ui.step_row.done";
        public const string GaugeSmallFrame = "ui.gauge_small.frame";
        public const string GaugeSmallFillDone = "ui.gauge_small.fill_done";
        public const string KnobLit = "ui.knob.lit";
        public const string ThermometerBracket = "ui.thermometer.bracket";
        public const string ThermometerLiquid = "ui.thermometer.liquid";
        public const string ThermometerMark = "ui.thermometer.mark";
        // 火力の案内の絵（W87）。つまみの機器とマウス。どちらも無くてよい。
        public const string HintController = "ui.hint.controller";
        public const string HintMouse = "ui.hint.mouse";
        // 納品した料理を載せる、全料理共通の皿（W69）。
        public const string DishPlate = "dish.plate";

        public static string Fire(int stage) => "kitchen.fire." + stage.ToString(CultureInfo.InvariantCulture);
        // 氷で火が弱っている間に、その段階の炎と差し替える青い炎（W66）。
        public static string FireIce(int stage) => Fire(stage) + ".ice";
        // 客の見た目1種類につき4枚。客 ID は PresentationCatalog.Customers にあるもの（W66）。
        public static string CustomerCalm(string customerId) => $"customer.{customerId}.calm";
        public static string CustomerHappy(string customerId) => $"customer.{customerId}.happy";
        public static string CustomerMeh(string customerId) => $"customer.{customerId}.meh";
        public static string CustomerAngry(string customerId) => $"customer.{customerId}.angry";
        public static string DishIngredients(string dishId) => $"dish.{dishId}.ingredients";
        public static string DishCooking(string dishId) => $"dish.{dishId}.cooking";
        public static string DishDone(string dishId) => $"dish.{dishId}.done";
        public static string DishBurnt(string dishId) => $"dish.{dishId}.burnt";
    }

    public static class GameUiTextKeys
    {
        public const string TimeLeft = "ui.time_left";
        public const string Score = "ui.score";
        public const string Pause = "ui.pause";
        public const string Resume = "ui.resume";
        public const string ReturnToTitle = "ui.return_to_title";
        public const string ResultTitle = "ui.result_title";
        public const string SuccessCount = "ui.success_count";
        public const string FailureCount = "ui.failure_count";
        public const string AverageQuality = "ui.average_quality";
        public const string HighScoreSaveFailed = "ui.high_score_save_failed";
        public const string SignalReady = "ui.signal_ready";
        public const string SignalGo = "ui.signal_go";
        public const string NewRecord = "ui.new_record";
        public const string SignalFinish = "ui.signal_finish";

        public static IReadOnlyList<string> Required { get; } =
            Array.AsReadOnly(new[]
            {
                TimeLeft, Score, Pause, Resume, ReturnToTitle,
                ResultTitle, SuccessCount, FailureCount, AverageQuality, HighScoreSaveFailed,
                SignalReady, SignalGo, NewRecord, SignalFinish
            });

        // 営業中の操作の案内（W87）。無ければその案内を出さない。
        // IUiTextReader.GetText はキーが無いと例外を投げるので、PresentationCatalog.UiTexts で有無を確かめて読む。
        public const string HintPickup = "ui.hint.pickup";
        public const string HintDelivery = "ui.hint.delivery";
        public const string HintPotMove = "ui.hint.pot_move";
        public const string HintFireMove = "ui.hint.fire_move";
        public const string HintPowerKnob = "ui.hint.power_knob";
        public const string HintPowerMouse = "ui.hint.power_mouse";

        public static IReadOnlyList<string> Optional { get; } =
            Array.AsReadOnly(new[]
            {
                HintPickup, HintDelivery, HintPotMove, HintFireMove, HintPowerKnob, HintPowerMouse
            });
    }

    public static class GameLineKeys
    {
        public const string PotDone = "line.pot.done";
        public const string PotBurnWarning = "line.pot.burn_warning";
        public const string PotFailed = "line.pot.failed";

        public static IReadOnlyList<string> Required { get; } = Array.AsReadOnly(new[] { PotDone, PotBurnWarning, PotFailed });
    }
}
