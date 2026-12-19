namespace Hackathon26Win07.Game.TypeIII
{
    // 納品成功の見せ場の時刻と長さ（仕様書 12.2 の段の表）。盤面の演出と HUD は互いを参照せず、
    // どちらも納品の事象を受けた時点を 0 秒として、ここの時刻から自分の動きを決める。
    public static class DeliveryTiming
    {
        // 予兆：鍋が沈む長さ。この後、料理が飛ぶ間に跳ねて戻る
        public const float AnticipationSeconds = 0.06f;
        // 着地：料理が箱に着く時刻。納品成功の音・星・得点の数え上げがここから始まる
        public const float LandingSeconds = 0.25f;
        // 反応：客の吹き出しの始まり。得点の数え上げ（0.156 秒）が終わる頃
        public const float ReactionStart = 0.41f;
        // 落ち着き：注文カードの退場の始まり。大満足の吹き出しとキラキラが落ち着く頃
        public const float CardExitStart = 0.75f;
        // 古い枠の退場と、次の空の枠の入りの長さ（失敗のときも同じ）
        public const float CardExitSeconds = 0.3f;
        public const float CardEnterSeconds = 0.4f;
        // 星1個の長さと、大満足のときに次の星を遅らせる間隔
        public const float StarSeconds = 0.36f;
        public const float StarStagger = 0.04f;
        // 大満足の喜ぶ顔を保つ長さ。最後の星が消えるまで（着地 0.25 ＋ ずれ 0.16 ＋ 星 0.36）
        public const float GreatFaceSeconds = 0.77f;

        // 星の数は客の反応の段で変える。微妙と怒りでは出さない
        public static int StarCount(ReactionKind? kind)
        {
            switch (kind)
            {
                case ReactionKind.Great: return 5;
                case ReactionKind.Good: return 3;
                default: return 0;
            }
        }
    }
}
