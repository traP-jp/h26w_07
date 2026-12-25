using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 停止メニューの見え方（ボタンの状態）。Figma の components にある4つ。v3（W84）は ふだん と 選択中だけ描かれている。
    internal enum PauseButtonLook
    {
        Normal = 0,
        Selected = 1,
        Pressed = 2,
        Disabled = 3
    }

    // 停止メニューの絵（W74・W84、#218）を、画像ファイルを使わず実行時に作る。停止メニュー専用で、ほかの Package の絵は使わない。
    // 値は Figma「停止メニュー v3」の dump（1920×1080）の2倍。Canvas の参照解像度が 3840×2160 なので、1画素が Canvas の1になる。
    // 作った Texture2D・Sprite は呼び出し側（PauseMenuView）が破棄する。
    internal static class PauseMenuArt
    {
        const string AssetName = "PauseMenu Generated";

        // ---- パネル：白の面、#3A22A6 の枠 6px（外形は変えず内側へ）、右下へ 10px の影（v2 と同じ） ----
        internal const int PanelRadius = 56;
        internal const int PanelBorder = 12;
        internal const int PanelShadow = 20;
        // 角の丸み 56 と影 20 が、切り分けの角の中に収まる大きさ。影の丸い角が伸びる所にかからない
        internal const int PanelSlice = PanelRadius + PanelShadow;
        // 伸ばす中央の大きさ。縦横どちらも同じ面と直線だけが並ぶ
        const int PanelCenter = 8;

        // ---- 見出しの帯：#6564BD。上の左右の角だけ、パネルの枠の内側に沿って丸める（Figma の帯は角が四角） ----
        // 枠の内側の角の半径 = パネルの角 56 − 枠 12 = 44（Canvas）。下の角は四角のまま
        internal const int HeaderRadius = PanelRadius - PanelBorder;
        // 伸ばす中央の大きさ。縦横どちらも同じ面だけが並ぶ
        const int HeaderCenter = 8;

        // ---- ボタン：幅 592 のカプセル。影は動かすので、本体の絵とは別の絵にする（W85b） ----
        internal const int ButtonWidth = 1184;
        // 押している間の明るさ（選択中の色の 85%、W86・W88）。RGB にだけ掛け、透明度は変えず、白は混ぜない
        const float PressedBrightness = 0.85f;

        // 縞：幅 52、96 おき、38° 傾けた11本、長さ 560。dump の縞の左上の角を軸に回してあるので、その角を原点にして並べる
        const int StripeCount = 11;
        const float StripeWidth = 52f;
        const float StripeLength = 560f;
        const float StripePitch = 96f;
        const float StripeOriginX = 128f;
        // 縞の原点は、ボタンの縦の中心より 133 上（dump の3つのボタンの平均）。Canvas では 266
        const float StripeOriginAboveCenter = 266f;
        const float StripeAngle = 38f * Mathf.Deg2Rad;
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
            // 面と縞に掛ける明るさ
            public float Brightness = 1f;
            public Color Border;
            public int BorderWidth;
        }

        internal static Color Dimmed(Color color) =>
            new Color(color.r * PressedBrightness, color.g * PressedBrightness, color.b * PressedBrightness, color.a);

        // 枠は #3A22A6 の 14（Figma の 7）。押下は選択中の面と縞を暗くしたもの。無効は v3 に描かれていないので、今までの値を残す
        static ButtonStyle StyleOf(PauseButtonLook look)
        {
            switch (look)
            {
                case PauseButtonLook.Selected:
                case PauseButtonLook.Pressed:
                    return new ButtonStyle
                    {
                        Left = Rgb(0xFF, 0xD8, 0xA8), Right = Rgb(0xFF, 0x9E, 0xB8), Stripe = 0.28f,
                        Brightness = look == PauseButtonLook.Pressed ? PressedBrightness : 1f,
                        Border = Ink, BorderWidth = 14
                    };
                case PauseButtonLook.Disabled:
                    return new ButtonStyle
                    {
                        Left = Rgb(0xEA, 0xE7, 0xF4), Right = Rgb(0xEA, 0xE7, 0xF4), Stripe = 0f,
                        Border = Rgb(0xA1, 0x9B, 0xC4), BorderWidth = 10
                    };
                default:
                    return new ButtonStyle
                    {
                        Left = Rgb(0xFF, 0xCA, 0x96), Right = Rgb(0xF9, 0x9B, 0xB3), Stripe = 0.14f,
                        Border = Ink, BorderWidth = 14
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

        // 見出しの帯。Image の Sliced（境目は四方とも HeaderRadius）で使う。上の左右の角だけ丸く、下の角は四角
        internal static Sprite HeaderBand()
        {
            int size = HeaderRadius * 2 + HeaderCenter;
            var color = Rgb(0x65, 0x64, 0xBD);
            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                for (int col = 0; col < size; col++)
                {
                    float px = col + 0.5f;
                    float py = row + 0.5f;
                    // 上半分の角だけ丸め、下半分は半径 0（四角）にする
                    float radius = py < size * 0.5f ? HeaderRadius : 0f;
                    float alpha = Coverage(RoundedBox(px, py, 0f, 0f, size, size, radius));
                    pixels[(size - 1 - row) * size + col] = Over(color, alpha, color, 0f, color);
                }
            }
            var border = new Vector4(HeaderRadius, HeaderRadius, HeaderRadius, HeaderRadius);
            return ToSprite(Build(size, size, pixels), border);
        }

        // 高さ height（Canvas の単位）のカプセルのボタン1つぶんの本体（面・縞・枠）。絵の大きさは ButtonWidth × height
        internal static Sprite Button(int height, PauseButtonLook look)
        {
            var style = StyleOf(look);
            int width = ButtonWidth;
            float radius = height * 0.5f;
            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                for (int col = 0; col < width; col++)
                {
                    float px = col + 0.5f;
                    float py = row + 0.5f;
                    float outer = RoundedBox(px, py, 0f, 0f, width, height, radius);
                    float bodyAlpha = Coverage(outer);
                    // 枠は外形の内側へ BorderWidth だけ。カプセルを内側へ削った形も、半径の違うカプセルになる
                    float borderMix = 1f - Coverage(outer + style.BorderWidth);
                    // 面のグラデーションは本体の幅で決める
                    var face = Color.Lerp(style.Left, style.Right, Mathf.Clamp01(px / width));
                    // 縞は面の上だけ（枠は上から塗り、外は透明）なので、見える画素だけ計算する
                    if (style.Stripe > 0f && bodyAlpha > 0f && borderMix < 1f)
                        face = Color.Lerp(face, White, style.Stripe * StripeCoverage(px, py, height));
                    if (style.Brightness < 1f) face = Dimmed(face);
                    var bodyColor = Color.Lerp(face, style.Border, borderMix);
                    pixels[(height - 1 - row) * width + col] = Over(bodyColor, bodyAlpha, style.Border, 0f, style.Border);
                }
            }
            return ToSprite(Build(width, height, pixels), Vector4.zero);
        }

        // ボタンの影。本体と同じカプセルを #3A22A6 で塗る（ぼかさない）。右下へのずらしは PauseButtonMotion が位置で決める
        internal static Sprite ButtonShadow(int height)
        {
            var pixels = new Color32[ButtonWidth * height];
            for (int row = 0; row < height; row++)
            {
                for (int col = 0; col < ButtonWidth; col++)
                {
                    float alpha = Coverage(RoundedBox(col + 0.5f, row + 0.5f, 0f, 0f, ButtonWidth, height, height * 0.5f));
                    pixels[(height - 1 - row) * ButtonWidth + col] = Over(Ink, alpha, Ink, 0f, Ink);
                }
            }
            return ToSprite(Build(ButtonWidth, height, pixels), Vector4.zero);
        }

        // 縞の覆う割合（0〜1）。縞 i は、原点 O + (i×ピッチ, 0) を左上の角にして 38° 回した 幅×長さ の長方形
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
