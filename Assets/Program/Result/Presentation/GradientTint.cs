using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Result
{
    // 2色のグラデーションを、頂点の色で付ける（CSS の linear-gradient と同じ角度の決め方）。
    // 色は位置の1次式なので、9 分割の Sliced の頂点でも、画像全体で一続きのグラデーションになる。
    [RequireComponent(typeof(Graphic))]
    public sealed class GradientTint : BaseMeshEffect
    {
        [SerializeField] Color startColor = Color.white;
        [SerializeField] Color endColor = Color.white;
        // 度。0 が上向き、90 が右向き、180 が下向き
        [SerializeField] float angle = 90f;

        internal Color StartColor => startColor;
        internal Color EndColor => endColor;

        // ボタンの状態に合わせて色を替える。2色が同じなら単色
        internal void SetColors(Color start, Color end)
        {
            startColor = start;
            endColor = end;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var rect = graphic.rectTransform.rect;
            float radians = angle * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            float length = Mathf.Abs(rect.width * direction.x) + Mathf.Abs(rect.height * direction.y);
            if (length <= 0f) return;
            var vertex = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                float t = Mathf.Clamp01(Vector2.Dot((Vector2)vertex.position - rect.center, direction) / length + 0.5f);
                vertex.color = (Color)vertex.color * Color.Lerp(startColor, endColor, t);
                vh.SetUIVertex(vertex, i);
            }
        }
    }
}
