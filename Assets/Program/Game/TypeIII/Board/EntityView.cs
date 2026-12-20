using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の上の1つのもの（鍋・炎・虫・落下物など）の View（制作データ管理設計書 12.4）。
    // GameObject の位置は足元（論理座標の位置を投影した点）。見た目はすべて外から渡され、ファイルは読まない。
    //
    // 子の構成:
    //   __visual   歪み M の外側（回転 φ と拡大 (sx, sy)）
    //     __art    回転 θ と倍率 scale。SpriteRenderer を持つ
    //       __content  鍋の中の料理。鍋と同じ範囲に重ね、重なり順は鍋の1つ手前
    //     __plate  料理の下に敷く皿（納品の演出だけ。ShowPlate を呼んだときだけ作る）。
    //              __art と同じ式（ずれ v・回転 θ・倍率）を皿自身の値で当て、重なり順は鍋と同じ
    //   __shadow   影（Field の Layer）。歪みはかけない
    [SelectionBase]
    public sealed class EntityView : MonoBehaviour
    {
        public const string VisualName = "__visual";
        public const string ArtName = "__art";
        public const string ContentName = "__content";
        public const string PlateName = "__plate";
        public const string MaskName = "__mask";
        public const string ShadowName = "__shadow";

        [SerializeField] string slotId;
        [SerializeField] Material spriteMaterial;

        Transform _visual;
        Transform _art;
        SpriteRenderer _renderer;
        SpriteRenderer _content;
        SpriteRenderer _plate;
        SpriteRenderer _shadow;

        Linear2 _distortion = Linear2.Identity;
        EntityVisual _visualValue;
        EntityVisual _plateValue;
        bool _hasVisual;
        float _stretch;
        // 納品の演出で、箱の絵の形に切り抜かれるか。あとから作る皿にも同じ値を当てる
        SpriteMaskInteraction _maskInteraction = SpriteMaskInteraction.None;

        // 足元と影を固定し、投影した絵だけを上下に弾ませる。再描画でも伸縮を保つ。
        internal void SetTransferPose(float height, float stretch, float contentAlpha)
        {
            _stretch = stretch;
            _visual.localPosition = Vector3.up * height;
            SetContentAlpha(contentAlpha);
            ApplyTransforms();
        }

        // 表示しているスロット。Edit モードのツールはこの値から画像を選ぶ
        public string SlotId
        {
            get => slotId;
            set => slotId = value;
        }

        // 子を作る前に呼ぶ。null なら SpriteRenderer の既定のマテリアル
        public Material SpriteMaterial
        {
            get => spriteMaterial;
            set => spriteMaterial = value;
        }

        public void Show(EntityVisual visual)
        {
            EnsureChildren();
            _visualValue = visual;
            _hasVisual = true;
            _renderer.sprite = visual.Sprite;
            _renderer.color = visual.Color;
            _renderer.sortingLayerName = visual.SortingLayer;
            _renderer.enabled = visual.Sprite != null;
            _content.sortingLayerName = visual.SortingLayer;
            ApplyTransforms();
        }

        // 鍋の中の料理を、鍋の画像と同じ範囲（左下をそろえる）に重ねる（12.4、D07 2章）。
        // 料理のスロットの pivot・scale・elevation は使わない
        public void ShowContent(Sprite sprite)
        {
            EnsureChildren();
            _content.sprite = sprite;
            _content.enabled = sprite != null;
            AlignContent();
        }

        // 料理の下に皿を敷く。Show の後に呼ぶ。本体の絵が透明な、納品の演出だけで使う。
        // 皿は料理の1つ後ろ（鍋の絵と同じ番号）に重ね、料理と同じ透明度で動く。
        internal void ShowPlate(EntityVisual plate)
        {
            EnsureChildren();
            if (_plate == null)
            {
                _plate = AddRenderer(FindOrCreateChild(_visual, PlateName).gameObject);
                _plate.sortingOrder = _renderer.sortingOrder;
                var color = _plate.color;
                color.a = _content.color.a;
                _plate.color = color;
            }
            _plateValue = plate;
            _plate.sprite = plate.Sprite;
            _plate.enabled = plate.Sprite != null;
            _plate.sortingLayerName = plate.SortingLayer;
            if (_hasVisual) ApplyTransforms();
        }

        // 納品の演出で、この絵（本体・料理・皿）を SpriteMask の外だけに見せる（箱の絵の裏に隠れて見える）。
        // None に戻すと切り抜かない。あとから作る子にも同じ値を当てる
        internal void SetMaskInteraction(SpriteMaskInteraction interaction)
        {
            EnsureChildren();
            _maskInteraction = interaction;
            _renderer.maskInteraction = interaction;
            _content.maskInteraction = interaction;
            if (_plate != null) _plate.maskInteraction = interaction;
        }

        // 箱の絵と同じ形の SpriteMask を、箱の絵（__art）の子に作る。箱の姿勢（弾み・伸縮・歪み）と一緒に動く。
        // 絵が無ければ null。後始末は呼んだ側が、この GameObject を破棄して行う
        internal SpriteMask CreateMask()
        {
            EnsureChildren();
            if (_renderer.sprite == null) return null;
            var mask = new GameObject(MaskName).AddComponent<SpriteMask>();
            mask.transform.SetParent(_art, false);
            mask.sprite = _renderer.sprite;
            return mask;
        }

        internal void SetContentAlpha(float alpha)
        {
            var color = _content.color;
            color.a = alpha;
            _content.color = color;
            if (_plate == null) return;
            color = _plate.color;
            color.a = alpha;
            _plate.color = color;
        }

        // 本体の絵の濃さ（残像用）。色は元のまま、透明度だけ alpha にする
        internal void SetBodyAlpha(float alpha)
        {
            EnsureChildren();
            var color = _renderer.color;
            color.a = alpha;
            _renderer.color = color;
        }

        public void HideContent()
        {
            if (_content != null)
            {
                _content.sprite = null;
                _content.enabled = false;
            }
        }

        // 12.2 の M。位置ごとに Presenter が StageProjection.Distortion で求めて渡す
        public void SetDistortion(Linear2 distortion)
        {
            _distortion = distortion;
            if (_hasVisual)
            {
                ApplyTransforms();
            }
        }

        public void SetSortingOrder(int order)
        {
            EnsureChildren();
            _renderer.sortingOrder = order;
            _content.sortingOrder = order + 1;
            if (_plate != null) _plate.sortingOrder = order;
        }

        // 影を足元の近くに描く。localCenter と size は、投影した判定の輪郭を囲む四角から求めた値（12.5）
        public void ShowShadow(Sprite sprite, float alpha, Vector3 localCenter, Vector2 size)
        {
            EnsureChildren();
            _shadow.sprite = sprite;
            _shadow.color = new Color(0f, 0f, 0f, alpha);
            _shadow.enabled = sprite != null && alpha > 0f;
            var t = _shadow.transform;
            t.localPosition = localCenter;
            var bounds = sprite != null ? sprite.bounds.size : Vector3.one;
            t.localScale = new Vector3(
                bounds.x > 0f ? size.x / bounds.x : 0f,
                bounds.y > 0f ? size.y / bounds.y : 0f,
                1f);
        }

        public void HideShadow()
        {
            if (_shadow != null)
            {
                _shadow.enabled = false;
            }
        }

        // 画像のずれ v = (取り込みの接地点 − pivot) × 画像の大きさ × scale + 上向き × elevation。
        // __art の位置は Rθ × v、回転 θ、拡大 scale。__visual の回転は φ、拡大は (sx, sy)。
        // こうすると v と画像の両方に M = Rφ × S × Rθ がかかる
        void ApplyTransforms()
        {
            var decomposition = _distortion.Decompose();

            _visual.localRotation = Quaternion.Euler(0f, 0f, decomposition.Phi * Mathf.Rad2Deg);
            _visual.localScale = new Vector3(decomposition.ScaleX * (1f - 0.6f * _stretch),
                decomposition.ScaleY * (1f + _stretch), 1f);

            PlaceArt(_art, _visualValue, decomposition);
            // 皿は __art の子ではなく __visual の子。鍋の倍率や接地点を掛けず、皿自身のスロットの値で置く。
            if (_plate != null) PlaceArt(_plate.transform, _plateValue, decomposition);
            AlignContent();
        }

        // 位置は Rθ × v、回転は θ、拡大は scale。__art と皿で同じ式を使う
        static void PlaceArt(Transform target, EntityVisual visual, Linear2.Decomposition decomposition)
        {
            var offset = Vector2.zero;
            var sprite = visual.Sprite;
            if (sprite != null)
            {
                offset = Vector2.Scale(ImportPivot(sprite) - visual.Pivot, Size(sprite)) * visual.Scale;
            }
            offset += Vector2.up * visual.Elevation;

            target.localPosition = Linear2.Rotation(decomposition.Theta).Apply(offset);
            target.localRotation = Quaternion.Euler(0f, 0f, decomposition.Theta * Mathf.Rad2Deg);
            target.localScale = new Vector3(visual.Scale, visual.Scale, 1f);
        }

        // 付随する絵にも、鍋と同じ M = Rφ × S × Rθ を適用する。鍋固有の倍率・接地点は引き継がない。
        internal Transform CreateProjectedRoot(string childName)
        {
            var root = new GameObject(childName).transform;
            root.SetParent(_visual, false);
            root.localRotation = _art.localRotation;
            return root;
        }

        // 料理の画像の左下を鍋の画像の左下にそろえる。どちらも __art の中では倍率 1
        void AlignContent()
        {
            var owner = _renderer.sprite;
            var content = _content.sprite;
            if (owner == null || content == null)
            {
                _content.transform.localPosition = Vector3.zero;
                return;
            }
            var ownerBottomLeft = -Vector2.Scale(ImportPivot(owner), Size(owner));
            var contentBottomLeft = -Vector2.Scale(ImportPivot(content), Size(content));
            _content.transform.localPosition = ownerBottomLeft - contentBottomLeft;
        }

        static Vector2 Size(Sprite sprite) => sprite.rect.size / sprite.pixelsPerUnit;

        static Vector2 ImportPivot(Sprite sprite)
        {
            return new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
        }

        void EnsureChildren()
        {
            if (_renderer != null)
            {
                return;
            }
            _visual = FindOrCreateChild(transform, VisualName);
            _art = FindOrCreateChild(_visual, ArtName);
            _renderer = AddRenderer(_art.gameObject);
            _content = AddRenderer(FindOrCreateChild(_art, ContentName).gameObject);
            _content.enabled = false;

            _shadow = AddRenderer(FindOrCreateChild(transform, ShadowName).gameObject);
            _shadow.sortingLayerName = SortingLayers.Field;
            _shadow.sortingOrder = SortingLayers.ShadowOrder;
            _shadow.enabled = false;
        }

        SpriteRenderer AddRenderer(GameObject target)
        {
            var renderer = target.GetComponent<SpriteRenderer>();
            if (renderer == null)
            {
                renderer = target.AddComponent<SpriteRenderer>();
            }
            if (spriteMaterial != null)
            {
                renderer.sharedMaterial = spriteMaterial;
            }
            renderer.maskInteraction = _maskInteraction;
            return renderer;
        }

#if UNITY_EDITOR
        // 同名の別オブジェクトが残っていても、実際に描画に使う参照が欠けていたら作り直す。
        public bool HasPreviewParts => _visual != null && _art != null &&
            _renderer != null && _content != null && _shadow != null;
#endif

        // Edit モードで作った子はシーンに保存しない（制作データ管理設計書 12.4）
        static Transform FindOrCreateChild(Transform parent, string childName)
        {
#if UNITY_EDITOR
            // 手動で置かれた同名の子を絵や影として上書きしない。
            if (!Application.isPlaying)
            {
                var preview = new GameObject(childName, typeof(PreviewPart));
                preview.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
                preview.transform.SetParent(parent, false);
                return preview.transform;
            }
#endif
            var existing = parent.Find(childName);
            if (existing != null)
            {
                return existing;
            }
            var child = new GameObject(childName);
            child.transform.SetParent(parent, false);
            return child.transform;
        }
    }
}
