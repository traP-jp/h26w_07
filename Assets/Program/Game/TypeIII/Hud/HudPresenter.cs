using System;
using System.Globalization;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // 基本の表情は最新状態から、完成の台詞と焦げた直後の演出は事象から受け取る（#123）。
    public sealed class PotSpeechSource
    {
        readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _lines;
        public Observable<GameEvent> Events { get; }

        public PotSpeechSource(Observable<GameEvent> events, IReadOnlyDictionary<string, IReadOnlyList<string>> lines)
        {
            Events = events ?? throw new ArgumentNullException(nameof(events));
            _lines = lines ?? throw new ArgumentNullException(nameof(lines));
        }

        public string GetLine(string key) => _lines[key][0];
    }

    // HUD の Presenter（W16）。IHudHandler.Hud（W15 の表示値）を購読し、HudView の部品に写す。
    // 値は Core と W15 の Model が決めたものをそのまま使い、ゲームルールを計算し直さない。
    // ここでするのは、表示の形（文字列・目盛りの上の位置・どの部品と画像を出すか）を決めることだけ。
    // 表示できない数（NaN・無限大）の守りは、View に渡す前にここで1か所にまとめる（Position01・Percent・Round）。
    public sealed class HudPresenter : IInitializable, IDisposable
    {
        readonly IHudHandler _handler;
        readonly HudView _view;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();

        readonly PotSpeechSource _speech;
        readonly ISpriteResolver _images;
        readonly IUiTextReader _texts;
        readonly ReactionSlots _reactions;
        readonly PresentationCatalog _catalog;
        PotFace? _previousFace;
        long? _lastSeconds;
        int? _completionFrame;
        // 客の反応が失敗（成功以外）の間は、完成の台詞を出さない（moppu599 の決定。残すのは納品に成功したときだけ）
        bool _failureReaction;
        bool _burntReaction;

        public HudPresenter(IHudHandler handler, HudView view, PotSpeechSource speech,
            ISpriteResolver images, IUiTextReader texts, ReactionSlots reactions, PresentationCatalog catalog)
        {
            _images = images ?? throw new ArgumentNullException(nameof(images));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _reactions = reactions ?? throw new ArgumentNullException(nameof(reactions));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _speech = speech ?? throw new ArgumentNullException(nameof(speech));
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
        }

        public void Initialize()
        {
            _view.ShowArtwork(_images, _catalog.Slots);
            _view.ShowLabels(_texts.GetText(GameUiTextKeys.TimeLeft), _texts.GetText(GameUiTextKeys.Score));
            _view.ShowSpeech(null);
            _handler.MenuOpen.Subscribe(_view.SetPaused).AddTo(_subscriptions);
            _handler.Hud.Subscribe(Apply).AddTo(_subscriptions);
            _speech.Events.Subscribe(OnEvent).AddTo(_subscriptions);
        }

        void OnEvent(GameEvent gameEvent)
        {
            // 同じ Tick に納品・失敗してカードが消えていたら再生しない。
            if (gameEvent is StepAdvanced step && _handler.Hud.CurrentValue?.Card is MenuCardDisplay card &&
                card.DishId == step.DishId && card.CurrentRow == step.StepIndex)
            {
                _view.PlayStepChange(step.StepIndex);
            }

            // 公開状態の後に届く失敗理由で、虫入り納品などの怒り反応と区別する。
            if (_failureReaction && gameEvent is DishFailed failed &&
                failed.Reason is DishFailureReason.Burn or DishFailureReason.Overcook or DishFailureReason.Oil)
            {
                _burntReaction = true;
                _view.ShowFace(_images.GetSprite(GameSlotIds.PotPanic), false, PotFace.NearBurnWarning, false);
            }

            // 同じ Tick に納品してカードが消えた後も、完成の台詞は残す。警告中は上書きしない。
            // 失敗の反応が出ている間は出さない（公開状態の配信の後に完成の事象が届く順でも同じ）
            if (gameEvent is DishCompleted && _previousFace != PotFace.NearBurnWarning && !_failureReaction)
            {
                _completionFrame = Time.frameCount;
                _view.ShowSpeech(_speech.GetLine(GameLineKeys.PotDone));
            }
        }

        public void Dispose()
        {
            _subscriptions.Dispose();
            if (_view != null)
            {
                _view.ResetMotion();
                _view.SetPaused(true);
                _view.ShowSpeech(null);
            }
        }

        void Apply(HudDisplay hud)
        {
            if (hud == null)
            {
                return;
            }
            long seconds = Seconds(hud.RemainingTicks);
            if (_lastSeconds != seconds)
            {
                _view.ShowRemainingTime(Clock(seconds));
                if (_lastSeconds > seconds && seconds is 120 or 60 or 30 or 10)
                    _view.PulseClock();
                _lastSeconds = seconds;
            }
            _view.ShowScore(hud.Score.ToString(CultureInfo.InvariantCulture));

            ApplyThermometer(hud);
            ApplyPower(hud);

            var warning = hud.Face == PotFace.NearBurnWarning;
            _failureReaction = hud.ReactionId != null && hud.ReactionId != ReactionIds.Success;
            if (!_failureReaction) _burntReaction = false;
            // 焦げた後は表情だけを維持し、警告マークや台詞は再生しない。
            var slot = _burntReaction ? GameSlotIds.PotPanic : FaceSlot(hud.Face);
            _view.ShowFace(_images.GetSprite(slot), warning, _burntReaction ? PotFace.NearBurnWarning : hud.Face,
                hud.ReactionId == ReactionIds.Success);
            // 反応が0 Tickでも、同じ描画フレームの次の注文通知で完成台詞を消さない。
            // 次の皿を受け取った場合と警告への切り替えは即時に反映する。
            bool keepCompletion = _completionFrame == Time.frameCount && hud.Card?.DishRemainingTicks == null;
            if (warning && _previousFace.HasValue && _previousFace != hud.Face)
            {
                _completionFrame = null;
                _view.ShowSpeech(_speech.GetLine(GameLineKeys.PotBurnWarning));
            }
            else if ((_previousFace == PotFace.NearBurnWarning && !warning) ||
                     (_failureReaction && !warning) ||
                     (hud.Face == PotFace.Normal && hud.ReactionId == null && !keepCompletion))
            {
                _completionFrame = null;
                _view.ShowSpeech(null);
            }
            _previousFace = hud.Face;

            ApplyCard(hud.Card, hud.ReactionId != null);

            if (hud.ReactionId == null)
            {
                _view.HideReaction();
            }
            else
            {
                _view.ShowReaction(_images.GetSprite(_reactions.SlotFor(hud.ReactionId, hud.ReactionQuality)),
                    hud.ReactionQuality.HasValue ? Percent(hud.ReactionQuality.Value) : null);
            }
        }

        void ApplyThermometer(HudDisplay hud)
        {
            var min = hud.ThermometerMinTemperature;
            var max = hud.ThermometerMaxTemperature;
            // 範囲外の温度の目印は Position01 で端に止める（D05-4）
            _view.ShowTemperature(Position01(OnScale(hud.Temperature, min, max)), Round(hud.Temperature));
            if (hud.HasTargetBand)
            {
                _view.ShowTargetBand(Position01(OnScale(hud.TargetMinTemperature, min, max)),
                    Position01(OnScale(hud.TargetMaxTemperature, min, max)));
            }
            else
            {
                _view.HideTargetBand();
            }
        }

        // 設定と実効は別の部品に出す（W16-01）。弱体は Core の Chilled をそのまま出す
        void ApplyPower(HudDisplay hud)
        {
            _view.ShowSetPower(Position01(hud.SetPower), Percent(hud.SetPower));
            _view.ShowEffectivePower(Position01(hud.EffectivePower), Percent(hud.EffectivePower), hud.FlameStage);
            _view.ShowFireWeakened(hud.FireWeakened);
            _view.ShowBurnMark(Position01(hud.BurnMark));
            _view.ShowFlameStage(hud.FlameStage.ToString(CultureInfo.InvariantCulture));
        }

        void ApplyCard(MenuCardDisplay card, bool reacting)
        {
            if (card == null)
            {
                _view.HideCard(reacting);
                return;
            }
            if (card.CurrentRow == 0) _view.StopStepChange();
            _view.ShowCard(card.DishName);
            if (card.DishRemainingTicks.HasValue)
            {
                _view.ShowDishRemaining(Seconds(card.DishRemainingTicks.Value).ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                _view.HideDishRemaining();
            }

            var rows = _view.SetRowCount(card.Rows.Count);
            var last = card.Rows.Count - 1;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = card.Rows[i];
                rows[i].Show(row.Name, _images.GetSprite(HeatSlot(row.Heat)), Position01(row.Bar), row.IsCurrent);
                // 完成は最後の工程のバーを光らせ、加熱しすぎは最後の工程のバーを振動させて煙を出す（仕様書 12.2）
                var isLast = i == last;
                rows[i].SetCookEffects(
                    isLast && card.CookState == DishCookState.Completed,
                    isLast && card.CookState == DishCookState.Overheated,
                    isLast && card.CookState == DishCookState.Overheated);
            }
        }

        static string FaceSlot(PotFace face)
        {
            switch (face)
            {
                case PotFace.Completed: return GameSlotIds.PotHappy;
                case PotFace.NearBurnWarning: return GameSlotIds.PotPanic;
                default: return GameSlotIds.PotCalm;
            }
        }

        static string HeatSlot(HeatLevel heat)
        {
            switch (heat)
            {
                case HeatLevel.Low: return GameSlotIds.HeatLow;
                case HeatLevel.High: return GameSlotIds.HeatHigh;
                default: return GameSlotIds.HeatMid;
            }
        }

        // 目盛りの幅が0か逆のときは0で割らずに下の端（0）にする。NaN と無限大は Position01 で守る
        static float OnScale(float value, float min, float max)
        {
            if (!(max > min))
            {
                return 0f;
            }
            return (value - min) / (max - min);
        }

        // 表示の守り（Core は NaN・無限大を出さない前提）。View に渡す位置（0〜1）は必ずここを通す。
        // NaN は 0、無限大と範囲外は端に止める。Mathf.Clamp01 は NaN を素通しするので、先に NaN を落とす
        static float Position01(float value)
        {
            return float.IsNaN(value) ? 0f : Mathf.Clamp01(value);
        }

        // 端数の秒は切り上げる。0 になるのは残りが本当に 0 のときだけ
        static long Seconds(long ticks)
        {
            if (ticks <= 0)
            {
                return 0;
            }
            return (ticks + GameRules.TicksPerSecond - 1) / GameRules.TicksPerSecond;
        }

        static string Clock(long seconds)
        {
            return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" +
                (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // 百分率の文字。int に収まらない値は伏せる（Round を参照）
        static string Percent(float value01)
        {
            var text = Round(value01 * 100f);
            return text == Hidden ? Hidden : text + "%";
        }

        const string Hidden = "--";

        // NaN・無限大・int に収まらない数は、int に丸めた結果が環境で変わる（-2147483648 や 2147483647 など）ので、数を伏せる
        // （Core は出さない前提の表示の守り）。数の文字は、温度も百分率もここを通す
        static string Round(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value >= int.MaxValue || value <= int.MinValue)
            {
                return Hidden;
            }
            return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
        }
    }
}
