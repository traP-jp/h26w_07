using UnityEngine;

namespace Hackathon26Win07.Contracts.Common
{
    public interface ISpriteResolver
    {
        // Root で共有する画像。利用側では破棄しない。
        Sprite GetSprite(string slotId);
    }
}
