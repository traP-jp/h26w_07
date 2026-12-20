using UnityEngine;

namespace Hackathon26Win07.Start
{
    // ボタンの状態（Selectable の状態に当てる）。SPEC の「通常・選択中（Focus）・押下（Pressed）・無効（Disabled）」。
    internal enum CapsuleState { Normal, Focus, Pressed, Disabled }

    // カプセルの見た目の値。長さは Canvas の単位。影（Shadow・ShadowColor）は絵に含めず、別の部品が使う。
    internal readonly struct CapsuleLook
    {
        internal readonly Color32 From, To, Border, ShadowColor;
        internal readonly int BorderWidth, Shadow;
        // 縞の白の濃さ（0〜1）。
        internal readonly float Stripes;
        // 面・縞・文字の明るさの倍率（0〜1）。RGB にだけ掛け、透明度は変えず、白は混ぜない。枠と影の色には掛けない。
        internal readonly float Brightness;

        internal CapsuleLook(Color32 from, Color32 to, Color32 border, int borderWidth, Color32 shadowColor, int shadow, float stripes,
            float brightness = 1f)
        {
            From = from;
            To = to;
            Border = border;
            BorderWidth = borderWidth;
            ShadowColor = shadowColor;
            Shadow = shadow;
            Stripes = stripes;
            Brightness = brightness;
        }
    }

    // タイトルの背景と札の飾り。画像ファイルは使わず、単純な図形・模様を実行時に作る。
    // 作った Texture2D・Sprite は呼び出し側（StartView）が破棄する。
    internal static class TitleArt
    {
        const string AssetName = "StartView Generated";

        // Figma（1920×1080）から Canvas（3840×2160）への倍率。
        const int Unit = 2;
        // 縞は 26° 傾けた、幅 24・54 おき（横の間隔）の白。
        const float StripeDegrees = 26f;
        const float StripeWidth = 24f * Unit;
        const float StripePitch = 54f * Unit;
        // 外形の中心を、縞の左の縁から 14.5（Figma の値）進んだ所に置く（開始・設定のどちらの縞の並びにも合う）。
        const float StripePhase = 14.5f * Unit;

        // 押している間の明るさ（選択中の色の 85%、W86・W88）。
        internal const float PressedBrightness = 0.85f;
        static readonly Color32 Ink = new Color32(0x3A, 0x22, 0xA6, 255);

