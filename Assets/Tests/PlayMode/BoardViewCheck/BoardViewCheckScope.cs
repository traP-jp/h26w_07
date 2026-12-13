using System.IO;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W14-03・04 の手動確認用の Scope（BoardViewCheck.unity）。
    // テスト用の制作データ（W38）から本物のカタログと画像取得サービスを作り、
    // 盤面の Model（W13）・Presenter・View（W14）を本物のまま組み立てる。公開状態は BoardViewCheck が流す。
    public sealed class BoardViewCheckScope : LifetimeScope
    {
        [SerializeField] BoardView boardView;
        [SerializeField] BoardViewCheck check;

        protected override void Configure(IContainerBuilder builder)
        {
            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>("W38/" + Path.GetFileNameWithoutExtension(file)).bytes);
            // 調理中の料理だけ「割り当てたがファイルが無い」状態にする（W14-03）。ほかは未割当で、どちらもダミーになる
            data.Visuals.Dish[BoardViewCheck.DishId]["cooking"].Image = "w41_missing.png";
            // テスト用の制作データは order がすべて 0 なので、Field の前後を決めておく（D07 5章：背景が最も奥）
            data.Visuals.Field["backdrop"].Order = -20;
            data.Visuals.Field["board"].Order = -10;
            data.Visuals.Field["port_highlight"].Order = 1;
            // テスト用の制作データは鍋の elevation が 0 で、同じ奥行きの炎と重なり順が同点になり前後が定まらない。
            // 本番と同じく鍋を火の上で少し浮かせる（D07 4章、制作データ管理設計書 9章の例）
            data.Visuals.Kitchen["pot"].Elevation = 0.5f;
            var catalog = new GameContent(data, "normal").Catalog;
            check.Setup(catalog);

            builder.RegisterInstance(catalog);
            builder.RegisterPresentationServices();
            builder.RegisterInstance(BoardViewCheck.Layout(catalog.Stage));
            builder.RegisterInstance(BoardViewCheck.Shapes());
            builder.RegisterComponent(check).As<IGameOutput>();
            builder.RegisterBoard(boardView);
        }
    }
}
