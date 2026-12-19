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
        // ui_knob_fire の炎の塊の谷に合わせた、下起点・時計回りの切り位置。
        // 段階そのものは氷の効果も反映済みの公開状態から受け取る。
        static readonly float[] FlameEdges = { 0.29f, 0.47f, 0.68f, 1f };
        float _pulse;
        float _period;
        float _startScale = 1f;
        bool _increasing;

        [SerializeField] Image baseImage;
        // 火力が最大のときの炎の絵。Filled（Radial 360・起点は下・時計回り）で、弱い側から塊ごとに見せる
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

        public static float FlameFillOf(float power01, int stage) =>
            power01 <= 0f ? 0f : FlameEdges[Mathf.Clamp(stage, 0, FlameEdges.Length - 1)];

        internal void AdvanceFlame(float delta)
        {
            if (FlameFill == 0f) return;
            _period = (_period + delta) % 0.6f;
            float amplitude = FlameFill == 1f ? 0.025f : 0.012f;
            float idle = 1f + amplitude * Mathf.Sin(_period * (2f * Mathf.PI / 0.6f));
            _pulse += delta;
            float t = Mathf.Clamp01(_pulse / (_increasing ? 0.16f : 0.10f));
            float u = t - 1f;
            float ease = _increasing ? 1f + u * u * (2.70158f * u + 1.70158f) : t * t;
            litImage.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(_startScale, idle, ease);
        }

        internal void ResetMotion()
        {
            _period = 0f;
            _pulse = 1f;
            litImage.rectTransform.localScale = Vector3.one;
        }

        public void ShowSetPower(float power01)
        {
            GripAngle = AngleOf(power01);
            Rotate(gripSideImage.rectTransform, GripAngle);
            Rotate(gripImage.rectTransform, GripAngle);
        }

        public void ShowEffectivePower(float power01, int stage)
        {
            EffectivePower01 = Mathf.Clamp01(power01);
            float next = FlameFillOf(EffectivePower01, stage);
            if (next != FlameFill || litImage.fillAmount != next)
            {
                _increasing = next > FlameFill;
                FlameFill = next;
                litImage.fillAmount = next;
                if (next == 0f) ResetMotion();
                else
                {
                    _pulse = 0f;
                    _startScale = _increasing ? 0.93f : 1.04f;
                    AdvanceFlame(0f);
                }
            }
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
            // 目盛りの位置を保ち、色と太さの両方で虫を焼ける境目を示す。
            burnMarkImage.rectTransform.localScale = BurnMarkLit ? new Vector3(1.6f, 1f, 1f) : Vector3.one;
        }

        // Unity の z 回転は反時計回りが正
        static void Rotate(RectTransform rect, float clockwise) => rect.localRotation = Quaternion.Euler(0f, 0f, -clockwise);
    }
}