        // linear-gradient(120deg, #8C89D6 0%, #8C89D6 30%, #FFB9A6 75%, #FFB9A6 100%) を 1280×720 の箱に敷いたもの。
        internal static Texture2D Gradient()
        {
            const int w = 640, h = 360;
            const float boxW = 1280f, boxH = 720f;
            var start = new Color32(0x8C, 0x89, 0xD6, 255);
            var end = new Color32(0xFF, 0xB9, 0xA6, 255);
            float angle = 120f * Mathf.Deg2Rad;
            // CSS の角度は上から時計回り。画面の座標は下向きが正。
            var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
            float length = Mathf.Abs(boxW * direction.x) + Mathf.Abs(boxH * direction.y);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = (x + 0.5f) / w * boxW - boxW * 0.5f;
                    float py = (1f - (y + 0.5f) / h) * boxH - boxH * 0.5f;
                    float t = (px * direction.x + py * direction.y) / length + 0.5f;
                    float k = Mathf.Clamp01((t - 0.30f) / 0.45f);
                    pixels[y * w + x] = Color32.Lerp(start, end, k);
                }
            }
            return Build(w, h, pixels, TextureWrapMode.Clamp);
        }

        // 白（透明度 16%）の帯と透明の帯が 120 画素ずつ。縦に並べて繰り返す（1 周期 = 240 画素）。
        internal static Texture2D Stripes()
        {
            const int h = 240;
            var pixels = new Color32[h];
            for (int y = 0; y < h; y++)
                pixels[y] = y < h / 2 ? new Color32(255, 255, 255, 41) : new Color32(255, 255, 255, 0);
            return Build(1, h, pixels, TextureWrapMode.Repeat);
        }

        // 28px 間隔（Canvas では 84）で並ぶ白い水玉（透明度 30%、半径 3px）。
        internal static Texture2D Dots()
        {
            const int size = 84;
            const float solid = 9f, edge = 12f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0.3f * (1f - Mathf.Clamp01((d - solid) / (edge - solid)));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            return Build(size, size, pixels, TextureWrapMode.Repeat);
        }

        // 角丸の四角。9 分割（角の半径 = radius、Canvas の単位）で、Image の Sliced に使う。
        internal static Sprite RoundedRect(int radius)
        {
            int size = radius * 2 + 2;
            float half = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float distance = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - distance) * 255f));
                }
            }
            var texture = Build(size, size, pixels, TextureWrapMode.Clamp);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            sprite.name = AssetName;
            return sprite;
        }

        // 足元の影の楕円。横長に引き伸ばして使う。
        internal static Sprite Ellipse()
        {
            const int w = 512, h = 68;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f - w * 0.5f) / (w * 0.5f);
                    float ny = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01((1f - d) * 34f) * 255f));
                }
            }
            var texture = Build(w, h, pixels, TextureWrapMode.Clamp);
            var sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = AssetName;
            return sprite;
        }

        // タイトルのボタン。配色と押下時の明るさは角丸長方形とカプセルで共通。
        // 値は Figma（1920×1080）の2倍（Canvas の基準は 3840×2160）。呼び出し側の大きさ（width・height）も Canvas の単位で渡す。
        // 横のグラデーションと斜めの縞は 9 分割で伸ばすと崩れるので、大きさごとに実際の大きさで作る。
        // 絵は外形（枠を含む）ちょうどの大きさで、影は含まない。影は状態で伸び縮みするので、別の部品にする（StartView.DrawButton）。
        internal static Sprite ButtonFace(int width, int height, int radius, CapsuleState state)
        {
            var look = Look(state);
            bool rounded = radius < height / 2;
            float cos = Mathf.Cos(StripeDegrees * Mathf.Deg2Rad), sin = Mathf.Sin(StripeDegrees * Mathf.Deg2Rad);
            // 縞は外形の中心を基準に並べる。外形の中心では、縞の左の縁から StripePhase だけ進んだ所に当たる。
            float centerX = width * 0.5f, centerY = height * 0.5f;
            float pitch = StripePitch * cos;
            var bleed = Rgb(look.Border);
            var pixels = new Color32[width * height];
            for (int top = 0; top < height; top++)
            {
                float py = top + 0.5f;
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f;
                    float r = bleed.r, g = bleed.g, b = bleed.b, a = 0f;
                    float body = Distance(px, py, width, height, radius);
                    Over(ref r, ref g, ref b, ref a, Rgb(look.Border), Coverage(body));
                    float inner = Coverage(body + look.BorderWidth);
                    if (inner > 0f)
                    {
                        var fill = Color.Lerp(Rgb(look.From), Rgb(look.To), Mathf.Clamp01(px / width));
                        // 練習付きタイトルの角丸ボタンは、左上の縞を中央へ向けて薄くする。
                        if (rounded && state != CapsuleState.Disabled)
                            fill = Color.Lerp(fill, new Color(.65f, .64f, .81f), .19f);
                        if (look.Stripes > 0f)
                        {
                            float s = cos * (px - centerX) + sin * (py - centerY) + StripePhase;
                            float m = s - pitch * Mathf.Floor(s / pitch);
                            float inside = m < StripeWidth ? Mathf.Min(m, StripeWidth - m) : -Mathf.Min(m - StripeWidth, pitch - m);
                            float white = look.Stripes * Coverage(-inside);
                            if (rounded) white *= Mathf.Clamp01(1.3f - px / width - py / height);
                            fill = Color.Lerp(fill, Color.white, white);
                        }
                        // 縞を重ねた後の色を暗くする（縞だけ薄くしたり、白を混ぜたりしない）。
                        fill = new Color(fill.r * look.Brightness, fill.g * look.Brightness, fill.b * look.Brightness, 1f);
                        Over(ref r, ref g, ref b, ref a, fill, inner);
                    }
                    pixels[(height - 1 - top) * width + x] = new Color32(Byte(r), Byte(g), Byte(b), Byte(a));
                }
            }
            var texture = Build(width, height, pixels, TextureWrapMode.Clamp, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = AssetName;
            return sprite;
        }

        // ボタンの文字の色。ふだんは紺で、押している間はその 85%。
        internal static Color LabelColor(CapsuleState state)
        {
            float brightness = Look(state).Brightness;
            return new Color(Ink.r / 255f * brightness, Ink.g / 255f * brightness, Ink.b / 255f * brightness, 1f);
        }

        internal static CapsuleLook Look(CapsuleState state)
        {
            var ink = Ink;
            switch (state)
            {
                case CapsuleState.Focus:
                    // 枠はふだんのまま。選択中は、明るい面と、持ち上がり・呼吸（TitleButtonMotion）で示す。
                    return new CapsuleLook(new Color32(0xFF, 0xD8, 0xA8, 255), new Color32(0xFF, 0x9E, 0xB8, 255),
                        ink, 6 * Unit, ink, 12 * Unit, 0.28f);
                case CapsuleState.Pressed:
                {
                    // 選択中の面と縞（同じ濃さ）を 85% の明るさにする。マウスで押すときは必ず先に載る（選択中になる）ため、
                    // ホバーや選択の有無によらず押した色は1つ。枠・影の色はふだんのまま、影の幅だけ縮む。
                    var focus = Look(CapsuleState.Focus);
                    return new CapsuleLook(focus.From, focus.To, ink, 6 * Unit, ink, 2 * Unit, focus.Stripes, PressedBrightness);
                }
                case CapsuleState.Disabled:
                    return new CapsuleLook(new Color32(0xEA, 0xE7, 0xF4, 255), new Color32(0xEA, 0xE7, 0xF4, 255),
                        new Color32(0xA1, 0x9B, 0xC4, 255), 5 * Unit, ink, 0, 0f);
                default:
                    return new CapsuleLook(new Color32(0xFF, 0xCA, 0x96, 255), new Color32(0xF9, 0x9B, 0xB3, 255),
                        ink, 6 * Unit, ink, 8 * Unit, 0.22f);
            }
        }

        // 角丸長方形までの符号付き距離。半径を高さの半分にすると従来のカプセルになる。
        static float Distance(float px, float py, float width, float height, float radius)
        {
            float dx = px - Mathf.Clamp(px, radius, width - radius);
            float dy = py - Mathf.Clamp(py, radius, height - radius);
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        // 距離（画素）から、縁の1画素ぶんの滑らかな覆い。
        static float Coverage(float distance) => Mathf.Clamp01(0.5f - distance);

        static Color Rgb(Color32 color) => new Color(color.r / 255f, color.g / 255f, color.b / 255f, 1f);

        static byte Byte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        // 通常の重ね合わせ（ストレートアルファ）。下が透明のときは、上の色だけが残る。
        static void Over(ref float r, ref float g, ref float b, ref float a, Color source, float alpha)
        {
            float outAlpha = alpha + a * (1f - alpha);
            if (outAlpha <= 0f) return;
            float keep = a * (1f - alpha);
            r = (source.r * alpha + r * keep) / outAlpha;
            g = (source.g * alpha + g * keep) / outAlpha;
            b = (source.b * alpha + b * keep) / outAlpha;
            a = outAlpha;
        }

        static Texture2D Build(int width, int height, Color32[] pixels, TextureWrapMode wrap, bool detailed = false)
        {
            // detailed: 画面が小さいときに縞や枠がちらつかないよう縮小用の画像を持ち、試験で画素を読めるよう読み取りも許す。
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, detailed, false)
            {
                name = AssetName,
                wrapMode = wrap,
                filterMode = detailed ? FilterMode.Trilinear : FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(detailed, !detailed);
            return texture;
        }
    }
}
