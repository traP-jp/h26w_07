using TMPro;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 開始の合図「Ready?」「GO!」の View（W56、仕様書 12.3）。Hud.prefab の StartSignal に1つ置く。
    // いつ出すか・いつ開店するかは Presenter が Core の状態と事象から決め、ここでは渡された秒数の中の動きだけを作る。
    // 盤面を覆う幕は出さない。字は濃いふちと影（マテリアル HudNumber SDF - Outline Signal）で読ませる。
    public sealed class StartSignalView : MonoBehaviour
    {
        const float ReadyPopSeconds = 0.2f;
        const float ReadyFromScale = 0.8f;
        // 「Ready?」を長く出すときだけ、途中で1回小さくふくらませる
        const float ReadySwellMinimum = 1.2f;
        const float ReadySwellSeconds = 0.4f;
        const float ReadySwellScale = 0.04f;
        const float GoPopSeconds = 0.167f;
        const float GoFromScale = 1.35f;
        const float GoAngle = -4f;
        const float GoFlashSeconds = 0.1f;
        const float GoFadeSeconds = 0.25f;

        enum Phase { None, Ready, Go }

        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text readyText;
        [SerializeField] TMP_Text goText;

        Phase _phase;
        float _seconds;
        float _elapsed;
        bool _paused;
        int _shownFrame = -1;

        public TMP_Text ReadyText => readyText;
        public TMP_Text GoText => goText;

        public void SetLabels(string ready, string go)
        {
            readyText.text = ready;
            goText.text = go;
        }

        // 消えるのは時間切れではなく、HideReady か ShowGo が呼ばれたとき
        public void ShowReady(float seconds) => Show(Phase.Ready, seconds);

        public void HideReady()
        {
            if (_phase == Phase.Ready) Hide();
        }

        public void ShowGo(float seconds) => Show(Phase.Go, seconds);

        public void Hide()
        {
            _phase = Phase.None;
            readyText.gameObject.SetActive(false);
            goText.gameObject.SetActive(false);
        }

        public void SetPaused(bool paused) => _paused = paused;

        void Show(Phase phase, float seconds)
        {
            _phase = phase;
            _seconds = seconds;
            _elapsed = 0f;
            _shownFrame = Time.frameCount;
            group.alpha = 1f;
            readyText.gameObject.SetActive(phase == Phase.Ready);
            goText.gameObject.SetActive(phase == Phase.Go);
            Advance(0f);
        }

        // 出たコマの姿勢を必ず1回は描くため、出したのと同じフレームでは進めない
        void Update()
        {
            if (!_paused && Time.frameCount != _shownFrame) Advance(Time.deltaTime);
        }

        public void Advance(float delta)
        {
            if (_phase == Phase.None) return;
            _elapsed += delta;
            if (_phase == Phase.Ready) PoseReady();
            else if (_elapsed < _seconds) PoseGo();
            else Hide();
        }

        void PoseReady()
        {
            float scale = Mathf.Lerp(ReadyFromScale, 1f, OutQuad(_elapsed / ReadyPopSeconds));
            if (_seconds > ReadySwellMinimum)
            {
                float swell = Mathf.Clamp01((_elapsed - (_seconds - ReadySwellSeconds) / 2f) / ReadySwellSeconds);
                scale *= 1f + ReadySwellScale * Mathf.Sin(Mathf.PI * swell);
            }
            readyText.rectTransform.localScale = Vector3.one * scale;
        }

        // はんこを押すように大きく出して縮める。白く光るのは出たときの1回だけで、すぐ「Ready?」と同じ色に戻す
        void PoseGo()
        {
            var rect = goText.rectTransform;
            rect.localScale = Vector3.one * Mathf.Lerp(GoFromScale, 1f, OutQuad(_elapsed / GoPopSeconds));
            rect.localEulerAngles = new Vector3(0f, 0f, GoAngle);
            goText.color = Color.Lerp(Color.white, readyText.color, _elapsed / GoFlashSeconds);
            group.alpha = Mathf.Clamp01((_seconds - _elapsed) / Mathf.Min(GoFadeSeconds, _seconds));
        }

        static float OutQuad(float t)
        {
            float rest = 1f - Mathf.Clamp01(t);
            return 1f - rest * rest;
        }
    }
}
