using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の View の入れ物（W14）。Game のシーンに1つ置く。
    // 実行中に数が変わるもの（鍋・炎・受け渡し口・妨害など）の EntityView は Presenter の指示でこの子に作り、消す。
    // 変形しない固定の絵（調理台・ベルト・背景。D07 1章・5章）はシーン所有者がシーンに置き、fixedViews に登録する。
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] Material spriteMaterial;
        [SerializeField] List<EntityView> fixedViews = new List<EntityView>();

        public IReadOnlyList<EntityView> FixedViews => fixedViews;

        // 常設の絵だけを登録する。演出は盤面を作り直した後も現在の鍋と箱に作用する。
        internal readonly Dictionary<string, EntityView> Entities = new Dictionary<string, EntityView>();

        internal void SetTransferPose(string key, float height, float stretch, float contentAlpha = 1f)
        {
            if (Entities.TryGetValue(key, out var entity) && entity != null)
                entity.SetTransferPose(height, stretch, contentAlpha);
        }

        // シーンに置いた固定の絵のうち、スロット slotId のもの。ベルトの運ぶ動きが、絵の位置から道すじを求めるのに使う
        internal bool TryGetFixed(string slotId, out EntityView view)
        {
            view = fixedViews.Find(fixedView => fixedView != null && fixedView.SlotId == slotId);
            return view != null;
        }

        Vector3 restPosition;
        Vector2 shake;
        Transform backdrop;
        Vector3 backdropPosition;

        // 背景以外の盤面を揺らす。HUD・カメラ・論理座標は動かさない。
        internal void SetShake(Vector2 offset)
        {
            if (shake.Equals(Vector2.zero))
            {
                if (offset.Equals(Vector2.zero)) return;
                restPosition = transform.position;
                var background = fixedViews.Find(view => view != null && view.SlotId == GameSlotIds.Backdrop);
                backdrop = background != null ? background.transform : null;
                if (backdrop != null) backdropPosition = backdrop.position;
            }
            shake = offset;
            transform.position = restPosition + (Vector3)offset;
            // 背景はカメラ幅ぴったりなので、揺れの開始時の位置に固定する。
            if (backdrop != null) backdrop.position = backdropPosition;
            foreach (var view in fixedViews)
            {
                if (view == null) continue;
                if (view.SlotId == GameSlotIds.LeftBelt) view.ExtendBelt(Mathf.Max(0f, offset.x));
                if (view.SlotId == GameSlotIds.RightBelt) view.ExtendBelt(Mathf.Min(0f, offset.x));
            }
        }

        // 揺れの途中に再描画した絵も、親と同じ変位を保つ。
        internal void Place(EntityView entity, Vector2 foot)
        {
            entity.transform.position = new Vector3(foot.x + shake.x, foot.y + shake.y, transform.position.z);
        }

        public EntityView CreateEntity(string entityName)
        {
            var go = new GameObject(entityName);
            go.transform.SetParent(transform, false);
            var view = go.AddComponent<EntityView>();
            view.SpriteMaterial = spriteMaterial;
            return view;
        }

        // GameObject だけを破棄する。表示していた Sprite は共通サービスの持ち物なので破棄しない（#122）
        public void Release(EntityView view)
        {
            if (view == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(view.gameObject);
            }
            else
            {
                DestroyImmediate(view.gameObject);
            }
        }
    }
}
