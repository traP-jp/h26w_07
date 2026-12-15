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

        public Sprite GetSprite(string slotId)
        {
            if (_sprites.TryGetValue(slotId, out var sprite)) return sprite;
            sprite = Sprite.Create(new Texture2D(4, 4), new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            sprite.name = slotId;
            _sprites.Add(slotId, sprite);
            return sprite;
        }

        public void Dispose()
        {
            foreach (var sprite in _sprites.Values)
            {
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
            _sprites.Clear();
        }
    }
}
