using System;
using System.Collections.Generic;
using System.IO;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Infrastructure.Content
{
    public static class PresentationRegistration
    {
        public static void RegisterPresentationServices(this IContainerBuilder builder)
        {
            builder.Register<PresentationService>(Lifetime.Singleton).As<ISpriteResolver, IUiTextReader>();
        }
    }

    sealed class PresentationService : ISpriteResolver, IUiTextReader, IDisposable
    {
        readonly PresentationCatalog catalog;
        readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        readonly List<Object> generated = new List<Object>();
        bool disposed;

        public PresentationService(PresentationCatalog catalog)
        {
            this.catalog = catalog;
        }

        public string GetText(string key)
        {
            if (disposed) throw new ObjectDisposedException(nameof(PresentationService));
            if (!catalog.UiTexts.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text))
                throw new InvalidDataException($"text.json: UI 文言 {key} がありません");
            return text;
        }

        public Sprite GetSprite(string slotId)
        {
            if (disposed) throw new ObjectDisposedException(nameof(PresentationService));
            if (cache.TryGetValue(slotId, out var cached)) return cached;
            if (!catalog.Slots.TryGetValue(slotId, out var slot))
                throw new InvalidDataException($"visuals.json: スロット {slotId} がありません");

            // image は art/ からの相対パス。Resources.Load は拡張子を含めない。
            var sprite = string.IsNullOrEmpty(slot.Image) ? null :
                Resources.Load<Sprite>("art/" + Path.ChangeExtension(slot.Image, null));
            if (sprite == null)
            {
                sprite = DummySprite.Create(slotId, slot.DummyWidthPx, slot.DummyHeightPx);
                generated.Add(sprite);
                generated.Add(sprite.texture);
            }
            cache.Add(slotId, sprite);
            return sprite;
        }

        public void Dispose()
        {
            disposed = true;
            foreach (var asset in generated)
            {
                if (Application.isPlaying) Object.Destroy(asset);
                else Object.DestroyImmediate(asset);
            }
            generated.Clear();
            cache.Clear();
        }
    }
}
