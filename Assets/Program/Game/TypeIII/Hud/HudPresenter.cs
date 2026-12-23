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
    // 基本の表情は最新状態から、完成と失敗の台詞・納品の強調は事象から受け取る（#123）。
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
        readonly HeatingSource _heating;
        // 料理ごとの制限時間（皿の残り時間の円の分母、W100）。制作データが無い組み立てでは null
        readonly IReadOnlyDictionary<string, DishRule> _dishes;
        PotFace? _previousFace;
        long? _lastSeconds;
        int? _completionFrame;
        // 失敗の台詞を出した描画フレーム。出していなければ null
        int? _failedFrame;
        // 客の反応が失敗（成功以外）の間は、完成の台詞を出さない（moppu599 の決定。残すのは納品に成功したときだけ）
        bool _failureReaction;
        // 今の皿に虫が混入したか。反応が 0 Tick だと、公開状態に怒りの反応が残らないので事象から覚える
        bool _bugMixed;
        // 客の反応が始まってから次の注文が来るまで真（皿の残り時間の円を戻さない間）
        bool _timerDismissed;

        public HudPresenter(IHudHandler handler, HudView view, PotSpeechSource speech,
            ISpriteResolver images, IUiTextReader texts, ReactionSlots reactions, PresentationCatalog catalog,
            HeatingSource heating = null, IGameRulesProvider rules = null)
        {
            // 省くと、皿の残り時間の円は分母が分からない扱い（残りがあれば満タン）になる。GetRules() はここで1回だけ読む
            _dishes = rules?.GetRules().Dishes;
            // 省くと、進捗バーのしまは流れない（HudDisplay に加熱の有無は入っていない）
            _heating = heating;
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
            _heating?.Heating.Subscribe(_view.SetHeating).AddTo(_subscriptions);
        }

        void OnEvent(GameEvent gameEvent)
        {
            // 表示していない間も、皿の切り替わりは覚える
            var bugMixed = _bugMixed;
            if (gameEvent is BugMixedIn) _bugMixed = true;
            if (gameEvent is DeliverySucceeded or DishFailed) _bugMixed = false;

            if (!_view.isActiveAndEnabled) return;
            // 同じ Tick に納品・失敗してカードが消えていたら再生しない。
            if (gameEvent is StepAdvanced step && _handler.Hud.CurrentValue?.Card is MenuCardDisplay card &&
                card.DishId == step.DishId && card.CurrentRow == step.StepIndex)
            {
                _view.PlayStepChange(step.StepIndex);
            }

            // 反応が 0 Tick でも、完成とは独立して得点欄と顔で納品を示す。
            if (gameEvent is DeliverySucceeded delivery && _handler.Hud.CurrentValue is HudDisplay hud)
            {
                _view.PlayDelivery(delivery.Score, IsGreat(delivery, hud, bugMixed), hud.RemainingTicks > 0);
                ApplyFace(hud);
            }

            // 同じ Tick に納品してカードが消えた後も、完成の台詞は残す。警告中は上書きしない。
            // 失敗の反応が出ている間は出さない（公開状態の配信の後に完成の事象が届く順でも同じ）
            if (gameEvent is DishCompleted && _previousFace != PotFace.NearBurnWarning && !_failureReaction)
            {
                _completionFrame = Time.frameCount;
                _failedFrame = null;
                _view.ShowSpeech(_speech.GetLine(GameLineKeys.PotDone));
            }

            // 失敗の事象では、理由を問わず完成の台詞を残さない。反応が 0 Tick だと、公開状態はすぐ次の注文になり、
            // 失敗の反応も Burnt の表情も届かないので、表情や反応の変化ではなく事象で決める（仕様書 11.1）。
            if (gameEvent is DishFailed failed)
            {
                if (failed.Reason is DishFailureReason.Burn or DishFailureReason.Overcook or DishFailureReason.Oil)
                {
                    // 事象ごとに1回出す。完成と焦げ警告の台詞より優先する
                    _completionFrame = null;
                    _failedFrame = Time.frameCount;
                    _view.ShowSpeech(_speech.GetLine(GameLineKeys.PotFailed));
                }
                else if (_completionFrame.HasValue)
                {
                    // 0点の納品と時間切れでは失敗の台詞を出さない。
                    // _completionFrame は完成の台詞が出ている間だけ値を持つので、焦げ警告の台詞は消さない
                    _completionFrame = null;
                    _view.ShowSpeech(null);
                }
            }
        }

        // 段の境目は ReactionSlots が決める。客が怒る納品（虫の混入）は、品質が高くても大満足にしない
        bool IsGreat(DeliverySucceeded delivery, HudDisplay hud, bool bugMixed)
        {
            if (bugMixed || (hud.ReactionId != null && hud.ReactionId != ReactionIds.Success)) return false;
            return ReactionKinds.FromSlot(_reactions.SlotFor(ReactionIds.Success, delivery.Quality)) == ReactionKind.Great;
        }

        // 大満足の納品の間だけ、通常の顔を喜ぶ顔に替える。焦げ警告と失敗の顔は優先する（仕様書 11.1）
        void ApplyFace(HudDisplay hud)
        {
            var great = _view.GreatDeliveryPlaying && hud.Face == PotFace.Normal;
            var face = great ? PotFace.Completed : hud.Face;
            // 反応中の喜ぶ顔は、得点のある納品のときだけ HudUseCase が出す。
            // 客が怒っていても（虫の混入）、納品の跳ねと星は虫なしの納品と同じに出す
            _view.ShowFace(_images.GetSprite(FaceSlot(face)), hud.Face == PotFace.NearBurnWarning, face,
                great || (hud.ReactionId != null && hud.Face == PotFace.Completed));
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
            bool restoring = !_previousFace.HasValue;
            long seconds = Seconds(hud.RemainingTicks);
            if (_lastSeconds != seconds)
            {
                _view.ShowRemainingTime(Clock(seconds));
                _view.ShowClockDanger(seconds <= ClockDangerSeconds);
                // 1 秒以上飛んで節目を通り過ぎた場合も、1 回だけ強調する。
                // 残り10秒の節目は縦の伸びだけにして、脈打ちを重ねない。10秒を切ってからは1秒ごとに脈打つ
                if (CrossedClockMark(_lastSeconds, seconds)) _view.PulseClock();
                else if (BeatsClock(_lastSeconds, seconds)) _view.BeatClock();
                _lastSeconds = seconds;
            }
            // 営業が終わると結果画面へ移るので、料理の着地を待たせない
            if (hud.RemainingTicks <= 0) _view.EndDeliveryWait();
            _view.ShowScore(hud.Score);

            ApplyThermometer(hud);
            ApplyPower(hud);

            var warning = hud.Face == PotFace.NearBurnWarning;
            _failureReaction = hud.ReactionId != null && hud.ReactionId != ReactionIds.Success;
            ApplyFace(hud);
            // 反応が0 Tickでも、同じ描画フレームの次の注文通知で完成台詞を消さない。
            // 次の皿を受け取った場合と警告への切り替えは即時に反映する。
            bool keepCompletion = _completionFrame == Time.frameCount && hud.Card?.DishRemainingTicks == null;
            // 失敗の台詞は、慌てた顔の間と、出した描画フレームの間は残す。
            // 1描画フレームに複数 Tick 進んで次の皿を受け取っていても、描画される前には消さない。
            bool keepFailed = _failedFrame.HasValue &&
                (hud.Face == PotFace.Burnt || _failedFrame == Time.frameCount);
            if (warning && _previousFace.HasValue && _previousFace != hud.Face)
            {
                _completionFrame = null;
                _failedFrame = null;
                _view.ShowSpeech(_speech.GetLine(GameLineKeys.PotBurnWarning));
            }
            else if (!keepFailed &&
                     (_failedFrame.HasValue ||
                      (_previousFace == PotFace.NearBurnWarning && !warning) ||
                      (_failureReaction && !warning) ||
                      (hud.Face == PotFace.Normal && hud.ReactionId == null && !keepCompletion)))
            {
                _completionFrame = null;
                _failedFrame = null;
                _view.ShowSpeech(null);
            }
            _previousFace = hud.Face;

            ApplyCard(hud.Card, hud.ReactionId != null);
            ApplyDishTimer(hud.Card, hud.ReactionId != null);

            if (hud.ReactionId == null)
            {
                _view.HideReaction();
                ApplyCustomer(hud, null);
            }
            else
            {
                // 段階の境目は ReactionSlots が決める。ここでは選ばれた絵から動きの種類を引くだけにする
                var reactionSlot = _reactions.SlotFor(hud.ReactionId, hud.ReactionQuality);
                _view.ShowReaction(_images.GetSprite(reactionSlot),
                    hud.ReactionQuality.HasValue ? Percent(hud.ReactionQuality.Value) : null,
                    hud.ShowMixedBug,
                    hud.ShowMixedBug ? _images.GetSprite(GameSlotIds.Bug) : null,
                    hud.ReactionRemainingTicks,
                    ReactionKinds.FromSlot(reactionSlot));
                ApplyCustomer(hud, ReactionKinds.FromSlot(reactionSlot));
            }
            if (restoring) _view.SettleMotion();
        }

        // 納品の着地を待つ間は View がふだんの顔を出すので、ふだんと今の段の2枚を渡す。
        // 営業終了などで客がいなくなっても、最後の客は残す
        void ApplyCustomer(HudDisplay hud, ReactionKind? reaction)
        {
            if (hud.CustomerId == null) return;
            _view.ShowCustomer(_images.GetSprite(CustomerFaces.SlotFor(hud.CustomerId, null)),
                _images.GetSprite(CustomerFaces.SlotFor(hud.CustomerId, reaction)));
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

        // 皿の残り時間（仕様書 12.1、W94）。受け取る前（注文なしと開店前を含む）は円だけ満タンにする。
        // 受け取った後は Core の残り Tick から円の割合を出し、数字は注文カードの秒と同じ値（Seconds）を使う。
        // 客の反応が始まったら、最後に出した円と数字をそのまま止めて残し、View が吹き出しの出た瞬間に消す。
        // 反応が終わっても、次の注文（メニューカードが出る）までは消したままにする。
        // 円の分母は制作データのその料理の制限時間（W100）。受け取った Tick の残りは制限時間と同じなので、次の注文は満タンから出る。
        // 分母を覚えないので、営業の途中で作り直しても、最新の WorldState だけで同じ割合に戻る（D03 #121）
        void ApplyDishTimer(MenuCardDisplay card, bool reacting)
        {
            if (reacting)
            {
                _timerDismissed = true;
                _view.HoldDishTimer();
                return;
            }
            if (card == null && _timerDismissed)
            {
                _view.HideDishTimer();
                return;
            }
            _timerDismissed = false;
            if (card?.DishRemainingTicks == null)
            {
                _view.ShowDishTimer(1f, null, false);
                return;
            }
            var ticks = card.DishRemainingTicks.Value;
            var seconds = Seconds(ticks);
            _view.ShowDishTimer(DishTimerFraction.Of(ticks, LimitOf(card.DishId)),
                seconds.ToString(CultureInfo.InvariantCulture), seconds <= ClockDangerSeconds);
        }

        // 料理の制限時間（Tick）。制作データが無い、または料理が見つからなければ null
        long? LimitOf(string dishId)
        {
            if (_dishes == null || dishId == null) return null;
            return _dishes.TryGetValue(dishId, out var dish) ? dish.TimeLimitTicks : (long?)null;
        }

        static string FaceSlot(PotFace face)
        {
            switch (face)
            {
                case PotFace.Completed: return GameSlotIds.PotHappy;
                case PotFace.Burnt:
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

        static readonly long[] ClockMarks = { 120, 60, 30, 10 };

        static bool CrossedClockMark(long? previous, long seconds)
        {
            if (!previous.HasValue) return false;
            foreach (var mark in ClockMarks)
            {
                if (previous.Value > mark && seconds <= mark) return true;
            }
            return false;
        }

        // 残りがこの秒数以下の間は、時計の文字を危険の色にする
        const long ClockDangerSeconds = 10;

        // 残り10〜1秒になった瞬間（秒が減ったときだけ）。0秒は営業の終わりなので脈打たない
        static bool BeatsClock(long? previous, long seconds)
        {
            return previous.HasValue && seconds < previous.Value && seconds >= 1 && seconds <= ClockDangerSeconds;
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
