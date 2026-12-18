using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // ISpriteResolver の代役。スロット ID ごとに別の絵を返すので、どのスロットの絵が入ったかを見分けられる。
    internal sealed class StubSprites : ISpriteResolver, IDisposable
    {
        readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        // Use で借りた絵（Resources のアセットなど）。破棄しない
        readonly HashSet<string> _borrowed = new HashSet<string>();

        public Sprite GetSprite(string slotId)
        {
            if (_sprites.TryGetValue(slotId, out var sprite)) return sprite;
            sprite = Sprite.Create(new Texture2D(4, 4), new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            sprite.name = slotId;
            _sprites.Add(slotId, sprite);
            return sprite;
        }

        // スロットの画像として、ほかで用意した絵を返す（W48: 中身と帯は、スロットの画像そのものが読めたときだけ出す）
        public void Use(string slotId, Sprite sprite)
        {
            if (sprite == null) throw new ArgumentNullException(nameof(sprite), slotId);
            if (_sprites.TryGetValue(slotId, out var made) && !_borrowed.Contains(slotId))
            {
                Object.Destroy(made.texture);
                Object.Destroy(made);
            }
            _sprites[slotId] = sprite;
            _borrowed.Add(slotId);
        }

        public void Dispose()
        {
            foreach (var pair in _sprites)
            {
                if (_borrowed.Contains(pair.Key)) continue;
                Object.Destroy(pair.Value.texture);
                Object.Destroy(pair.Value);
            }
            _sprites.Clear();
            _borrowed.Clear();
        }
    }
}
