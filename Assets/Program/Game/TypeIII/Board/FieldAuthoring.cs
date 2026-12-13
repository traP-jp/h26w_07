using UnityEngine;

namespace Hackathon26Win07.Game.TypeIII
{
    // 調理台の絵（field.board）の EntityView に付ける目印（制作データ管理設計書 13.6・16章）。
    // 調理台の絵は変形させずに原点に置く（12.1、D07 1章）。四隅と描いた前提の位置は visuals.json の値で、
    // この部品を選んだときに Editor のツール（B05）がハンドルを出す。値は持たない。
    [RequireComponent(typeof(EntityView))]
    [DisallowMultipleComponent]
    public sealed class FieldAuthoring : MonoBehaviour
    {
    }
}
