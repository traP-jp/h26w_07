using UnityEngine;

namespace Hackathon26Win07.Result
{
    // 結果画面の背景と飾り。画像ファイルは使わず、単純な図形・模様を実行時に作る（寸法は 3840×2160 の Canvas の単位）。
    // 作った Texture2D・Sprite は呼び出し側（ResultView）が破棄する。
    internal static class ResultArt
    {
        static readonly Color32 Pale = new Color32(0xFF, 0xDE, 0xD6, 255);

        // 背景の紙。linear-gradient(140deg, #fff2bf, #fffdf0 56%, 桃) を、画面と同じ縦横比の箱に敷いたもの。
        internal static Texture2D Paper()
        {
            const int w = 384, h = 216;
            const float boxW = 3840f, boxH = 2160f;
            var first = new Color32(0xFF, 0xF2, 0xBF, 255);
            var middle = new Color32(0xFF, 0xFD, 0xF0, 255);
            float angle = 140f * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            float length = Mathf.Abs(boxW * direction.x) + Mathf.Abs(boxH * direction.y);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = (x + 0.5f) / w * boxW - boxW * 0.5f;
                    float py = (y + 0.5f) / h * boxH - boxH * 0.5f;
                    float t = Mathf.Clamp01((px * direction.x + py * direction.y) / length + 0.5f);
                    pixels[y * w + x] = t < 0.56f
                        ? Color32.Lerp(first, middle, t / 0.56f)
                        : Color32.Lerp(middle, Pale, (t - 0.56f) / 0.44f);
                }
            }
            return ScreenSprites.Build(w, h, pixels, TextureWrapMode.Clamp, FilterMode.Bilinear);
        }

        // 薄い点の1マス。108 間隔（Figma の 54 の 2 倍）で並べる。半径 4（直径 4 の 2 倍の 8）
        internal const float DotPitch = 108f;

        internal static Texture2D Dots()
        {
            const int size = 64;
            const float radius = 4f / DotPitch * size;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0.533f * Mathf.Clamp01(radius + 0.5f - d);
                    pixels[y * size + x] = new Color32(0xFF, 0xBD, 0xAB, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            return ScreenSprites.Build(size, size, pixels, TextureWrapMode.Repeat, FilterMode.Bilinear);
        }

        // 日よけの縞の1周期（桃 #FF95A4 と白 #FFFDF7、153.6 ずつ）。横に繰り返す
        internal const int AwningWidth = 256;

        internal static Texture2D Awning() =>
            ScreenSprites.Build(AwningWidth, 1, AwningPixels(), TextureWrapMode.Repeat, FilterMode.Bilinear);

        internal static Color32[] AwningPixels()
        {
            var pixels = new Color32[AwningWidth];
            for (int x = 0; x < pixels.Length; x++)
                pixels[x] = x < AwningWidth / 2 ? new Color32(0xFF, 0x95, 0xA4, 255) : new Color32(0xFF, 0xFD, 0xF7, 255);
            return pixels;
        }

        // 市松の1周期（2×2 マス。1マス 96）。くっきり出すので補間しない
        internal static Texture2D Checker() => ScreenSprites.Build(2, 2, CheckerPixels(), TextureWrapMode.Repeat, FilterMode.Point);

        // 左下から右へ、下の段・上の段の順。上の段は #FFFAF1 から、下の段は #FFDED6 から
        internal static Color32[] CheckerPixels()
        {
            var tile = new Color32(0xFF, 0xFA, 0xF1, 255);
            return new[] { Pale, tile, tile, Pale };
        }

        // 白い5つ角の星（紙吹雪の紙片）。Image の大きさに合わせて伸ばして使う。作った Texture2D・Sprite は呼び出し側が破棄する。
        // 先端を上にして、中心から外の角（半径 R）と内の角（半径 R/2）を結んだ辺からの距離で縁をなだらかにする。
        internal static Sprite Star(int size)
        {
            float outer = size / 2f - 1f;
            float inner = outer / 2f;
            // 外の角 A と、36° 回した内の角 B を結ぶ辺の向き（正規化）
            var a = new Vector2(0f, outer);
            var b = new Vector2(inner * Mathf.Sin(36f * Mathf.Deg2Rad), inner * Mathf.Cos(36f * Mathf.Deg2Rad));
            var edge = (b - a).normalized;
            var pixels = new Color32[size * size];
            float center = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - center, dy = y + 0.5f - center;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    // 上を 0 とする角度を 72° ごとに折りたたみ、-36°〜36° の絶対値にする
                    float angle = Mathf.Atan2(dx, dy);
                    const float Slice = 72f * Mathf.Deg2Rad;
                    angle = Mathf.Abs(angle - Mathf.Round(angle / Slice) * Slice);
                    float px = distance * Mathf.Sin(angle), py = distance * Mathf.Cos(angle);
                    float s = edge.x * (py - outer) - edge.y * px;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - s) * 255f));
                }
            }
            var texture = ScreenSprites.Build(size, size, pixels, TextureWrapMode.Clamp, FilterMode.Bilinear);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name;
            return sprite;
        }
    }
}
