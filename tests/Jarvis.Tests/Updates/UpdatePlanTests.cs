using Jarvis.Core.Updates;

namespace Jarvis.Tests.Updates;

public sealed class UpdatePlanTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 24, 18, 0, 0, TimeSpan.FromHours(1));
    private static readonly ConsoleVersion Offered = ConsoleVersion.Parse("0.3.0");
    private static readonly UpdateSituation Quiet = new(
        IsGameRunning: false, IsStreaming: false, IsBrowserOpen: false, IsHomeInFront: true, SinceInput: UpdatePlan.QuietBeforeRestart);

    private static UpdatePlan Plan(bool mayRestart = true, ConsoleVersion? rejected = null) => new(Start, mayRestart, rejected);

    private static UpdateStep Idle(UpdatePlan plan, DateTimeOffset now) => plan.Next(now, offered: null, isStaged: false, Quiet);

    [Fact]
    public void Check_ComesShortlyAfterStart_ThenEveryTwoHours()
    {
        var plan = Plan();
        var first = Start + UpdatePlan.FirstCheckDelay;

        Assert.Equal(UpdateStep.Wait, Idle(plan, first - TimeSpan.FromSeconds(1)));
        Assert.Equal(UpdateStep.Check, Idle(plan, first));

        plan.CheckFinished(first, isAnswered: true);
        Assert.Equal(UpdateStep.Wait, Idle(plan, first + TimeSpan.FromMinutes(119)));
        Assert.Equal(UpdateStep.Check, Idle(plan, first + TimeSpan.FromHours(2)));
    }

    [Fact]
    public void Check_IsRepeatedSoonerWhenGitHubDidNotAnswer()
    {
        var plan = Plan();
        plan.CheckFinished(Start, isAnswered: false);

        Assert.Equal(UpdateStep.Wait, Idle(plan, Start + UpdatePlan.RetryDelay - TimeSpan.FromSeconds(1)));
        Assert.Equal(UpdateStep.Check, Idle(plan, Start + UpdatePlan.RetryDelay));
    }

    [Fact]
    public void Check_IsNotLostWhenTheClockIsSetBack()
    {
        var plan = Plan();
        plan.CheckFinished(Start, isAnswered: true);

        Assert.Equal(UpdateStep.Check, Idle(plan, Start - TimeSpan.FromDays(1)));
    }

    [Fact]
    public void Download_StartsForAnOfferedUpdate_ButNotDuringGamesOrStreaming()
    {
        var plan = Plan();
        plan.CheckFinished(Start, isAnswered: true);
        UpdateStep Next(UpdateSituation situation) => plan.Next(Start, Offered, isStaged: false, situation);

        Assert.Equal(UpdateStep.Wait, Next(Quiet with { IsGameRunning = true }));
        Assert.Equal(UpdateStep.Wait, Next(Quiet with { IsStreaming = true }));
        Assert.Equal(UpdateStep.Download, Next(Quiet with { IsHomeInFront = false, SinceInput = TimeSpan.Zero }));
    }

    [Fact]
    public void Download_SkipsOnlyTheVersionThatWasRolledBack()
    {
        var plan = Plan(rejected: Offered);
        plan.CheckFinished(Start, isAnswered: true);

        Assert.True(plan.IsRejected(Offered));
        Assert.Equal(UpdateStep.Wait, plan.Next(Start, Offered, isStaged: false, Quiet));
        Assert.Equal(UpdateStep.Download, plan.Next(Start, ConsoleVersion.Parse("0.3.1"), isStaged: false, Quiet));
    }

    [Fact]
    public void Restart_WaitsUntilNobodyUsesTheConsole()
    {
        var plan = Plan();
        UpdateStep Next(UpdateSituation situation) => plan.Next(Start, offered: null, isStaged: true, situation);

        Assert.Equal(UpdateStep.Restart, Next(Quiet));
        Assert.Equal(UpdateStep.Wait, Next(Quiet with { SinceInput = UpdatePlan.QuietBeforeRestart - TimeSpan.FromSeconds(1) }));
        Assert.Equal(UpdateStep.Wait, Next(Quiet with { IsHomeInFront = false }));
        Assert.Equal(UpdateStep.Wait, Next(Quiet with { IsGameRunning = true }));
        Assert.Equal(UpdateStep.Wait, Next(Quiet with { IsStreaming = true }));
        Assert.Equal(UpdateStep.Wait, Next(Quiet with { IsBrowserOpen = true }));
    }

    [Fact]
    public void Restart_NeverHappensWhenItIsNotAllowed()
    {
        var plan = Plan(mayRestart: false);

        Assert.Equal(UpdateStep.Wait, plan.Next(Start + TimeSpan.FromDays(1), offered: null, isStaged: true, Quiet));
    }
}
