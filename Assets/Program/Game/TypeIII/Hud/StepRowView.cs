using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // メニューカードの工程1行分の View（W16）。HudView が行の型から作る。
    // 今の工程は大きい行、終わった工程とまだの工程は小さい行で出す（W48）。値は Presenter が決めたものを表示するだけにする。
    public sealed class StepRowView : MonoBehaviour
    {
        [SerializeField] LayoutElement element;
        [SerializeField] StepRowLayout large;
        [SerializeField] StepRowLayout small;
        [SerializeField] Image largeBackground;
        [SerializeField] Image largeGlow;
        [SerializeField] Image largeSmoke;
        [SerializeField] Image smallBackground;
        [SerializeField] Image smallGlow;
        [SerializeField] Image smallSmoke;
        [SerializeField] Image checkImage;
        [SerializeField] Image starImage;

        // 今出している形。Show を呼ぶ前は大きい行
        StepRowLayout _shown;
        StepRowLayout Shown => _shown != null ? _shown : large;

        public TMP_Text NameText => Shown.NameText;
        public Image HeatImage => Shown.HeatImage;
        public RectTransform Fill => Shown.Gauge.Fill;
        public RectTransform Bar => Shown.Bar;
        public GameObject Highlight => large.gameObject;
        public GameObject Glow => Shown.Glow;
        public GameObject Smoke => Shown.Smoke;
        public GameObject Check => small.Check;
        public bool IsShaking => Shown.IsShaking;
        public GaugeView Gauge => Shown.Gauge;

        // しまを流してよい行か。今の工程で、バーがまだ100%に達していないときだけ（完了した行と最後まで届いた行は流さない）
        bool _flowable;

        public void Show(string stepName, Sprite heat, float bar01, bool current)
        {
            _flowable = current && bar01 < 1f;
            var next = current ? large : small;
            var other = current ? small : large;
            // 隠すほうに古い光・振動・煙を残さない
            other.SetCookEffects(false, false, false);
            other.gameObject.SetActive(false);
            next.gameObject.SetActive(true);
            _shown = next;
            element.minHeight = next.MinHeight;
            element.preferredHeight = next.PreferredHeight;
            next.Show(stepName, heat, bar01);
            small.Check.SetActive(!current && bar01 >= 1f);
        }

        public void SetCookEffects(bool glowing, bool shaking, bool smoking) =>
            Shown.SetCookEffects(glowing || (Shown == small && _sweeping), shaking, smoking);

        internal void AdvanceShake(float deltaTime) => Shown.AdvanceShake(deltaTime);

        // 加熱が進んでいる間だけ、今の工程のバーのしまを右へ流す。止まっても位置は保つ
        internal void AdvanceFlow(float deltaTime, bool heating)
        {
            if (heating && _flowable && Shown == large) large.Gauge.Flow(deltaTime);
        }

        bool _sweeping;

        // 完了した小さい行の枠を左から光らせる。完成・加熱しすぎの表示とは別の行。
        internal void ShowStepSweep(float progress)
        {
            smallGlow.type = Image.Type.Filled;
            smallGlow.fillMethod = Image.FillMethod.Horizontal;
            smallGlow.fillOrigin = (int)Image.OriginHorizontal.Left;
            smallGlow.fillAmount = Mathf.Clamp01(progress);
            _sweeping = progress < 1f;
            smallGlow.gameObject.SetActive(_sweeping);
        }

        // 実行時に作った絵（しまの切り出し）を破棄する
        public void ReleaseArtwork() => large.Gauge.ReleaseStripes();

        public void ShowArtwork(ISpriteResolver images)
        {
            largeBackground.sprite = images.GetSprite(GameSlotIds.StepRow);
            smallBackground.sprite = images.GetSprite(GameSlotIds.StepRowDone);

            var frame = images.GetSprite(GameSlotIds.GaugeFrame);
            var fill = images.GetSprite(GameSlotIds.GaugeFill);
            large.Gauge.SetArtwork(fill, images.GetSprite(GameSlotIds.GaugeFillDone), frame);
            large.Gauge.EnableStripes(fill);
            largeGlow.sprite = frame;

            // 小さいバーの中身の絵は1種類だけ
            var smallFrame = images.GetSprite(GameSlotIds.GaugeSmallFrame);
            var smallFill = images.GetSprite(GameSlotIds.GaugeSmallFillDone);
            small.Gauge.SetArtwork(smallFill, smallFill, smallFrame);
            smallGlow.sprite = smallFrame;

            largeSmoke.sprite = smallSmoke.sprite = images.GetSprite(GameSlotIds.Smoke);
            checkImage.sprite = images.GetSprite(GameSlotIds.Check);
            starImage.sprite = images.GetSprite(GameSlotIds.Star);
        }
    }
}
