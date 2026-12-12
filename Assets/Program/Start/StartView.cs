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
            score.font = highScoreLabel.font = font;
            highScoreLabel.text = "ハイスコア";

            // 未納素材は発注寸法の色付き矩形とスロット ID で示す（D07 §6）。
            Caption(logo.transform, "title.logo", 0f, 1f);
            Caption(pot.transform, "character.pot.standing", 0f, 1f);
            Caption(fire.transform, "character.fire.standing", 0f, 1f);
            ButtonCaptions(play, "開始");
            ButtonCaptions(settings, "設定");
        }

        void ButtonCaptions(Button button, string label)
        {
            Caption(button.transform, label, 0.32f, 0.96f);
            Caption(button.transform, "title.button", 0.04f, 0.32f);
        }

        void Caption(Transform parent, string value, float bottom, float top)
        {
            var label = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchorMin = new Vector2(0.04f, bottom);
            label.rectTransform.anchorMax = new Vector2(0.96f, top);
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
