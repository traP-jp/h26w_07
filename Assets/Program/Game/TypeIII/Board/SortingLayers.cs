using System;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の重なり順（制作データ管理設計書 9・12.5）。
    // Sorting Layer は手前から UI → Effect → Entity → Field（team-development.md 5.4 で定義済み）。
    public static class SortingLayers
    {
        public const string Field = "Field";
        public const string Entity = "Entity";
        public const string Effect = "Effect";
        public const string UI = "UI";

        // 影は Field の Layer のこの sortingOrder に描く
        public const int ShadowOrder = 100;

        // 奥行き 1 ユニットあたりの sortingOrder の差
        const double OrdersPerUnit = 100d;

        // スロットのカテゴリ（スロット ID の最初の「.」より前）から Layer を決める（9章の表）
        public static string ForSlot(string slotId)
        {
            if (slotId == null)
            {
                throw new ArgumentNullException(nameof(slotId));
            }
            var dot = slotId.IndexOf('.');
            var category = dot < 0 ? slotId : slotId.Substring(0, dot);
            switch (category)
            {
                case "field": return Field;
                case "dish":
                case "kitchen":
                case "hazard": return Entity;
                case "effect": return Effect;
                default: return UI;
            }
        }

        // Field では 0 + order。ほかの Layer では round(−(z − elevation) × 100) + order。
        // 奥ほど小さく（奥に描かれ）、奥行きが同じなら高い方が手前に来る。丸めは 0 から遠い方へ
        public static int OrderFor(string layer, float depthZ, float elevation, int order)
        {
            if (layer == Field)
            {
                return order;
            }
            var depthOrder = Math.Round(-(depthZ - elevation) * OrdersPerUnit, MidpointRounding.AwayFromZero);
            return (int)depthOrder + order;
        }
    }
}
