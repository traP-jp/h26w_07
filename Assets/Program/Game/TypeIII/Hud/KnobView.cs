using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 火力のつまみの View（W48）。握りは設定火力、点いた目盛りは実効火力を示すので、氷で火が弱ると2つがずれる（D08）。
    // 角度は真上を 0°、時計回りを正とし、火力 0 が左下（-135°）、1 が右下（+135°）。
    public sealed class KnobView : MonoBehaviour
    {
        public const int TickCount = 10;
        const float StartAngle = -135f;
        const float SweepAngle = 270f;

        [SerializeField] Image baseImage;
        // 10個とも点いた絵。Filled（Radial 360・起点は下・時計回り）で、弱い側から1個ずつ見せる
        [SerializeField] Image litImage;
        [SerializeField] Image gripSideImage;
        [SerializeField] Image gripImage;
        // 虫を焼ける境目。つまみの中心に置いた大きさ 0 の親を回す
        [SerializeField] RectTransform burnMark;
        [SerializeField] Image burnMarkImage;
        [SerializeField] Color burnMarkIdle = new Color32(0x3A, 0x22, 0xA6, 0xFF);
        [SerializeField] Color burnMarkReached = new Color32(0xE8, 0x41, 0x2B, 0xFF);

        float _burnPosition;

        public float GripAngle { get; private set; } = StartAngle;
        public int LitCount { get; private set; }
        public float EffectivePower01 { get; private set; }
        public float BurnMarkAngle { get; private set; } = StartAngle;
        // 目盛りは1割刻みなので、境目に届いたかどうかは点いた数ではなく印の色で示す
        public bool BurnMarkLit { get; private set; }

        // 火力は Presenter が 0〜1 にそろえて渡す。Clamp01 は範囲外の念のための守り
        public static float AngleOf(float power01) => StartAngle + SweepAngle * Mathf.Clamp01(power01);

        // 0.7 × 10 が誤差で 7 を下回らないように、少し足してから切り捨てる
        public static int LitCountOf(float power01) =>
            Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(power01) * TickCount + 0.001f), 0, TickCount);

        // 1目盛りは 30°。真下の 60° には何も描いていないので、その半分の 30° から始める
        public static float LitFillOf(int count) => (count + 1) / 12f;

        public void ShowSetPower(float power01)
        {
            GripAngle = AngleOf(power01);
            Rotate(gripSideImage.rectTransform, GripAngle);
            Rotate(gripImage.rectTransform, GripAngle);
        }

        public void ShowEffectivePower(float power01)
        {
            EffectivePower01 = Mathf.Clamp01(power01);
            LitCount = LitCountOf(EffectivePower01);
            litImage.fillAmount = LitFillOf(LitCount);
            UpdateBurnMark();
        }

        public void ShowBurnMark(float position01)
        {
            _burnPosition = Mathf.Clamp01(position01);
            BurnMarkAngle = AngleOf(_burnPosition);
            Rotate(burnMark, BurnMarkAngle);
            UpdateBurnMark();
        }

        public void ShowArtwork(ISpriteResolver images)
        {
            baseImage.sprite = images.GetSprite(GameSlotIds.Knob);
            litImage.sprite = images.GetSprite(GameSlotIds.KnobLit);
            gripSideImage.sprite = images.GetSprite(GameSlotIds.KnobGripSide);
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
