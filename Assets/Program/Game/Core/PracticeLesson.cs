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

    public sealed class PracticeConfig
    {
        public static PracticeConfig Default { get; } = new PracticeConfig(
            ticksPerCharacter: 3,
            holdTicks: 90,
            goodTicks: 54,
            retryTicks: 60,
            distanceThreshold: 0.5,
            powerThreshold: 0.1f,
            ringTicks: 600,
            captionTicks: 1200,
            repeatTicks: 1800,
            dialOverride: new Dictionary<string, string>
            {
                ["power_wheel"] = "power_dial",
                ["wheel_hint"] = "dial_hint",
                ["help_wheel"] = "help_dial"
            },
            potStillCaption: "help_pot",
            wrongPortCaption: "help_port",
            heldCaption: "help_press",
            lowPowerCaption: "help_low",
            tooFarCaption: "help_far",
            highPowerCaption: "help_wheel",
            bugCaption: "help_bug",
            iceCaption: "help_ice",
            oilCaption: "help_oil");

        public int TicksPerCharacter { get; }
        public int HoldTicks { get; }
        public int GoodTicks { get; }
        public int RetryTicks { get; }
        public double DistanceThreshold { get; }
        public float PowerThreshold { get; }
        public int RingTicks { get; }
        public int CaptionTicks { get; }
        public int RepeatTicks { get; }
        public IReadOnlyDictionary<string, string> DialOverride { get; }
        public string PotStillCaption { get; }
        public string WrongPortCaption { get; }
        public string HeldCaption { get; }
        public string LowPowerCaption { get; }
        public string TooFarCaption { get; }
        public string HighPowerCaption { get; }
        public string BugCaption { get; }
        public string IceCaption { get; }
        public string OilCaption { get; }

        public PracticeConfig(
            int ticksPerCharacter,
            int holdTicks,
            int goodTicks,
            int retryTicks,
            double distanceThreshold,
            float powerThreshold,
            int ringTicks,
            int captionTicks,
            int repeatTicks,
            IReadOnlyDictionary<string, string> dialOverride,
            string potStillCaption,
            string wrongPortCaption,
            string heldCaption,
            string lowPowerCaption,
            string tooFarCaption,
            string highPowerCaption,
            string bugCaption,
            string iceCaption,
            string oilCaption)
        {
            if (ticksPerCharacter < 1) throw new ArgumentOutOfRangeException(nameof(ticksPerCharacter));
            if (holdTicks < 1) throw new ArgumentOutOfRangeException(nameof(holdTicks));
            if (goodTicks < 1) throw new ArgumentOutOfRangeException(nameof(goodTicks));
            if (retryTicks < 1) throw new ArgumentOutOfRangeException(nameof(retryTicks));
            if (!(distanceThreshold > 0)) throw new ArgumentOutOfRangeException(nameof(distanceThreshold));
            if (!(powerThreshold > 0)) throw new ArgumentOutOfRangeException(nameof(powerThreshold));
            if (ringTicks < 1) throw new ArgumentOutOfRangeException(nameof(ringTicks));
            if (captionTicks <= ringTicks) throw new ArgumentOutOfRangeException(nameof(captionTicks));
            if (repeatTicks <= captionTicks) throw new ArgumentOutOfRangeException(nameof(repeatTicks));

            TicksPerCharacter = ticksPerCharacter;
            HoldTicks = holdTicks;
            GoodTicks = goodTicks;
            RetryTicks = retryTicks;
            DistanceThreshold = distanceThreshold;
            PowerThreshold = powerThreshold;
            RingTicks = ringTicks;
            CaptionTicks = captionTicks;
            RepeatTicks = repeatTicks;
            DialOverride = dialOverride != null
                ? new Dictionary<string, string>(dialOverride)
                : new Dictionary<string, string>();
            PotStillCaption = potStillCaption ?? throw new ArgumentNullException(nameof(potStillCaption));
            WrongPortCaption = wrongPortCaption ?? throw new ArgumentNullException(nameof(wrongPortCaption));
            HeldCaption = heldCaption ?? throw new ArgumentNullException(nameof(heldCaption));
            LowPowerCaption = lowPowerCaption ?? throw new ArgumentNullException(nameof(lowPowerCaption));
            TooFarCaption = tooFarCaption ?? throw new ArgumentNullException(nameof(tooFarCaption));
            HighPowerCaption = highPowerCaption ?? throw new ArgumentNullException(nameof(highPowerCaption));
            BugCaption = bugCaption ?? throw new ArgumentNullException(nameof(bugCaption));
            IceCaption = iceCaption ?? throw new ArgumentNullException(nameof(iceCaption));
            OilCaption = oilCaption ?? throw new ArgumentNullException(nameof(oilCaption));
        }
    }

    // No Unity time or input callbacks here. Timers count 60 Hz updates.
    public sealed class PracticeLesson
    {
        readonly PracticeStep[] steps;
        readonly IReadOnlyDictionary<string, string> lines;
        readonly PracticeConfig config;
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
        public int GoodTicks => config.GoodTicks;
        public bool LiveCoaching => Number == 8 && Phase == PracticePhase.Dialogue && !praiseAfterBurn;
        public bool CookingPaused => Number is >= 10 and <= 12 ||
            Number == 13 && Phase == PracticePhase.Dialogue;
        public bool Previewing => Phase == PracticePhase.Dialogue &&
            (Number == 10 && page > 0 || Number is 11 or 12);
        public int ActionTicks { get; private set; }
        public int TotalTicks { get; private set; }
        public int Assistance => TotalTicks >= config.RepeatTicks ? 3 :
            TotalTicks >= config.CaptionTicks ? 2 : TotalTicks >= config.RingTicks ? 1 : 0;
        public Vec2 Impact { get; internal set; }
        internal bool TouchesSpecifiedPort { get; set; }
        public PracticeStep Step => steps[Number - 1];
        public int Visible => Phase == PracticePhase.Dialogue ? Clock / config.TicksPerCharacter : int.MaxValue;
        public string Line(string key) => lines[Dial && config.DialOverride.TryGetValue(key, out var mapped) ? mapped : key];

        public PracticeLesson(PracticeStep[] steps, IReadOnlyDictionary<string, string> lines)
            : this(steps, lines, PracticeConfig.Default) { }

        public PracticeLesson(PracticeStep[] steps, IReadOnlyDictionary<string, string> lines, PracticeConfig config)
        {
            this.steps = steps ?? throw new ArgumentNullException(nameof(steps));
            this.lines = lines ?? throw new ArgumentNullException(nameof(lines));
            this.config = config ?? throw new ArgumentNullException(nameof(config));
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
                    case 2: return Line(config.PotStillCaption);
                    case 6: return Line(TouchesSpecifiedPort ? config.HeldCaption : config.WrongPortCaption);
                    case 8: case 9: case 13:
                        if (w.Pot.Temperature > w.Order.MaxTemperature) return Line(config.HighPowerCaption);
                        if (w.Pot.Temperature < w.Order.MinTemperature)
                            return Line(Distance(w.Pot.Position, w.Fire.Position) > 2 ? config.TooFarCaption : config.LowPowerCaption);
                        break;
                    case 10: return Line(config.BugCaption);
                    case 11: return Line(config.IceCaption);
                    case 12: return Line(config.OilCaption);
                    case 14: return Line(TouchesSpecifiedPort ? config.HeldCaption : Step.Pages[0]);
                }
            }
            return Line(Step.Action.Hint);
        }

        internal void Next() => Next(Number, page);

        internal void Next(int stepNumber, int pageIndex)
        {
            if (Phase == PracticePhase.Dialogue && Number == stepNumber && page == pageIndex)
                next = true;
        }

        internal void Suspend()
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
                    int full = Line(Step.Pages[page]).Length * config.TicksPerCharacter;
                    bool pressed = next;
                    next = false;
                    if (pressed && Clock < full) { Clock = full; return false; }
                    if (!pressed && ++Clock < full + config.HoldTicks) return false;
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
                    if (++Clock >= config.GoodTicks) Advance();
                    return false;
                case PracticePhase.Retry:
                    if (++Clock >= config.RetryTicks) Begin(w);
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
        internal bool Changed(float power) => Math.Abs(power - baseline) >= config.PowerThreshold - 1e-6f;
        internal bool Moved(Vec2 v) => Distance(Number == 2 ? pot : fire, v) >= config.DistanceThreshold - 1e-6;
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
