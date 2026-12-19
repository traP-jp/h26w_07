using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Settings
{
    // 文字の書体・大きさ・色は Prefab の TMP の文字が持ち、ここでは文字だけを書く（W47）。
    // 窓・ボタン・スライダーの形は画像ファイルを使わず実行時に作る（W55）
    [RequireComponent(typeof(Canvas))]
    public sealed class SettingsView : MonoBehaviour
    {
        [Serializable]
        struct Shape
        {
            public Image image;
            // 角の半径（Canvas の単位）。この値の角丸の絵を実行時に作って割り当てる。
            public int radius;
            public RoundedCorners corners;
        }

        [SerializeField] GameObject overlay;
        [SerializeField] GameObject controls;
        [SerializeField] GameObject confirmation;
        [SerializeField] TMP_Text heading;
        [SerializeField] TMP_Text bgmLabel;
        [SerializeField] TMP_Text seLabel;
        [SerializeField] TMP_Text wheelLabel;
        [SerializeField] TMP_Text bgmValue;
        [SerializeField] TMP_Text seValue;
        [SerializeField] TMP_Text wheelValue;
        [SerializeField] TMP_Text question;
        [SerializeField] TMP_Text error;
        [SerializeField] Slider bgm;
        [SerializeField] Slider se;
        [SerializeField] Slider wheel;
        [SerializeField] Button reset;
        [SerializeField] Button confirm;
        [SerializeField] Button cancel;
        [SerializeField] Button close;

        [Header("形")]
        [SerializeField] RawImage[] dashes;
        [SerializeField] Shape[] shapes;

        readonly List<Object> generated = new List<Object>();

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
            DrawShapes();
        }

        void DrawShapes()
        {
            var dashTexture = Keep(ScreenSprites.Dashes());
            foreach (var dash in dashes) dash.texture = dashTexture;

            var cache = new Dictionary<(int, RoundedCorners), Sprite>();
            foreach (var shape in shapes)
            {
                var key = (shape.radius, shape.corners);
                if (!cache.TryGetValue(key, out var sprite))
                    cache[key] = sprite = Keep(ScreenSprites.RoundedRect(shape.radius, shape.corners));
                shape.image.sprite = sprite;
                shape.image.type = Image.Type.Sliced;
            }
        }

        T Keep<T>(T asset) where T : Object
        {
            generated.Add(asset);
            if (asset is Sprite sprite) generated.Add(sprite.texture);
            return asset;
        }

        void OnDestroy()
        {
            foreach (var asset in generated)
                if (asset != null) Destroy(asset);
            generated.Clear();
        }

        internal void ShowLabels(string title, string bgmText, string seText, string wheelText,
            string resetText, string closeText, string questionText, string confirmText, string cancelText)
        {
            heading.text = title;
            bgmLabel.text = bgmText;
            seLabel.text = seText;
            wheelLabel.text = wheelText;
            question.text = questionText;
            reset.GetComponentInChildren<TMP_Text>(true).text = resetText;
            close.GetComponentInChildren<TMP_Text>(true).text = closeText;
            confirm.GetComponentInChildren<TMP_Text>(true).text = confirmText;
            cancel.GetComponentInChildren<TMP_Text>(true).text = cancelText;
        }

        internal void Show(bool visible) => overlay.SetActive(visible);

        internal void ShowBgm(float value) => SetLevel(bgm, bgmValue, value);
        internal void ShowSe(float value) => SetLevel(se, seValue, value);
        internal void ShowWheel(float value) => SetLevel(wheel, wheelValue, value);

        static void SetLevel(Slider slider, TMP_Text label, float value)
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
    }
}
