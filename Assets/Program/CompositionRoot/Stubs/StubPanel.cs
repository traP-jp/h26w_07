using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.CompositionRoot
{
    // B10 の仮画面だけで共用。Input System の UI 操作をそのまま使い、Scene に保存しない。
    sealed class StubPanel : IDisposable
    {
        readonly LifetimeScope scope;
        PanelSettings settings;
        UIDocument document;
        bool navigating;

        public VisualElement Main { get; } = new VisualElement();
        public VisualElement Options { get; } = new VisualElement();

        public StubPanel(LifetimeScope scope)
        {
            this.scope = scope;
            Options.style.display = DisplayStyle.None;
        }

        public void Mount()
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("B10Kitchen");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(960, 540);
            settings.screenMatchMode = PanelScreenMatchMode.Expand;

            var host = new GameObject("B10 Kitchen");
            host.SetActive(false);
            host.transform.SetParent(scope.transform, false);
            document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;
            host.SetActive(true);

            var root = document.rootVisualElement;
            root.AddToClassList("kitchen");
            root.Add(Main);
            root.Add(Options);
        }

        public static Label Title(string text)
        {
            var label = new Label(text);
            label.AddToClassList("heading");
            return label;
        }

        public static Button ActionButton(string name, string text, Action clicked)
            => new Button(clicked) { name = name, text = text };

        public async UniTask Navigate(Func<CancellationToken, UniTask<SceneTransitionResult>> load)
        {
            if (navigating) return;
            navigating = true;
            Main.SetEnabled(false);
            var result = await load(scope.destroyCancellationToken);
            if (result != SceneTransitionResult.Success && document != null)
            {
                navigating = false;
                Main.SetEnabled(true);
                Debug.LogWarning($"[B10] Scene transition {result}");
            }
        }

        public void Dispose()
        {
            if (document != null)
            {
                document.enabled = false;
                Object.Destroy(document.gameObject);
            }
            if (settings != null) Object.Destroy(settings);
        }
    }
}
