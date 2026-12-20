using System.Collections.Generic;
using Hackathon26Win07.Game.TypeI;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Hackathon26Win07.Tests.EditMode
{
    // W87（#218）：操作の案内が読む入力の様子（IInputActivityReader）。
    [Category("W87")]
    public sealed class InputActivityTests : InputTestFixture
    {
        GameInputView view;
        InputActivity activity;
        int operated;
        System.IDisposable subscription;

        public override void Setup()
        {
            base.Setup();
            currentTime = 1;
            InputSystem.RegisterLayout<TestKnob>();
            view = new GameInputView(CreateActions());
            activity = new InputActivity(view);
            operated = 0;
            subscription = activity.PowerOperated.Subscribe(_ => operated++);
            view.Enable();
        }

        public override void TearDown()
        {
            // 入力設定の複製を、InputTestFixture の後始末より先に破棄する
            subscription.Dispose();
            activity.Dispose();
            view.Dispose();
            base.TearDown();
        }

        static InputActionAsset CreateActions()
        {
            var actions = ScriptableObject.CreateInstance<InputActionAsset>();
            var pot = actions.AddActionMap("Pot");
            AddMove(pot, "w", "s", "a", "d");
            pot.AddAction("Interact", InputActionType.Button, "<Keyboard>/leftShift");
            var fire = actions.AddActionMap("Fire");
            AddMove(fire, "upArrow", "downArrow", "leftArrow", "rightArrow");
            fire.AddAction("Knob", InputActionType.Value, "<TestKnob>/position", expectedControlLayout: "Axis");
            fire.AddAction("Wheel", InputActionType.PassThrough, "<Mouse>/scroll/y", expectedControlLayout: "Axis");
            actions.AddActionMap("Control").AddAction("TogglePause", InputActionType.Button, "<Keyboard>/escape");
            return actions;
        }

        static void AddMove(InputActionMap map, string up, string down, string left, string right) =>
            map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2").AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/" + up).With("Down", "<Keyboard>/" + down)
                .With("Left", "<Keyboard>/" + left).With("Right", "<Keyboard>/" + right);

        static void Keys(Keyboard keyboard, params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.Update();
        }

        static void Turn(TestKnob knob, float position)
        {
            InputSystem.QueueStateEvent(knob, new TestKnobState { position = position });
            InputSystem.Update();
        }

        static void Scroll(Mouse mouse, float y)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, y) });
            InputSystem.Update();
        }

        (bool Pot, bool Fire) Moving => (activity.PotMoving.CurrentValue, activity.FireMoving.CurrentValue);

        [Test]
        public void ActivityReportsMovementWhileKeysAreHeld()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Assert.That(Moving, Is.EqualTo((false, false)));
            Keys(keyboard, Key.W);
            Assert.That(Moving, Is.EqualTo((true, false)));
            InputSystem.Update();
            Keys(keyboard, Key.W, Key.D);
            Assert.That(Moving, Is.EqualTo((true, false)), "押し続けている間");
            Keys(keyboard, Key.LeftArrow);
            Assert.That(Moving, Is.EqualTo((false, true)));
            Keys(keyboard);
            Assert.That(Moving, Is.EqualTo((false, false)));
            Assert.That(operated, Is.Zero, "移動は火力の操作ではない");
        }

        [Test]
        public void KnobReportsOperationsOnlyBeyondTheNoiseWidth()
        {
            var knob = InputSystem.AddDevice<TestKnob>();
            Turn(knob, 0.5f);
            Assert.That(operated, Is.Zero, "最初の位置の報告");
            foreach (float position in new[] { 0.51f, 0.49f, 0.505f, 0.5f }) Turn(knob, position);
            Assert.That(operated, Is.Zero, "細かい揺れ");
            Turn(knob, 0.53f);
            Assert.That(operated, Is.EqualTo(1));
            Turn(knob, 0.53f);
            Assert.That(operated, Is.EqualTo(1), "止めた");

            // ゆっくり回しても、最後に数えた位置から幅を超えれば数える
            Turn(knob, 0.54f);
            Assert.That(operated, Is.EqualTo(1));
            Turn(knob, 0.545f);
            Assert.That(operated, Is.EqualTo(1));
            Turn(knob, 0.555f);
            Assert.That(operated, Is.EqualTo(2));
        }

        [Test]
        public void KnobConnectionFollowsPlugAndUnplugWithoutCountingAsOperation()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            var changes = new List<bool>();
            using var connection = activity.KnobConnected.Subscribe(changes.Add);
            var knob = InputSystem.AddDevice<TestKnob>();
            InputSystem.Update();
            Assert.That(changes, Is.EqualTo(new[] { false }), "位置が届くまではホイールが効く");
            Turn(knob, 0.2f);
            Assert.That(changes, Is.EqualTo(new[] { false, true }));
            InputSystem.RemoveDevice(knob);
            InputSystem.Update();
            Assert.That(changes, Is.EqualTo(new[] { false, true, false }));
            InputSystem.AddDevice(knob);
            Turn(knob, 0.8f);
            Assert.That(changes, Is.EqualTo(new[] { false, true, false, true }));
            Assert.That(operated, Is.Zero, "抜き差しと、つなぎ直した後の最初の位置は操作ではない");

            InputSystem.RemoveDevice(knob);
            InputSystem.Update();
            Scroll(mouse, 1);
            Assert.That(operated, Is.EqualTo(1), "ホイール");
        }

        [Test]
        public void DisposeStopsActivity()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var knob = InputSystem.AddDevice<TestKnob>();
            Turn(knob, 0.2f);
            int notified = 0;
            using var pot = activity.PotMoving.Skip(1).Subscribe(_ => notified++);
            using var fire = activity.FireMoving.Skip(1).Subscribe(_ => notified++);
            using var connected = activity.KnobConnected.Skip(1).Subscribe(_ => notified++);
            activity.Dispose();
            Assert.DoesNotThrow(() =>
            {
                Keys(keyboard, Key.W, Key.LeftArrow);
                Turn(knob, 0.9f);
                InputSystem.RemoveDevice(knob);
                InputSystem.Update();
                Scroll(mouse, 1);
            });
            Assert.That((notified, operated), Is.EqualTo((0, 0)));
            Assert.DoesNotThrow(() => activity.Dispose());
        }
    }
}
