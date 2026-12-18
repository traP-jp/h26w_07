using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 食材が届く前に、左のベルトで受け取り口まで運ばれてくる絵（仕様書 12.2「食材が届く」）。
    // 届いた時点（▼と盤面の食材の表示）は Core が決めるので、ここは届く前の演出だけを出し、届いたら消す。
    // 食材の絵のスロット・倍率・接地点・重なり順は、盤面の食材と同じにして、届いた時点で入れ替わっても跳ばないようにする
    public sealed class BeltView
    {
        readonly BoardView board;
        readonly PresentationCatalog catalog;
        readonly ISpriteResolver sprites;
        readonly StageProjection projection;

        EntityView entity;
        BeltMotion.Route route;
        SlotVisual slot;
        string slotId;
        float elapsed;

        public BeltView(BoardView board, PresentationCatalog catalog, ISpriteResolver sprites)
        {
            this.board = board;
            this.catalog = catalog;
            this.sprites = sprites;
            projection = new StageProjection(catalog.Stage);
        }

        // 運んでいる最中か
        public bool IsCarrying => entity != null;

        // 食材 dishId を、受け取り口 port（論理座標）まで運び始める。左のベルトが盤面にないときは何も出さない
        public void Begin(string dishId, Vec2 port)
        {
            End();
            slotId = GameSlotIds.DishIngredients(dishId);
            if (!board.TryGetFixed(GameSlotIds.LeftBelt, out var belt) ||
                !catalog.Slots.TryGetValue(GameSlotIds.LeftBelt, out var beltSlot) ||
                !catalog.Slots.TryGetValue(slotId, out slot))
            {
                return;
            }
            var foot = projection.ToWorld(new Vector2(port.X, port.Z));
            route = BeltMotion.Ingredient(belt.transform.position, beltSlot.Scale, foot);
            elapsed = 0f;
            entity = board.CreateEntity("Belt.Ingredients");
            entity.SlotId = slotId;
            entity.Show(new EntityVisual(sprites.GetSprite(slotId), slot.Scale, new Vector2(slot.Pivot.X, slot.Pivot.Y),
                slot.Elevation, SortingLayers.ForSlot(slotId)));
            Pose();
        }

        // 運ぶ動きを seconds だけ進める。一時停止中は呼ばない
        public void Advance(float seconds)
        {
            if (entity == null || !(seconds > 0f))
            {
                return;
            }
            elapsed += seconds;
            Pose();
        }

        // 食材が届いた・注文が替わった・画面を出るときに、運ぶ絵を消す
        public void End()
        {
            if (entity == null)
            {
                return;
            }
            var done = entity;
            entity = null;
            route = null;
            elapsed = 0f;
            done.gameObject.SetActive(false);
            board.Release(done);
        }

        void Pose()
        {
            var point = route.At(BeltMotion.IngredientProgress(elapsed));
            // ベルトは調理台の外にも続くので、歪みと奥行きは調理台の中に収めた位置で決める
            var logical = projection.FromWorld(point);
            logical = new Vector2(Mathf.Clamp(logical.x, 0f, projection.Board.x), Mathf.Clamp(logical.y, 0f, projection.Board.y));
            board.Place(entity, point);
            entity.SetDistortion(projection.Distortion(slotId, logical));
            entity.SetSortingOrder(SortingLayers.OrderFor(SortingLayers.ForSlot(slotId), logical.y, slot.Elevation, slot.Order));
        }
    }
}
