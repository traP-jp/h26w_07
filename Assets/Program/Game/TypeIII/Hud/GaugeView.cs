using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 進捗バー1本分の View。中身の絵は動かさずに、割合の分だけ見せる。
    // 中身と同じ形の mask を左へずらし、子の content を同じだけ右へ戻すので、しまは伸び縮みせず、先端は丸いままになる。
    //
    // 今の工程の大きいバーだけ、しまを右へ流せる（EnableStripes）。割合の見せ方は変えず、content の中に
    // 「しまだけを並べた層」を足し、その層を横へずらす。先端の丸みは、元の絵の形の Mask を2枚重ねて出す
    // （既存の mask が右の先端、足した StripeClip が左の先端と上下の縁）。
    public sealed class GaugeView : MonoBehaviour
    {
        // 中身の絵と同じ大きさの枠（FillArea）の子。右端の位置（anchorMax.x）が割合になる
        [SerializeField] RectTransform mask;
        [SerializeField] RectTransform content;
        [SerializeField] Image maskImage;
        [SerializeField] Image fillImage;
        [SerializeField] Image fillDoneImage;
        [SerializeField] Image frameImage;

        [Header("しまの流れ（今の工程の大きいバーだけ）")]
        [Tooltip("ui.gauge.fill の絵のしま1周期（原画の px）。絵を差し替えたらここも直す。継ぎ目が出ないようにこの整数倍で切り出す")]
        [SerializeField] float stripePeriod = 673f / 11f;
        [Tooltip("1枚に切り出す幅（しまの周期の何個ぶんか）。横へずらすとき、並べた絵が枠から出る分もこの幅で決まるので1周期にしてある")]
        [SerializeField] int stripeCycles = 1;
        [Tooltip("しま1周期ぶん動くのにかかる秒数")]
        [SerializeField] float stripeSeconds = 0.7f;

        const string ClipName = "StripeClip";
        const string StripesName = "Stripes";

        // 切り出したしまの絵（このバーが作ったときだけ持つ。共有の絵は壊さない）
        Sprite _slice;
        RectTransform _stripes;
        GameObject _clip;
        bool _clipLooked;
        float _phase;

        public RectTransform Fill => mask;
        public RectTransform Content => content;
        public float Ratio { get; private set; }
        // しまを流せる状態か。絵が足りないとき（ダミーの絵など）は流さず、元の1枚絵のまま出す
        public bool HasStripes => Stripes() != null;
        // しまの位置（0〜1。1周期のうちのどこか）。止まっても戻らない
        public float StripePhase => _phase;
        // 流れる層の横のずれ（content の単位）。テストと撮影用
        public float StripeOffset => Stripes() != null ? _stripes.anchoredPosition.x : 0f;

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
            var clip = FindClip();
            if (clip != null) clip.GetComponent<Image>().sprite = fill;
        }

        // 完成した工程の中身の絵に替える
        public void SetDone(bool done)
        {
            fillImage.gameObject.SetActive(!done);
            fillDoneImage.gameObject.SetActive(done);
            var clip = FindClip();
            if (clip != null) clip.SetActive(!done);
        }

        // 中身の絵（fill）の中央から、しまの周期の整数倍の幅を切り出して並べ、流せるようにする。
        // 切り出せないとき（絵が小さい・無いとき）は何も足さず、今までの1枚絵のままにする。
        // 作った絵は破棄できるように持つ。fill 自体は共有なので触らない
        public void EnableStripes(Sprite fill)
        {
            DestroySlice();
            _stripes = null;
            FindClip();
            if (fill == null || stripePeriod <= 0f || stripeCycles < 1) return;

            var sliceWidth = stripePeriod * stripeCycles;
            var source = fill.rect;
            // 左右の丸みは高さの半分ほど。そこに掛からない幅だけを切り出す
            if (sliceWidth + source.height > source.width || content.rect.width <= 0f) return;

            var uiPerPixel = content.rect.width / source.width;
            var sourceX = (source.width - sliceWidth) / 2f;
            _slice = Sprite.Create(fill.texture, new Rect(source.x + sourceX, source.y, sliceWidth, source.height),
                new Vector2(0.5f, 0.5f), fill.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            _slice.name = fill.name + ".Stripe";
            var tileUi = sliceWidth * uiPerPixel;

            if (_clip == null) _clip = CreateClip(fill);
            _clip.GetComponent<Image>().sprite = fill;
            _clip.SetActive(!fillDoneImage.gameObject.activeSelf);

            var holder = _clip.transform.Find(StripesName);
            if (holder == null) holder = CreateStripes(_clip.transform);
            _stripes = (RectTransform)holder;
            for (var i = _stripes.childCount - 1; i >= 0; i--)
            {
                // Destroy はフレームの終わりに効くので、その間は描かれないようにしておく
                var old = _stripes.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }

            // 元の絵のしまと同じ位置から始まるように、切り出した位置を基準に並べる。
            // 1周期ぶんまで右へずらしても左端が見えないよう、左へ1枚ぶん余分に置く（枠から出るのは左右とも2枚ぶんまで）
            var start = sourceX * uiPerPixel;
            var first = start - Mathf.Ceil(start / tileUi) * tileUi - tileUi;
            var count = Mathf.CeilToInt((content.rect.width - first) / tileUi);
            for (var i = 0; i < count; i++) CreateTile(_stripes, first + i * tileUi, tileUi, _slice);
            ApplyPhase();
        }

        // 複製された行は、複製元で作った層を子として持っている（フィールドは複製されないので、見つけて使う）
        RectTransform Stripes()
        {
            if (_stripes != null) return _stripes;
            var clip = FindClip();
            var holder = clip != null ? clip.transform.Find(StripesName) : null;
            _stripes = holder != null ? (RectTransform)holder : null;
            return _stripes;
        }

        // しま1周期ぶんの横幅（content の単位）。元の絵の幅と今の枠の幅から出す
        float PeriodUi()
        {
            var clip = FindClip();
            var sprite = clip != null ? clip.GetComponent<Image>().sprite : null;
            return sprite != null && sprite.rect.width > 0f ? stripePeriod * content.rect.width / sprite.rect.width : 0f;
        }

        // 流れる位置を進める。割合も、ほかの動きも変えない
        public void Flow(float deltaTime)
        {
            if (Stripes() == null || stripeSeconds <= 0f || deltaTime <= 0f) return;
            _phase = Mathf.Repeat(_phase + deltaTime / stripeSeconds, 1f);
            ApplyPhase();
        }

        void ApplyPhase() => _stripes.anchoredPosition = new Vector2(_phase * PeriodUi(), 0f);

        GameObject FindClip()
        {
            if (_clip != null || _clipLooked) return _clip;
            _clipLooked = true;
            var found = content.Find(ClipName);
            _clip = found != null ? found.gameObject : null;
            return _clip;
        }

        GameObject CreateClip(Sprite fill)
        {
            var clip = new GameObject(ClipName, typeof(RectTransform), typeof(Image), typeof(Mask));
            clip.layer = gameObject.layer;
            var rect = (RectTransform)clip.transform;
            rect.SetParent(content, false);
            Stretch(rect);
            var image = clip.GetComponent<Image>();
            image.sprite = fill;
            image.raycastTarget = false;
            // 絵は描かず、形だけを切り抜きに使う
            clip.GetComponent<Mask>().showMaskGraphic = false;
            return clip;
        }

        RectTransform CreateStripes(Transform parent)
        {
            var holder = new GameObject(StripesName, typeof(RectTransform));
            holder.layer = gameObject.layer;
            var rect = (RectTransform)holder.transform;
            rect.SetParent(parent, false);
            Stretch(rect);
            return rect;
        }

        void CreateTile(RectTransform parent, float x, float width, Sprite sprite)
        {
            var tile = new GameObject("Tile", typeof(RectTransform), typeof(Image));
            tile.layer = gameObject.layer;
            var rect = (RectTransform)tile.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, 0f);
            rect.anchoredPosition = new Vector2(x, 0f);
            var image = tile.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        void DestroySlice()
        {
            if (_slice == null) return;
            Destroy(_slice);
            _slice = null;
        }

        // 非表示のままの型の行には OnDestroy が届かないので、持ち主（HudView）からも呼べるようにする
        public void ReleaseStripes() => DestroySlice();

        void OnDestroy() => DestroySlice();
    }
}
