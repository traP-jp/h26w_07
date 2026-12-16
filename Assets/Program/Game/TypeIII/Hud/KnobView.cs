using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 火力のつまみの View（W48）。握りは設定火力、台のまわりの炎は実効火力を示すので、氷で火が弱ると2つがずれる（D08）。
    // 角度は真上を 0°、時計回りを正とし、火力 0 が左下（-135°）、1 が右下（+135°）。
    public sealed class KnobView : MonoBehaviour
    {
        const float StartAngle = -135f;
        const float SweepAngle = 270f;
        // 炎の絵が台の外に見えるのは -148.6°〜+150.3°（台と同じ大きさで重ねて測った値）で、握りの ±135° より広い。
        // 火力の両端の1割だけで差を埋め、0 で全部隠れて 1 で全部見えるようにする。途中は握りの向きと同じ
        const float FlameEdgePower = 0.1f;
        const float FlameEdgeAngle = 15f;

        [SerializeField] Image baseImage;
        // 火力が最大のときの炎の絵。Filled（Radial 360・起点は下・時計回り）で、弱い側からなめらかに見せる
        [SerializeField] Image litImage;
        [SerializeField] Image gripSideImage;
        [SerializeField] Image gripImage;
        // 虫を焼ける境目。つまみの中心に置いた大きさ 0 の親を回す
        [SerializeField] RectTransform burnMark;
        [SerializeField] Image burnMarkImage;
        [SerializeField] Color burnMarkIdle = new Color32(0x3A, 0x22, 0xA6, 0xFF);
        [SerializeField] Color burnMarkReached = new Color32(0xFF, 0xE1, 0x4D, 0xFF);

        float _burnPosition;

        public float GripAngle { get; private set; } = StartAngle;
        // 炎の絵の見える割合（fillAmount）
        public float FlameFill { get; private set; }
        public float EffectivePower01 { get; private set; }
        public float BurnMarkAngle { get; private set; } = StartAngle;
        // 境目に届いたかどうかは、炎の端の位置だけでは読みにくいので、印の色で示す
        public bool BurnMarkLit { get; private set; }

        // 火力は Presenter が 0〜1 にそろえて渡す。Clamp01 は範囲外の念のための守り
        public static float AngleOf(float power01) => StartAngle + SweepAngle * Mathf.Clamp01(power01);

        // 実効火力から炎の見える割合を出す。真下（-180°）が 0、時計回りに1周で 1
        public static float FlameFillOf(float power01)
        {
            var power = Mathf.Clamp01(power01);
            if (power <= 0f) return 0f;
            if (power >= 1f) return 1f;
            var angle = AngleOf(power);
            if (power < FlameEdgePower) angle -= FlameEdgeAngle * (1f - power / FlameEdgePower);
            else if (power > 1f - FlameEdgePower) angle += FlameEdgeAngle * (power - (1f - FlameEdgePower)) / FlameEdgePower;
            return (angle + 180f) / 360f;
        }

        public void ShowSetPower(float power01)
        {
            GripAngle = AngleOf(power01);
            Rotate(gripSideImage.rectTransform, GripAngle);
            Rotate(gripImage.rectTransform, GripAngle);
        }

        public void ShowEffectivePower(float power01)
        {
            EffectivePower01 = Mathf.Clamp01(power01);
            FlameFill = FlameFillOf(EffectivePower01);
            litImage.fillAmount = FlameFill;
            UpdateBurnMark();
        }

        public void ShowBurnMark(float position01)
        {
            _burnPosition = Mathf.Clamp01(position01);
            BurnMarkAngle = AngleOf(_burnPosition);
            Rotate(burnMark, BurnMarkAngle);
            UpdateBurnMark();
        }

        public void ShowArtwork(ISpriteResolver images, IReadOnlyDictionary<string, SlotVisual> slots)
        {
            baseImage.sprite = images.GetSprite(GameSlotIds.Knob);
            litImage.sprite = images.GetSprite(GameSlotIds.KnobLit);
            HudView.ShowOptional(gripSideImage, GameSlotIds.KnobGripSide, images, slots);
            gripImage.sprite = images.GetSprite(GameSlotIds.KnobGrip);
        }

        void UpdateBurnMark()
        {
            BurnMarkLit = EffectivePower01 >= _burnPosition;
            burnMarkImage.color = BurnMarkLit ? burnMarkReached : burnMarkIdle;
        }

        // Unity の z 回転は反時計回りが正
        static void Rotate(RectTransform rect, float clockwise) => rect.localRotation = Quaternion.Euler(0f, 0f, -clockwise);
    }
}
