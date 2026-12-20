using System.Collections.Generic;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // EntityView の配置と鍋の中の料理（制作データ管理設計書 12.4）、重なり順（9・12.5）。
    public sealed class EntityViewTests
    {
        // 座標の許容差（ユニット）。Transform を何段か通るので投影のテストより緩くする
        const float Tolerance = 1e-4f;

        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var target in _created)
            {
                Object.DestroyImmediate(target);
            }
            _created.Clear();
        }

        [Test]
        public void 接地点が足元に来る()
        {
            var view = CreateView(new Vector3(3f, 2f, 0f));
            var sprite = CreateSprite(200, 100);
            var pivot = new Vector2(0.5f, 0.2f);

            view.Show(new EntityVisual(sprite, 1.5f, pivot, 0f, SortingLayers.Entity));

            AssertClose(view.transform.position, PivotWorldPosition(view, sprite, pivot));
        }

        [Test]
        public void 歪みをかけても接地点は足元に残り_高さは歪んだ上向きにずれる()
        {
            var view = CreateView(new Vector3(-1f, 4f, 0f));
            var sprite = CreateSprite(120, 80);
            var pivot = new Vector2(0.3f, 0.1f);
            var m = new Linear2(0.8f, 0.15f, -0.05f, 0.7f);

            view.Show(new EntityVisual(sprite, 1.2f, pivot, 0.5f, SortingLayers.Entity));
            view.SetDistortion(m);

            var expected = (Vector2)view.transform.position + m.Apply(Vector2.up * 0.5f);
            AssertClose(expected, PivotWorldPosition(view, sprite, pivot));
        }

        [Test]
        public void 画像の大きさは画素数と倍率で決まり_色を掛ける()
        {
            var view = CreateView(Vector3.zero);
            var tint = new Color(0.5f, 0.75f, 1f, 0.5f);

            view.Show(new EntityVisual(CreateSprite(200, 100), 1.5f, new Vector2(0.5f, 0.5f), 0f, SortingLayers.Entity, tint));

            var size = Renderer(view).bounds.size;
            Assert.That(size.x, Is.EqualTo(2f * 1.5f).Within(Tolerance));
            Assert.That(size.y, Is.EqualTo(1f * 1.5f).Within(Tolerance));
            Assert.That(Renderer(view).color, Is.EqualTo(tint));
        }

        [Test]
        public void 鍋の中の料理は鍋の画像と同じ範囲に重なり_重なり順は鍋の1つ手前()
        {
            var view = CreateView(new Vector3(1f, 1f, 0f));
            var pot = CreateSprite(200, 100);
            // 取り込みの接地点が鍋と違っても、同じ範囲に重なる
            var dish = CreateSprite(200, 100, new Vector2(0.25f, 0f));
            view.Show(new EntityVisual(pot, 1.5f, new Vector2(0.5f, 0.1f), 0.3f, SortingLayers.Entity));
            view.SetDistortion(new Linear2(0.9f, 0.1f, 0f, 0.8f));
            view.SetSortingOrder(-120);

            view.ShowContent(dish);

            var content = Content(view);
            Assert.That(content.enabled, Is.True);
            AssertClose(Renderer(view).bounds.min, content.bounds.min);
            AssertClose(Renderer(view).bounds.max, content.bounds.max);
            Assert.That(content.sortingOrder, Is.EqualTo(-119));
            Assert.That(content.sortingLayerName, Is.EqualTo(SortingLayers.Entity));

            view.HideContent();
            Assert.That(content.enabled, Is.False);
        }

        [Test]
        public void Editモードで作った子はシーンに保存しない()
        {
            var view = CreateView(Vector3.zero);
            view.Show(new EntityVisual(CreateSprite(100, 100), 1f, Vector2.zero, 0f, SortingLayers.Entity));

            foreach (var name in new[] { EntityView.VisualName, EntityView.ShadowName })
            {
                var child = view.transform.Find(name);
                Assert.That(child, Is.Not.Null, name);
                Assert.That(child.gameObject.hideFlags & HideFlags.DontSave, Is.EqualTo(HideFlags.DontSave), name);
            }
        }

        [Test]
        public void 重なり順を渡すと画像に反映される()
        {
            var view = CreateView(Vector3.zero);
            view.Show(new EntityVisual(CreateSprite(100, 100), 1f, Vector2.zero, 0f, SortingLayers.Entity));

            view.SetSortingOrder(-250);

            Assert.That(Renderer(view).sortingOrder, Is.EqualTo(-250));
            Assert.That(Renderer(view).sortingLayerName, Is.EqualTo(SortingLayers.Entity));
        }

        [Test]
        public void 奥ほど奥に描かれ_同じ奥行きなら高い方が手前に来る()
        {
            var front = SortingLayers.OrderFor(SortingLayers.Entity, 1f, 0f, 0);
            var back = SortingLayers.OrderFor(SortingLayers.Entity, 4f, 0f, 0);
            var raised = SortingLayers.OrderFor(SortingLayers.Entity, 4f, 0.5f, 0);

            Assert.That(back, Is.LessThan(front));
            Assert.That(raised, Is.GreaterThan(back));
            Assert.That(SortingLayers.OrderFor(SortingLayers.Entity, 3f, 0.5f, 7), Is.EqualTo(-250 + 7));
        }

        [Test]
        public void Fieldの重なり順は補正値だけで決まる()
        {
            Assert.That(SortingLayers.OrderFor(SortingLayers.Field, 5f, 1f, -3), Is.EqualTo(-3));
        }

        [Test]
        public void 重なり順の丸めは0から遠い方へ()
        {
            // −(0.125 − 0) × 100 = −12.5 → −13（偶数への丸めなら −12）。0.125 は float で正確に表せる
            Assert.That(SortingLayers.OrderFor(SortingLayers.Entity, 0.125f, 0f, 0), Is.EqualTo(-13));
        }

        [TestCase("field.port", SortingLayers.Field)]
        [TestCase("field.belt.left", SortingLayers.Field)]
        [TestCase("dish.fried_rice.cooking", SortingLayers.Entity)]
        [TestCase("kitchen.fire.3", SortingLayers.Entity)]
        [TestCase("hazard.warning", SortingLayers.Entity)]
        [TestCase("hazard.warning.band", SortingLayers.Entity)]
        [TestCase("effect.smoke", SortingLayers.Effect)]
        [TestCase("character.pot.calm", SortingLayers.UI)]
        [TestCase("ui.thermometer", SortingLayers.UI)]
        public void スロットのカテゴリからLayerを決める(string slotId, string layer)
        {
            Assert.That(SortingLayers.ForSlot(slotId), Is.EqualTo(layer));
        }

        EntityView CreateView(Vector3 position)
        {
            var go = new GameObject("EntityViewTest");
            _created.Add(go);
            go.transform.position = position;
            return go.AddComponent<EntityView>();
        }

        Sprite CreateSprite(int width, int height, Vector2? pivot = null)
        {
            var texture = new Texture2D(width, height);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), pivot ?? new Vector2(0.5f, 0.5f), 100f);
            _created.Add(sprite);
            _created.Add(texture);
            return sprite;
        }

        static SpriteRenderer Renderer(EntityView view)
        {
            return view.transform.Find(EntityView.VisualName).Find(EntityView.ArtName).GetComponent<SpriteRenderer>();
        }

        static SpriteRenderer Content(EntityView view)
        {
            return view.transform.Find(EntityView.VisualName).Find(EntityView.ArtName).Find(EntityView.ContentName)
                .GetComponent<SpriteRenderer>();
        }

        // スロットの pivot が指す点の、ワールド座標
        static Vector2 PivotWorldPosition(EntityView view, Sprite sprite, Vector2 pivot)
        {
            var art = view.transform.Find(EntityView.VisualName).Find(EntityView.ArtName);
            var size = sprite.rect.size / sprite.pixelsPerUnit;
            var importPivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            return art.TransformPoint(Vector2.Scale(pivot - importPivot, size));
        }

        static void AssertClose(Vector2 expected, Vector2 actual)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), "x");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), "y");
        }
    }
}
