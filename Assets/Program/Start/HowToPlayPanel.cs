using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Keys = Hackathon26Win07.Contracts.Common.CommonUiTextKeys;

namespace Hackathon26Win07.Start
{
    // Figma 11-1 の左上基準の座標を、配置するときだけ Canvas の単位に直す。
    sealed class HowToPlayPanel
    {
        const float Unit = 2f;
        static readonly Color Ink = Rgb(0x39239E);
        static readonly Color Cream = Rgb(0xFFFDFA);
        static readonly Color Lavender = Rgb(0x6564BD);
        readonly Dictionary<int, Sprite> corners = new Dictionary<int, Sprite>();
        readonly TMP_FontAsset pop, body;
        readonly Func<Sprite, Sprite> keep;
        readonly GameObject overlay;
        readonly Button close, closeX;
        readonly HowToPlayCancel closeCancel, closeXCancel;
        UnityAction onConfirm, onCancel;

        internal bool Visible => overlay.activeSelf;

        internal HowToPlayPanel(Transform parent, TMP_FontAsset pop, TMP_FontAsset body,
            Func<string, string> text, Func<Sprite, Sprite> keep)
        {
            this.pop = pop;
            this.body = body;
            this.keep = keep;
            var dim = Box(parent, "HowToPlayOverlay", 0, 0, 0, 0, 0, new Color32(0, 0, 0, 153));
            overlay = dim.gameObject;
            overlay.SetActive(false);
            dim.raycastTarget = true;
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;

            var frame = Rect(dim.transform, "HowToPlayPanel", 0, 0, 1113.6f, 799.2f);
            frame.anchorMin = frame.anchorMax = Vector2.one * 0.5f;
            frame.anchoredPosition = new Vector2(-0.2f, 0.4f) * Unit;
            Box(frame, "Shadow", 7, 8, 1113.6f, 799.2f, 38.5f, Ink);
            Border(frame, "Window", 0, 0, 1113.6f, 799.2f, 38.5f, 6.2f, Ink, Cream);
            Box(frame, "Header", 6.2f, 6.2f, 1101.2f, 122.8f, 32.3f, Lavender);
            Box(frame, "HeaderBase", 6.2f, 90, 1101.2f, 39, 0, Lavender);
            Label(frame, "Title", text(Keys.HowToPlay), 556.8f, 65, 800, 90, pop, 55, Color.white)
                .characterSpacing = 8;

            closeX = CreateCloseX(frame);
            closeXCancel = closeX.GetComponent<HowToPlayCancel>();
            var pan = Card(frame, 48, "Pan", Rgb(0xC9CCF0), Rgb(0xF4F5FF), Lavender,
                text(Keys.HowToPlayPanRole), HowToPlayArt.Pan(), 182);
            var fire = Card(frame, 570, "Fire", Rgb(0xF7C8D2), Rgb(0xFFF5F3), Rgb(0xFF6D8A),
                text(Keys.HowToPlayFireRole), HowToPlayArt.Fire(), 156);
            PanControls(pan, text);
            FireControls(fire, text);

            Icon(frame, "Divider", 48, 653, HowToPlayArt.Divider());
            close = CreateClose(frame, text(Keys.Close));
            closeCancel = close.GetComponent<HowToPlayCancel>();
        }

        internal void Show(UnityAction confirm, UnityAction cancel)
        {
            onConfirm = confirm;
            onCancel = cancel;
            close.onClick.AddListener(onConfirm);
            closeX.onClick.AddListener(onConfirm);
            closeCancel.Cancelled = onCancel;
            closeXCancel.Cancelled = onCancel;
            overlay.SetActive(true);
            Canvas.ForceUpdateCanvases();
            close.Select();
        }

        internal void Hide()
        {
            if (onConfirm == null) return;
            close.onClick.RemoveListener(onConfirm);
            closeX.onClick.RemoveListener(onConfirm);
            closeCancel.Cancelled = null;
            closeXCancel.Cancelled = null;
            onConfirm = null;
            onCancel = null;
            if (overlay != null) overlay.SetActive(false);
        }

        internal void KeepFocus()
        {
            // 余白のクリックで EventSystem が選択を外した場合も次の Cancel を受け取る。
            var events = EventSystem.current;
            if (events == null || events.alreadySelecting) return;
            if (events.currentSelectedGameObject != close.gameObject) close.Select();
        }

