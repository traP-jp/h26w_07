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
        readonly BoardView board;
        readonly PresentationCatalog catalog;
        readonly ISpriteResolver sprites;
        readonly StageProjection projection;
        readonly List<Playing> active = new List<Playing>();

        sealed class Playing
        {
            public EntityView Entity;
            public bool Dish;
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
                EffectKind.IceHit => GameSlotIds.Chill,
                EffectKind.FallingWarned => GameSlotIds.Warning,
                EffectKind.OrderArrived or EffectKind.DishPickedUp => GameSlotIds.PortHighlight,
                EffectKind.DeliverySucceeded => GameSlotIds.PotHappy,
                EffectKind.StepAdvanced => GameSlotIds.MenuCard,
                _ => dish == null ? GameSlotIds.Smoke : GameSlotIds.Pot
            };

            // 料理は鍋の絵を透明にし、常設の鍋と同じ基準で中身だけを描く。
            var slot = catalog.Slots[id];
            var sprite = sprites.GetSprite(id);
            var content = dish == null ? null : sprites.GetSprite(dish);
            var logical = new Vector2(position.X, position.Z);
            var foot = projection.ToWorld(logical);
            var entity = board.CreateEntity($"Effect.{request.Kind}");
            entity.SlotId = dish ?? id;
            entity.Show(new EntityVisual(sprite, slot.Scale, new Vector2(slot.Pivot.X, slot.Pivot.Y),
                slot.Elevation, SortingLayers.Effect, dish == null ? Color.white : Color.clear));
            if (dish != null) entity.ShowContent(content);
            entity.transform.position = new Vector3(foot.x, foot.y, board.transform.position.z);
            entity.SetDistortion(id == GameSlotIds.PortHighlight
                ? projection.PortDistortion(logical)
                : projection.Distortion(logical));
            entity.SetSortingOrder(SortingLayers.OrderFor(SortingLayers.Effect, position.Z, slot.Elevation, slot.Order));
            active.Add(new Playing { Entity = entity, Dish = dish != null });
        }

        public void Advance(float seconds)
        {
            for (int i = active.Count - 1; i >= 0; --i)
            {
                var effect = active[i];
                effect.Elapsed += seconds;
                if (effect.Elapsed >= Duration || effect.Entity == null)
                {
                    Release(i);
                    continue;
                }
                if (!effect.Dish)
                {
                    float progress = effect.Elapsed / Duration;
                    effect.Entity.transform.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(Mathf.PI * progress));
                }
            }
        }

        public void Clear()
        {
            for (int i = active.Count - 1; i >= 0; --i) Release(i);
        }

        void Release(int index)
        {
            var entity = active[index].Entity;
            active.RemoveAt(index);
            if (entity == null) return;
            entity.gameObject.SetActive(false);
            board.Release(entity);
        }
    }
}
