using UnityEngine;

namespace Hackathon26Win07.Result
{
    // 角丸をどの角に付けるか。Top は上の2つの角だけ（見出しの帯や札の上端の縞）、Bottom は下の2つの角だけ
    public enum RoundedCorners
    {
        All = 0,
        Top = 1,
        // 下の2つの角だけ（見出しの帯の下に敷く面）
        Bottom = 2
    }

    // 画像ファイルを使わず、角丸・輪郭の線・点線を実行時に作る。
    // 作った Texture2D・Sprite は呼び出し側（ResultView・PopFeedback）が破棄する。
    internal static class ScreenSprites
    {
        const string AssetName = "ResultView Generated";

        // 角丸の四角。9 分割（角の半径 = radius、Canvas の単位）で、Image の Sliced に使う。
        internal static Sprite RoundedRect(int radius, RoundedCorners corners)
        {
            int size = radius * 2 + 2;
            float half = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Distance(x + 0.5f - half, y + 0.5f - half, half, radius, corners);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f));
                }
            }
            return Slice(Build(size, size, pixels, TextureWrapMode.Clamp, FilterMode.Bilinear), radius);
        }

        // 角丸の四角の輪郭だけ（内側は透明）。フォーカスの枠に使う。radius は外側の半径。
        internal static Sprite Ring(int radius, int thickness)
        {
            int size = radius * 2 + 2;
            float half = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Distance(x + 0.5f - half, y + 0.5f - half, half, radius, RoundedCorners.All);
                    float outer = Mathf.Clamp01(0.5f - d);
                    float inner = Mathf.Clamp01(0.5f - (d + thickness));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(outer * (1f - inner) * 255f));
                }
            }
            return Slice(Build(size, size, pixels, TextureWrapMode.Clamp, FilterMode.Bilinear), radius);
        }

        // 点線の1周期（線 16 画素・間 16 画素）。横に繰り返して使う。
        internal static Texture2D Dashes() => Dashes(16, 16);

        // 点線の1周期（線 dash 画素・間 gap 画素）。線が先頭で、横に繰り返して使う。
        internal static Texture2D Dashes(int dash, int gap)
        {
            var pixels = new Color32[dash + gap];
            for (int x = 0; x < pixels.Length; x++)
                pixels[x] = new Color32(255, 255, 255, (byte)(x < dash ? 255 : 0));
            return Build(pixels.Length, 1, pixels, TextureWrapMode.Repeat, FilterMode.Bilinear);
        }

        // 楕円の面（白）。1 画素 = Canvas の 1 単位で、伸ばさずに使う。金具の輪と留め具に使う。
        internal static Sprite Oval(int width, int height)
        {
            var pixels = new Color32[width * height];
            float a = width * 0.5f, b = height * 0.5f;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = x + 0.5f - a, dy = y + 0.5f - b;
                    // 楕円の距離の近似（(f - 1) / |勾配|）。縁を 1 画素でなだらかにする
                    float f = Mathf.Sqrt(dx * dx / (a * a) + dy * dy / (b * b));
                    float gradient = f > 1e-4f ? Mathf.Sqrt(dx * dx / (a * a * a * a) + dy * dy / (b * b * b * b)) / f : 1f / Mathf.Min(a, b);
                    float d = (f - 1f) / gradient;
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f));
                }
            }
            var texture = Build(width, height, pixels, TextureWrapMode.Clamp, FilterMode.Bilinear);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = AssetName;
            return sprite;
        }

        // 中心からの符号付きの距離（箱の外が正）。r は角の半径で、Top のときは下半分、Bottom のときは上半分の角を丸めない。
        static float Distance(float cx, float cy, float half, int radius, RoundedCorners corners)
        {
            float r = corners == RoundedCorners.All || (corners == RoundedCorners.Top ? cy > 0f : cy < 0f) ? radius : 0f;
            float qx = Mathf.Abs(cx) - (half - r);
            float qy = Mathf.Abs(cy) - (half - r);
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static Sprite Slice(Texture2D texture, int border)
        {
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.name = AssetName;
            return sprite;
        }

        internal static Texture2D Build(int width, int height, Color32[] pixels, TextureWrapMode wrap, FilterMode filter)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = AssetName,
                wrapMode = wrap,
                filterMode = filter,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