        Button CreateClose(Transform frame, string closeText)
        {
            var target = Box(frame, "Close", 427, 684, 260, 88, 0, Color.clear);
            target.raycastPadding = Vector4.one * -24f;
            var button = CloseButton(target);
            var root = Rect(target.transform, "Visual", 0, 0, 260, 88);
            var shadow = Box(root, "Shadow", 0, 4, 260, 88, 44, Rgb(0xC5BFE8));
            var border = Box(root, "Border", 0, 0, 260, 88, 44, Rgb(0x8F88C7));
            var face = Box(root, "Face", 4, 4, 252, 80, 40, Rgb(0xFAF8FF));
            var label = Label(root, "CloseLabel", closeText, 130, 44, 210, 62, pop, 30, Rgb(0x554B8F));
            label.characterSpacing = StartView.ButtonSpacing(closeText);
            label.fontSizeMin = 1f;
            // 設定の Close と同じく、当たり判定の中心を基準に各部品を動かす。
            foreach (RectTransform part in root)
            {
                part.anchorMin = Vector2.zero;
                part.anchorMax = Vector2.one;
                part.sizeDelta = Vector2.zero;
                part.anchoredPosition = Vector2.zero;
            }
            shadow.rectTransform.anchoredPosition = Vector2.down * 8f;
            face.rectTransform.sizeDelta = Vector2.one * -16f;
            label.rectTransform.anchorMin = new Vector2(0.05f, 0.08f);
            label.rectTransform.anchorMax = new Vector2(0.95f, 0.92f);
            button.gameObject.AddComponent<HowToPlayButtonFeedback>().Initialize(root, 6f,
                border.rectTransform, face.rectTransform, label.rectTransform);
            return button;
        }

        Button CreateCloseX(Transform frame)
        {
            var target = Box(frame, "CloseX", 1026, 37, 56, 56, 0, Color.clear);
            var button = CloseButton(target);
            var root = Rect(target.transform, "Visual", 0, 0, 56, 56);
            Box(root, "Border", 0, 0, 56, 56, 28, Rgb(0xD1D1EB));
            Box(root, "Face", 3, 3, 50, 50, 25, Rgb(0x8786CC));
            Icon(root, "Cross", 16, 16, HowToPlayArt.Cross());
            button.gameObject.AddComponent<HowToPlayButtonFeedback>().Initialize(root, 0f);
            return button;
        }

        static Button CloseButton(Image target)
        {
            target.raycastTarget = true;
            target.canvasRenderer.cullTransparentMesh = false;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            // × はマウス専用。方向入力で移動する先はなく、選択は Close に保つ。
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            target.gameObject.AddComponent<HowToPlayCancel>();
            return button;
        }

        Transform Card(Transform parent, float x, string name, Color border, Color fill, Color heading,
            string role, Sprite icon, float textWidth)
        {
            var card = Border(parent, name + "Card", x, 152, 496, 484, 24, 3, border, fill).transform;
            Box(card, "RoleHeader", 25, 23, 446, 58, 16, heading);
            Icon(card, "RoleIcon", 223 - textWidth / 2, 34, icon);
            Label(card, "Role", role, 271, 52, textWidth + 8, 48, pop, 26, Color.white);
            return card;
        }

        Transform Control(Transform card, string name, float top, string title, float titleY, string description, float descriptionY)
        {
            var box = Border(card, name, 25, top, 446, 174, 18, 2, Rgb(0xE5DCF7), Color.white).transform;
            Label(box, "Heading", title, 223, titleY, 420, 38, pop, 24, Ink);
            Label(box, "Description", description, 223, descriptionY, 418, 24, body, 14, Rgb(0x6D619E));
            return box;
        }

        void PanControls(Transform card, Func<string, string> text)
        {
            var move = Control(card, "MovePan", 97, text(Keys.HowToPlayMovePan), 26,
                text(Keys.HowToPlayMovePanDescription), 156);
            Key(move, 223, 53.5f, text(Keys.HowToPlayKeyW));
            Key(move, 175, 97.5f, text(Keys.HowToPlayKeyA));
            Key(move, 223, 97.5f, text(Keys.HowToPlayKeyS));
            Key(move, 271, 97.5f, text(Keys.HowToPlayKeyD));

            var transfer = Control(card, "Transfer", 287, text(Keys.HowToPlayTransfer), 44,
                text(Keys.HowToPlayTransferDescription), 139);
            // 「左」を明示するため、元の 156px から幅を広げる。⇧ は共通フォントにない。
            var shift = Keycap(transfer, 223, 70.5f, 188, 48);
            Icon(shift, "ShiftArrow", 44, 13, HowToPlayArt.ShiftArrow());
            Label(shift, "KeyLabel", text(Keys.HowToPlayKeyShift), 107, 24, 88, 38, body, 22, Ink);
        }

