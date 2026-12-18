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

        public void Show(string stepName, Sprite heat, float bar01, bool current)
        {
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

        public void ShowArtwork(ISpriteResolver images)
        {
            largeBackground.sprite = images.GetSprite(GameSlotIds.StepRow);
            smallBackground.sprite = images.GetSprite(GameSlotIds.StepRowDone);

            var frame = images.GetSprite(GameSlotIds.GaugeFrame);
            large.Gauge.SetArtwork(images.GetSprite(GameSlotIds.GaugeFill), images.GetSprite(GameSlotIds.GaugeFillDone), frame);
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
