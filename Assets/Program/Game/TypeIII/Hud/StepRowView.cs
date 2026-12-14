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
        bool _shaking;

        public Text NameText => nameText;
        public Image HeatImage => heatImage;
        public RectTransform Fill => fill;
        public RectTransform Bar => bar;
        public GameObject Highlight => highlight;
        public GameObject Glow => glow;
        public GameObject Smoke => smoke;
        public bool IsShaking => _shaking;

        void Awake()
        {
            _barPosition = bar.anchoredPosition;
        }

        public void Show(string stepName, Color heat, float bar01, bool current)
        {
            nameText.text = stepName;
            heatImage.color = heat;
            fill.anchorMax = new Vector2(Mathf.Clamp01(bar01), fill.anchorMax.y);
            highlight.SetActive(current);
        }

        // 完成の光、加熱しすぎの振動と煙（仕様書 12.2）
        public void SetCookEffects(bool glowing, bool shaking, bool smoking)
        {
            glow.SetActive(glowing);
            smoke.SetActive(smoking);
            _shaking = shaking;
            if (!shaking)
            {
                bar.anchoredPosition = _barPosition;
            }
        }

        // ゲームの演出なので、拡大縮小される時間で動かす。一時停止（timeScale 0）の間は止まる（architecture.md 8.2）
        void Update()
        {
            if (_shaking)
            {
                bar.anchoredPosition = _barPosition + new Vector2(Mathf.Sin(Time.time * shakeFrequency) * shakeAmplitude, 0f);
            }
        }
    }
}
