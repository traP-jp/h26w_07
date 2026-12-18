using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Game.TypeIII
{
    // 台詞と警告は Face の子なので、絵だけを中央基準の子に分けて動かす。
    // 追加した Image はすべて HUD と一緒に破棄される。
    internal sealed class HudFaceMotion
    {
        internal Image Portrait { get; }
        readonly Image[] _stars = new Image[2];
        PotFace _expression;
        bool _delivered;
        bool _completionPlayed;
        float _elapsed;

        internal HudFaceMotion(Image frame)
        {
            Portrait = AddImage(frame, "Portrait", frame.rectTransform.rect.size);
            Portrait.transform.SetAsFirstSibling();
            frame.enabled = false;
            for (int i = 0; i < _stars.Length; i++)
            {
                _stars[i] = AddImage(frame, "Sparkle", Vector2.one * 54f);
                _stars[i].enabled = false;
            }
        }

        static Image AddImage(Image frame, string name, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = frame.gameObject.layer;
            image.rectTransform.SetParent(frame.transform, false);
            image.rectTransform.sizeDelta = size;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        internal void SetStar(Sprite sprite)
        {
            foreach (var star in _stars) star.sprite = sprite;
        }

        internal void Show(Sprite sprite, PotFace expression, bool delivered)
        {
            Portrait.sprite = sprite;
            if (expression == _expression && delivered == _delivered) return;
            Reset();
            _expression = expression;
            _delivered = delivered;
            // 完成後に焦げ警告が割り込んでも、同じ皿の完成ジャンプを繰り返さない。
            if (expression is PotFace.Normal or PotFace.Burnt) _completionPlayed = false;
            _elapsed = !delivered && expression == PotFace.Completed && _completionPlayed ? 0.35f : 0f;
            if (expression == PotFace.Completed) _completionPlayed = true;
        }

        internal void Reset()
        {
            // 復元時は一度きりのジャンプと星を終端に置く。表情が変わった時だけ開始する。
            _elapsed = _delivered || _expression == PotFace.Completed ? 0.35f : 0f;
            Portrait.rectTransform.localScale = Vector3.one;
            Portrait.rectTransform.localRotation = Quaternion.identity;
            Portrait.rectTransform.anchoredPosition = Vector2.zero;
            foreach (var star in _stars) star.enabled = false;
        }

        internal void Advance(float delta)
        {
            _elapsed += delta;
            var rect = Portrait.rectTransform;
            if (_delivered || _expression == PotFace.Completed)
            {
                float t = Mathf.Clamp01(_elapsed / (_delivered ? 0.35f : 0.26f));
                float jump = t < 1f ? Mathf.Sin(Mathf.PI * t) : 0f;
                rect.anchoredPosition = Vector2.up * (jump * 12f);
                rect.localScale = Vector3.one * (1f + jump * (_delivered ? 0.10f : 0.04f));
                if (!_delivered) return;
                for (int i = 0; i < _stars.Length; i++)
                {
                    var star = _stars[i];
                    star.enabled = t < 1f;
                    star.rectTransform.anchoredPosition = new Vector2(i == 0 ? -1f : 1f, 0.75f) * (68f + 54f * t);
                    star.rectTransform.localScale = Vector3.one * jump;
                }
            }
            else if (_expression is PotFace.NearBurnWarning or PotFace.Burnt)
            {
                rect.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(16f * Mathf.PI * _elapsed));
            }
            else
            {
                float wave = Mathf.Sin(Mathf.PI * _elapsed / 1.1f);
                rect.localRotation = Quaternion.Euler(0f, 0f, 4f * wave);
                rect.localScale = Vector3.one * (1f + 0.015f * wave);
            }
        }
    }
}
