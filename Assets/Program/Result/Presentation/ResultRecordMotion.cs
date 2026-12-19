using UnityEngine;

namespace Hackathon26Win07.Result
{
    // 最高得点を更新したときの演出の時刻（秒）。時刻 x は「5行の数字が終わってからの秒」。
    // 予兆（Pause）→ 開示（札を押す）→ 見返り（縁を光らせ、紙吹雪を降らせる）→ 落ち着き（札と数字が残る）。
    internal static class ResultRecordMotion
    {
        // 予兆。数字が出そろってから札が出るまでの間
        internal const float Pause = 0.2f;
        // 札を押す動きの長さ
        internal const float StampPop = 0.167f;
        // 札を押す前の大きさ（倍率）。1.0 倍に縮む
        internal const float StampFromScale = 1.35f;
        // 札の傾き（度）。Unity の z 回転で右下がり（GO! と同じ向き）
        internal const float StampAngle = -4f;
        // 縁の光と紙吹雪が始まる時刻
        internal const float PayoffAt = Pause + StampPop;
        // 縁が明るくなるまで／暗くなるまで
        internal const float GlowRise = 0.1f;
        internal const float GlowFall = 0.5f;
        // 紙吹雪の長さ
        internal const float ConfettiSeconds = 2f;
        // 演出全体の長さ
        internal const float Length = PayoffAt + ConfettiSeconds;

        internal static bool StampVisible(float x) => x >= Pause;

        // 1.35 倍から 1.0 倍へ、はじめ速く終わりゆっくり（OutQuad）
        internal static float StampScale(float x)
        {
            float t = Mathf.Clamp01((x - Pause) / StampPop);
            return Mathf.Lerp(StampFromScale, 1f, 1f - (1f - t) * (1f - t));
        }

        // 縁の光。1回だけ上がって下がる（点滅しない）
        internal static float Glow(float x)
        {
            float y = x - PayoffAt;
            if (y <= 0f) return 0f;
            if (y < GlowRise) return y / GlowRise;
            float r = Mathf.Clamp01((y - GlowRise) / GlowFall);
            return (1f - r) * (1f - r);
        }

        // 数字の動きの後ろに演出をつないだ、全体の終わりの時刻（表示してからの秒）
        internal static float End(int rows) => ResultMotion.End(rows) + Length;
    }
}
