using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // EntityView に渡す、1つのスロットの見た目（制作データ管理設計書 12.4）。
    // 実行時は Presenter が ISpriteResolver で解決した Sprite と SlotVisual の表示値を組み合わせて作る。
    // EntityView はファイルを読まないので、Sprite はここで渡す。
    public readonly struct EntityVisual
    {
        public EntityVisual(
            Sprite sprite,
            float scale,
            Vector2 pivot,
            float elevation,
            string sortingLayer,
            Color? color = null)
        {
            Sprite = sprite;
            Scale = scale;
            Pivot = pivot;
            Elevation = elevation;
            SortingLayer = sortingLayer;
            Color = color ?? Color.white;
        }

        public Sprite Sprite { get; }

        // 表示の大きさの倍率。artAnchor に置いたときの大きさに対する倍率
        public float Scale { get; }

        // 接地点。画像の左下が (0, 0)、右上が (1, 1)。この点が足元に来る
        public Vector2 Pivot { get; }

        // 見た目の高さ（ユニット）。画像をこの分だけ上にずらして描く。判定には影響しない
        public float Elevation { get; }

        public string SortingLayer { get; }

        // 画像に掛ける色。予告の不透明度と、弱体中の炎の色に使う
        public Color Color { get; }
    }
}
