using System;
using UnityEngine;

namespace Hackathon26Win07.Start
{
    // 11-1 の小さな図を、元のアイコンの左上を原点として描く。生成物の寿命は StartView が管理する。
    static class HowToPlayArt
    {
        static readonly Color Ink = new Color32(0x39, 0x23, 0x9E, 255);
        static readonly Color Cream = new Color32(0xFF, 0xFD, 0xFA, 255);
        static readonly Color Pink = new Color32(0xFF, 0x6D, 0x8A, 255);
        static readonly Color Yellow = new Color32(0xFF, 0xD0, 0x56, 255);

        // 設定画面と同じ、外周から内側へ線を引く 9 分割の枠。寸法は Canvas の単位。
        internal static Sprite Ring(int radius, int thickness)
        {
            int size = radius * 2 + 2;
            float half = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float outer = Mathf.Clamp01(0.5f - d);
                float inner = Mathf.Clamp01(0.5f - (d + thickness));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(outer * (1f - inner) * 255f));
            }
            return Build(size, size, pixels, radius);
        }

        internal static Sprite Cross() => Draw(24, 24, p =>
            Line(p, 6, 6, 18, 18, 3.2f) || Line(p, 18, 6, 6, 18, 3.2f) ? Color.white : Color.clear);

        internal static Sprite ShiftArrow() => Draw(16, 22, p =>
        {
            p.x = Mathf.Abs(p.x - 8);
            return Line(p, 0, 1, 7, 9, 1.2f) || Line(p, 7, 9, 2.6f, 9, 1.2f) ||
                   Line(p, 2.6f, 9, 2.6f, 20, 1.2f) || Line(p, 2.6f, 20, 0, 20, 1.2f) ? Ink : Color.clear;
        });

        internal static Sprite Divider() => Draw(1018, 3, p =>
            Mathf.Repeat(p.x * 64 / 1018, 1) is < 0.25f or > 0.75f
                ? new Color32(0xE6, 0xDC, 0xF0, 255) : Color.clear);

        internal static Sprite Pan() => Draw(36, 36, p =>
        {
            if (Line(p, 23, 14.85f, 32.4f, 9.9f, 2.2f)) return Yellow;
            if (Line(p, 23, 14.85f, 32.4f, 9.9f, 5.5f)) return Ink;
            float r = (p - new Vector2(14.4f, 18.9f)).magnitude;
            if (r < 5.3f) return Cream;
            if (r < 7.3f) return Ink;
            if (r < 8.4f) return new Color32(0xA9, 0xB3, 0xF2, 255);
            return r < 11.4f ? Ink : Color.clear;
        });

        internal static Sprite Fire()
        {
            // 炎の外周と、内側の黄色いしずく。
            Vector2[] outline =
            {
                new(18.9f, 4.5f), new(22.5f, 8), new(26, 13), new(28, 17), new(28.8f, 21.15f),
                new(28, 25), new(25.5f, 28.6f), new(22, 30.8f), new(18, 31.5f), new(14, 30.8f),
                new(10.5f, 28.6f), new(8, 25), new(7.2f, 21.15f), new(8, 17), new(10, 13.5f),
                new(12.8f, 10.35f), new(13, 13), new(14.2f, 14.85f), new(16, 9)
            };
            return Draw(36, 36, p =>
            {
                if ((p - new Vector2(18, 23)).sqrMagnitude < 29 ||
                    (p.y < 23 && Mathf.Abs(p.x - 18.4f) < (p.y - 14.8f) * 0.72f)) return Yellow;
                bool inside = false;
                var a = outline[outline.Length - 1];
                foreach (var b in outline)
                {
                    if (Line(p, a.x, a.y, b.x, b.y, 3)) return Ink;
                    if ((a.y > p.y) != (b.y > p.y) &&
                        p.x < a.x + (b.x - a.x) * (p.y - a.y) / (b.y - a.y)) inside = !inside;
                    a = b;
                }
                return inside ? Pink : Color.clear;
            });
        }

        internal static Sprite Stick() => Draw(66, 66, p =>
        {
            if ((p - new Vector2(29.2f, 13)).sqrMagnitude < 7.2f) return Color.Lerp(Pink, Cream, 0.7f);
            float r = (p - new Vector2(33, 16.9f)).magnitude;
            if (r < 9.15f) return Pink;
            if (r < 12.35f) return Ink;
            if (Line(p, 33, 24, 33, 40, 3.9f)) return Cream;
            if (Line(p, 33, 24, 33, 40, 9.9f)) return Ink;
            float x = Mathf.Abs(p.x - 33);
            var side = new Vector2(x, p.y);
            if (Line(side, 19.2f, 26.9f, 24.6f, 31.5f, 3) || Line(side, 19.2f, 36.1f, 24.6f, 31.5f, 3)) return Ink;
            if (new Vector2(x / 11.65f, (p.y - 43) / 3.2f).sqrMagnitude < 1) return new Color32(0x65, 0x64, 0xBD, 255);
            if (new Vector2(x / 14.45f, (p.y - 43) / 6).sqrMagnitude < 1) return Ink;
            float edge = new Vector2(Mathf.Max(0, x - 16.9f), Mathf.Max(0, Mathf.Abs(p.y - 50.65f) - 1.55f)).magnitude;
            if (edge < 6.1f) return new Color32(0xE9, 0xE4, 0xFA, 255);
            return edge < 9.3f ? Ink : Color.clear;
        });

        internal static Sprite Scroll() => Draw(58, 64, p =>
        {
            if (Line(p, 29, 16, 29, 22, 5.4f)) return Yellow;
            if (Line(p, 29, 16, 29, 22, 11) || Line(p, 29, 7.5f, 29, 26.8f, 2.6f) ||
                Line(p, 13.4f, 26.8f, 44.6f, 26.8f, 2.6f)) return Ink;
            if (Line(p, 29, 23.8f, 29, 40.2f, 29.5f)) return Cream;
            if (Line(p, 29, 23.8f, 29, 40.2f, 35.9f)) return Ink;
            p.x = Mathf.Abs(p.x - 54.3f);
            return Line(p, 0, 10.4f, 0, 26.8f, 3) || Line(p, 0, 10.4f, 3.7f, 14.9f, 3) ||
                   Line(p, 0, 26.8f, 3.7f, 22.3f, 3) ? Pink : Color.clear;
        });

        internal static Sprite Knob() => Draw(64, 64, p =>
        {
            if (Line(p, 32, 33.5f, 39.45f, 24.55f, 4)) return Ink;
            float r = (p - new Vector2(32, 33.5f)).magnitude;
            if (r < 2.6f) return Ink;
            if (r < 9.86f) return Yellow;
            if (r < 12.46f) return Ink;
            if (r < 14.77f) return Cream;
            if (r < 17.97f) return Ink;
            p.x = Mathf.Abs(p.x - 32);
            if (Line(p, 10.4f, 6, 6, 9, 2.8f) || Line(p, 6, 9, 9.7f, 12.65f, 2.8f) ||
                Line(p, 6, 9, 14, 12.5f, 3) || Line(p, 14, 12.5f, 18.2f, 16, 3) ||
                Line(p, 18.2f, 16, 20.8f, 19.35f, 3)) return Pink;
            return (Mathf.Abs(r - 22.4f) < 2.75f && p.y < 43.2f) ||
                   (p - new Vector2(20.1f, 43.2f)).sqrMagnitude < 7.56f
                ? new Color32(0xFF, 0xC5, 0x97, 255) : Color.clear;
        });

        static bool Line(Vector2 p, float x, float y, float endX, float endY, float width)
        {
            var delta = p - new Vector2(x, y);
            var axis = new Vector2(endX - x, endY - y);
            float t = Mathf.Clamp01(Vector2.Dot(delta, axis) / axis.sqrMagnitude);
            return (delta - axis * t).sqrMagnitude <= width * width / 4;
        }

        // Canvas の 1 画素を 4 点でサンプリングし、細い斜線や輪郭を滑らかにする。
        static Sprite Draw(int width, int height, Func<Vector2, Color> sample)
        {
            width *= 2;
            height *= 2;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var sum = Color.clear;
                for (int i = 0; i < 4; i++)
                    sum += sample(new Vector2(x * 0.5f + (i % 2) * 0.25f + 0.125f,
                        y * 0.5f + (i / 2) * 0.25f + 0.125f));
                if (sum.a > 0)
                    pixels[(height - y - 1) * width + x] = new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a / 4);
            }
            return Build(width, height, pixels);
        }

        static Sprite Build(int width, int height, Color32[] pixels, int border = 0)
        {
            bool mipmaps = border == 0;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps)
            {
                name = "StartView Generated",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(mipmaps, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f,
                100, 0, SpriteMeshType.FullRect, Vector4.one * border);
            sprite.name = texture.name;
            return sprite;
        }
    }
}
