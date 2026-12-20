using System;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Game.TypeIII
{
    // Shift の案内を出す受け渡し口の種類
    public enum InputHintPort { None, Pickup, Delivery }

    // 営業中の操作の案内（W87）で、何を出すかだけを決める。文言・位置・動きは持たない。
    // 時間は公開状態の PlayedTicks の差で数えるので、停止中と開店前は進まない。
    public sealed class InputHintModel
    {
        // 最後の操作から、移動の案内をもう一度出すまでの営業の時間
        public const long IdleTicks = 5L * GameRules.TicksPerSecond;

        // 鍋か火の片方ぶん。最後に操作した時の PlayedTicks を覚える。操作がまだ無ければ null
        struct Idle
        {
            public bool Moving;
            public long? LastTick;

            public bool IsOver(long now) => !Moving && (!LastTick.HasValue || now - LastTick.Value >= IdleTicks);
        }

        Idle _pot;
        Idle _fire;
        long _now;

        // 営業中（開店済みで、停止も終了もしていない）か。false の間は何も出さない
        public bool Visible { get; private set; }
        public bool ShowPot => Visible && _pot.IsOver(_now);
        // 火の移動と火力の案内は、同時に出して同時に消す
        public bool ShowFire => Visible && _fire.IsOver(_now);
        public InputHintPort Port { get; private set; }
        public int PortIndex { get; private set; } = -1;

        public void SetPotMoving(bool moving) => SetMoving(ref _pot, moving);

        public void SetFireMoving(bool moving) => SetMoving(ref _fire, moving);

        public void OperatePower()
        {
            if (Visible) _fire.LastTick = _now;
        }

        public void Apply(WorldState world)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            Visible = world.Status == GameStatus.Running && world.OpeningTicks == 0;
            _now = world.Statistics.PlayedTicks;
            Port = !Visible || !world.CanInteract ? InputHintPort.None
                : world.Pot.HasOrder ? InputHintPort.Delivery : InputHintPort.Pickup;
            PortIndex = Port switch
            {
                InputHintPort.Pickup => world.Order.PickupPortIndex,
                InputHintPort.Delivery => world.Order.DeliveryPortIndex,
                _ => -1
            };
            if (!Visible) return;
            // 押し続けている間は操作中なので、離すまで数え始めない
            if (_pot.Moving) _pot.LastTick = _now;
            if (_fire.Moving) _fire.LastTick = _now;
        }

        // 停止中と開店前の操作は数えない。押しているかどうかだけは覚え、営業に戻った時に使う
        void SetMoving(ref Idle idle, bool moving)
        {
            if (idle.Moving == moving) return;
            idle.Moving = moving;
            if (Visible) idle.LastTick = _now;
        }
    }
}
