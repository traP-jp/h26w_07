using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 営業中の操作の案内（W87）の View。受け渡し口の Shift、鍋の移動、火の移動と火力の3つを出す。
    // 部品は HUD の Canvas の下に実行時に作る（Hud.prefab には置かない）。一番下に描き、ほかの HUD を隠さない。
    // 何を出すか・どこに出すかは Presenter が決め、ここでは渡された秒数ぶんの動きだけを作る。自分では時間を進めない。
    public sealed class InputHintView : MonoBehaviour
    {
        const float FontSize = 56f;
        const float RowHeight = 72f;
        const float IconSize = 72f;
        const float IconGap = 12f;
        // 一度も出していない間の置き場所。隠れていても、注文カードなどほかの部品と重ねない
        static readonly Vector2 RestPosition = new Vector2(1920f, 700f);

        sealed class Row
        {
            public TMP_Text Text;
            public Image Icon;
            // 文字と絵を合わせた幅。出していなければ 0
            public float Width;

            public bool Shown => Text.gameObject.activeSelf;
        }

        sealed class Hint
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Row[] Rows;
            public bool Fades;
            public float Seconds;
            public Vector2 Center = RestPosition;

            public bool Shown => Rect.gameObject.activeSelf;

            public void Pose()
            {
                Rect.anchoredPosition = Center + new Vector2(0f, InputHintMotion.Bounce(Seconds));
                Group.alpha = Fades ? InputHintMotion.FadeAlpha(Seconds) : 1f;
            }
        }

        Hint _port;
        Hint _pot;
        Hint _fire;

        // 案内の箱。大きさは、今出している行に合わせた sizeDelta
        public RectTransform Port => _port.Rect;
        public RectTransform Pot => _pot.Rect;
        public RectTransform Fire => _fire.Rect;
        public CanvasGroup PortGroup => _port.Group;
        public CanvasGroup PotGroup => _pot.Group;
        public CanvasGroup FireGroup => _fire.Group;
        public TMP_Text PortText => _port.Rows[0].Text;
        public TMP_Text PotText => _pot.Rows[0].Text;
        public TMP_Text FireMoveText => _fire.Rows[0].Text;
        public TMP_Text FirePowerText => _fire.Rows[1].Text;
        public Image PowerIcon => _fire.Rows[1].Icon;

        public static InputHintView Create(RectTransform parent, TMP_FontAsset font, Material material)
        {
            var root = NewRect("InputHints", parent);
            root.gameObject.SetActive(false);
            root.SetAsFirstSibling();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = Vector2.zero;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            var view = root.gameObject.AddComponent<InputHintView>();
            Row NewRow(string name, Transform owner, bool icon) => new Row
            {
                Text = NewText(name, owner, font, material),
                Icon = icon ? NewIcon(name + "Icon", owner) : null
            };
            view._port = NewHint("PortHint", root, false);
            view._port.Rows = new[] { NewRow("Interact", view._port.Rect, false) };
            view._pot = NewHint("PotHint", root, true);
            view._pot.Rows = new[] { NewRow("PotMove", view._pot.Rect, false) };
            view._fire = NewHint("FireHint", root, true);
            view._fire.Rows = new[] { NewRow("FireMove", view._fire.Rect, false), NewRow("Power", view._fire.Rect, true) };
            return view;
        }

        // 停止中などに、動きの途中のまま全部を隠す・戻す。案内ごとの時刻は変えない
        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        // 文言が null の行は出さない。出す行が無ければ、その案内をすぐに隠す

        public void ShowPort(string text) => Show(_port, text, null, null);

        public void ShowPot(string text) => Show(_pot, text, null, null);

        public void ShowFire(string moveText, Sprite powerIcon, string powerText) =>
            Show(_fire, moveText, powerIcon, powerText);

        public void PlacePort(Vector2 center) => Place(_port, center);

        public void PlacePot(Vector2 center) => Place(_pot, center);

        public void PlaceFire(Vector2 center) => Place(_fire, center);

        // 出したまま別の口に移るときに、跳ねを最初からにする
        public void RestartPort()
        {
            _port.Seconds = 0f;
            _port.Pose();
        }

        public void Advance(float seconds)
        {
            Advance(_port, seconds);
            Advance(_pot, seconds);
            Advance(_fire, seconds);
        }

        public void Release()
        {
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        static void Advance(Hint hint, float seconds)
        {
            if (!hint.Shown) return;
            hint.Seconds += seconds;
            hint.Pose();
        }

        static void Place(Hint hint, Vector2 center)
        {
            hint.Center = center;
            hint.Pose();
        }

        static void Show(Hint hint, string first, Sprite secondIcon, string second)
        {
            bool show = first != null || second != null;
            if (!show)
            {
                if (hint.Shown) hint.Rect.gameObject.SetActive(false);
                return;
            }
            bool appearing = !hint.Shown;
            if (appearing)
            {
                hint.Rect.gameObject.SetActive(true);
                hint.Seconds = 0f;
            }
            bool changed = SetRow(hint.Rows[0], first, null);
            if (hint.Rows.Length > 1) changed |= SetRow(hint.Rows[1], second, secondIcon);
            if (changed) Arrange(hint);
            if (appearing) hint.Pose();
        }

        // 変わったときだけ書き換え、幅を測り直す
        static bool SetRow(Row row, string text, Sprite icon)
        {
            bool show = text != null;
            if (row.Shown == show && (!show || (row.Text.text == text && (row.Icon == null || row.Icon.sprite == icon))))
                return false;
            row.Text.gameObject.SetActive(show);
            if (row.Icon != null)
            {
                row.Icon.sprite = icon;
                row.Icon.gameObject.SetActive(show && icon != null);
            }
            row.Width = 0f;
            if (!show) return true;
            row.Text.text = text;
            row.Width = row.Text.GetPreferredValues(text).x;
            row.Text.rectTransform.sizeDelta = new Vector2(row.Width, RowHeight);
            if (row.Icon != null && icon != null) row.Width += IconSize + IconGap;
            return true;
        }

        // 出している行を上から詰め、絵と文字を合わせて左右の中央に置く
        static void Arrange(Hint hint)
        {
            int count = 0;
            float width = 0f;
            foreach (var row in hint.Rows)
            {
                if (!row.Shown) continue;
                count++;
                width = Mathf.Max(width, row.Width);
            }
            hint.Rect.sizeDelta = new Vector2(width, count * RowHeight);
            float y = (count - 1) * RowHeight / 2f;
            foreach (var row in hint.Rows)
            {
                if (!row.Shown) continue;
                var text = row.Text.rectTransform;
                // 絵があるときは、その分だけ文字を右へ寄せる
                text.anchoredPosition = new Vector2((row.Width - text.sizeDelta.x) / 2f, y);
                if (row.Icon != null) row.Icon.rectTransform.anchoredPosition = new Vector2((IconSize - row.Width) / 2f, y);
                y -= RowHeight;
            }
        }

        static Hint NewHint(string name, RectTransform root, bool fades)
        {
            var rect = NewRect(name, root);
            // 絶対の座標（左下が原点）で置く
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.sizeDelta = new Vector2(RowHeight, RowHeight);
            rect.anchoredPosition = RestPosition;
            rect.gameObject.SetActive(false);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            return new Hint { Rect = rect, Group = group, Fades = fades };
        }

        static TMP_Text NewText(string name, Transform owner, TMP_FontAsset font, Material material)
        {
            // 親は非表示なので、TMP の初期設定（Awake）を済ませてから書体などを決め、その後で親に入れる
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSharedMaterial = material;
            text.fontSize = FontSize;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(RowHeight, RowHeight);
            text.gameObject.layer = owner.gameObject.layer;
            text.transform.SetParent(owner, false);
            text.gameObject.SetActive(false);
            return text;
        }

        static Image NewIcon(string name, Transform owner)
        {
            var rect = NewRect(name, owner);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.gameObject.SetActive(false);
            var image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
