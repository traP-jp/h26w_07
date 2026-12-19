using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作データ管理設計書9章。UIと盤面で同じ画像を使えるように、IDの文字も画像に含める。
    static class DummySprite
    {
        public static Sprite Create(string id, int width, int height)
        {
            // 実行ごとに変わる string.GetHashCode を使わず、白い文字が読める範囲の色にする。
            uint hash = 0;
            foreach (var c in id) hash = unchecked(hash * 31 + c);
            byte Channel(int shift) => (byte)(32 + ((hash >> shift) & 0xff) % 96);
            var pixels = new Color32[width * height];
            if (id == GameSlotIds.DishPlate)
            {
                // 料理の下に敷く皿は、色付きの四角ではなく白い楕円にする（W69）。
                DrawPlate(pixels, width, height);
            }
            else
            {
                Array.Fill(pixels, new Color32(Channel(0), Channel(8), Channel(16), 255));
                // タイトルのボタン中央は、画面側が「開始」「設定」を重ねるために空ける。
                int labelHeight = id == CommonSlotIds.TitleButton ? height * 22 / 100 : height;
                DrawLabel(pixels, width, labelHeight, id);
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = id,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
                100, 0, SpriteMeshType.FullRect);
            // 名前はスロット ID にし、画像のファイル名にはしない。HUD の温度計の中身と帯（HudView.IsImageOf）は、
            // 名前がファイル名と同じかどうかで本物の画像かを見分け、ダミーなら単色に戻す
            sprite.name = id;
            return sprite;
        }

        // 画像いっぱいの白い楕円。外は透明、縁の約1割は薄い灰色にして皿の縁に見せる。
        static void DrawPlate(Color32[] pixels, int width, int height)
        {
            var rim = new Color32(214, 218, 222, 255);
            var outside = new Color32(214, 218, 222, 0);
            float halfMin = Math.Min(width, height) / 2f;
            for (int y = 0; y < height; y++)
            {
                float dy = (y + 0.5f - height / 2f) / (height / 2f);
                for (int x = 0; x < width; x++)
                {
                    float dx = (x + 0.5f - width / 2f) / (width / 2f);
                    float r = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (r > 1f) pixels[y * width + x] = outside;
                    else
                    {
                        // 縁のぎりぎりだけ半透明にして、ギザギザを目立たなくする
                        var color = r > 0.9f ? rim : new Color32(255, 255, 255, 255);
                        color.a = (byte)(255f * Math.Min(1f, (1f - r) * halfMin));
                        pixels[y * width + x] = color;
                    }
                }
            }
        }

        static void DrawLabel(Color32[] pixels, int width, int height, string id)
        {
            // 横5・縦8ドット（字間込み）。細いスロットでは折り返す。
            int scale = Math.Max(1, Math.Min(width / (id.Length * 5 + 2), height / 10));
            int columns = Math.Max(1, width / (5 * scale));
            int rows = (id.Length + columns - 1) / columns;
            int top = (height + rows * 8 * scale) / 2 - 1;
            for (int i = 0; i < id.Length; i++)
            {
                int row = i / columns;
                int count = Math.Min(columns, id.Length - row * columns);
                int left = (width - count * 5 * scale) / 2 + i % columns * 5 * scale;
                int glyph = Glyph(id[i]);
                for (int y = 0; y < 7 * scale; y++)
                {
                    int py = top - row * 8 * scale - y;
                    if (py < 0 || py >= height) continue;
                    for (int x = 0; x < 4 * scale; x++)
                    {
                        int bit = (6 - y / scale) * 4 + 3 - x / scale;
                        if (left + x < width && (glyph & (1 << bit)) != 0)
                            pixels[py * width + left + x] = new Color32(255, 255, 255, 255);
                    }
                }
            }
        }

        // ID用の4×7ドット文字。16進数の1桁が上から順に1行を表す。
        static int Glyph(char c) => c switch
        {
            'a' => 0x0061797, 'b' => 0x88e999e, 'c' => 0x0078887, 'd' => 0x1179997,
            'e' => 0x0069f86, 'f' => 0x348e888, 'g' => 0x0799716, 'h' => 0x88e9999,
            'i' => 0x406444e, 'j' => 0x203222c, 'k' => 0x889aca9, 'l' => 0xc44444e,
            'm' => 0x00ed999, 'n' => 0x00e9999, 'o' => 0x0069996, 'p' => 0x0e99e88,
            'q' => 0x0799711, 'r' => 0x00bc888, 's' => 0x007861e, 't' => 0x44e4443,
            'u' => 0x0099997, 'v' => 0x0099966, 'w' => 0x0099bb5, 'x' => 0x0099699,
            'y' => 0x0999716, 'z' => 0x00f124f, '.' => 0x0000044, '_' => 0x000000f,
            '0' => 0x6999996, '1' => 0x2622227, '2' => 0x691248f, '3' => 0xe11611e,
            _ => 0x6912404
        };
    }
}
