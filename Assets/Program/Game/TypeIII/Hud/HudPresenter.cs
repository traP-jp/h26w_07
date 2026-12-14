using System;
using System.Globalization;
using Hackathon26Win07.Game.Core;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // HUD の Presenter（W16）。IHudHandler.Hud（W15 の表示値）を購読し、HudView の部品に写す。
    // 値は Core と W15 の Model が決めたものをそのまま使い、ゲームルールを計算し直さない。
    // ここでするのは、表示の形（文字列・目盛りの上の位置・どの部品を出すか）を決めることだけ。
    public sealed class HudPresenter : IInitializable, IDisposable
    {
        readonly IHudHandler _handler;
        readonly HudView _view;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();

        public HudPresenter(IHudHandler handler, HudView view)
        {
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
        }

        public void Initialize()
        {
            _handler.Hud.Subscribe(Apply).AddTo(_subscriptions);
        }

        public void Dispose()
        {
            _subscriptions.Dispose();
        }

        void Apply(HudDisplay hud)
        {
            if (hud == null)
            {
                return;
            }
            _view.ShowRemainingTime(Clock(hud.RemainingTicks));
            _view.ShowScore(hud.Score.ToString(CultureInfo.InvariantCulture));

            ApplyThermometer(hud);
            ApplyPower(hud);

            // 表情が焦げ警告か完成のときに吹き出しを出す。台詞を1回だけ出す仕組みは W17 #57 の範囲
            _view.ShowFace(hud.Face, hud.Face != PotFace.Normal, hud.Face == PotFace.NearBurnWarning);

            ApplyCard(hud.Card);

            if (hud.ReactionId == null)
            {
                _view.HideReaction();
            }
            else
            {
                _view.ShowReaction(hud.ReactionId == ReactionIds.Success,
                    hud.ReactionQuality.HasValue ? Percent(hud.ReactionQuality.Value) : null);
            }
        }

        void ApplyThermometer(HudDisplay hud)
        {
            var min = hud.ThermometerMinTemperature;
            var max = hud.ThermometerMaxTemperature;
            // 範囲外の温度もそのまま渡し、目印を端に止めるのは View（D05-4）
            _view.ShowTemperature(OnScale(hud.Temperature, min, max), Round(hud.Temperature));
            if (hud.HasTargetBand)
            {
                _view.ShowTargetBand(OnScale(hud.TargetMinTemperature, min, max), OnScale(hud.TargetMaxTemperature, min, max));
            }
            else
            {
                _view.HideTargetBand();
            }
        }

        // 設定と実効は別の部品に出す（W16-01）。弱体は Core の Chilled をそのまま出す
        void ApplyPower(HudDisplay hud)
        {
            _view.ShowSetPower(hud.SetPower, Percent(hud.SetPower));
            _view.ShowEffectivePower(hud.EffectivePower, Percent(hud.EffectivePower));
            _view.ShowFireWeakened(hud.FireWeakened);
            _view.ShowBurnMark(hud.BurnMark);
            _view.ShowFlameStage(hud.FlameStage.ToString(CultureInfo.InvariantCulture));
        }

        void ApplyCard(MenuCardDisplay card)
        {
            if (card == null)
            {
                _view.HideCard();
                return;
            }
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
                rows[i].Show(row.Name, _view.HeatColor(row.Heat), row.Bar, row.IsCurrent);
                // 完成は最後の工程のバーを光らせ、加熱しすぎは最後の工程のバーを振動させて煙を出す（仕様書 12.2）
                var isLast = i == last;
                rows[i].SetCookEffects(
                    isLast && card.CookState == DishCookState.Completed,
                    isLast && card.CookState == DishCookState.Overheated,
                    isLast && card.CookState == DishCookState.Overheated);
            }
        }

        // 目盛りの幅が0か逆のときは0で割らずに下の端（0）にする。
        // 値が NaN のときも下の端にする（Core は NaN を出さない前提。来ても NaN の位置を View に渡さない表示の守り）。
        // 無限大はそのまま渡し、View が端に止める
        static float OnScale(float value, float min, float max)
        {
            if (!(max > min))
            {
                return 0f;
            }
            var position = (value - min) / (max - min);
            return float.IsNaN(position) ? 0f : position;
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

        static string Clock(long ticks)
        {
            var seconds = Seconds(ticks);
            return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" +
                (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        static string Percent(float value01)
        {
            return Mathf.RoundToInt(value01 * 100f).ToString(CultureInfo.InvariantCulture) + "%";
        }

        // NaN と無限大は int に丸めると最小値になるので、数を伏せる（Core は出さない前提の表示の守り）
        static string Round(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return "--";
            }
            return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
        }
    }
}
