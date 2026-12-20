using Hackathon26Win07.Game.TypeIII;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 判定輪郭とハンドルの逆投影に使う投影。絵・口と同じ EditorContent の値を使う（13.2）。
    // 一度も読めていないあいだだけ、D09 の検証用の台形を使う
    static class HitShapeStage
    {
        static readonly StageProjection Fallback = new StageProjection(new Vector2(12, 6),
            new Vector2(-6, -3), new Vector2(6, -3), new Vector2(4, 2), new Vector2(-4, 2), new Vector2(6, 3));

        public static StageProjection Current => EditorContent.Projection ?? Fallback;
    }
}
