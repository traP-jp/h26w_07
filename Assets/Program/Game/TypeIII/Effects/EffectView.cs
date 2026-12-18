using System.Collections.Generic;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の常設表示とは別に、発生位置に短時間だけ残す。共有 Sprite と時間設定は所有しない。
    public sealed class EffectView
    {
        const float Duration = 0.45f;
        const float BurntDuration = 2f;
        const float ShakeDuration = 1f;
        const float DishDuration = 1.5f;
        const float SmokeScale = 1.5f;
        const float FadeDuration = 0.3f;
        readonly BoardView board;
        readonly PresentationCatalog catalog;
        readonly ISpriteResolver sprites;
        readonly StageProjection projection;
        readonly List<Playing> active = new List<Playing>();

        sealed class Playing
        {
            public EntityView Entity;
            public bool Dish;
            public bool Burnt;
            public SpriteRenderer[] Smoke;
            public float Elapsed;
        }

        public EffectView(BoardView board, PresentationCatalog catalog, ISpriteResolver sprites)
        {
            this.board = board;
            this.catalog = catalog;
            this.sprites = sprites;
            projection = new StageProjection(catalog.Stage);
        }

        public void Play(EffectRequest request, Vec2 position)
        {
            // 工程は注文カード、納品は得点と温度計・客の反応、氷の弱体は盤面の炎で示す。
            // SE は Presenter で再生済み。
            if (request.Kind is EffectKind.StepAdvanced or EffectKind.DeliverySucceeded or EffectKind.IceHit) return;

            if (request.Kind == EffectKind.DishPickedUp || request.Kind == EffectKind.DishFailed)
            {
                // 反応時間が0でも次の皿に古い料理を重ねない。
                for (int i = active.Count - 1; i >= 0; --i)
                    if (active[i].Dish) Release(i);
            }

            string dish = request.Kind switch
            {
                EffectKind.DishCompleted => GameSlotIds.DishDone(request.DishId),
                EffectKind.DishFailed when request.FailureReason is DishFailureReason.Burn
                    or DishFailureReason.Oil or DishFailureReason.Overcook => GameSlotIds.DishBurnt(request.DishId),
                _ => null
            };
            string id = request.Kind switch
            {
                EffectKind.OilHitFire => GameSlotIds.Flare,
                EffectKind.OrderArrived or EffectKind.DishPickedUp => GameSlotIds.PortHighlight,
                _ => dish == null ? GameSlotIds.Smoke : GameSlotIds.Pot
            };

            // 到着・受取の強調は盤面の口と同じ層で動かし、食材と鍋の手前に出さない。
            var layer = id == GameSlotIds.PortHighlight ? SortingLayers.Field : SortingLayers.Effect;
            // 料理は鍋の絵を透明にし、常設の鍋と同じ基準で中身だけを描く。
            var slot = catalog.Slots[id];
            var sprite = sprites.GetSprite(id);
            var content = dish == null ? null : sprites.GetSprite(dish);
            var logical = new Vector2(position.X, position.Z);
            var foot = projection.ToWorld(logical);
            var entity = board.CreateEntity($"Effect.{request.Kind}");
            entity.SlotId = dish ?? id;
            entity.Show(new EntityVisual(sprite, slot.Scale, new Vector2(slot.Pivot.X, slot.Pivot.Y),
                slot.Elevation, layer, dish == null ? Color.white : Color.clear));
            if (dish != null) entity.ShowContent(content);
            board.Place(entity, foot);
            entity.SetDistortion(projection.Distortion(id, logical));
            entity.SetSortingOrder(SortingLayers.OrderFor(layer, position.Z, slot.Elevation, slot.Order));
            var playing = new Playing { Entity = entity, Dish = dish != null };
            if (dish != null && request.Kind == EffectKind.DishFailed)
            {
                playing.Burnt = true;
                playing.Smoke = CreateSmoke(entity, position.Z, request.FailureReason == DishFailureReason.Oil);
                AnimateBurn(playing);
            }
            active.Add(playing);
        }

        public void Advance(float seconds)
        {
            for (int i = active.Count - 1; i >= 0; --i)
            {
                var effect = active[i];
                effect.Elapsed += seconds;
                if (effect.Elapsed >= (effect.Burnt ? BurntDuration : Duration) || effect.Entity == null)
                {
                    Release(i);
                    continue;
                }
                if (effect.Burnt)
                {
                    AnimateBurn(effect);
                }
                else if (!effect.Dish)
                {
                    float progress = effect.Elapsed / Duration;
                    effect.Entity.transform.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(Mathf.PI * progress));
                }
            }
        }

        // 煙は焦げ画像の子にして、受取・退出で料理と一緒に破棄する。油では炎上も出るので控えめにする。
        SpriteRenderer[] CreateSmoke(EntityView entity, float depth, bool oil)
        {
            var sprite = sprites.GetSprite(GameSlotIds.Smoke);
            if (sprite == null) return null;
            var slot = catalog.Slots[GameSlotIds.Smoke];
            int order = SortingLayers.OrderFor(SortingLayers.Effect, depth, slot.Elevation, slot.Order);
            var root = entity.CreateProjectedRoot("SmokeRoot");
            var clouds = new SpriteRenderer[oil ? 3 : 5];
            for (int i = 0; i < clouds.Length; i++)
            {
                var cloud = new GameObject("BurnSmoke").AddComponent<SpriteRenderer>();
                cloud.transform.SetParent(root, false);
                cloud.sprite = sprite;
                if (entity.SpriteMaterial != null) cloud.sharedMaterial = entity.SpriteMaterial;
                cloud.sortingLayerName = SortingLayers.Effect;
                cloud.sortingOrder = order + i;
                clouds[i] = cloud;
            }
            return clouds;
        }

        void AnimateBurn(Playing effect)
        {
            float seconds = effect.Elapsed;
            // 盤面は左右だけに揺らし、煙より先に静止する。
            float phase = seconds * (2f * Mathf.PI * 9f);
            float t = Mathf.Clamp01(seconds / ShakeDuration);
            float strength = Mathf.Lerp(1f, 0.5f, t) * Mathf.SmoothStep(0f, 1f, (1f - t) / 0.2f);
            board.SetShake(Vector2.right * (0.34f * Mathf.Cos(phase) * strength));

            float tilt = -12f * Mathf.Clamp01(1f - seconds / 0.18f) * Mathf.Cos(phase);
            effect.Entity.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            effect.Entity.SetContentAlpha(Mathf.Clamp01((DishDuration - seconds) / FadeDuration));

            var clouds = effect.Smoke;
            if (clouds == null) return;
            var slot = catalog.Slots[GameSlotIds.Smoke];
            float rise = seconds / BurntDuration;
            float spread = 1f - Mathf.Pow(1f - Mathf.Clamp01(seconds / 0.45f), 3f);
            float x = Mathf.Clamp01(seconds / 0.25f) - 1f;
            float pop = 1f + 0.8f * x * x * (3.6f * x + 2.6f); // OutBack
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.25f, BurntDuration, seconds));
            for (int i = 0; i < clouds.Length; i++)
            {
                // 中央は高く、両端は横へ弾ける。料理の輪郭を早めに見せる。
                float side = 2f * i / (clouds.Length - 1) - 1f;
                float height = 1f - Mathf.Abs(side);
                var cloud = clouds[i];
                var tr = cloud.transform;
                tr.localScale = Vector3.one * (slot.Scale * SmokeScale * pop * (1.1f + 0.45f * height));
                tr.localRotation = Quaternion.Euler(0f, 0f, -side * (25f + 40f * rise));
                var foot = new Vector3(side * 1.95f * SmokeScale * spread,
                    slot.Elevation + (0.6f + height * 1.3f) * SmokeScale * spread + 2.4f * rise, 0f);
                var pivot = Vector2.Scale(new Vector2(slot.Pivot.X, slot.Pivot.Y), cloud.sprite.rect.size);
                var offset = (cloud.sprite.pivot - pivot) / cloud.sprite.pixelsPerUnit;
                tr.localPosition = foot + tr.localRotation * (Vector3)(offset * tr.localScale.x);
                cloud.color = new Color(1f, 1f, 1f, opacity);
            }
        }

        public void Clear()
        {
            for (int i = active.Count - 1; i >= 0; --i) Release(i);
        }

        void Release(int index)
        {
            if (active[index].Burnt && board != null) board.SetShake(Vector2.zero);
            var entity = active[index].Entity;
            active.RemoveAt(index);
            if (entity == null) return;
            entity.gameObject.SetActive(false);
            board.Release(entity);
        }
    }
}
