using System;
using Hackathon26Win07.Game.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeIII
{
    // 影に使う白い楕円と四角（制作データ管理設計書 12.5）。絵の素材ではなく、判定の形を描くための図形。
    // どちらも1ユニット四方。EntityView.ShowShadow が投影した輪郭を囲む四角の大きさに伸ばし、色で半透明の黒にする。
    // 作った Sprite と Texture2D は持ち主（盤面 Presenter）が Dispose で破棄する。
    public sealed class ShadowSprites : IDisposable
    {
        const int EllipseResolution = 64;
        const int BoxResolution = 4;

        Sprite _ellipse;
        Sprite _box;

        // 円と楕円は楕円の画像、四角は四角の画像
        public Sprite For(HitShapeType type)
        {
            if (type == HitShapeType.Box)
            {
                return _box != null ? _box : _box = Create("shadow.box", BoxResolution, (x, y) => 1f);
            }
            return _ellipse != null ? _ellipse : _ellipse = Create("shadow.ellipse", EllipseResolution, EllipseCoverage);
        }

        public void Dispose()
        {
            Destroy(ref _ellipse);
            Destroy(ref _box);
        }

        // 画素の中心が単位円の内側なら 1。縁は画素1つ分でなめらかにする
        static float EllipseCoverage(int x, int y)
        {
            var half = EllipseResolution / 2f;
            var dx = (x + 0.5f - half) / half;
            var dy = (y + 0.5f - half) / half;
            var distance = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01((1f - distance) * half + 0.5f);
        }

        static Sprite Create(string name, int resolution, Func<int, int, float> coverage)
        {
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[resolution * resolution];
            for (var y = 0; y < resolution; y++)
            {
                for (var x = 0; x < resolution; x++)
                {
                    pixels[y * resolution + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage(x, y) * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f),
                resolution, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static void Destroy(ref Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }
            var texture = sprite.texture;
            DestroyObject(sprite);
            DestroyObject(texture);
            sprite = null;
        }

        static void DestroyObject(Object target)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
