using UnityEngine;

namespace Hackathon26Win07.Start
{
    // タイトル画面の登場・待機の動き（モック案F）の時刻と値。長さは秒、位置は Canvas の単位（モックの px の3倍）。
    // DOTween を Start のアセンブリから参照しないため、経過時間から姿勢を求める。
    internal static class TitleMotion
    {
        // モックは 1280×720、Canvas の基準は 3840×2160。
        internal const float Px = 3f;

        internal const float FireStart = 0.08f;
        internal const float PotStart = 0.20f;
        internal const float DashDuration = 0.76f;
        internal const float DashKnee = 0.72f;

        internal const float LogoStart = 0.90f;
        internal const float LogoDuration = 0.42f;

        internal const float ScoreStart = 1.12f;
        internal const float ScoreDuration = 0.24f;
        internal const float PlayStart = 1.22f;
        internal const float PlayDuration = 0.32f;
        internal const float SettingsStart = 1.30f;
        internal const float SettingsDuration = 0.30f;

        internal const float StreakDuration = 0.60f;
        internal static readonly float[] StreakStarts = { 0.56f, 0.64f, 0.60f };

        internal const float FireBobStart = 1.20f;
        internal const float PotBobStart = 1.35f;
        internal const float BobPeriod = 1.8f;
        internal const float BobHeight = 9f * Px;

        // 縞は 80px（モックの値）を 6 秒で 1 周する。
        internal const float StripeSeconds = 6f;

        // 登場がすべて終わる時刻（設定ボタンが出きるまで）。
        internal const float IntroEnd = SettingsStart + SettingsDuration;

        // CSS の cubic-bezier(x1, y1, x2, y2)。x は 0〜1 の経過割合、戻り値は進み具合（行き過ぎることがある）。
        internal static readonly Vector4 DashEase = new Vector4(0.22f, 1f, 0.36f, 1f);
        internal static readonly Vector4 SlideEase = new Vector4(0.34f, 1.4f, 0.64f, 1f);
        internal static readonly Vector4 PopEase = new Vector4(0.34f, 1.56f, 0.64f, 1f);
        internal static readonly Vector4 EaseOut = new Vector4(0f, 0f, 0.58f, 1f);
        internal static readonly Vector4 EaseInOut = new Vector4(0.42f, 0f, 0.58f, 1f);

        internal static float Bezier(Vector4 curve, float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            float low = 0f, high = 1f, t = x;
            for (int i = 0; i < 24; i++)
            {
                t = (low + high) * 0.5f;
                if (Coordinate(curve.x, curve.z, t) < x) low = t;
                else high = t;
            }
            return Coordinate(curve.y, curve.w, t);
        }

        static float Coordinate(float a, float b, float t)
        {
            float u = 1f - t;
            return 3f * u * u * t * a + 3f * u * t * t * b + t * t * t;
        }

        // 左から駆け込み、行き過ぎて少し戻る。angle は Unity の z 回転（反時計回りが正）。
        internal static void Dash(float seconds, out float x, out float angle)
        {
            float p = Mathf.Clamp01(seconds / DashDuration);
            float cssAngle;
            if (p < DashKnee)
            {
                float e = Bezier(DashEase, p / DashKnee);
                x = Mathf.LerpUnclamped(-1150f * Px, 26f * Px, e);
                cssAngle = Mathf.LerpUnclamped(9f, -4f, e);
            }
            else
            {
                float e = Bezier(DashEase, (p - DashKnee) / (1f - DashKnee));
                x = Mathf.LerpUnclamped(26f * Px, 0f, e);
                cssAngle = Mathf.LerpUnclamped(-4f, 0f, e);
            }
            angle = -cssAngle;
        }

        internal static void Slide(float seconds, out float x, out float angle)
        {
            float e = Bezier(SlideEase, Mathf.Clamp01(seconds / LogoDuration));
            x = Mathf.LerpUnclamped(-640f * Px, 0f, e);
            angle = Mathf.LerpUnclamped(6f, 0f, e);
        }

        // 0.3 倍の大きさ・透明から、拡大しながら出る。
        internal static void Pop(float seconds, float duration, Vector4 curve, out float scale, out float alpha)
        {
            float e = Bezier(curve, Mathf.Clamp01(seconds / duration));
            scale = Mathf.LerpUnclamped(0.3f, 1f, e);
            alpha = Mathf.Clamp01(e);
        }

        // 白い速度線。左へ 420px 走りながら現れて消える。
        internal static void Streak(float seconds, out float x, out float alpha)
        {
            float p = Mathf.Clamp01(seconds / StreakDuration);
            x = -420f * Px * Bezier(EaseOut, p);
            alpha = p < 0.25f
                ? 0.9f * Bezier(EaseOut, p / 0.25f)
                : 0.9f * (1f - Bezier(EaseOut, (p - 0.25f) / 0.75f));
        }

        // 待機の上下。seconds が負の間は動かさない。
        internal static float Bob(float seconds)
        {
            if (seconds <= 0f) return 0f;
            float u = (seconds / BobPeriod) % 1f;
            return u < 0.5f
                ? BobHeight * Bezier(EaseInOut, u * 2f)
                : BobHeight * (1f - Bezier(EaseInOut, (u - 0.5f) * 2f));
        }

        // 縞の流れ。0〜1 の割合を周期の何周分ずらすか（負の向きへ進む）。
        internal static float StripeOffset(float seconds) => -((seconds / StripeSeconds) % 1f);
    }
}
