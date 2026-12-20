using TMPro;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    public sealed class EndSignalView : MonoBehaviour
    {
        const float PopSeconds = 0.167f;
        const float FromScale = 1.35f;
        const float Angle = -3f;
        const float FlashSeconds = 0.1f;
        const float FadeSeconds = 0.25f;
        static readonly Color Top = new Color32(0xFF, 0xE9, 0x94, 0xFF);
        static readonly Color Bottom = new Color32(0xFF, 0xD0, 0x56, 0xFF);

        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text finishText;

        float _seconds;
        float _elapsed;
        int _shownFrame = -1;
        bool _flashing;

        public TMP_Text FinishText => finishText;

        public void SetLabel(string label) => finishText.text = label;

        public void ShowFinish(float seconds)
        {
            if (seconds <= 0f)
            {
                Hide();
                return;
            }

            _seconds = seconds;
            _elapsed = 0f;
            _shownFrame = Time.frameCount;
            _flashing = true;
            finishText.gameObject.SetActive(true);
            finishText.rectTransform.localEulerAngles = new Vector3(0f, 0f, Angle);
            finishText.color = Color.white;
            finishText.enableVertexGradient = true;
            Advance(0f);
        }

        void Update()
        {
            if (Time.frameCount != _shownFrame) Advance(Time.unscaledDeltaTime);
        }

        public void Advance(float delta)
        {
            if (_seconds <= 0f) return;
            _elapsed += Mathf.Max(0f, delta);
            if (_elapsed >= _seconds)
            {
                Hide();
                return;
            }

            finishText.rectTransform.localScale =
                Vector3.one * Mathf.Lerp(FromScale, 1f, HudEasing.OutQuad(_elapsed / PopSeconds));
            group.alpha = Mathf.Clamp01((_seconds - _elapsed) / Mathf.Min(FadeSeconds, _seconds));
            if (_flashing)
            {
                float t = _elapsed / FlashSeconds;
                var top = Color.Lerp(Color.white, Top, t);
                var bottom = Color.Lerp(Color.white, Bottom, t);
                finishText.colorGradient = new VertexGradient(top, top, bottom, bottom);
                _flashing = _elapsed < FlashSeconds;
            }
        }

        public void Hide()
        {
            _seconds = 0f;
            if (finishText != null) finishText.gameObject.SetActive(false);
        }

        void OnDisable() => Hide();
    }
}
