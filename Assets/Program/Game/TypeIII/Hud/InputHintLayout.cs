using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 操作の案内（W87）の位置。引数も戻り値も HUD の Canvas（3840×2160）の左下を原点とする座標で、戻り値は箱の中心。
    // foot は口・鍋・火の足元、scale は盤面の奥行きによる絵の倍率（作画の基準位置で 1）、size は箱の大きさ。
    public static class InputHintLayout
    {
        // ▼は口の足元から内側へ寄せて描いてあるので、その真上に合わせる
        const float PortShift = 57f;
        const float PortLift = 330f;
        const float PotLift = 200f;
        const float FireDrop = 50f;

        // 口の案内を収める範囲。画面の端と、上の注文カードの段を避ける
        static readonly Rect PortArea = Rect.MinMaxRect(394f, 40f, 3786f, 1616f);
        // 鍋と火の案内を収める範囲。左の温度計・上の注文カード・右下の火力の欄と台詞を避ける
        static readonly Rect MoveArea = Rect.MinMaxRect(394f, 420f, 3070f, 1440f);

        public static Vector2 Port(Vector2 foot, float scale, bool left, Vector2 size) =>
            Fit(new Vector2(foot.x + (left ? -PortShift : PortShift) * scale, foot.y + PortLift * scale + size.y / 2f),
                size, PortArea);

        // 鍋の案内は鍋の上、火の案内は火の下に出し、鍋と火が重なっても案内どうしは重ならない
        public static Vector2 Pot(Vector2 foot, float scale, Vector2 size) =>
            Fit(new Vector2(foot.x, foot.y + PotLift * scale + size.y / 2f), size, MoveArea);

        public static Vector2 Fire(Vector2 foot, float scale, Vector2 size) =>
            Fit(new Vector2(foot.x, foot.y - FireDrop * scale - size.y / 2f), size, MoveArea);

        static Vector2 Fit(Vector2 center, Vector2 size, Rect area) => new Vector2(
            Mathf.Clamp(center.x, area.xMin + size.x / 2f, area.xMax - size.x / 2f),
            Mathf.Clamp(center.y, area.yMin + size.y / 2f, area.yMax - size.y / 2f));
    }
}
