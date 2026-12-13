using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Hackathon26Win07.Start
{
    public sealed class StartView : MonoBehaviour
    {
        [SerializeField] GameObject menu;
        [SerializeField] Image logo;
        [SerializeField] Image pot;
        [SerializeField] Image fire;
        [SerializeField] Text score;
        [SerializeField] Text highScoreLabel;
        [SerializeField] Button play;
        [SerializeField] Button settings;
        Font font;

        internal Button Play => play;
        internal Button Settings => settings;

        void Awake()
        {
            GetComponent<Canvas>().worldCamera = Camera.main;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Title Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }

            font = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Yu Gothic UI", "Meiryo", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP"
            }, 96);
            // Scene の Scope が先に初期化したボタン文言にも同じフォントを使う。
            foreach (var label in GetComponentsInChildren<Text>(true))
                label.font = font;
        }

        internal void ShowArtwork(Sprite title, Sprite potStanding, Sprite fireStanding, Sprite button)
        {
            SetArtwork(logo, title);
            SetArtwork(pot, potStanding);
            SetArtwork(fire, fireStanding);
            SetArtwork(play.image, button);
            SetArtwork(settings.image, button);
        }

        static void SetArtwork(Image image, Sprite sprite)
        {
            // 仮表示用の色で共有画像を着色しない。画像の寿命は Root が管理する。
            image.color = Color.white;
            image.sprite = sprite;
            image.preserveAspect = true;
        }

        internal void ShowLabels(string highScore, string start, string openSettings)
        {
            highScoreLabel.text = highScore;
            Caption(play.transform, start);
            Caption(settings.transform, openSettings);
        }

        void Caption(Transform parent, string value)
        {
            var label = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            // 下部22%の仮画像IDと、日本語フォントで枠から下にはみ出す字形の間を空ける。
            label.rectTransform.anchorMin = new Vector2(0.04f, 0.38f);
            label.rectTransform.anchorMax = new Vector2(0.96f, 1f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = font;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 1;
            label.resizeTextMaxSize = 110;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = value;
        }

        internal void ShowScore(int value)
        {
            score.text = value.ToString();
            menu.SetActive(true);
        }

        internal void HideMenu() => menu.SetActive(false);

        internal void SetInteractable(bool enabled)
        {
            play.interactable = settings.interactable = enabled;
        }

        void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
