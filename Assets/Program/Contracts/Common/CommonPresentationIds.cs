using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Contracts.Common
{
    public static class CommonSlotIds
    {
        public const string TitleLogo = "title.logo";
        public const string TitleButton = "title.button";
        public const string PotStanding = "character.pot.standing";
        public const string FireStanding = "character.fire.standing";
        public const string PanelWindow = "ui.panel.window";
        public const string Tape = "ui.tape";
        public const string SelectMarker = "ui.select_marker";
        public const string TitleButtonSelected = "title.button.selected";
        public const string TitleButtonPressed = "title.button.pressed";
        public const string TitleButtonDisabled = "title.button.disabled";
        // 結果画面の立ち絵の表情（W58）。
        public const string PotStandingHappy = "character.pot.standing.happy";
        public const string PotStandingSad = "character.pot.standing.sad";
        public const string FireStandingHappy = "character.fire.standing.happy";
        public const string FireStandingSad = "character.fire.standing.sad";
        // 結果画面の背景の絵（W81）。
        public const string ResultBackdrop = "ui.result_backdrop";
    }

    public static class CommonUiTextKeys
    {
        public const string Start = "ui.start";
        public const string Settings = "ui.settings";
        public const string HighScore = "ui.high_score";
        public const string BgmVolume = "ui.bgm_volume";
        public const string SeVolume = "ui.se_volume";
        public const string WheelSensitivity = "ui.wheel_sensitivity";
        public const string ResetHighScore = "ui.reset_high_score";
        public const string ConfirmReset = "ui.confirm_reset";
        public const string ResetFailed = "ui.reset_failed";
        public const string SaveFailed = "ui.save_failed";
        public const string Confirm = "ui.confirm";
        public const string Cancel = "ui.cancel";
        public const string Close = "ui.close";

        public const string HowToPlay = "ui.how_to_play";
        public const string HowToPlayPanRole = "ui.how_to_play_pan_role";
        public const string HowToPlayFireRole = "ui.how_to_play_fire_role";
        public const string HowToPlayMovePan = "ui.how_to_play_move_pan";
        public const string HowToPlayMovePanDescription = "ui.how_to_play_move_pan_description";
        public const string HowToPlayTransfer = "ui.how_to_play_transfer";
        public const string HowToPlayTransferDescription = "ui.how_to_play_transfer_description";
        public const string HowToPlayMoveFire = "ui.how_to_play_move_fire";
        public const string HowToPlayMoveFireDescription = "ui.how_to_play_move_fire_description";
        public const string HowToPlayAdjustHeat = "ui.how_to_play_adjust_heat";
        public const string HowToPlayAdjustHeatDescription = "ui.how_to_play_adjust_heat_description";
        public const string HowToPlayStick = "ui.how_to_play_stick";
        public const string HowToPlayScroll = "ui.how_to_play_scroll";
        public const string HowToPlayKnob = "ui.how_to_play_knob";
        public const string HowToPlayOr = "ui.how_to_play_or";
        public const string HowToPlayKeyW = "ui.how_to_play_key_w";
        public const string HowToPlayKeyA = "ui.how_to_play_key_a";
        public const string HowToPlayKeyS = "ui.how_to_play_key_s";
        public const string HowToPlayKeyD = "ui.how_to_play_key_d";
        public const string HowToPlayKeyShift = "ui.how_to_play_key_shift";
        public const string HowToPlayKeyUp = "ui.how_to_play_key_up";
        public const string HowToPlayKeyLeft = "ui.how_to_play_key_left";
        public const string HowToPlayKeyDown = "ui.how_to_play_key_down";
        public const string HowToPlayKeyRight = "ui.how_to_play_key_right";

        public static IReadOnlyList<string> Required { get; } = Array.AsReadOnly(new[]
        {
            Start, Settings, HighScore, BgmVolume, SeVolume, WheelSensitivity,
            ResetHighScore, ConfirmReset, ResetFailed, SaveFailed, Confirm, Cancel, Close,
            HowToPlay, HowToPlayPanRole, HowToPlayFireRole,
            HowToPlayMovePan, HowToPlayMovePanDescription, HowToPlayTransfer,
            HowToPlayTransferDescription, HowToPlayMoveFire, HowToPlayMoveFireDescription,
            HowToPlayAdjustHeat, HowToPlayAdjustHeatDescription, HowToPlayStick,
            HowToPlayScroll, HowToPlayKnob, HowToPlayOr,
            HowToPlayKeyW, HowToPlayKeyA, HowToPlayKeyS,
            HowToPlayKeyD, HowToPlayKeyShift, HowToPlayKeyUp,
            HowToPlayKeyLeft, HowToPlayKeyDown, HowToPlayKeyRight
        });
    }

    // Resources/Audio からの相対 ID。拡張子を含めない。
    public static class AudioIds
    {
        public const string KitchenBgm = "bgm/kitchen";
        public const string UiConfirm = "se/ui_confirm";
        public const string OrderArrived = "se/order_arrived";
        public const string DishPickedUp = "se/dish_picked_up";
        public const string Cooking = "se/cooking";
        public const string StepAdvanced = "se/step_advanced";
        public const string BurnWarning = "se/burn_warning";
        public const string DishCompleted = "se/dish_completed";
        public const string DeliverySucceeded = "se/delivery_succeeded";
        public const string DishFailed = "se/dish_failed";
        public const string FallingWarned = "se/falling_warned";
        public const string IceHit = "se/ice_hit";
        public const string OilHitFire = "se/oil_hit_fire";
        public const string BugBurned = "se/bug_burned";
        public const string BugMixedIn = "se/bug_mixed_in";
        public const string BusinessEnded = "se/business_ended";
    }
}
