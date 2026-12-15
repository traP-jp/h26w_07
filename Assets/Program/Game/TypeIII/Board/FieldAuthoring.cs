using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 調理台の絵（field.board）を置く GameObject の印。原点に置く（四隅はワールド座標で visuals.json に保存するため）。
    // 四隅と作画の基準点のハンドルは EditorTools の FieldAuthoringEditor が描く（制作データ管理設計書 13.6）
    [DisallowMultipleComponent]
    public sealed class FieldAuthoring : MonoBehaviour
    {
    }
}
