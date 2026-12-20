using System.Collections.Generic;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // ベルトで運ぶ絵（食材・料理）につける、速さに応じたブラー。後処理は使わない。
    // 速く動いている間だけ、進む向きに少し伸ばし（最大 BeltMotion.MaxStretch）、道すじの上で後ろに薄い残像をつける。
    // 強さは速さ（0〜1）に比例し、止まる前に消える。位置を置く処理もここにまとめ、本体と残像で同じ規則にする。
    // 動きの進みは呼び出し側が持つので、一時停止の間は呼ばれず、残像も止まる。End で残像を消す
    public sealed class BeltBlur
    {
        readonly BoardView board;
        readonly StageProjection projection;
        readonly List<EntityView> ghosts = new List<EntityView>();

        string slotId;
        EntityVisual visual;
        int slotOrder;
        // 絵の本体が透明で、鍋の中の料理だけが見える（料理の運び）か。残像の濃さは中身に付ける
        bool contentOnly;

        public BeltBlur(BoardView board, StageProjection projection)
        {
            this.board = board;
            this.projection = projection;
        }

        // 残像として今出ている（または出せる）枚数
        public int GhostCount => ghosts.Count;

        // 本体と同じ絵の残像を、隠した状態で作る。slotId は歪みを決めるスロット、visual は本体の見た目、
        // content は鍋の中の料理（食材は null）、order はスロットの重なり順、
        // plate は料理の下に敷く皿（なければ null）。残像にも付けて、皿だけが取り残されて見えないようにする。
        // mask は残像にも当てる切り抜き（納品の料理が箱の裏に隠れる間。食材は None のまま）
        public void Begin(string slotId, EntityVisual visual, Sprite content, int order, EntityVisual? plate = null,
            SpriteMaskInteraction mask = SpriteMaskInteraction.None)
        {
            End();
            this.slotId = slotId;
            this.visual = visual;
            slotOrder = order;
            contentOnly = visual.Color.a <= 0f;
            for (var i = 0; i < BeltMotion.GhostCount; i++)
            {
                var ghost = board.CreateEntity("Belt.Ghost");
                ghost.SlotId = slotId;
                ghost.Show(visual);
                if (content != null)
                {
                    ghost.ShowContent(content);
                }
                if (plate.HasValue)
                {
                    ghost.ShowPlate(plate.Value);
                }
                if (mask != SpriteMaskInteraction.None)
                {
                    ghost.SetMaskInteraction(mask);
                }
                ghost.gameObject.SetActive(false);
                ghosts.Add(ghost);
            }
        }

        // 本体 main を道すじ route の progress（0〜1）の位置に置き、速さ speed（0〜1）に応じて伸ばして残像をつける。
        // scale は本体の拡大で、残像も同じにする
        public void Pose(EntityView main, BeltMotion.Route route, float progress, float speed, float scale)
        {
            var stretch = BeltMotion.Stretch(speed);
            PlaceOne(main, route.At(progress), route.Lift, route.Direction(progress), stretch, 0);
            for (var i = 0; i < ghosts.Count; i++)
            {
                var ghost = ghosts[i];
                var alpha = BeltMotion.GhostAlpha(i, speed);
                if (ghost == null || !(alpha > 0f))
                {
                    if (ghost != null)
                    {
                        ghost.gameObject.SetActive(false);
                    }
                    continue;
                }
                var behind = BeltMotion.GhostBehind(i, speed);
                var ghostProgress = route.Length > 0f ? Mathf.Max(0f, progress - behind / route.Length) : 0f;
                ghost.gameObject.SetActive(true);
                ghost.transform.localScale = Vector3.one * scale;
                PlaceOne(ghost, route.At(ghostProgress), route.Lift, route.Direction(ghostProgress), stretch, -2 * (i + 1));
                if (contentOnly)
                {
                    ghost.SetContentAlpha(alpha);
                }
                else
                {
                    ghost.SetBodyAlpha(alpha);
                }
            }
        }

        // 残像を消す。打ち切りでも、運び終わりでも呼ぶ
        public void End()
        {
            for (var i = ghosts.Count - 1; i >= 0; i--)
            {
                var ghost = ghosts[i];
                if (ghost != null)
                {
                    ghost.gameObject.SetActive(false);
                    board.Release(ghost);
                }
            }
            ghosts.Clear();
        }

        void PlaceOne(EntityView entity, Vector2 point, float lift, Vector2 direction, float stretch, int orderBias)
        {
            // ベルトは調理台の外にも続くので、歪みと奥行きは調理台の中に収めた位置で決める。
            // 道すじはベルトの帯の高さへ lift だけ持ち上げてあるので、奥行きは持ち上げる前の足元の高さで決める
            var logical = projection.FromWorld(point - Vector2.up * lift);
            logical = new Vector2(Mathf.Clamp(logical.x, 0f, projection.Board.x), Mathf.Clamp(logical.y, 0f, projection.Board.y));
            board.Place(entity, point);
            entity.SetDistortion(StretchAlong(direction, stretch) * projection.Distortion(slotId, logical));
            entity.SetSortingOrder(SortingLayers.OrderFor(visual.SortingLayer, logical.y, visual.Elevation, slotOrder) + orderBias);
        }

        // 向き direction の方向にだけ stretch 倍に伸ばす変換
        static Linear2 StretchAlong(Vector2 direction, float stretch)
        {
            if (stretch <= 1f)
            {
                return Linear2.Identity;
            }
            var angle = Mathf.Atan2(direction.y, direction.x);
            return Linear2.Rotation(angle) * Linear2.Scale(stretch, 1f) * Linear2.Rotation(-angle);
        }
    }
}
