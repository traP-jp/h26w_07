using System;
using System.IO;
using Hackathon26Win07.Infrastructure.Content;
using UnityEditor;
using UnityEngine.UIElements;

namespace Hackathon26Win07.EditorTools
{
    // 変更一覧と編集欄は Scene のハンドルと同じ ContentStore を使う（制作データ管理設計書 13.4）。
    public sealed class ContentWindow : EditorWindow
    {
        public const string MenuRoot = "パラメータ・画像の調整/";
        const string Title = "パラメータ・画像・文言";

        VisualElement header;
        ScrollView fields;
        ContentData bound;
        string directory;
        string tab = "料理";
        // 実 Editor では誤破棄を防ぐ確認ダイアログを出し、テストでは差し替えて確認・キャンセルの両方を検証できる。
        internal Func<bool> ConfirmConflictReload { get; set; } =
            () => !ContentStore.IsProjectDirectory || ConfirmDiscard();

        [MenuItem(MenuRoot + "調整ウィンドウを開く", priority = 0)]
        public static void Open()
        {
            GetWindow<ContentWindow>(Title).Show();
        }

        void OnEnable() => ContentStore.Changed += Refresh;

        void OnDisable() => ContentStore.Changed -= Refresh;

        void CreateGUI() => Build(rootVisualElement, ContentStore.Directory);

        internal void Build(VisualElement root, string dataDirectory)
        {
            directory = dataDirectory;
            root.Clear();
            header = new VisualElement();
            root.Add(header);
            var tabs = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            root.Add(tabs);
            foreach (string title in new[] { "料理", "画像", "文言", "検証" })
            {
                tabs.Add(new Button(() =>
                {
                    tab = title;
                    RenderTab();
                }) { text = title, name = title, style = { flexGrow = 1 } });
            }
            fields = new ScrollView { style = { flexGrow = 1 } };
            root.Add(fields);
            bound = null;
            Refresh();
        }

        void Refresh()
        {
            if (header == null) return;
            // 個別に戻す・Undo・再読込は DTO を入れ替える。通常の入力ではフォーカスを維持する。
            if (bound != ContentStore.Current || tab == "検証") RenderTab();
            header.Clear();
            if (bound == null)
            {
                header.Add(new HelpBox("制作データを読めない: " + ContentStore.LoadError, HelpBoxMessageType.Error));
                header.Add(new Button(ContentStore.Reload) { text = "読み込み直す" });
                return;
            }
            if (ContentStore.HasExternalChange && !ContentStore.AnyDirty)
            {
                // 個別にすべて戻しても、表示は外部変更前の値。再読込の入口を残す。
                header.Add(new HelpBox("制作データが外部で変更されています。表示は変更前の値です。",
                    HelpBoxMessageType.Warning));
                header.Add(new Button(ContentStore.Reload) { text = "外部変更を再読込", name = "reload" });
            }
            else if (ContentStore.HasExternalChange)
            {
                header.Add(new ContentConflictNotice("制作データ", ContentStore.Reload, ConfirmConflictReload));
            }

            var changes = ContentStore.PendingChanges;
            header.Add(new Label($"未保存の変更 {changes.Count} 件"));
            if (changes.Count == 0) return;
            var rows = new ScrollView { style = { maxHeight = 140 } };
            header.Add(rows);
            foreach (var change in changes)
            {
                var row = new VisualElement { name = change.File + ":" + change.TokenPath,
                    style = { flexDirection = FlexDirection.Row } };
                row.Add(new Label(change.ToString())
                {
                    style = { flexGrow = 1, flexShrink = 1, whiteSpace = WhiteSpace.Normal }
                });
                row.Add(new Button(() => ContentStore.SaveChange(change, ShowSaveError)) { text = "保存", name = "save" });
                row.Add(new Button(() => ContentStore.RevertChange(change)) { text = "戻す", name = "revert" });
                rows.Add(row);
            }
            var actions = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            actions.Add(new Button(() => ContentStore.SaveAll(ShowSaveError)) { text = "すべて保存", name = "save-all" });
            actions.Add(new Button(() =>
            {
                if (ConfirmDiscard()) ContentStore.Reload();
            }) { text = "すべて取り消し" });
            header.Add(actions);
        }

        void ShowSaveError(string message)
        {
            header.Q<HelpBox>("save-error")?.RemoveFromHierarchy();
            header.Insert(0, new HelpBox("保存できませんでした。" + message, HelpBoxMessageType.Error)
                { name = "save-error" });
        }

        void RenderTab()
        {
            var data = ContentStore.Current;
            bound = data;
            fields.Clear();
            fields.scrollOffset = UnityEngine.Vector2.zero;
            if (tab == "検証")
            {
                if (data != null)
                {
                    fields.Add(new Label("編集中の値と参照"));
                    try
                    {
                        var issues = ContentValidator.ValidateCatalog(file => file switch
                        {
                            ContentFiles.Balance => ContentJson.ToBytes(data.Balance),
                            ContentFiles.Visuals => ContentJson.ToBytes(data.Visuals),
                            _ => ContentJson.ToBytes(data.Text)
                        });
                        fields.Add(ContentFields.Validation(issues));
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
                    {
                        fields.Add(new HelpBox("編集中の値を検証できませんでした。" + e.Message, HelpBoxMessageType.Error)
                            { name = "validation-error" });
                    }
                }
                fields.Add(new Label("保存済みのファイルと画像"));
                try
                {
                    fields.Add(ContentFields.Validation(ContentValidator.ValidateDirectory(directory)));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
                {
                    fields.Add(new HelpBox("保存済みのファイルを検証できませんでした。" + e.Message, HelpBoxMessageType.Error)
                        { name = "validation-error" });
                }
                return;
            }
            if (data == null) return;
            var editor = new ContentFields((_, change) =>
            {
                if (ContentStore.Current == data) ContentStore.Edit(_ => change());
            });
            switch (tab)
            {
                case "料理": fields.Add(editor.Cooking(data.Balance)); break;
                case "画像": fields.Add(editor.Images(data.Visuals)); break;
                case "文言": fields.Add(editor.Words(data.Text)); break;
            }
        }

        public static bool ConfirmDiscard()
        {
            return EditorUtility.DisplayDialog("未保存の変更を取り消す",
                $"未保存の変更 {ContentStore.PendingChanges.Count} 件を取り消して、ファイルの内容に戻しますか？",
                "取り消す", "キャンセル");
        }
    }
}
