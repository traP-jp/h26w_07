using UnityEngine;

namespace Hackathon26Win07.Settings
{
    // 角丸をどの角に付けるか。Top は上の2つの角だけ（見出しの帯や札の上端の縞）、Bottom は下の2つの角だけ
    public enum RoundedCorners
    {
        All = 0,
        Top = 1,
        // 下の2つの角だけ（見出しの帯の下に敷く面）
        Bottom = 2
    }

    // 画像ファイルを使わず、角丸・輪郭の線・点線・× と ⚠ の印を実行時に作る。
    // 作った Texture2D・Sprite は呼び出し側（SettingsView・PopFeedback）が破棄する。
    internal static class ScreenSprites
    {
        const string AssetName = "SettingsView Generated";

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

        // 角丸の四角の輪郭だけ（内側は透明）。フォーカスの枠と、内側の枠に使う。radius は外側の半径。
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

        // 右上の × の印（32×32、白、線の端は丸い）。中心からの距離で、斜めの 2 本の線を描く。
        internal static Sprite Cross()
        {
            const int size = 32;
            float root2 = Mathf.Sqrt(2f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - size * 0.5f);
                    float dy = Mathf.Abs(y + 0.5f - size * 0.5f);
                    // 斜めの線に沿った位置 u と、線からの距離 v
                    float u = (dx + dy) / root2;
                    float v = Mathf.Abs(dx - dy) / root2;
                    float beyond = Mathf.Max(u - 12f * root2, 0f);
                    float d = Mathf.Sqrt(beyond * beyond + v * v) - 3.2f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f));
                }
            }
            return Slice(Build(size, size, pixels, TextureWrapMode.Clamp, FilterMode.Bilinear), 0);
        }

        // 危険の入口の ⚠（48×44）。丸い角の三角形の線と「！」で、色は絵に入れる（面 #FFF0F2、線 #C92A3E）。
        internal static Sprite Warning()
        {
            const int width = 48;
            const int height = 44;
            var face = new Color(1f, 240f / 255f, 242f / 255f);
            var ink = new Color(201f / 255f, 42f / 255f, 62f / 255f);
            var top = new Vector2(0f, 15.1f);
            var left = new Vector2(-17.3f, -15f);
            var right = new Vector2(17.3f, -15f);
            var barTop = new Vector2(0f, 3.3f);
            var barBottom = new Vector2(0f, -3.7f);
            var dot = new Vector2(0f, -11.1f);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // 中心が原点、y は上向き
                    var p = new Vector2(x + 0.5f - width * 0.5f, y + 0.5f - height * 0.5f);
                    float d = TriangleDistance(p, top, left, right) - 3.7f;
                    float alpha = Mathf.Clamp01(0.5f - (d - 2.23f));
                    float line = d > 0f ? 1f : Mathf.Clamp01(0.5f - (-d - 2.23f));
                    float bar = Mathf.Clamp01(0.5f - (SegmentDistance(p, barTop, barBottom) - 2.23f));
                    float point = Mathf.Clamp01(0.5f - ((p - dot).magnitude - 2.7f));
                    var color = alpha > 0f ? Color.Lerp(face, ink, Mathf.Max(line, Mathf.Max(bar, point))) : ink;
                    pixels[y * width + x] = new Color32((byte)Mathf.RoundToInt(color.r * 255f),
                        (byte)Mathf.RoundToInt(color.g * 255f), (byte)Mathf.RoundToInt(color.b * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            return Slice(Build(width, height, pixels, TextureWrapMode.Clamp, FilterMode.Bilinear), 0);
        }

        // 点線の1周期（線 16 画素・間 16 画素）。横に繰り返して使う。
        internal static Texture2D Dashes()
        {
            var pixels = new Color32[32];
            for (int x = 0; x < pixels.Length; x++)
                pixels[x] = new Color32(255, 255, 255, (byte)(x < 16 ? 255 : 0));
            return Build(32, 1, pixels, TextureWrapMode.Repeat, FilterMode.Bilinear);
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

        // 三角形までの符号付きの距離（外が正）
        static float TriangleDistance(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float distance = Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
            float s1 = Side(a, b, p);
            float s2 = Side(b, c, p);
            float s3 = Side(c, a, p);
            bool inside = (s1 >= 0f && s2 >= 0f && s3 >= 0f) || (s1 <= 0f && s2 <= 0f && s3 <= 0f);
            return inside ? -distance : distance;
        }

        static float Side(Vector2 from, Vector2 to, Vector2 p) =>
            (to.x - from.x) * (p.y - from.y) - (to.y - from.y) * (p.x - from.x);

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var along = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / Vector2.Dot(along, along));
            return (p - (a + along * t)).magnitude;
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
