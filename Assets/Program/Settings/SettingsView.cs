using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Settings
{
    [RequireComponent(typeof(Canvas))]
    public sealed class SettingsView : MonoBehaviour
    {
        [SerializeField] GameObject overlay;
        [SerializeField] GameObject controls;
        [SerializeField] GameObject confirmation;
        [SerializeField] Text heading;
        [SerializeField] Text bgmLabel;
        [SerializeField] Text seLabel;
        [SerializeField] Text wheelLabel;
        [SerializeField] Text bgmValue;
        [SerializeField] Text seValue;
        [SerializeField] Text wheelValue;
        [SerializeField] Text question;
        [SerializeField] Text error;
        [SerializeField] Slider bgm;
        [SerializeField] Slider se;
        [SerializeField] Slider wheel;
        [SerializeField] Button reset;
        [SerializeField] Button confirm;
        [SerializeField] Button cancel;
        [SerializeField] Button close;

        Font font;

        internal Slider Bgm => bgm;
        internal Slider Se => se;
        internal Slider Wheel => wheel;
        internal Button Reset => reset;
        internal Button Confirm => confirm;
        internal Button Cancel => cancel;
        internal Button Close => close;

        void Awake()
        {
            GetComponent<Canvas>().worldCamera = Camera.main;
            font = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Yu Gothic UI", "Meiryo", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP"
            }, 96);
            foreach (var label in GetComponentsInChildren<Text>(true))
                label.font = font;
        }

        internal void ShowLabels(string title, string bgmText, string seText, string wheelText,
            string resetText, string closeText, string questionText, string confirmText, string cancelText)
        {
            heading.text = title;
            bgmLabel.text = bgmText;
            seLabel.text = seText;
            wheelLabel.text = wheelText;
            question.text = questionText;
            reset.GetComponentInChildren<Text>(true).text = resetText;
            close.GetComponentInChildren<Text>(true).text = closeText;
            confirm.GetComponentInChildren<Text>(true).text = confirmText;
            cancel.GetComponentInChildren<Text>(true).text = cancelText;
        }

        internal void Show(bool visible) => overlay.SetActive(visible);

        internal void ShowBgm(float value) => SetLevel(bgm, bgmValue, value);
        internal void ShowSe(float value) => SetLevel(se, seValue, value);
        internal void ShowWheel(float value) => SetLevel(wheel, wheelValue, value);

        static void SetLevel(Slider slider, Text label, float value)
        {
            // 初期値や外部からの変更をユーザー操作として送り返さない。
            slider.SetValueWithoutNotify(value);
            label.text = Mathf.RoundToInt(slider.value * 100) + "%";
        }

        internal void ShowDialog(bool confirming, string message)
        {
            controls.SetActive(!confirming);
            confirmation.SetActive(confirming);
            error.text = message;
            error.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
