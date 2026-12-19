using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Settings
{
    // 右上の ×。下を押したときの移動先（BGM のスライダー）だけを返す。
    // navigation を None にして、ほかの部品の自動の移動先の候補から外すため、自分で下だけを決める。
    // 候補に入れると、後ろの画面（停止メニューなど）の「設定」ボタンを選んだまま右を押したときの移動先が、
    // 設定の閉じるボタンから × に変わってしまう。BGM から上を押したときの移動先は、BGM 側に直に決めてある。
    public sealed class CornerCloseButton : Button
    {
        [SerializeField] Selectable below;

        public override Selectable FindSelectableOnDown() => below;
    }
}
