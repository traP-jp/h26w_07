using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 停止メニューの見え方（ボタンの状態）。Figma「v2 カプセル統一」の components にある4つ。
    internal enum PauseButtonLook
    {
        Normal = 0,
        Selected = 1,
        Pressed = 2,
        Disabled = 3
    }

    // 停止メニューの絵（W74、#218）を、画像ファイルを使わず実行時に作る。停止メニュー専用で、ほかの Package の絵は使わない。
    // 値は Figma の dump（1920×1080）の2倍。Canvas の参照解像度が 3840×2160 なので、1画素が Canvas の1になる。
    // 作った Texture2D・Sprite は呼び出し側（PauseMenuView）が破棄する。
    internal static class PauseMenuArt
    {
        const string AssetName = "PauseMenu Generated";

        // ---- パネル：白の面、#3A22A6 の枠 6px（外形は変えず内側へ）、右下へ 10px の影 ----
        internal const int PanelRadius = 56;
        internal const int PanelBorder = 12;
        internal const int PanelShadow = 20;
        // 角の丸み 56 と影 20 が、切り分けの角の中に収まる大きさ。影の丸い角が伸びる所にかからない
        internal const int PanelSlice = PanelRadius + PanelShadow;
        // 伸ばす中央の大きさ。縦横どちらも同じ面と直線だけが並ぶ
        const int PanelCenter = 8;

        // ---- ボタン：幅 592 のカプセル。絵は影の置き場（下へ 20）を含む ----
        internal const int ButtonWidth = 1184;
        internal const int ButtonShadowRoom = 20;

        // 縞：幅 24、54 おき、26° 傾けた12本。dump の縞の左上の角を軸に回してあるので、その角を原点にして並べる
        const int StripeCount = 12;
        const float StripeWidth = 48f;
        const float StripeLength = 632f;
        const float StripePitch = 108f;
        const float StripeOriginX = 158.8f;
        // 縞の原点は、ボタンの縦の中心より 171 上（dump の3つのボタンの平均）
        const float StripeOriginAboveCenter = 342f;
        const float StripeAngle = 26f * Mathf.Deg2Rad;
        static readonly float StripeCos = Mathf.Cos(StripeAngle);
        static readonly float StripeSin = Mathf.Sin(StripeAngle);

        static readonly Color Ink = Rgb(0x3A, 0x22, 0xA6);
        static readonly Color White = Rgb(255, 255, 255);

        sealed class ButtonStyle
        {
            public Color Left;
            public Color Right;
            // 白い縞の濃さ。0 なら縞なし
            public float Stripe;
            public Color Border;
            public int BorderWidth;
            // 真下へずらす影の長さ。0 なら影なし
            public int Shadow;
        }

        static ButtonStyle StyleOf(PauseButtonLook look)
        {
            switch (look)
            {
                case PauseButtonLook.Selected:
                    return new ButtonStyle
                    {
                        Left = Rgb(0xFF, 0xD8, 0xAA), Right = Rgb(0xFF, 0xA8, 0xBF), Stripe = 0.28f,
                        Border = Rgb(0x00, 0x9D, 0xAB), BorderWidth = 14, Shadow = 20
                    };
                case PauseButtonLook.Pressed:
                    return new ButtonStyle
                    {
                        Left = Rgb(0xF0, 0xB5, 0x7D), Right = Rgb(0xE8, 0x82, 0x9C), Stripe = 0.14f,
                        Border = Ink, BorderWidth = 12, Shadow = 4
                    };
                case PauseButtonLook.Disabled:
                    return new ButtonStyle
                    {
                        Left = Rgb(0xEA, 0xE7, 0xF4), Right = Rgb(0xEA, 0xE7, 0xF4), Stripe = 0f,
                        Border = Rgb(0xA1, 0x9B, 0xC4), BorderWidth = 10, Shadow = 0
                    };
                default:
                    return new ButtonStyle
                    {
                        Left = Rgb(0xFF, 0xCA, 0x96), Right = Rgb(0xF9, 0x9B, 0xB3), Stripe = 0.22f,
                        Border = Ink, BorderWidth = 12, Shadow = 16
                    };
            }
        }

        // パネルの枠と影。Image の Sliced（境目は四方とも PanelSlice）で使う。
        // 絵の大きさは (PanelSlice×2 + 中央) の正方形で、パネル本体は左上の (大きさ − 影) 四方、影はそれを右下へ影の長さだけずらした形。
        internal static Sprite Panel()
        {
            int size = PanelSlice * 2 + PanelCenter;
            int body = size - PanelShadow;
            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                for (int col = 0; col < size; col++)
                {
                    float px = col + 0.5f;
                    float py = row + 0.5f;
                    float outer = RoundedBox(px, py, 0f, 0f, body, body, PanelRadius);
                    float panelAlpha = Coverage(outer);
                    float borderMix = 1f - Coverage(outer + PanelBorder);
                    var face = Color.Lerp(White, Ink, borderMix);
                    float shadowAlpha = Coverage(RoundedBox(px, py, PanelShadow, PanelShadow, body, body, PanelRadius));
                    pixels[(size - 1 - row) * size + col] = Over(face, panelAlpha, Ink, shadowAlpha, Ink);
                }
            }
            var border = new Vector4(PanelSlice, PanelSlice, PanelSlice, PanelSlice);
            return ToSprite(Build(size, size, pixels), border);
        }

        // 高さ height（Canvas の単位）のカプセルのボタン1つぶん。幅は ButtonWidth、高さは影の置き場を足した height + ButtonShadowRoom。
        // 上の height が本体（面・縞・枠）で、その下へ影が出る。
        internal static Sprite Button(int height, PauseButtonLook look)
        {
            var style = StyleOf(look);
            int width = ButtonWidth;
            int total = height + ButtonShadowRoom;
            float radius = height * 0.5f;
            var pixels = new Color32[width * total];
            for (int row = 0; row < total; row++)
            {
                for (int col = 0; col < width; col++)
                {
                    float px = col + 0.5f;
                    float py = row + 0.5f;
                    float outer = RoundedBox(px, py, 0f, 0f, width, height, radius);
                    float bodyAlpha = Coverage(outer);
                    // 枠は外形の内側へ BorderWidth だけ。カプセルを内側へ削った形も、半径の違うカプセルになる
                    float borderMix = 1f - Coverage(outer + style.BorderWidth);
                    var face = Color.Lerp(style.Left, style.Right, px / width);
                    // 縞は面の上だけ（枠は上から塗り、外は透明）なので、見える画素だけ計算する
                    if (style.Stripe > 0f && bodyAlpha > 0f && borderMix < 1f)
                        face = Color.Lerp(face, White, style.Stripe * StripeCoverage(px, py, height));
                    var body = Color.Lerp(face, style.Border, borderMix);
                    float shadowAlpha = style.Shadow > 0
                        ? Coverage(RoundedBox(px, py - style.Shadow, 0f, 0f, width, height, radius))
                        : 0f;
                    pixels[(total - 1 - row) * width + col] = Over(body, bodyAlpha, Ink, shadowAlpha, style.Border);
                }
            }
            return ToSprite(Build(width, total, pixels), Vector4.zero);
        }

        // 縞の覆う割合（0〜1）。縞 i は、原点 O + (i×ピッチ, 0) を左上の角にして 26° 回した 幅×長さ の長方形
        static float StripeCoverage(float px, float py, int height)
        {
            float cos = StripeCos;
            float sin = StripeSin;
            float dx = px - StripeOriginX;
            float dy = py - (height * 0.5f - StripeOriginAboveCenter);
            // 縞の幅の向き(s)と長さの向き(t)。i 番目の縞は s が i×ピッチ×cos だけ、t が i×ピッチ×sin だけ手前にずれる
            float s = dx * cos + dy * sin;
            float t = -dx * sin + dy * cos;
            float period = StripePitch * cos;
            int first = Mathf.FloorToInt(s / period);
            float coverage = 0f;
            for (int i = first - 1; i <= first + 1; i++)
            {
                if (i < 0 || i >= StripeCount) continue;
                float along = t + i * StripePitch * sin;
                if (along < 0f || along > StripeLength) continue;
                float across = s - i * period;
                // 幅の向きの両端から 0.5 画素ぶんだけなだらかにして、縁のぎざぎざを消す
                float edge = Mathf.Min(Mathf.Clamp01(across + 0.5f), Mathf.Clamp01(StripeWidth - across + 0.5f));
                if (edge > coverage) coverage = edge;
            }
            return coverage;
        }

        // 角丸の長方形までの符号付きの距離（外が正）。左上が (left, top)、y は下向き。radius が高さの半分ならカプセル
        static float RoundedBox(float px, float py, float left, float top, float width, float height, float radius)
        {
            float halfWidth = width * 0.5f;
            float halfHeight = height * 0.5f;
            float qx = Mathf.Abs(px - (left + halfWidth)) - (halfWidth - radius);
            float qy = Mathf.Abs(py - (top + halfHeight)) - (halfHeight - radius);
            float outsideX = Mathf.Max(qx, 0f);
            float outsideY = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        // 画素の中心での距離から、その画素のうち形が覆う割合を出す
        static float Coverage(float distance) => Mathf.Clamp01(0.5f - distance);

        // 上の面 top（不透明度 topAlpha）の下に、影 under（不透明度 underAlpha）を敷く。
        // 透明な画素の色は、縁のにじみ（Bilinear）が目立たないよう fallback にそろえる
        static Color32 Over(Color top, float topAlpha, Color under, float underAlpha, Color fallback)
        {
            float alpha = topAlpha + underAlpha * (1f - topAlpha);
            if (alpha <= 0f) return new Color32(To8(fallback.r), To8(fallback.g), To8(fallback.b), 0);
            float underWeight = underAlpha * (1f - topAlpha);
            float r = (top.r * topAlpha + under.r * underWeight) / alpha;
            float g = (top.g * topAlpha + under.g * underWeight) / alpha;
            float b = (top.b * topAlpha + under.b * underWeight) / alpha;
            return new Color32(To8(r), To8(g), To8(b), To8(alpha));
        }

        static byte To8(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

        static Texture2D Build(int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = AssetName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        // 1画素が Canvas の1になる（Canvas の Reference Pixels Per Unit と同じ 100）
        static Sprite ToSprite(Texture2D texture, Vector4 border)
        {
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
            sprite.name = AssetName;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
