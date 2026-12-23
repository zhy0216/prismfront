namespace Prismfront;

// Relative milliseconds only. The host and each viewer advance the same snapshot
// against their own monotonic clock, without sharing wall time or rounding a turn.
internal readonly record struct TimeBank(int Millis, bool Shortened = false);

internal readonly record struct BattleClock(
    TimeBank Seat0, TimeBank Seat1, int Actor, int ActionMs, int GraceMs, int DelayMs)
{
    public TimeBank Bank(int seat) => seat == 0 ? Seat0 : Seat1;
    public int RemainingMs() => Actor < 0 ? ActionMs : Math.Min(ActionMs, GraceMs + Bank(Actor).Millis);
    public int SecondsLeft() => (RemainingMs() + 999) / 1000;

    public static BattleClock Start(GameMatch game)
    {
        var bank = new TimeBank(game.Rules.InitialBankSeconds * 1000);
        return new BattleClock(bank, bank, -1, 0, 0, 0).NewWindow(game);
    }

    // Actor -1 means an independent draft, setup or deployment deadline.
    private BattleClock NewWindow(GameMatch game)
    {
        int actor = game.Phase == "actions" ? MatchBot.Actor(game) : -1;
        int limit = actor < 0 ? game.Rules.PreparationSeconds :
            Bank(actor).Shortened ? game.Rules.ShortActionSeconds : game.Rules.ActionSeconds;
        return this with
        {
            Actor = actor,
            ActionMs = limit * 1000,
            GraceMs = actor >= 0 ? game.Rules.ActionGraceSeconds * 1000 : 0
        };
    }

    public BattleClock Elapse(long milliseconds)
    {
        if (milliseconds <= 0) return this;
        if (milliseconds <= DelayMs) return this with { DelayMs = DelayMs - (int)milliseconds };
        // Stop at the first deadline, even if the server tick arrived late.
        int spent = (int)Math.Min(milliseconds - DelayMs, RemainingMs());
        int charged = Math.Max(0, spent - GraceMs);
        return this with
        {
            DelayMs = 0,
            ActionMs = ActionMs - spent,
            GraceMs = Math.Max(0, GraceMs - spent),
            Seat0 = Actor == 0 ? Seat0 with { Millis = Seat0.Millis - charged } : Seat0,
            Seat1 = Actor == 1 ? Seat1 with { Millis = Seat1.Millis - charged } : Seat1
        };
    }

    public BattleClock AfterMove(GameMatch game, int previousRound, bool timedOut, int animationMs)
    {
        if (game.Winner != null) return this with { Actor = -1, ActionMs = 0, GraceMs = 0, DelayMs = 0 };
        // A preselected spell may send its responses before the cast has finished.
        // Queue all blocking animation time, but give the whole choice only one clock.
        var next = this with { DelayMs = DelayMs + animationMs };
        if (game.PendingInput != null && Actor == MatchBot.Actor(game)) return next;
        int bonus = previousRound > 0 && game.Round > previousRound ? game.Rules.RoundBonusSeconds * 1000 : 0;
        next = next with
        {
            Seat0 = new(Seat0.Millis + bonus, Actor == 0 ? timedOut : Seat0.Shortened),
            Seat1 = new(Seat1.Millis + bonus, Actor == 1 ? timedOut : Seat1.Shortened)
        };
        return next.NewWindow(game);
    }
}
