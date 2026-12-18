using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 進捗バー1本分の View。中身の絵は動かさずに、割合の分だけ見せる。
    // 中身と同じ形の mask を左へずらし、子の content を同じだけ右へ戻すので、しまは伸び縮みせず、先端は丸いままになる。
    public sealed class GaugeView : MonoBehaviour
    {
        // 中身の絵と同じ大きさの枠（FillArea）の子。右端の位置（anchorMax.x）が割合になる
        [SerializeField] RectTransform mask;
        [SerializeField] RectTransform content;
        [SerializeField] Image maskImage;
        [SerializeField] Image fillImage;
        [SerializeField] Image fillDoneImage;
        [SerializeField] Image frameImage;

        public RectTransform Fill => mask;
        public RectTransform Content => content;
        public float Ratio { get; private set; }

        // Clamp01 は範囲外の念のための守りで、NaN は通す。NaN を落とすのは Presenter の Position01
        public void Show(float ratio01)
        {
            Ratio = Mathf.Clamp01(ratio01);
            mask.anchorMin = new Vector2(Ratio - 1f, 0f);
            mask.anchorMax = new Vector2(Ratio, 1f);
            content.anchorMin = new Vector2(1f - Ratio, 0f);
            content.anchorMax = new Vector2(2f - Ratio, 1f);
        }

        public void SetArtwork(Sprite fill, Sprite fillDone, Sprite frame)
        {
            maskImage.sprite = fill;
            fillImage.sprite = fill;
            fillDoneImage.sprite = fillDone;
            frameImage.sprite = frame;
        }

        // 完成した工程の中身の絵に替える
        public void SetDone(bool done)
        {
            fillImage.gameObject.SetActive(!done);
            fillDoneImage.gameObject.SetActive(done);
        }
    }
}
