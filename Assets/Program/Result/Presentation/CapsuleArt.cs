using UnityEngine;

namespace Hackathon26Win07.Result
{
    // 押せるものの状態。優先は 押せない > 押している > 選択中（キーボード・つまみ・ホバーとも同じ）> 通常
    internal enum CapsuleState
    {
        Normal,
        Focus,
        Pressed,
        Disabled
    }

    // 通常のカプセルの状態ごとの見た目（Figma「v2 カプセル統一」の components）。長さは 3840×2160 の Canvas の単位（Figma の 2 倍）。
    // 枠は外形を変えずに内側へ描く。影は真下で、ぼかさない。
    internal readonly struct CapsuleStyle
    {
        // 面の横のグラデーション（左 → 右）。無効は2色が同じ
        internal readonly Color FaceStart;
        internal readonly Color FaceEnd;
        // 斜めの縞の濃さ（白の不透明度）。0 なら縞を出さない
        internal readonly float StripeAlpha;
        internal readonly Color Border;
        internal readonly int BorderWidth;
        // 影の下へのずれ。0 なら影を出さない
        internal readonly int ShadowOffset;
        internal readonly Color Label;
        // 縞の白の明るさ（0〜1）。ふだんは 1（白）で、押している間は面と同じ割合で暗くする（濃さ StripeAlpha は変えない）
        internal readonly float StripeBrightness;

        internal CapsuleStyle(Color faceStart, Color faceEnd, float stripeAlpha, Color border, int borderWidth, int shadowOffset, Color label,
            float stripeBrightness = 1f)
        {
            FaceStart = faceStart;
            FaceEnd = faceEnd;
            StripeAlpha = stripeAlpha;
            Border = border;
            BorderWidth = borderWidth;
            ShadowOffset = shadowOffset;
            Label = label;
            StripeBrightness = stripeBrightness;
        }
    }

    // 通常のカプセルのボタン（タイトルへ戻る）の絵。面・影・枠は角丸の絵を伸ばして作り、斜めの縞は実際の大きさで作る
    // （縞を 9 分割で伸ばすと傾きが崩れるため）。作った Texture2D・Sprite は呼び出し側（PopFeedback）が破棄する。
    internal static class CapsuleArt
    {
        // 見本（結果の「タイトルへ戻る」）の大きさ 597×106 の 2 倍
        internal const int Width = 1194;
        internal const int Height = 212;
        // 角の半径 = 高さ ÷ 2
        internal const int Radius = Height / 2;

        // 縞：幅 24、54 おき、26° 傾ける（Figma の 2 倍で 48・108）。12 本
        internal const float StripeWidth = 48f;
        internal const float StripePitch = 108f;
        internal const float StripeAngle = 26f;
        internal const int StripeCount = 12;
        // 1 本目の縞の左上の角（ボタンの左上から）。この角を中心に傾ける
        internal static readonly Vector2 StripeOrigin = new Vector2(156.4f, -236.6f);

        // 押している間の明るさ（選択中の色の 85%、W86・W88）。RGB にだけ掛け、透明度は変えず、白は混ぜない
        internal const float PressedBrightness = 0.85f;

        static readonly Color Ink = new Color32(0x3A, 0x22, 0xA6, 255);
        static readonly Color Gray = new Color32(0xA1, 0x9B, 0xC4, 255);
        static readonly Color DisabledFace = new Color32(0xEA, 0xE7, 0xF4, 255);
        static readonly Color DisabledLabel = new Color32(0x91, 0x8B, 0xB5, 255);
        internal static readonly Color Shadow = Ink;

        internal static CapsuleStyle StyleOf(CapsuleState state)
        {
            switch (state)
            {
                case CapsuleState.Focus:
                    // 枠は通常のまま。選択中は、明るい面と、持ち上がり・呼吸（PopFeedback）で示す
                    return new CapsuleStyle(Hex(0xFF, 0xD8, 0xA8), Hex(0xFF, 0x9E, 0xB8), 0.28f, Ink, 12, 24, Ink);
                case CapsuleState.Pressed:
                {
                    // 選択中の面・縞（同じ濃さ）・文字を 85% の明るさにする。枠はふだんのまま、影の幅だけ 4 に縮む。
                    // マウスで押すときは必ず先に載る（選択中になる）ため、ホバーや選択の有無によらず押した色は1つ
                    var focus = StyleOf(CapsuleState.Focus);
                    return new CapsuleStyle(Dim(focus.FaceStart), Dim(focus.FaceEnd), focus.StripeAlpha, Ink, 12, 4, Dim(focus.Label),
                        PressedBrightness);
                }
                case CapsuleState.Disabled:
                    return new CapsuleStyle(DisabledFace, DisabledFace, 0f, Gray, 10, 0, DisabledLabel);
                default:
                    return new CapsuleStyle(Hex(0xFF, 0xCA, 0x96), Hex(0xF9, 0x9B, 0xB3), 0.22f, Ink, 12, 16, Ink);
            }
        }

        static Color Hex(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        static Color Dim(Color color) =>
            new Color(color.r * PressedBrightness, color.g * PressedBrightness, color.b * PressedBrightness, color.a);

        // 縞（白）。外形のカプセルで切り取ってあり、色の濃さは Image の color の不透明度で決める
        internal static Texture2D Stripes() => Stripes(Width, Height);

        internal static Texture2D Stripes(int width, int height) =>
            ScreenSprites.Build(width, height, StripePixels(width, height), TextureWrapMode.Clamp, FilterMode.Bilinear);

        // 画像の行は下から数える（Texture2D と同じ並び）
        internal static Color32[] StripePixels(int width, int height)
        {
            float angle = StripeAngle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            float pitch = StripePitch * cos;
            float radius = height * 0.5f;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                // 画像の行は下から数える。縞の座標は上から下へ
                float down = height - (y + 0.5f);
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f;
                    // 縞の幅に垂直な向きの座標。0 が 1 本目の縞の左の縁、pitch ごとに次の縞
                    float t = cos * (px - StripeOrigin.x) + sin * (down - StripeOrigin.y);
                    int index = Mathf.RoundToInt((t - StripeWidth * 0.5f) / pitch);
                    float coverage = 0f;
                    if (index >= 0 && index < StripeCount)
                    {
                        float local = t - index * pitch;
                        coverage = Mathf.Clamp01(Mathf.Min(local, StripeWidth - local) + 0.5f);
                    }
                    if (coverage > 0f)
                        coverage *= Mathf.Clamp01(0.5f - CapsuleDistance(px - width * 0.5f, down - height * 0.5f, width * 0.5f, radius));
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
                }
            }
            return pixels;
        }

        // 中心からの符号付きの距離（カプセルの外が正）。halfWidth は幅の半分、radius は高さの半分
        static float CapsuleDistance(float cx, float cy, float halfWidth, float radius)
        {
            float qx = Mathf.Abs(cx) - (halfWidth - radius);
            float qy = Mathf.Abs(cy);
            return (qx > 0f ? Mathf.Sqrt(qx * qx + qy * qy) : qy) - radius;
        }
    }
}
