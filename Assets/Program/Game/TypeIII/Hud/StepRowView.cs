using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // メニューカードの工程1行分の View（W16）。HudView が行の型から作る。
    // 値は Presenter が決めたものを表示するだけにする。
    public sealed class StepRowView : MonoBehaviour
    {
        [SerializeField] Text nameText;
        [SerializeField] Image heatImage;
        // 進捗バーの塗り。anchorMax.x を 0〜1 にして長さを出す
        [SerializeField] RectTransform fill;
        // 振動させるバー全体（塗りと枠）
        [SerializeField] RectTransform bar;
        [SerializeField] GameObject highlight;
        [SerializeField] GameObject glow;
        [SerializeField] GameObject smoke;
        [SerializeField] float shakeAmplitude = 12f;
        [SerializeField] float shakeFrequency = 40f;

        Vector2 _barPosition;
        bool _originCaptured;
        bool _shaking;
        float _shakeTime;

        internal bool ShakePaused { get; set; }

        public Text NameText => nameText;
        public Image HeatImage => heatImage;
        public RectTransform Fill => fill;
        public RectTransform Bar => bar;
        public GameObject Highlight => highlight;
        public GameObject Glow => glow;
        public GameObject Smoke => smoke;
        public bool IsShaking => _shaking;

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

        public void Show(string stepName, Color heat, float bar01, bool current)
        {
            CaptureOrigin();
            nameText.text = stepName;
            heatImage.color = heat;
            // bar01 は Presenter の Position01 を通した値。Clamp01 は範囲外の念のための守りで、NaN は通すので、ここでは NaN を守らない
            fill.anchorMax = new Vector2(Mathf.Clamp01(bar01), fill.anchorMax.y);
            highlight.SetActive(current);
        }

        // 完成の光、加熱しすぎの振動と煙（仕様書 12.2）
        public void SetCookEffects(bool glowing, bool shaking, bool smoking)
        {
            CaptureOrigin();
            glow.SetActive(glowing);
            smoke.SetActive(smoking);
            _shaking = shaking;
            if (!shaking)
            {
                _shakeTime = 0f;
                bar.anchoredPosition = _barPosition;
            }
        }

        // 設定画面の前後も、営業が再開するまで同じ位置と位相を保つ。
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
