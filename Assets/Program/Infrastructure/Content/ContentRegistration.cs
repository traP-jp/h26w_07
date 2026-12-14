using System.IO;
using Hackathon26Win07.Contracts.Game;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Infrastructure.Content
{
    public static class ContentRegistration
    {
        public static void RegisterContent(this IContainerBuilder builder, string resourcesFolder = "")
        {
            byte[] Read(string file)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string path = resourcesFolder.Length == 0 ? name : $"{resourcesFolder}/{name}";
                var asset = Resources.Load<TextAsset>(path);
                return asset == null ? null : asset.bytes;
            }

            try
            {
                // D05 の対象は通常営業のみ。乱数の抽選方法は Core が持つ。
                var content = new GameContent(ContentData.Read(Read), "normal", Debug.LogWarning);
                builder.RegisterInstance<IGameRulesProvider>(content);
                builder.RegisterInstance(content.Catalog);
            }
            catch (InvalidDataException ex)
            {
                Debug.LogError($"[Content] {ex.Message}");
                throw;
            }
        }
    }
}
