using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 工程の行の形1つ分（今の工程の大きい行、それ以外の小さい行）。StepRowView が2つ持ち、片方だけを出す。
    public sealed class StepRowLayout : MonoBehaviour
    {
        [SerializeField] TMP_Text nameText;
        [SerializeField] Image heatImage;
        [SerializeField] GaugeView gauge;
        // 振動させるバー全体（中身・枠・光・煙）
        [SerializeField] RectTransform bar;
        [SerializeField] GameObject glow;
        [SerializeField] GameObject smoke;
        // 終わった印。大きい行には無い
        [SerializeField] GameObject check;
        [SerializeField] float minHeight;
        [SerializeField] float preferredHeight;
        [SerializeField] float shakeAmplitude = 12f;
        [SerializeField] float shakeFrequency = 40f;

        Vector2 _barPosition;
        bool _originCaptured;
        bool _shaking;
        float _shakeTime;
        internal bool ShakePaused { get; set; }

        public TMP_Text NameText => nameText;
        public Image HeatImage => heatImage;
        public GaugeView Gauge => gauge;
        public RectTransform Bar => bar;
        public GameObject Glow => glow;
        public GameObject Smoke => smoke;
        public GameObject Check => check;
        public bool IsShaking => _shaking;
        public float MinHeight => minHeight;
        public float PreferredHeight => preferredHeight;

        // バーの元の位置は、最初に触る前に一度だけ記録する。
        // 親が非表示の間に作られた行では Awake が呼ばれないので、Awake では記録しない
        void CaptureOrigin()
        {
            if (!_originCaptured)
            {
                _barPosition = bar.anchoredPosition;
                _originCaptured = true;
            }
        }

        public void Show(string stepName, Sprite heat, float bar01)
        {
            CaptureOrigin();
            nameText.text = stepName;
            heatImage.sprite = heat;
            gauge.Show(bar01);
        }

        // 完成の光、加熱しすぎの振動と煙（仕様書 12.2）
        public void SetCookEffects(bool glowing, bool shaking, bool smoking)
        {
            CaptureOrigin();
            glow.SetActive(glowing);
            gauge.SetDone(glowing);
            smoke.SetActive(smoking);
            _shaking = shaking;
            if (!shaking)
            {
                _shakeTime = 0f;
                bar.anchoredPosition = _barPosition;
            }
        }

        // 停止メニューや設定の表示中は振動の経過時間を進めない。
        void Update()
        {
            if (_shaking && !ShakePaused)
            {
                _shakeTime += Time.deltaTime;
                bar.anchoredPosition = _barPosition + new Vector2(Mathf.Sin(_shakeTime * shakeFrequency) * shakeAmplitude, 0f);
            }
        }
    }
}
