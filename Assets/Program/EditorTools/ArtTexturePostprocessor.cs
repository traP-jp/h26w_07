using System;
using Hackathon26Win07.Infrastructure.Content;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // art/ の画像のインポート設定を固定する（制作データ管理設計書 10）。人はインポート設定を触らない。
    // 表の値（Sprite / Single、PPU 100、Mip Maps なし、Alpha Is Transparency あり、Bilinear / Clamp、Center / Full Rect）に加えて、
    // 最大サイズを 4096 にする。最大サイズは10章の表に無く、既定の 2048 で調理台や背景が縮むのを防ぐための値（2026-12-15 の決定）。
    // 取り込み済みかどうかで分けず、Apply のたびに固定値へ戻す。設定を変えたら GetVersion() の値を上げる
    public sealed class ArtTexturePostprocessor : AssetPostprocessor
    {
        internal const string ArtDirectory = ContentFiles.ResourcesDirectory + "/art";
        internal const int MaxTextureSize = 4096;

        // Mac と Windows の展示ビルドは、どちらも Unity では "Standalone"（仕様書 21行）
        const string StandalonePlatform = "Standalone";

        public override uint GetVersion() => 1;

        // art/ の下の .png・.jpg・.jpeg（拡張子の大文字・小文字は区別しない。フォルダは区別する）
        internal static bool IsArtTexture(string assetPath)
        {
            if (assetPath == null || !assetPath.StartsWith(ArtDirectory + "/", StringComparison.Ordinal)) return false;
            return assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                assetPath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                assetPath.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
        }

        void OnPreprocessTexture()
        {
            if (!IsArtTexture(assetPath)) return;

            var importer = (TextureImporter)assetImporter;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = 100f;
            settings.mipmapEnabled = false;
            settings.alphaIsTransparency = true;
            settings.filterMode = FilterMode.Bilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = MaxTextureSize;

            // Standalone の上書きが有効だと、既定の最大サイズが効かない。上書きは消さず、最大サイズだけを直す
            TextureImporterPlatformSettings standalone = importer.GetPlatformTextureSettings(StandalonePlatform);
            if (standalone.overridden)
            {
                standalone.maxTextureSize = MaxTextureSize;
                importer.SetPlatformTextureSettings(standalone);
            }
        }

        // Project ウィンドウで外から art/ へ移した画像は、Unity が取り込み直さず元の設定が残るので、取り込み直す。
        // imported には反応しない（取り込み直しの繰り返しを防ぐ）
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            for (int i = 0; i < moved.Length; i++)
            {
                if (IsArtTexture(moved[i]) && !IsArtTexture(movedFrom[i]))
                    AssetDatabase.ImportAsset(moved[i], ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
