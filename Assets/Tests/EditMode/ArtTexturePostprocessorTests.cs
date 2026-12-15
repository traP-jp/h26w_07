using System;
using System.IO;
using System.Linq;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W48：art/ の画像の取り込み設定の固定（制作データ管理設計書 10）。
    // art/ の中と外にテスト用フォルダ（W48_ で始まる）を作り、合成画像を取り込んで確かめる。終わったら消す
    [Category("W48")]
    public sealed class ArtTexturePostprocessorTests
    {
        const string OutsideParent = "Assets/Tests/EditMode";
        const string SharedTestImage = "Assets/Tests/Editor/Resources/art/w41_shared.png";

        bool _artExisted;
        string _inArt;
        string _outside;

        [SetUp]
        public void SetUp()
        {
            _artExisted = Directory.Exists(ArtTexturePostprocessor.ArtDirectory);
            try
            {
                if (!_artExisted) AssetDatabase.CreateFolder(ContentFiles.ResourcesDirectory, "art");
                string name = "W48_" + Guid.NewGuid().ToString("N");
                string inArtGuid = AssetDatabase.CreateFolder(ArtTexturePostprocessor.ArtDirectory, name);
                _inArt = AssetDatabase.GUIDToAssetPath(inArtGuid);
                string outsideGuid = AssetDatabase.CreateFolder(OutsideParent, "W48_" + Guid.NewGuid().ToString("N"));
                _outside = AssetDatabase.GUIDToAssetPath(outsideGuid);
            }
            catch
            {
                CleanUp();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            CleanUp();
        }

        // 3つの削除をすべて試してから、失敗したパスをまとめて知らせる（途中で止めると残りの削除が動かない）
        void CleanUp()
        {
            var failed = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrEmpty(_inArt) && !AssetDatabase.DeleteAsset(_inArt)) failed.Add(_inArt);
            if (!string.IsNullOrEmpty(_outside) && !AssetDatabase.DeleteAsset(_outside)) failed.Add(_outside);
            _inArt = null;
            _outside = null;
            string art = ArtTexturePostprocessor.ArtDirectory;
            if (!_artExisted && Directory.Exists(art) && IsEmptyDirectory(art) && !AssetDatabase.DeleteAsset(art)) failed.Add(art);
            if (failed.Count > 0) Assert.Fail("テスト用のフォルダを消せませんでした: " + string.Join(", ", failed));
        }

        static bool IsEmptyDirectory(string path)
        {
            return Directory.GetFileSystemEntries(path).All(entry => Path.GetFileName(entry) == ".DS_Store");
        }

        // ---- 合成画像 ----

        static byte[] MakePng(int width, int height, params RectInt[] opaqueRects)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[width * height];
                var opaque = new Color32(255, 80, 40, 255);
                if (opaqueRects.Length == 0)
                {
                    for (int i = 0; i < pixels.Length; i++) pixels[i] = opaque;
                }
                else
                {
                    foreach (var rect in opaqueRects)
                        for (int y = rect.yMin; y < rect.yMax; y++)
                            for (int x = rect.xMin; x < rect.xMax; x++)
                                pixels[y * width + x] = opaque;
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return texture.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        static void Import(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }

        static string WriteAndImport(string folder, string name, byte[] png)
        {
            string path = folder + "/" + name;
            File.WriteAllBytes(path, png);
            Import(path);
            return path;
        }

        // 外のテスト用フォルダで画像を取り込んで configure で設定を変え、その .meta を art/ のテスト用フォルダへ
        // 別の guid で写してから、同じ名前の画像を置いて取り込む。取り込み済みの古い設定の .meta を作る
        string ImportIntoArtWithMeta(string name, int width, int height, Action<TextureImporter> configure)
        {
            byte[] png = MakePng(width, height);
            string outsidePath = WriteAndImport(_outside, name, png);
            var importer = (TextureImporter)AssetImporter.GetAtPath(outsidePath);
            configure(importer);
            importer.SaveAndReimport();

            string[] lines = File.ReadAllLines(outsidePath + ".meta");
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("guid: ", StringComparison.Ordinal))
                    lines[i] = "guid: " + Guid.NewGuid().ToString("N");
            }
            string artPath = _inArt + "/" + name;
            File.WriteAllLines(artPath + ".meta", lines);
            File.WriteAllBytes(artPath, png);
            Import(artPath);
            return artPath;
        }

        // ---- 確認 ----

        static Sprite[] LoadSprites(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
        }

        // 表（制作データ管理設計書 10）の値と最大サイズ 4096 に固定されていて、絵が1枚の Sprite になっていること
        static void AssertFixed(string path, int width, int height)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.AreEqual(100f, importer.spritePixelsPerUnit);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode);
            Assert.AreEqual(TextureWrapMode.Clamp, importer.wrapMode);
            Assert.AreEqual(4096, importer.maxTextureSize);

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            Assert.AreEqual((int)SpriteAlignment.Center, settings.spriteAlignment);
            Assert.AreEqual(SpriteMeshType.FullRect, settings.spriteMeshType);

            Sprite[] sprites = LoadSprites(path);
            Assert.AreEqual(1, sprites.Length);
            Sprite sprite = sprites[0];
            Assert.AreEqual(100f, sprite.pixelsPerUnit);
            Assert.AreEqual(new Rect(0, 0, width, height), sprite.rect);
            Assert.AreEqual(new Vector2(width / 2f, height / 2f), sprite.pivot);
            Assert.AreEqual(4, sprite.vertices.Length);
            Assert.AreEqual(1, sprite.texture.mipmapCount);
            Assert.AreEqual(width, sprite.texture.width);
            Assert.AreEqual(height, sprite.texture.height);
        }

        static void SetStaleSettings(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 50f;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Repeat;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
            settings.spriteMeshType = SpriteMeshType.Tight;
            importer.SetTextureSettings(settings);
        }

        // SetStaleSettings で入れた古い値がすべて残っていること
        static void AssertStaleSettings(TextureImporter importer)
        {
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Multiple, importer.spriteImportMode);
            Assert.AreEqual(50f, importer.spritePixelsPerUnit);
            Assert.AreEqual(2048, importer.maxTextureSize);
            Assert.IsTrue(importer.mipmapEnabled);
            Assert.IsFalse(importer.alphaIsTransparency);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.AreEqual(TextureWrapMode.Repeat, importer.wrapMode);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            Assert.AreEqual((int)SpriteAlignment.BottomLeft, settings.spriteAlignment);
            Assert.AreEqual(SpriteMeshType.Tight, settings.spriteMeshType);
        }

        // ---- テスト ----

        [Test]
        public void FixesImportSettingsOfNewArtImage()
        {
            string path = WriteAndImport(_inArt, "new.png", MakePng(64, 32));

            AssertFixed(path, 64, 32);
        }

        [Test]
        public void ImportsSeparatedShapesAsOneSprite()
        {
            byte[] png = MakePng(64, 32, new RectInt(4, 8, 16, 16), new RectInt(44, 8, 16, 16));
            string path = WriteAndImport(_inArt, "split.png", png);

            Sprite[] sprites = LoadSprites(path);
            Assert.AreEqual(1, sprites.Length);
            Assert.AreEqual(new Rect(0, 0, 64, 32), sprites[0].rect);
        }

        [Test]
        public void KeepsWidthOver2048()
        {
            string path = WriteAndImport(_inArt, "wide.png", MakePng(2100, 8));

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(4096, importer.maxTextureSize);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.AreEqual(2100, texture.width);
            Assert.AreEqual(8, texture.height);
        }

        [Test]
        public void OverwritesStaleMeta()
        {
            string path = ImportIntoArtWithMeta("stale.png", 2100, 8, importer =>
            {
                SetStaleSettings(importer);
                importer.SaveAndReimport();
                // 保存後に取り直して、古い値がすべて .meta に残っていることを確かめる（準備の失敗で通るのを防ぐ）
                AssertStaleSettings((TextureImporter)AssetImporter.GetAtPath(importer.assetPath));
            });

            AssertFixed(path, 2100, 8);
        }

        [Test]
        public void RaisesMaxSizeOfStandaloneOverride()
        {
            string path = ImportIntoArtWithMeta("override.png", 2100, 8, importer =>
            {
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "Standalone",
                    overridden = true,
                    maxTextureSize = 1024,
                    format = TextureImporterFormat.RGBA32,
                });
                TextureImporterPlatformSettings before = importer.GetPlatformTextureSettings("Standalone");
                Assert.IsTrue(before.overridden);
                Assert.AreEqual(1024, before.maxTextureSize);
                Assert.AreEqual(TextureImporterFormat.RGBA32, before.format);
            });

            var importerAfter = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporterPlatformSettings after = importerAfter.GetPlatformTextureSettings("Standalone");
            Assert.AreEqual(4096, after.maxTextureSize);
            Assert.IsTrue(after.overridden);
            Assert.AreEqual(TextureImporterFormat.RGBA32, after.format);
            Assert.AreEqual(2100, AssetDatabase.LoadAssetAtPath<Texture2D>(path).width);
        }

        [Test]
        public void ImportsDefaultTypeMetaAtOriginalSize()
        {
            string path = ImportIntoArtWithMeta("default.png", 2100, 8, importer =>
            {
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.ToNearest;
                Assert.AreEqual(TextureImporterType.Default, importer.textureType);
                Assert.AreEqual(TextureImporterNPOTScale.ToNearest, importer.npotScale);
            });

            var importerAfter = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(TextureImporterType.Sprite, importerAfter.textureType);
            Assert.AreEqual(1, LoadSprites(path).Length);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.AreEqual(2100, texture.width);
            Assert.AreEqual(8, texture.height);
        }

        [Test]
        public void AppliesSettingsWhenMovedIntoArt()
        {
            string outsidePath = WriteAndImport(_outside, "moved.png", MakePng(64, 32));
            var importer = (TextureImporter)AssetImporter.GetAtPath(outsidePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 50f;
            importer.SaveAndReimport();
            Assert.AreEqual(SpriteImportMode.Multiple, ((TextureImporter)AssetImporter.GetAtPath(outsidePath)).spriteImportMode);

            string target = _inArt + "/moved.png";
            Assert.AreEqual(string.Empty, AssetDatabase.MoveAsset(outsidePath, target));

            var moved = (TextureImporter)AssetImporter.GetAtPath(target);
            Assert.AreEqual(SpriteImportMode.Single, moved.spriteImportMode);
            Assert.AreEqual(100f, moved.spritePixelsPerUnit);
            Assert.AreEqual(4096, moved.maxTextureSize);
            Sprite[] sprites = LoadSprites(target);
            Assert.AreEqual(1, sprites.Length);
            Assert.AreEqual(100f, sprites[0].pixelsPerUnit);
        }

        [Test]
        public void VersionIsOne()
        {
            Assert.AreEqual(1u, new ArtTexturePostprocessor().GetVersion());
        }

        [TestCase("Assets/Content/Resources/art/a.png", true)]
        [TestCase("Assets/Content/Resources/art/kitchen/pot.jpg", true)]
        [TestCase("Assets/Content/Resources/art/ui/a.jpeg", true)]
        [TestCase("Assets/Content/Resources/art/ui/a.PNG", true)]
        [TestCase("Assets/Content/Resources/artwork/a.png", false)]
        [TestCase("Assets/Content/Resources/a.png", false)]
        [TestCase("Assets/Content/Resources/art.png", false)]
        [TestCase("Assets/Content/Resources/art/a.psd", false)]
        [TestCase("Assets/Tests/Editor/Resources/art/w41_shared.png", false)]
        [TestCase("Assets/Plugins/Demigiant/DOTween/Editor/Imgs/DOTweenIcon.png", false)]
        [TestCase("Assets/Plugins/Demigiant/DOTween/Editor/Imgs/Header.jpg", false)]
        public void RecognizesOnlyArtTextures(string path, bool expected)
        {
            Assert.AreEqual(expected, ArtTexturePostprocessor.IsArtTexture(path));
        }

        [Test]
        public void LeavesImagesOutsideArtUnchanged()
        {
            string path = WriteAndImport(_outside, "outside.png", MakePng(64, 32));
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 50f;
            importer.maxTextureSize = 1024;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();

            var after = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(SpriteImportMode.Multiple, after.spriteImportMode);
            Assert.AreEqual(50f, after.spritePixelsPerUnit);
            Assert.AreEqual(1024, after.maxTextureSize);
            Assert.AreEqual(FilterMode.Point, after.filterMode);

            var shared = (TextureImporter)AssetImporter.GetAtPath(SharedTestImage);
            Assert.AreEqual(2048, shared.maxTextureSize);
        }
    }
}
