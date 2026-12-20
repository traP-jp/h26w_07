using UnityEngine;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeIII
{
    // 客欄の枠と、皿の残り時間の円（仕様書 12.1、W89・W94、#218）の絵を、画像ファイルを使わず実行時に作る。
    // 値は 1920×1080 の基準を2倍にしたもの。Canvas の参照解像度が 3840×2160 なので、1画素が Canvas の1になる。
    // 作った Texture2D・Sprite は、持ち主（HudView）が OnDestroy で Release して破棄する。
    internal static class CustomerFrameArt
    {
        const string AssetName = "CustomerFrame Generated";

        // ---- 枠：面 #FFFDFA、枠線 #3A22A6 の 6px（Canvas で 12。外形は変えず内側へ）、右下へ 8px（Canvas で 16）の影 ----
        internal const int Radius = 32;
        internal const int Border = 12;
        internal const int Shadow = 16;
        // 角の丸み 32 と影 16 が、切り分けの角の中に収まる大きさ。影の丸い角が伸びる所にかからない
        internal const int Slice = Radius + Shadow;
        // 伸ばす中央の大きさ。縦横どちらも同じ面と直線だけが並ぶ
        const int Center = 8;

        // ---- 残り時間の札（W94）：直径 280 の濃い円（白い縁 12。枠線と同じ太さ）に、幅 30 の輪（外の半径 118）を重ねる。
        // 輪の内側（半径 90）に、秒の数字が収まる。直径は客の切り抜き（244×398.72）の幅以上・高さ以下 ----
        internal const int BadgeSize = 280;
        const float BadgeRadius = 140f;
        const float BadgeRim = 12f;
        const float RingOuter = 118f;
        const float RingInner = 88f;
        // 輪が減ったあとに残る、薄い輪の跡の濃さ
        const float TrackAlpha = 0.22f;

        internal static readonly Color FaceColor = Rgb(0xFF, 0xFD, 0xFA);
        internal static readonly Color Ink = Rgb(0x3A, 0x22, 0xA6);
        static readonly Color White = Rgb(255, 255, 255);

        // 枠と影。Image の Sliced（境目は四方とも Slice）で使う。
        // 絵の大きさは (Slice×2 + 中央) の正方形で、枠の本体は左上の (大きさ − 影) 四方、影はそれを右下へ影の長さだけずらした形
        internal static Sprite Frame()
        {
            int size = Slice * 2 + Center;
            int body = size - Shadow;
            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                for (int col = 0; col < size; col++)
                {
                    float px = col + 0.5f;
                    float py = row + 0.5f;
                    float outer = RoundedBox(px, py, 0f, 0f, body, body, Radius);
                    float frameAlpha = Coverage(outer);
                    float borderMix = 1f - Coverage(outer + Border);
                    var face = Color.Lerp(FaceColor, Ink, borderMix);
                    float shadowAlpha = Coverage(RoundedBox(px, py, Shadow, Shadow, body, body, Radius));
                    pixels[(size - 1 - row) * size + col] = Over(face, frameAlpha, Ink, shadowAlpha, Ink);
                }
            }
            var slice = new Vector4(Slice, Slice, Slice, Slice);
            return ToSprite(Build(size, size, pixels), slice);
        }

        // 札の土台：濃い円・白い縁・減ったあとに残る薄い輪の跡
        internal static Sprite Badge()
        {
            var pixels = new Color32[BadgeSize * BadgeSize];
            float middle = BadgeSize * 0.5f;
            for (int row = 0; row < BadgeSize; row++)
            {
                for (int col = 0; col < BadgeSize; col++)
                {
                    float distance = Distance(col, row, middle);
                    float discAlpha = Coverage(distance - BadgeRadius);
                    float inkMix = 1f - Coverage(distance - (BadgeRadius - BadgeRim));
                    var disc = Color.Lerp(White, Ink, inkMix);
                    float track = Ring(distance) * TrackAlpha;
                    var color = Color.Lerp(disc, White, track * inkMix);
                    pixels[(BadgeSize - 1 - row) * BadgeSize + col] = Over(color, discAlpha, Ink, 0f, Ink);
                }
            }
            return ToSprite(Build(BadgeSize, BadgeSize, pixels), Vector4.zero);
        }

        // 減る輪。白で作り、Image の色で染める。Filled（Radial360）で使うので、札と同じ大きさ・同じ中心にそろえる
        internal static Sprite RingFill()
        {
            var pixels = new Color32[BadgeSize * BadgeSize];
            float middle = BadgeSize * 0.5f;
            for (int row = 0; row < BadgeSize; row++)
            {
                for (int col = 0; col < BadgeSize; col++)
                {
                    float alpha = Ring(Distance(col, row, middle));
                    pixels[(BadgeSize - 1 - row) * BadgeSize + col] = new Color32(255, 255, 255, To8(alpha));
                }
            }
            return ToSprite(Build(BadgeSize, BadgeSize, pixels), Vector4.zero);
        }

        // Sprite と、その Texture2D を破棄する
        internal static void Release(ref Sprite sprite)
        {
            if (sprite == null) return;
            var texture = sprite.texture;
            DestroyObject(sprite);
            DestroyObject(texture);
            sprite = null;
        }

        static void DestroyObject(Object target)
        {
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        static float Distance(int col, int row, float middle)
        {
            float dx = col + 0.5f - middle;
            float dy = row + 0.5f - middle;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // 輪の中に入る割合（縁は画素1つ分でなめらかにする）
        static float Ring(float distance) =>
            Mathf.Min(Coverage(distance - RingOuter), Coverage(RingInner - distance));

        // 角丸の長方形までの符号付きの距離（外が正）。左上が (left, top)、y は下向き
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
