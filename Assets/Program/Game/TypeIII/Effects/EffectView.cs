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
        const float TransferDuration = 0.36f;
        const float FlightDuration = 0.25f;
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

        // 受け渡しは同時に1皿。納品は発生地点から、受け取りは移動中の鍋へ向かう。
        sealed class Transfer
        {
            public bool Pickup;
            public string PortKey;
            public Vector2 Port;
            public Vector2 Pot;
            public string ProjectionSlot;
            public float Elevation;
            public int Order;
        }

        sealed class Playing
        {
            public EntityView Entity;
            public bool Dish;
            public Transfer Flight;
            public bool Burnt;
            public SpriteRenderer[] Smoke;
            public float Elapsed;
            // 納品の後に右のベルトで奥へ運ぶ道すじ。右のベルトが盤面にないときは null（箱に入るところまで）
            public BeltMotion.Route Belt;
            public bool BeltStarted;
            // 運ぶときのブラー（伸びと残像）。運び始めに作り、打ち切りでも消す
            public BeltBlur Blur;
            public EntityVisual Visual;
            public Sprite Content;
            public string SlotId;
        }

        public EffectView(BoardView board, PresentationCatalog catalog, ISpriteResolver sprites)
        {
            this.board = board;
            this.catalog = catalog;
            this.sprites = sprites;
            projection = new StageProjection(catalog.Stage);
        }

        public void Play(EffectRequest request, Vec2 position, Vec2? pot = null)
        {
            // 到着は常設の▼で示す。食材の前面に追加の発光を重ねない。SE は Presenter で再生済み。
            if (request.Kind is EffectKind.StepAdvanced or EffectKind.OrderArrived or EffectKind.IceHit) return;

            bool pickup = request.Kind == EffectKind.DishPickedUp;
            bool delivery = request.Kind == EffectKind.DeliverySucceeded;
            if ((pickup || delivery) && (!pot.HasValue || request.DishId == null || !request.PortIndex.HasValue)) return;
            if (pickup || delivery || request.Kind is EffectKind.DishFailed or EffectKind.DishCompleted)
            {
                // 反応時間が0でも次の皿に古い料理を重ねない。
                for (int i = active.Count - 1; i >= 0; --i)
                    if (active[i].Dish) Release(i);
            }

            // 盤面に鍋があれば完成絵は BoardPresenter が鍋に重ねて運ぶ。
            // 完成地点に同じ皿を残さない。鍋が空になる納品・失敗では下で演出用の絵を作る。
            if (request.Kind == EffectKind.DishCompleted &&
                board.Entities.TryGetValue("pot", out var pan) && pan != null) return;

            string dish = request.Kind switch
            {
                EffectKind.DishCompleted or EffectKind.DeliverySucceeded => GameSlotIds.DishDone(request.DishId),
                EffectKind.DishFailed when request.FailureReason is DishFailureReason.Burn
                    or DishFailureReason.Oil or DishFailureReason.Overcook => GameSlotIds.DishBurnt(request.DishId),
                _ => null
            };
            string id = request.Kind switch
            {
                EffectKind.OilHitFire => GameSlotIds.Flare,
                EffectKind.DishPickedUp => GameSlotIds.DishIngredients(request.DishId),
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
            var visual = new EntityVisual(sprite, slot.Scale, new Vector2(slot.Pivot.X, slot.Pivot.Y),
                slot.Elevation, SortingLayers.Effect, dish == null ? Color.white : Color.clear);
            entity.Show(visual);
            if (dish != null) entity.ShowContent(content);
            board.Place(entity, foot);
            entity.SetDistortion(projection.Distortion(id, logical));
            entity.SetSortingOrder(SortingLayers.OrderFor(SortingLayers.Effect, position.Z, slot.Elevation, slot.Order));
            var playing = new Playing
            {
                Entity = entity, Dish = dish != null || pickup || delivery, Visual = visual, Content = content, SlotId = id
            };
            if (pickup || delivery)
            {
                playing.Flight = new Transfer
                {
                    Pickup = pickup,
                    PortKey = "port." + request.PortIndex.Value,
                    Port = logical,
                    Pot = new Vector2(pot.Value.X, pot.Value.Z),
                    ProjectionSlot = id,
                    Elevation = slot.Elevation,
                    Order = slot.Order
                };
                if (delivery && board.TryGetFixed(GameSlotIds.RightBelt, out var belt) &&
                    catalog.Slots.TryGetValue(GameSlotIds.RightBelt, out var beltSlot))
                {
                    playing.Belt = BeltMotion.Dish(belt.transform.position, beltSlot.Scale, projection.ToWorld(logical));
                }
                AnimateTransfer(playing, pot);
            }
            else if (dish != null && request.Kind == EffectKind.DishFailed)
            {
                playing.Burnt = true;
                playing.Smoke = CreateSmoke(entity, position.Z, request.FailureReason == DishFailureReason.Oil);
                AnimateBurn(playing);
            }
            active.Add(playing);
        }

        public void Advance(float seconds, Vec2? pot = null)
        {
            for (int i = active.Count - 1; i >= 0; --i)
            {
                var effect = active[i];
                effect.Elapsed += seconds;
                float duration = effect.Flight != null
                    ? TransferDuration + (effect.Belt != null ? BeltMotion.DishSeconds : 0f)
                    : effect.Burnt ? BurntDuration : Duration;
                if (effect.Elapsed >= duration || effect.Entity == null)
                {
                    Release(i);
                    continue;
                }
                if (effect.Flight != null)
                {
                    // 箱に入った後は、料理を右のベルトで奥へ運ぶ
                    if (effect.Belt != null && effect.Elapsed >= TransferDuration)
                    {
                        AnimateBelt(effect);
                    }
                    else
                    {
                        AnimateTransfer(effect, pot);
                    }
                }
                else if (effect.Burnt)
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

        void AnimateTransfer(Playing playing, Vec2? pot)
        {
            var flight = playing.Flight;
            if (flight.Pickup && pot.HasValue) flight.Pot = new Vector2(pot.Value.X, pot.Value.Z);
            // 完成と同時の納品でも、鍋の位置で完成した料理を一度見せてから飛ばす。
            float start = flight.Pickup ? 0f : 0.055f;
            float t = Mathf.InverseLerp(start, FlightDuration, playing.Elapsed);
            float arc = 4f * t * (1f - t);
            float travel = Mathf.SmoothStep(0f, 1f, t);
            var point = Vector2.Lerp(flight.Port, flight.Pot, flight.Pickup ? travel : 1f - travel);
            var food = playing.Entity;
            // 奥ほど列間が詰まるので、隣の箱を隠さないよう弧を低くする。
            float lift = Mathf.Lerp(1.55f, 1.05f, flight.Port.y / projection.Board.y);
            board.Place(food, projection.ToWorld(point) + Vector2.up * (lift * arc));
            food.SetDistortion(projection.Distortion(flight.ProjectionSlot, point));
            // 描画順は今いる位置の奥行きに合わせる（制作データ管理設計書 12.5）。
            food.SetSortingOrder(SortingLayers.OrderFor(SortingLayers.Effect, point.y, flight.Elevation, flight.Order));
            food.transform.localRotation = Quaternion.Euler(0f, 0f, -18f * Mathf.Sin(2f * Mathf.PI * t));
            float disappear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, t));
            float pop = flight.Pickup ? 0f : 0.15f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(playing.Elapsed / 0.11f));
            food.transform.localScale = Vector3.one * ((1f + pop + 0.22f * arc) * (1f - disappear));

            // 放す側が先に跳ね、受ける側は着地に合わせて沈んで戻る。
            float launch = playing.Elapsed < 0.19f ? Mathf.Sin(Mathf.PI * playing.Elapsed / 0.19f) : 0f;
            float impact = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.19f, TransferDuration, playing.Elapsed));
            float box = flight.Pickup ? launch : -impact;
            PoseBox(flight, box);
            if (flight.Pickup)
                board.SetTransferPose("pot", -0.16f * impact, -0.13f * impact, disappear);
        }

        // 納品した料理を、箱から出して右のベルトで奥へ運ぶ。箱は元の姿勢に戻し、料理は箱の位置から現れる
        void AnimateBelt(Playing playing)
        {
            var flight = playing.Flight;
            if (!playing.BeltStarted)
            {
                playing.BeltStarted = true;
                PoseBox(flight, 0f);
                playing.Blur = new BeltBlur(board, projection);
                playing.Blur.Begin(playing.SlotId, playing.Visual, playing.Content, flight.Order);
            }
            float seconds = playing.Elapsed - TransferDuration;
            var food = playing.Entity;
            food.transform.localRotation = Quaternion.identity;
            var scale = BeltMotion.DishScale * BeltMotion.DishPop(seconds);
            food.transform.localScale = Vector3.one * scale;
            // ease-in で、はじめゆっくり。速くなるほど進む向きに伸びて、後ろに残像がつく
            playing.Blur.Pose(food, playing.Belt, BeltMotion.DishProgress(seconds), BeltMotion.DishSpeed(seconds), scale);
        }

        void PoseBox(Transfer flight, float amount)
        {
            float height = Mathf.Max(0f, amount) * 0.26f;
            board.SetTransferPose(flight.PortKey, height, 0.18f * amount);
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
            var flight = active[index].Flight;
            if (flight != null && board != null)
            {
                PoseBox(flight, 0f);
                if (flight.Pickup) board.SetTransferPose("pot", 0f, 0f);
            }
            if (active[index].Burnt && board != null) board.SetShake(Vector2.zero);
            active[index].Blur?.End();
            var entity = active[index].Entity;
            active.RemoveAt(index);
            if (entity == null) return;
            entity.gameObject.SetActive(false);
            board.Release(entity);
        }
    }
}
