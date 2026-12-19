using UnityEngine;

namespace Hackathon26Win07.Start
{
    // タイトルの背景と札の飾り。画像ファイルは使わず、単純な図形・模様を実行時に作る。
    // 作った Texture2D・Sprite は呼び出し側（StartView）が破棄する。
    internal static class TitleArt
    {
        const string AssetName = "StartView Generated";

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

        static Texture2D Build(int width, int height, Color32[] pixels, TextureWrapMode wrap)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = AssetName,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
