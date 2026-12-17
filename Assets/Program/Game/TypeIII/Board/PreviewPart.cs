#if UNITY_EDITOR
using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 複製すると hideFlags が外れる場合もある。名前や現在の子の構成に頼らず、生成物を識別する。
    [AddComponentMenu("")]
    public sealed class PreviewPart : MonoBehaviour
    {
        public bool IsPort;
    }
}
#endif
