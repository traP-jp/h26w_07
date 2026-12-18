using System;
using System.Collections.Generic;
using System.IO;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Infrastructure.Content;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.EditorTools
{
    // Edit モードのプレビュー用の ISpriteResolver（制作データ管理設計書 9章・16章）。実行時は Infrastructure.Content の PresentationService が担う。
    // スロットの画像を art/ から引き、未割り当てかファイルが無ければ、実行時と同じダミー（DummySprite）を作る。
    // 実行時と違い、編集のたびに Catalog が差し替わる。画像は毎回引き直し、作ったダミーだけを Dispose まで使い回す
    // ダミーの名前はスロット ID のままにし、画像のファイル名にしない（HUD の温度計の中身と帯は、名前がファイル名と同じかで本物の画像かを見分ける。HudView.IsImageOf）
    sealed class SpriteResolver : ISpriteResolver, IDisposable
    {
        readonly Dictionary<string, Sprite> dummies = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        public PresentationCatalog Catalog { get; set; }

        public Sprite GetSprite(string slotId)
        {
            if (!Catalog.Slots.TryGetValue(slotId, out var slot))
                throw new InvalidDataException($"visuals.json: スロット {slotId} がありません");

            var image = slot.Image == null ? null :
                Resources.Load<Sprite>(SlotCatalog.ImageResourceKey(slotId, slot.Image));
            if (image != null) return image;
            if (dummies.TryGetValue(slotId, out var cached) && cached != null) return cached;

            var dummy = DummySprite.Create(slotId, slot.DummyWidthPx, slot.DummyHeightPx);
            // シーンの切り替えで消えず、シーンにも保存されないようにする。破棄は Dispose で行う
            dummy.hideFlags = HideFlags.HideAndDontSave;
            dummy.texture.hideFlags = HideFlags.HideAndDontSave;
            dummies[slotId] = dummy;
            return dummy;
        }

        // art/ の画像は Unity が持つアセットなので破棄しない
        public void Dispose()
        {
            foreach (var dummy in dummies.Values)
            {
                if (dummy == null) continue;
                var texture = dummy.texture;
                Object.DestroyImmediate(dummy);
                Object.DestroyImmediate(texture);
            }
            dummies.Clear();
        }
    }
}
