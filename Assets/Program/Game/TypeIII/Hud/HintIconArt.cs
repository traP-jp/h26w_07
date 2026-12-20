using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeIII
{
    // 火力の案内（W87）の絵が制作データに無いときに出す、白い簡単な形。USB の端子とマウス。
    // 作った Sprite と Texture2D は、持ち主（InputHintPresenter）が Dispose で破棄する。
    public sealed class HintIconArt : IDisposable
    {
        const int Size = 96;

        Sprite _controller;
        Sprite _mouse;

        public Sprite Controller => _controller != null ? _controller : _controller = Create("hint.controller", ControllerDistance);
        public Sprite Mouse => _mouse != null ? _mouse : _mouse = Create("hint.mouse", MouseDistance);

        public void Dispose()
        {
            Destroy(ref _controller);
            Destroy(ref _mouse);
        }

        // 形の内側が負、外側が正の距離（画素）。左下が原点

        // 上向きの端子: 穴が2つある金具・持ち手・ケーブル
        static float ControllerDistance(Vector2 p)
        {
            float shell = Box(p, 48f, 75f, 17f, 15f, 2f);
            float holes = Mathf.Min(Box(p, 40f, 77f, 4f, 4f, 0f), Box(p, 56f, 77f, 4f, 4f, 0f));
            float body = Box(p, 48f, 39f, 24f, 18f, 7f);
            float cable = Box(p, 48f, 12f, 4f, 10f, 2f);
            return Mathf.Min(Mathf.Max(shell, -holes), Mathf.Min(body, cable));
        }

        // マウス: 左右のボタンの境目を抜き、まん中にホイールを残す
        static float MouseDistance(Vector2 p)
        {
            float body = Box(p, 48f, 48f, 28f, 42f, 28f);
            float gaps = Mathf.Min(Box(p, 48f, 48f, 28f, 2f, 0f), Box(p, 48f, 70f, 2f, 22f, 0f));
            float slot = Box(p, 48f, 69f, 8f, 13f, 8f);
            float wheel = Box(p, 48f, 69f, 4f, 9f, 4f);
            return Mathf.Min(Mathf.Max(body, -Mathf.Min(gaps, slot)), wheel);
        }

        // 中心 (x, y)、半分の幅と高さ、角の丸みで表した四角
        static float Box(Vector2 p, float x, float y, float halfWidth, float halfHeight, float radius)
        {
            float dx = Mathf.Abs(p.x - x) - halfWidth + radius;
            float dy = Mathf.Abs(p.y - y) - halfHeight + radius;
            return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
        }

        static Sprite Create(string name, Func<Vector2, float> distance)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    // 縁は画素1つ分でなめらかにする
                    var alpha = Mathf.Clamp01(0.5f - distance(new Vector2(x + 0.5f, y + 0.5f)));
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static void Destroy(ref Sprite sprite)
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
    }
}
