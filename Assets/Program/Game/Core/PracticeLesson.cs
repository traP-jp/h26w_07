using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core
{
    public enum PracticePhase { Dialogue, Action, Praise, Retry, Finished }

    public sealed class PracticeStep
    {
        public string Id { get; set; }
        public string[] Pages { get; set; }
        public string[] Focus { get; set; }
        public PracticeAction Action { get; set; }
    }

    public sealed class PracticeAction
    {
        public string Condition { get; set; }
        public string Hint { get; set; }
        public string[] Controls { get; set; }
        public string Good { get; set; }
        public string Retry { get; set; }
    }

    // No Unity time or input callbacks here. Timers count 60 Hz updates.
    public sealed class PracticeLesson
    {
        readonly PracticeStep[] steps;
        readonly IReadOnlyDictionary<string, string> lines;
        int page;
        bool sync = true;
        float baseline;
        Vec2 pot, fire;
        bool next;
        bool praiseAfterBurn;
        public bool Dial { get; private set; }
        public PracticePhase Phase { get; private set; }
        public int Number { get; private set; } = 1;
        public int Clock { get; private set; }
        public int Page => page;
        public bool LiveCoaching => Number == 8 && Phase == PracticePhase.Dialogue && !praiseAfterBurn;
        public bool CookingPaused => Number is >= 10 and <= 12 ||
            Number == 13 && Phase == PracticePhase.Dialogue;
        public bool Previewing => Phase == PracticePhase.Dialogue &&
            (Number == 10 && page > 0 || Number is 11 or 12);
        public int ActionTicks { get; private set; }
        public int TotalTicks { get; private set; }
        public int Assistance => TotalTicks >= 1800 ? 3 : TotalTicks >= 1200 ? 2 : TotalTicks >= 600 ? 1 : 0;
        public Vec2 Impact { get; internal set; }
        internal bool TouchesSpecifiedPort { get; set; }
        public PracticeStep Step => steps[Number - 1];
        public int Visible => Phase == PracticePhase.Dialogue ? Clock / 3 : int.MaxValue;
        public string Line(string key) => lines[Dial ? key switch
        {
            "power_wheel" => "power_dial", "wheel_hint" => "dial_hint",
            "help_wheel" => "help_dial", _ => key
        } : key];

        public PracticeLesson(PracticeStep[] steps, IReadOnlyDictionary<string, string> lines)
        {
            this.steps = steps;
            this.lines = lines;
        }

        public string Caption(WorldState w)
        {
            if (Phase == PracticePhase.Dialogue) return Line(Step.Pages[page]);
            if (Phase == PracticePhase.Retry) return Line(Step.Action.Retry);
            if (Phase == PracticePhase.Finished) return Line("finish");
            if (Phase == PracticePhase.Praise) return "";
            if (Assistance >= 2)
            {
                switch (Number)
                {
                    case 2: return Line("help_pot");
                    case 6: return Line(TouchesSpecifiedPort ? "help_press" : "help_port");
                    case 8: case 9: case 13:
                        if (w.Pot.Temperature > w.Order.MaxTemperature) return Line("help_wheel");
                        if (w.Pot.Temperature < w.Order.MinTemperature)
                            return Line(Distance(w.Pot.Position, w.Fire.Position) > 2 ? "help_far" : "help_low");
                        break;
                    case 10: return Line("help_bug");
                    case 11: return Line("help_ice");
                    case 12: return Line("help_oil");
                    case 14: return Line(TouchesSpecifiedPort ? "help_press" : Step.Pages[0]);
                }
            }
            return Line(Step.Action.Hint);
        }

        public void Next()
        {
            if (Phase == PracticePhase.Dialogue) next = true;
        }

        public void Suspend()
        {
            next = false;
            sync = true;
        }

        void Advance()
        {
            Clock = page = TotalTicks = ActionTicks = 0;
            if (Number == steps.Length) Phase = PracticePhase.Finished;
            else { Number++; Phase = PracticePhase.Dialogue; }
        }

        void Begin(WorldState state)
        {
            Phase = PracticePhase.Action;
            Clock = ActionTicks = 0;
            pot = state.Pot.Position;
            fire = state.Fire.Position;
            sync = true;
        }

        internal bool Accept(WorldState w, InputFrame raw, bool available)
        {
            if (available && Dial != raw.Fire.PowerTarget.HasValue)
            {
                Dial = raw.Fire.PowerTarget.HasValue;
                sync = true;
                if (Number == 4 && Phase == PracticePhase.Dialogue) Clock = 0;
            }
            switch (Phase)
            {
                case PracticePhase.Dialogue:
                    int full = Line(Step.Pages[page]).Length * 3;
                    bool pressed = next;
                    next = false;
                    if (pressed && Clock < full) { Clock = full; return false; }
                    if (!pressed && ++Clock < full + 90) return false;
                    Clock = 0;
                    if (++page < Step.Pages.Length) return false;
                    if (praiseAfterBurn)
                    {
                        praiseAfterBurn = false;
                        Phase = PracticePhase.Praise;
                    }
                    else if (Step.Action == null) Advance();
                    else Begin(w);
                    return false;
                case PracticePhase.Praise:
                    if (++Clock >= 54) Advance();
                    return false;
                case PracticePhase.Retry:
                    if (++Clock >= 60) Begin(w);
                    return false;
                case PracticePhase.Action:
                    if (!available) return false;
                    if (sync)
                    {
                        baseline = raw.Fire.PowerTarget ?? w.Fire.Power;
                        sync = false;
                    }
                    ActionTicks++;
                    TotalTicks++;
                    return true;
                default: return false;
            }
        }

        internal InputFrame Filter(InputFrame raw)
        {
            bool Allow(string control) => Array.IndexOf(Step.Action.Controls, control) >= 0;
            return new InputFrame(new PotInput(Allow("pot") ? raw.Pot.Move : default,
                Allow("interact") && raw.Pot.Interact), new FireInput(Allow("fire") ? raw.Fire.Move : default,
                Allow("power") ? raw.Fire.PowerTarget : null, Allow("power") ? raw.Fire.PowerDelta : 0));
        }

        internal static double Distance(Vec2 a, Vec2 b) =>
            Math.Sqrt((a.X-b.X)*(a.X-b.X) + (a.Z-b.Z)*(a.Z-b.Z));
        internal bool Changed(float power) => Math.Abs(power - baseline) >= .1f - 1e-6f;
        internal bool Moved(Vec2 v) => Distance(Number == 2 ? pot : fire, v) >= .5 - 1e-6;
        internal bool MovedFromWarning(Vec2 p, Vec2 f) =>
            Number == 11 ? Distance(pot, p) > 0 : Distance(fire, f) > 0;

        internal void Resolve(bool success, Vec2 point)
        {
            Impact = point;
            if (success && LiveCoaching)
            {
                // S08 の最終ページは検証済みの burn。表示中なら文字送りと全文後の待ち時間を保つ。
                praiseAfterBurn = true;
                int burnPage = Step.Pages.Length - 1;
                if (page != burnPage)
                {
                    page = burnPage;
                    Clock = 0;
                }
                return;
            }
            Phase = success ? PracticePhase.Praise : PracticePhase.Retry;
            if (success) TotalTicks = 0;
            Clock = 0;
        }
    }
}
