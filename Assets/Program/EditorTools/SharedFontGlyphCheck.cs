using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace Hackathon26Win07.EditorTools
{
    // Font Asset に登録があるのに、正しく出ない字を探す（W47、#220）。
    // 書体によっては、中身が空の字や、仮の箱（四角に斜め線など）の字が登録されている。
    // TMP は登録があればそのまま描き、ほかの書体で補わないので、作るときとテストで見つける
    internal static class SharedFontGlyphCheck
    {
        // 輪郭がもともと四角い字。見出しと本文の字の形を目で確かめた（数字の書体には無い）
        static readonly HashSet<uint> SquareCharacters =
            new HashSet<uint>(SharedFontBuilder.ToCodePoints("□ロ口囚四回因団困囲図固国圏園日田目"));

        const byte Inside = 127;         // SDF で、字の内側になる値
        const float EdgeDepth = 0.06f;   // 端からこの割合までに形があれば、その辺に届いているとみなす
        const float EdgeCoverage = 0.98f;
        const float SolidFill = 0.9f;    // 内側がこれより埋まっていれば、箱ではなく塗りつぶし（■ ー ＿ など）

        internal static uint[] FindBroken(TMP_FontAsset fontAsset)
        {
            Texture2D atlas = fontAsset.atlasTextures[0];
            byte[] pixels = ReadPixels(atlas);
            return fontAsset.characterTable
                .Where(x => !IsBlankByNature(x.unicode) && IsBroken(x, pixels, atlas.width))
                .Select(x => x.unicode).OrderBy(c => c).ToArray();
        }

        // 空白は、もともと中身が無い
        static bool IsBlankByNature(uint unicode) => unicode <= char.MaxValue && char.IsWhiteSpace((char)unicode);

        static bool IsBroken(TMP_Character character, byte[] pixels, int atlasWidth)
        {
            GlyphRect rect = character.glyph.glyphRect;
            int width = rect.width, height = rect.height;
            if (width <= 0 || height <= 0) return true;

            bool IsInside(int x, int y) => pixels[(rect.y + y) * atlasWidth + rect.x + x] >= Inside;
            if (CountInside(0, 0) == 0) return true;

            if (SquareCharacters.Contains(character.unicode)) return false;
            int trimX = Mathf.Max(1, width / 8), trimY = Mathf.Max(1, height / 8);
            if (CountInside(trimX, trimY) > (width - 2 * trimX) * (height - 2 * trimY) * SolidFill) return false;

            int depthX = Mathf.Max(1, Mathf.RoundToInt(width * EdgeDepth));
            int depthY = Mathf.Max(1, Mathf.RoundToInt(height * EdgeDepth));
            return Reaches(depthX, width, depthY, (along, depth) => IsInside(along, depth))
                && Reaches(depthX, width, depthY, (along, depth) => IsInside(along, height - 1 - depth))
                && Reaches(depthY, height, depthX, (along, depth) => IsInside(depth, along))
                && Reaches(depthY, height, depthX, (along, depth) => IsInside(width - 1 - depth, along));

            // 端から trim の分を除いた中で、字の内側の画素を数える
            int CountInside(int skipX, int skipY)
            {
                int count = 0;
                for (int y = skipY; y < height - skipY; y++)
                    for (int x = skipX; x < width - skipX; x++)
                        if (IsInside(x, y)) count++;
                return count;
            }
        }

        // 1つの辺のほぼ全体で、端の近くに形があるか。角の丸みの分（margin）は見ない
        static bool Reaches(int margin, int length, int depth, Func<int, int, bool> isInside)
        {
            int reached = 0;
            for (int along = margin; along < length - margin; along++)
                if (Enumerable.Range(0, depth + 1).Any(x => isInside(along, x))) reached++;
            return reached >= (length - 2 * margin) * EdgeCoverage;
        }

        // 保存したアトラスは読み取り不可なので、写しを読む。元のアセットは変えない
        static byte[] ReadPixels(Texture2D atlas)
        {
            if (atlas.isReadable) return atlas.GetRawTextureData();
            var copy = new Texture2D(1, 1, TextureFormat.Alpha8, false);
            try
            {
                EditorUtility.CopySerialized(atlas, copy);
                using (var serializedCopy = new SerializedObject(copy))
                {
                    serializedCopy.FindProperty("m_IsReadable").boolValue = true;
                    serializedCopy.ApplyModifiedPropertiesWithoutUndo();
                }
                return copy.GetRawTextureData();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }
    }
}
