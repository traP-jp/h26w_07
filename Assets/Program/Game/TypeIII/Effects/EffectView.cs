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
        const float FlightDuration = DeliveryTiming.LandingSeconds;
        const float Duration = 0.45f;
        const float BurntDuration = 2f;
        const float ShakeDuration = 1f;
        const float DishDuration = 1.5f;
        const float SmokeScale = 1.5f;
        // 納品の料理が箱の絵の裏に隠れ始める、飛行の進み（0〜1）。箱の縁に掛かる少し手前から切り抜く。
        // 切り抜きは箱の形のところだけを隠すので、箱に重ならないうちは見た目が変わらない
        const float EnterBoxFrom = 0.6f;
        // 縮んで消える範囲（飛行の進み）。納品は箱の裏で見えなくなるまで縮まず、着地の間際だけ縮める
        const float PickupShrinkFrom = 0.72f;
        const float DeliveryShrinkFrom = 0.9f;
        const float FadeDuration = 0.3f;
        // 納品の星。箱の口の高さから出し、口が左を向いているので全体を左に傾ける（真上から左へ何度か）
        const float StarHeight = 0.65f;
        const float StarDistance = 2f;
        const float StarScale = 0.7f;
        static readonly float[] GreatStarAngles = { 20f, 50f, -10f, 80f, -40f };
        static readonly float[] GoodStarAngles = { 20f, 55f, -15f };
        readonly BoardView board;
        readonly PresentationCatalog catalog;
        readonly ISpriteResolver sprites;
        readonly StageProjection projection;
        readonly List<Playing> active = new List<Playing>();
        // 納品の星。次の皿で料理の絵を打ち切っても最後まで流すので、active とは分けて持つ
        readonly List<Burst> bursts = new List<Burst>();

        sealed class Burst
        {
            public EntityView Entity;
            public SpriteRenderer[] Stars;
            public float[] Angles;
            public float Stagger;
            public float Scale;
            public float Elapsed;
        }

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
            // 納品の後に右の外へ運ぶ道すじ。右のベルトが盤面にないときは null（箱に入るところまで）
            public BeltMotion.Route Belt;
            public bool BeltStarted;
            // 運ぶときのブラー（伸びと残像）。運び始めに作り、打ち切りでも消す
            public BeltBlur Blur;
            public EntityVisual Visual;
            public Sprite Content;
            // 料理の下に敷く皿（納品の成功だけ）。残像にも同じ皿を付ける
            public EntityVisual? Plate;
            public string SlotId;
            // 納品で箱の絵の裏に隠す切り抜き（箱の絵の子）。箱が盤面になければ null。打ち切りでも消す
            public SpriteMask Mask;
            public bool Hidden;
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
            // 皿は納品の成功だけ。料理と同じ親に付け、納品の瞬間から料理の後ろに出す。
            // スロットか絵が無ければ皿なしで続ける。ダミーかどうかは見分けない。
            var plate = delivery ? PlateVisual() : null;
            if (plate.HasValue) entity.ShowPlate(plate.Value);
            board.Place(entity, foot);
            entity.SetDistortion(projection.Distortion(id, logical));
            entity.SetSortingOrder(SortingLayers.OrderFor(SortingLayers.Effect, position.Z, slot.Elevation, slot.Order));
            var playing = new Playing
            {
                Entity = entity, Dish = dish != null || pickup || delivery, Visual = visual, Content = content, SlotId = id,
                Plate = plate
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
                if (delivery && board.TryGetFixed(GameSlotIds.RightBelt, out _) &&
                    catalog.Slots.TryGetValue(GameSlotIds.RightBelt, out var beltSlot))
                {
                    playing.Belt = BeltMotion.Dish(beltSlot.Scale, projection.ToWorld(logical),
                        BeltMotion.Fit(catalog, projection, logical).Lift);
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

        EntityVisual? PlateVisual()
        {
            if (!catalog.Slots.TryGetValue(GameSlotIds.DishPlate, out var slot)) return null;
            var sprite = sprites.GetSprite(GameSlotIds.DishPlate);
            if (sprite == null) return null;
            return new EntityVisual(sprite, slot.Scale, new Vector2(slot.Pivot.X, slot.Pivot.Y), slot.Elevation,
                SortingLayers.Effect);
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
                    // 箱に入った後は、料理を右の外へ運ぶ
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
            for (int i = bursts.Count - 1; i >= 0; --i)
            {
                var burst = bursts[i];
                burst.Elapsed += seconds;
                if (burst.Entity == null ||
                    burst.Elapsed >= DeliveryTiming.StarSeconds + burst.Stagger * (burst.Stars.Length - 1)) ReleaseStars(i);
                else AnimateStars(burst);
            }
        }

        // 納品口から星をはじけさせる。elapsed は着地を過ぎた分の秒数。星を出さない段では何も作らない
        public void PlayStars(Vec2 port, ReactionKind? reaction, float elapsed = 0f)
        {
            int count = DeliveryTiming.StarCount(reaction);
            if (count == 0) return;
            var sprite = sprites.GetSprite(GameSlotIds.Star);
            if (sprite == null) return;

            bool great = reaction == ReactionKind.Great;
            var entity = board.CreateEntity("Effect.DeliveryStars");
            entity.SlotId = GameSlotIds.Star;
            board.Place(entity, projection.ToWorld(new Vector2(port.X, port.Z)) + Vector2.up * StarHeight);
            int order = SortingLayers.OrderFor(SortingLayers.Effect, port.Z, 0f, 0) + 100;
            var stars = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                var star = new GameObject("DeliveryStar").AddComponent<SpriteRenderer>();
                star.transform.SetParent(entity.transform, false);
                star.sprite = sprite;
                if (entity.SpriteMaterial != null) star.sharedMaterial = entity.SpriteMaterial;
                star.sortingLayerName = SortingLayers.Effect;
                star.sortingOrder = order + i;
                stars[i] = star;
            }
            var burst = new Burst
            {
                Entity = entity, Stars = stars, Angles = great ? GreatStarAngles : GoodStarAngles,
                Stagger = great ? DeliveryTiming.StarStagger : 0f,
                Scale = StarScale * (catalog.Slots.TryGetValue(GameSlotIds.Star, out var slot) ? slot.Scale : 1f),
                Elapsed = elapsed
            };
            AnimateStars(burst);
            bursts.Add(burst);
        }

        // 外へ飛びながら開いて閉じる。点滅に見えないよう、透明度は変えない
        static void AnimateStars(Burst burst)
        {
            for (int i = 0; i < burst.Stars.Length; i++)
            {
                var star = burst.Stars[i];
                float u = (burst.Elapsed - i * burst.Stagger) / DeliveryTiming.StarSeconds;
                star.enabled = u >= 0f && u < 1f;
                if (!star.enabled) continue;
                float angle = burst.Angles[i] * Mathf.Deg2Rad;
                var direction = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                float size = u < 0.45f ? HudEasing.OutBack(u / 0.45f, HudEasing.StandardBack)
                    : 1f - HudEasing.InQuad((u - 0.45f) / 0.55f);
                star.transform.localPosition = direction * (StarDistance * HudEasing.OutCubic(u));
                star.transform.localScale = Vector3.one * (size * burst.Scale);
                star.transform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 36f : -36f) * u);
            }
        }

        void ReleaseStars(int index)
        {
            var entity = bursts[index].Entity;
            bursts.RemoveAt(index);
            if (entity == null) return;
            entity.gameObject.SetActive(false);
            board.Release(entity);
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
            // 箱に入る所から、皿と料理のうち箱の絵と重なる部分を箱の裏に隠す
            if (!flight.Pickup && t >= EnterBoxFrom) HideBehindBox(playing);
            float shrinkFrom = flight.Pickup ? PickupShrinkFrom : DeliveryShrinkFrom;
            float disappear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shrinkFrom, 1f, t));
            float pop = flight.Pickup ? 0f : 0.15f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(playing.Elapsed / 0.11f));
            food.transform.localScale = Vector3.one * ((1f + pop + 0.22f * arc) * (1f - disappear));

            // 放す側が先に跳ね、受ける側は着地に合わせて沈んで戻る。
            float launch = playing.Elapsed < 0.19f ? Mathf.Sin(Mathf.PI * playing.Elapsed / 0.19f) : 0f;
            float impact = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.19f, TransferDuration, playing.Elapsed));
            float box = flight.Pickup ? launch : -impact;
            PoseBox(flight, box);
            if (flight.Pickup) board.SetTransferPose("pot", -0.16f * impact, -0.13f * impact, disappear);
            else PosePot(DeliveryPot(playing.Elapsed));
        }

        // 納品の予兆。鍋が一度沈んでから（負）、料理を放して跳ねる（正）
        static float DeliveryPot(float elapsed)
        {
            const float sink = DeliveryTiming.AnticipationSeconds;
            if (elapsed < sink) return -Mathf.Sin(Mathf.PI * elapsed / sink);
            return elapsed < 0.19f ? Mathf.Sin(Mathf.PI * (elapsed - sink) / (0.19f - sink)) : 0f;
        }

        void PosePot(float amount)
        {
            board.SetTransferPose("pot", amount * (amount < 0f ? 0.16f : 0.26f), amount * 0.13f);
        }

        // 納品した料理を、箱から出して右の外へ運ぶ。箱は元の姿勢に戻し、料理は箱の位置から現れる
        void AnimateBelt(Playing playing)
        {
            var flight = playing.Flight;
            if (!playing.BeltStarted)
            {
                playing.BeltStarted = true;
                PoseBox(flight, 0f);
                PosePot(0f);
                // 飛行の途中を飛ばして運搬に入っても、箱の裏から出てくる形にそろえる
                HideBehindBox(playing);
                playing.Blur = new BeltBlur(board, projection);
                playing.Blur.Begin(playing.SlotId, playing.Visual, playing.Content, flight.Order, playing.Plate,
                    playing.Mask != null ? SpriteMaskInteraction.VisibleOutsideMask : SpriteMaskInteraction.None);
            }
            float seconds = playing.Elapsed - TransferDuration;
            var food = playing.Entity;
            food.transform.localRotation = Quaternion.identity;
            var scale = BeltMotion.DishScale * BeltMotion.DishPop(seconds);
            food.transform.localScale = Vector3.one * scale;
            // ease-in で、はじめゆっくり。速くなるほど進む向きに伸びて、後ろに残像がつく
            playing.Blur.Pose(food, playing.Belt, BeltMotion.DishProgress(seconds), BeltMotion.DishSpeed(seconds), scale);
        }

        // 納品口の箱の絵の形で、皿・料理（と運ぶときの残像）を切り抜く。箱と重なる部分だけが消え、箱の外へ出た部分は
        // ベルトの上に見える。箱が盤面になければ何もしない（今までどおり手前に見える）。重なり順は変えない
        void HideBehindBox(Playing playing)
        {
            if (playing.Hidden) return;
            playing.Hidden = true;
            if (!board.Entities.TryGetValue(playing.Flight.PortKey, out var box) || box == null) return;
            playing.Mask = box.CreateMask();
            if (playing.Mask != null) playing.Entity.SetMaskInteraction(SpriteMaskInteraction.VisibleOutsideMask);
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
            for (int i = bursts.Count - 1; i >= 0; --i) ReleaseStars(i);
        }

        void Release(int index)
        {
            var flight = active[index].Flight;
            if (flight != null && board != null)
            {
                PoseBox(flight, 0f);
                PosePot(0f);
            }
            if (active[index].Burnt && board != null) board.SetShake(Vector2.zero);
            active[index].Blur?.End();
            var mask = active[index].Mask;
            if (mask != null)
            {
                mask.gameObject.SetActive(false);
                Object.Destroy(mask.gameObject);
            }
            var entity = active[index].Entity;
            active.RemoveAt(index);
            if (entity == null) return;
            entity.gameObject.SetActive(false);
            board.Release(entity);
        }
    }
}