        void FireControls(Transform card, Func<string, string> text)
        {
            var move = Control(card, "MoveFire", 97, text(Keys.HowToPlayMoveFire), 22,
                text(Keys.HowToPlayMoveFireDescription), 161);
            Key(move, 140.5f, 58, text(Keys.HowToPlayKeyUp), true);
            Key(move, 97.5f, 97, text(Keys.HowToPlayKeyLeft), true);
            Key(move, 140.5f, 97, text(Keys.HowToPlayKeyDown), true);
            Key(move, 183.5f, 97, text(Keys.HowToPlayKeyRight), true);
            Or(move, 247.5f, text(Keys.HowToPlayOr));
            Device(move, 330, 131, text(Keys.HowToPlayStick), HowToPlayArt.Stick());

            var heat = Control(card, "AdjustHeat", 287, text(Keys.HowToPlayAdjustHeat), 22,
                text(Keys.HowToPlayAdjustHeatDescription), 160);
            Device(heat, 146, 130, text(Keys.HowToPlayScroll), HowToPlayArt.Scroll());
            Or(heat, 228.5f, text(Keys.HowToPlayOr));
            Device(heat, 305.5f, 130, text(Keys.HowToPlayKnob), HowToPlayArt.Knob());
        }

        void Device(Transform parent, float x, float y, string label, Sprite sprite)
        {
            Icon(parent, "DeviceIcon", x - sprite.rect.width / (2 * Unit), 49, sprite);
            Label(parent, "Device", label, x, y, 85, 25, body, 15, Ink);
        }

        void Or(Transform parent, float x, string value)
        {
            Border(parent, "OrBadge", x - 31, 79.5f, 62, 30, 15, 1.5f, Rgb(0xD2C8F0), Rgb(0xF3EDFF));
            Label(parent, "Or", value, x, 94.5f, 54, 23, body, 13, Lavender);
        }

        void Key(Transform parent, float x, float top, string value, bool arrow = false)
        {
            float w = arrow ? 38 : 42, h = arrow ? 34 : 38;
            var key = Keycap(parent, x, top, w, h);
            Label(key, "KeyLabel", value, w / 2, h / 2, w - 6, h - 6, body, arrow ? 15 : 18, Ink);
        }

        Transform Keycap(Transform parent, float x, float top, float width, float height)
        {
            Box(parent, "KeyShadow", x - width / 2, top + 4, width, height, 10, Ink);
            return Border(parent, "Keycap", x - width / 2, top, width, height, 10, 2.6f, Ink, Cream).transform;
        }

        Image Border(Transform parent, string name, float x, float y, float w, float h, float radius,
            float stroke, Color outline, Color fill)
        {
            var border = Box(parent, name, x, y, w, h, radius, outline);
            Box(border.transform, "Fill", stroke, stroke, w - stroke * 2, h - stroke * 2, radius - stroke, fill);
            return border;
        }

        Image Box(Transform parent, string name, float x, float y, float w, float h, float radius, Color color)
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            int r = Mathf.RoundToInt(radius * Unit);
            if (r > 0)
            {
                if (!corners.TryGetValue(r, out var sprite)) corners[r] = sprite = keep(TitleArt.RoundedRect(r));
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        void Icon(Transform parent, string name, float x, float y, Sprite sprite)
        {
            var rect = Rect(parent, name, x, y, sprite.rect.width / Unit, sprite.rect.height / Unit);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = keep(sprite);
        }

        static TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h,
            TMP_FontAsset font, float size, Color color)
        {
            var rect = Rect(parent, name, x - w / 2, y - h / 2, w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.font = font;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSize = label.fontSizeMax = size * Unit;
            label.fontSizeMin = size * Unit * 0.75f;
            label.enableAutoSizing = true;
            label.text = text;
            return label;
        }

        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.anchoredPosition = new Vector2(x + w / 2, -y - h / 2) * Unit;
            rect.sizeDelta = new Vector2(w, h) * Unit;
            return rect;
        }

        static Color32 Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
