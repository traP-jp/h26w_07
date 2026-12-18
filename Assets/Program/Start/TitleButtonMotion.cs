using UnityEngine;
using UnityEngine.EventSystems;

namespace Hackathon26Win07.Start
{
    // 選ぶ（ポインターを乗せる・フォーカス）と少し大きく、押している間は少し縮む。
    // 入力の処理（Button の onClick）には関わらず、見た目の大きさだけを動かす。
    [RequireComponent(typeof(RectTransform))]
    sealed class TitleButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        const float SelectedScale = 1.06f;
        const float PressedScale = 0.94f;
        const float SelectSeconds = 0.11f;
        const float PressSeconds = 0.065f;

        bool hovered, selected, pressed;
        float startScale = 1f, endScale = 1f, elapsed, duration = SelectSeconds;
        float current = 1f;

        public void OnPointerEnter(PointerEventData eventData) => Set(ref hovered, true);
        public void OnPointerExit(PointerEventData eventData) => Set(ref hovered, false);
        public void OnPointerDown(PointerEventData eventData) => Set(ref pressed, true);
        public void OnPointerUp(PointerEventData eventData) => Set(ref pressed, false);
        public void OnSelect(BaseEventData eventData) => Set(ref selected, true);
        public void OnDeselect(BaseEventData eventData) => Set(ref selected, false);

        void Set(ref bool flag, bool value)
        {
            if (flag == value) return;
            flag = value;
            float target = pressed ? PressedScale : hovered || selected ? SelectedScale : 1f;
            if (Mathf.Approximately(target, endScale)) return;
            startScale = current;
            endScale = target;
            elapsed = 0f;
            duration = pressed || endScale == PressedScale ? PressSeconds : SelectSeconds;
        }

        void OnEnable()
        {
            // 設定を開いて閉じる間に表示が消える。入力の状態は残さず、元の大きさから始める。
            hovered = selected = pressed = false;
            startScale = endScale = current = 1f;
            ((RectTransform)transform).localScale = Vector3.one;
        }

        void Update()
        {
            if (Mathf.Approximately(current, endScale)) return;
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            current = Mathf.Lerp(startScale, endScale, TitleMotion.Bezier(TitleMotion.EaseOut, p));
            if (p >= 1f) current = endScale;
            ((RectTransform)transform).localScale = new Vector3(current, current, 1f);
        }
    }
}
