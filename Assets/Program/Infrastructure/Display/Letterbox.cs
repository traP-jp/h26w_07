using System;
using UnityEngine;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Infrastructure
{
    // ウィンドウの比率が 16:9 からずれたとき、上下か左右に黒帯を入れて 16:9 の表示を保つ（spec.md 2）。
    // Root に登録するので、各シーンに部品を置く必要はない。シーンの Main Camera の表示範囲を、
    // ウィンドウの大きさかカメラが変わったときだけ直す。
    // UI の Canvas は Screen Space - Camera にする。Screen Space - Overlay は黒帯を無視する
    // （team-development-supplement.md 6.4）。
    public sealed class Letterbox : IStartable, ITickable, IDisposable
    {
        const float TargetAspect = 16f / 9f;

        GameObject background;
        Camera target;
        int width;
        int height;

        public void Start()
        {
            // 黒帯の部分を塗るためのカメラ。何も描かず、シーンのカメラより先に画面全体を黒で消す。
            background = new GameObject("LetterboxBackground");
            Object.DontDestroyOnLoad(background);
            var camera = background.AddComponent<Camera>();
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.depth = -100;
        }

        public void Tick()
        {
            var current = Camera.main;
            if (current == null || Screen.height <= 0) return;
            if (current == target && Screen.width == width && Screen.height == height) return;

            target = current;
            width = Screen.width;
            height = Screen.height;
            target.rect = Fit((float)width / height);
        }

        public void Dispose()
        {
            if (background != null) Object.Destroy(background);
        }

        static Rect Fit(float screenAspect)
        {
            if (screenAspect > TargetAspect)
            {
                var w = TargetAspect / screenAspect;
                return new Rect((1f - w) / 2f, 0f, w, 1f);
            }

            var h = screenAspect / TargetAspect;
            return new Rect(0f, (1f - h) / 2f, 1f, h);
        }
    }
}
