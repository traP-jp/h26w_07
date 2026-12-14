using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class ContentResourcesTests
    {
        [Test, Description("W38-03")]
        public void RegistersRulesAndCatalogFromResourcesEvenWithoutImages()
        {
            var builder = new ContainerBuilder();
            builder.RegisterContent("W38");
            using var scope = builder.Build();

            var provider = scope.Resolve<IGameRulesProvider>();
            var catalog = scope.Resolve<PresentationCatalog>();
            Assert.That(scope.Resolve<PresentationCatalog>(), Is.SameAs(catalog));
            var dish = provider.GetRules().Dishes["fried_rice"];
            Assert.That(dish.Steps[0].MinTemperature, Is.EqualTo(120));
            Assert.That(dish.Steps[0].MaxTemperature, Is.EqualTo(145));
            Assert.That(catalog.Names[dish.Id], Is.EqualTo("チャーハン"));
            var image = catalog.Slots[$"dish.{dish.Id}.cooking"];
            Assert.That(image.Image, Is.EqualTo("dish/missing.png"));
            Assert.That(Resources.Load<Texture2D>("art/dish/missing"), Is.Null);
            Assert.That(image.DummyWidthPx, Is.EqualTo(650));
            Assert.That(catalog.Slots[$"dish.{dish.Id}.done"].Image, Is.Null);
        }
    }
}
