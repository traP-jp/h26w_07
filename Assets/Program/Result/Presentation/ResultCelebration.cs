using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Result
{
    // 最高得点を更新したときの演出の物（「新記録！」の札・光る縁2つ・紙吹雪）。更新ありの Show が初めて来たときに
    // まとめて1回だけ作り、時刻の姿にする。SetActive は使わず、CanvasGroup の alpha で出し入れする
    // （OnDisable の中で子の SetActive を呼ぶと Unity がエラーを出すことがあるため）。
    // 作った Sprite・Texture2D は keep を通して呼び出し側（ResultView）が破棄する。GameObject は View の子なので、View と一緒に消える。
    internal sealed class ResultCelebration
    {
        // 色（結果の見本 kurabe-pop-result-settings.html の --accent・--hot・--cool・--alt・--ink）
        static readonly Color Accent = new Color32(0xFF, 0x6D, 0x8A, 0xFF);
        static readonly Color Hot = new Color32(0xFF, 0xD0, 0x56, 0xFF);
        static readonly Color Cool = new Color32(0x93, 0xED, 0xDF, 0xFF);
        static readonly Color Alt = new Color32(0xFF, 0xC5, 0x97, 0xFF);
        // 中華の朱色。Game の HudView.ClockDangerColor と同じ値（Result は Game を参照できないので値だけ持つ）
        static readonly Color Vermilion = new Color32(0xE8, 0x41, 0x2B, 0xFF);
        static readonly Color Ink = new Color32(0x39, 0x23, 0x9E, 0xFF);
        // 紙片の色の番号 0〜4
        static readonly Color[] ConfettiColors = { Accent, Hot, Cool, Alt, Vermilion };

        // 領域の大きさがまだ決まっていないときの、基準の解像度
        static readonly Vector2 ReferenceArea = new Vector2(3840f, 2160f);

        readonly Func<Sprite, Sprite> keep;
        readonly int layer;
        readonly CanvasGroup stamp;
        readonly RectTransform stampRect;
        readonly TMP_Text stampLabel;
        readonly CanvasGroup scoreGlow;
        readonly CanvasGroup highScoreGlow;
        readonly CanvasGroup confetti;
        readonly RectTransform confettiRect;
        readonly ConfettiPiece[] pieces;
        readonly RectTransform[] pieceRects;
        readonly Image[] pieceImages;

        internal ResultCelebration(RectTransform total, RectTransform highScoreLabel, RectTransform highScore,
            Transform confettiAfter, TMP_Text heading, Func<Sprite, Sprite> keep)
        {
            this.keep = keep;
            var receipt = (RectTransform)total.parent;
            layer = receipt.gameObject.layer;

            scoreGlow = Glow("ScoreGlow", total, 72);
            var glow = scoreGlow.GetComponent<RectTransform>();
            glow.anchorMin = Vector2.zero;
            glow.anchorMax = Vector2.one;
            glow.sizeDelta = new Vector2(44f, 44f);

            highScoreGlow = Glow("HighScoreGlow", receipt, 44);
            glow = highScoreGlow.GetComponent<RectTransform>();
            glow.anchorMin = highScoreLabel.anchorMin;
            glow.anchorMax = highScore.anchorMax;
            glow.sizeDelta = new Vector2(44f, 0f);

            // 札
            var board = Create("NewRecordStamp", receipt, typeof(Image), typeof(CanvasGroup));
            stampRect = (RectTransform)board.transform;
            // 用紙の右上。見出しの右で、金具と重ならない
            stampRect.anchorMin = stampRect.anchorMax = new Vector2(0.854f, 0.901f);
            stampRect.pivot = new Vector2(0.5f, 0.5f);
            stampRect.sizeDelta = new Vector2(560f, 176f);
            Paint(board.GetComponent<Image>(), keep(ScreenSprites.RoundedRect(40, RoundedCorners.All)), Ink);
            stamp = Invisible(board.GetComponent<CanvasGroup>());

            var face = Create("Face", stampRect, typeof(Image));
            Stretch((RectTransform)face.transform, new Vector2(-20f, -20f));
            Paint(face.GetComponent<Image>(), keep(ScreenSprites.RoundedRect(30, RoundedCorners.All)), Hot);

            var label = Create("NewRecordLabel", stampRect, typeof(TextMeshProUGUI));
            Stretch((RectTransform)label.transform, new Vector2(-64f, -32f));
            stampLabel = label.GetComponent<TextMeshProUGUI>();
            stampLabel.font = heading.font;
            stampLabel.fontSharedMaterial = heading.fontSharedMaterial;
            stampLabel.color = Ink;
            stampLabel.alignment = TextAlignmentOptions.Center;
            stampLabel.enableAutoSizing = true;
            stampLabel.fontSizeMin = 1f;
            stampLabel.fontSizeMax = 112f;
            stampLabel.textWrappingMode = TextWrappingModes.NoWrap;
            stampLabel.richText = false;
            stampLabel.raycastTarget = false;

            // 紙吹雪。立ち絵より手前、伝票とその影より後ろ（数字とボタンを隠さない）
            var root = Create("Confetti", confettiAfter.parent, typeof(CanvasGroup));
            confettiRect = (RectTransform)root.transform;
            Stretch(confettiRect, Vector2.zero);
            confettiRect.SetSiblingIndex(confettiAfter.GetSiblingIndex() + 1);
            confetti = Invisible(root.GetComponent<CanvasGroup>());

            var rounded = keep(ScreenSprites.RoundedRect(10, RoundedCorners.All));
            var star = keep(ResultArt.Star(64));
            pieces = ResultConfetti.Create();
            pieceRects = new RectTransform[pieces.Length];
            pieceImages = new Image[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = Create("Piece", confettiRect, typeof(Image));
                var rect = (RectTransform)piece.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = pieces[i].Size;
                var image = piece.GetComponent<Image>();
                bool isStar = pieces[i].Shape == ConfettiShape.Star;
                Paint(image, isStar ? star : rounded, ConfettiColors[pieces[i].Color]);
                image.type = isStar ? Image.Type.Simple : Image.Type.Sliced;
                image.enabled = false;
                pieceRects[i] = rect;
                pieceImages[i] = image;
            }
            Hide();
        }

        // 光る縁。下は --accent の太い縁、上は6内側に --hot の細い縁を重ねる（明るい札の上でも見えるように2色）
        CanvasGroup Glow(string name, RectTransform parent, int radius)
        {
            var go = Create(name, parent, typeof(CanvasGroup));
            var rect = (RectTransform)go.transform;
            var outer = Create("Outer", rect, typeof(Image));
            Stretch((RectTransform)outer.transform, Vector2.zero);
            Paint(outer.GetComponent<Image>(), keep(ScreenSprites.Ring(radius, 22)), Accent);
            var inner = Create("Inner", rect, typeof(Image));
            Stretch((RectTransform)inner.transform, new Vector2(-12f, -12f));
            Paint(inner.GetComponent<Image>(), keep(ScreenSprites.Ring(radius - 6, 10)), Hot);
            return Invisible(go.GetComponent<CanvasGroup>());
        }

        GameObject Create(string name, Transform parent, params Type[] components)
        {
            var types = new Type[components.Length + 1];
            types[0] = typeof(RectTransform);
            Array.Copy(components, 0, types, 1, components.Length);
            var go = new GameObject(name, types) { layer = layer };
            go.transform.SetParent(parent, false);
            return go;
        }

        static void Stretch(RectTransform rect, Vector2 sizeDelta)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = sizeDelta;
        }

        static void Paint(Image image, Sprite sprite, Color color)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
        }

        // 押下を受けず、最初は見えない
        static CanvasGroup Invisible(CanvasGroup group)
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            return group;
        }

        internal void SetLabel(string text) => stampLabel.text = text;

        internal void Hide()
        {
            stamp.alpha = 0f;
            HideEffects();
        }

        // 縁と紙吹雪だけを隠す
        void HideEffects()
        {
            scoreGlow.alpha = 0f;
            highScoreGlow.alpha = 0f;
            HideConfetti();
        }

        void HideConfetti()
        {
            confetti.alpha = 0f;
            foreach (var image in pieceImages) image.enabled = false;
        }

        // 数字が終わってからの秒 x の姿にする。x が負なら Hide と同じ
        internal void Apply(float x)
        {
            if (x < 0f)
            {
                Hide();
                return;
            }
            stamp.alpha = ResultRecordMotion.StampVisible(x) ? 1f : 0f;
            float scale = ResultRecordMotion.StampScale(x);
            stampRect.localScale = new Vector3(scale, scale, 1f);
            stampRect.localEulerAngles = new Vector3(0f, 0f, ResultRecordMotion.StampAngle);

            float glow = ResultRecordMotion.Glow(x);
            scoreGlow.alpha = glow;
            highScoreGlow.alpha = glow;

            float seconds = x - ResultRecordMotion.PayoffAt;
            if (seconds <= 0f || seconds >= ResultRecordMotion.ConfettiSeconds)
            {
                HideConfetti();
                return;
            }
            var area = confettiRect.rect.size;
            if (area.x <= 0f || area.y <= 0f) area = ReferenceArea;
            confetti.alpha = 1f;
            for (int i = 0; i < pieces.Length; i++)
            {
                bool shown = ResultConfetti.TryEvaluate(pieces[i], seconds, area, out var position, out float angle);
                pieceImages[i].enabled = shown;
                if (!shown) continue;
                pieceRects[i].anchoredPosition = position;
                pieceRects[i].localEulerAngles = new Vector3(0f, 0f, angle);
            }
        }

        // 最後の姿。札は 1.0 倍・-4° で見え、縁と紙吹雪は見えない
        internal void Finish()
        {
            stamp.alpha = 1f;
            stampRect.localScale = Vector3.one;
            stampRect.localEulerAngles = new Vector3(0f, 0f, ResultRecordMotion.StampAngle);
            HideEffects();
        }
    }
}
