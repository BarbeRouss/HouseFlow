using FluentAssertions;
using HouseFlow.Web.Api;
using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Components;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #479 — the form preview (M4, P06) asks the API for the due date: debounced, one call in flight, the previous value kept while
/// loading, no preview (and no blocked form) when the call fails.
/// </summary>
public class DuePreviewTests
{
    private const int Debounce = 20;

    private sealed class Probe
    {
        public int Calls;
        public int Changes;
        public readonly List<IReadOnlyList<MaintenancePreviewItem>> Requests = new();
        public Func<IReadOnlyList<MaintenancePreviewItem>, CancellationToken, Task<List<MaintenancePreviewResult>>> Answer =
            (items, _) => Task.FromResult(items.Select(i => Result(i.IntervalMonths)).ToList());

        public DuePreview Create() => new(
            async (items, ct) =>
            {
                Interlocked.Increment(ref Calls);
                Requests.Add(items);
                return await Answer(items, ct);
            },
            () => Interlocked.Increment(ref Changes),
            Debounce);
    }

    private static MaintenancePreviewItem Item(int months) => new() { IntervalMonths = months };

    private static MaintenancePreviewResult Result(int months) => new() { NextDueDate = new DateOnly(2027, months, 1), Status = MaintenancePreviewResultStatus.Up_to_date };

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++) await Task.Delay(10);
        condition().Should().BeTrue("the condition should be reached");
    }

    [Fact]
    public async Task Update_AsksTheApi_ThenExposesTheAnswerOfTheItem()
    {
        var probe = new Probe();
        using var preview = probe.Create();

        preview.Update(new[] { Item(6), Item(12) });

        preview.Loading.Should().BeTrue();
        await WaitAsync(() => !preview.Loading);
        preview.First!.NextDueDate.Should().Be(new DateOnly(2027, 6, 1));
        preview.Find(Item(12))!.NextDueDate.Should().Be(new DateOnly(2027, 12, 1));
        preview.Find(Item(3)).Should().BeNull();
        probe.Calls.Should().Be(1); // one call for the whole list
    }

    [Fact]
    public async Task Update_WithTheSameRequest_DoesNotAskAgain()
    {
        var probe = new Probe();
        using var preview = probe.Create();
        preview.Update(new[] { Item(6) });
        await WaitAsync(() => !preview.Loading);
        var changes = probe.Changes;

        preview.Update(new[] { Item(6) });
        await Task.Delay(Debounce * 3);

        probe.Calls.Should().Be(1);
        probe.Changes.Should().Be(changes);
        preview.Loading.Should().BeFalse();
    }

    [Fact]
    public async Task Update_Burst_SendsOnlyTheLastRequest()
    {
        var probe = new Probe();
        using var preview = probe.Create();

        preview.Update(new[] { Item(1) });
        preview.Update(new[] { Item(3) });
        preview.Update(new[] { Item(6) });
        await WaitAsync(() => !preview.Loading);

        probe.Calls.Should().Be(1);
        probe.Requests.Single().Single().IntervalMonths.Should().Be(6);
        preview.First!.NextDueDate.Should().Be(new DateOnly(2027, 6, 1));
    }

    [Fact]
    public async Task Update_WhileLoading_KeepsThePreviousValue()
    {
        var probe = new Probe();
        using var preview = probe.Create();
        preview.Update(new[] { Item(6) });
        await WaitAsync(() => !preview.Loading);
        var gate = new TaskCompletionSource();
        probe.Answer = async (items, _) =>
        {
            await gate.Task;
            return items.Select(i => Result(i.IntervalMonths)).ToList();
        };

        preview.Update(new[] { Item(12) });
        await WaitAsync(() => probe.Calls == 2);

        preview.Loading.Should().BeTrue();
        preview.First!.NextDueDate.Should().Be(new DateOnly(2027, 6, 1)); // the previous value, not blank
        gate.SetResult();
        await WaitAsync(() => !preview.Loading);
        preview.First!.NextDueDate.Should().Be(new DateOnly(2027, 12, 1));
    }

    [Fact]
    public async Task Update_AStaleAnswer_IsIgnored()
    {
        var probe = new Probe();
        var slow = new TaskCompletionSource<List<MaintenancePreviewResult>>();
        probe.Answer = (items, ct) => items[0].IntervalMonths == 6
            ? slow.Task // the first call never answers in time
            : Task.FromResult(items.Select(i => Result(i.IntervalMonths)).ToList());
        using var preview = probe.Create();

        preview.Update(new[] { Item(6) });
        await WaitAsync(() => probe.Calls == 1);
        preview.Update(new[] { Item(12) });
        await WaitAsync(() => !preview.Loading);
        slow.SetResult(new List<MaintenancePreviewResult> { Result(6) }); // late answer of the superseded request
        await Task.Delay(Debounce * 3);

        preview.First!.NextDueDate.Should().Be(new DateOnly(2027, 12, 1));
    }

    [Theory]
    [InlineData(400, true)]
    [InlineData(500, false)]
    [InlineData(503, false)]
    [InlineData(0, false)] // HttpRequestException: offline
    public async Task Update_OnErrorOrOffline_HasNoPreview_AndDoesNotThrow(int status, bool invalid)
    {
        var probe = new Probe();
        using var preview = probe.Create();
        preview.Update(new[] { Item(6) });
        await WaitAsync(() => !preview.Loading);
        preview.First.Should().NotBeNull();
        probe.Answer = (_, _) => throw (Exception)(status == 0 ? new HttpRequestException("offline") : new ApiException(status, "failure"));

        preview.Update(new[] { Item(12) });
        await WaitAsync(() => !preview.Loading);

        preview.First.Should().BeNull();
        preview.Find(Item(12)).Should().BeNull();
        preview.Invalid.Should().Be(invalid); // only a refusal of the inputs (400) is told to the user
    }

    [Fact]
    public async Task Update_AfterARefusal_ANewRequestOrNothingToPreview_ResetsInvalid()
    {
        var probe = new Probe();
        probe.Answer = (_, _) => throw new ApiException(400, "anchorMonth is not allowed");
        using var preview = probe.Create();
        preview.Update(new[] { Item(1) });
        await WaitAsync(() => !preview.Loading);
        preview.Invalid.Should().BeTrue();

        probe.Answer = (items, _) => Task.FromResult(items.Select(i => Result(i.IntervalMonths)).ToList());
        preview.Update(new[] { Item(3) });
        preview.Invalid.Should().BeFalse(); // reset as soon as a new request starts
        await WaitAsync(() => !preview.Loading);
        preview.Invalid.Should().BeFalse();
        preview.First.Should().NotBeNull();

        probe.Answer = (_, _) => throw new ApiException(400, "invalid");
        preview.Update(new[] { Item(6) });
        await WaitAsync(() => !preview.Loading);
        preview.Invalid.Should().BeTrue();
        preview.Update(null);
        preview.Invalid.Should().BeFalse();
    }

    [Fact]
    public async Task Update_WithNothingToPreview_ClearsTheValue_WithoutCallingTheApi()
    {
        var probe = new Probe();
        using var preview = probe.Create();
        preview.Update(new[] { Item(6) });
        await WaitAsync(() => !preview.Loading);

        preview.Update(null);

        preview.First.Should().BeNull();
        preview.Loading.Should().BeFalse();
        probe.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Dispose_CancelsTheCallInFlight()
    {
        var probe = new Probe();
        var cancelled = false;
        probe.Answer = async (_, ct) =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { cancelled = true; throw; }
            return new List<MaintenancePreviewResult>();
        };
        var preview = probe.Create();
        preview.Update(new[] { Item(6) });
        await WaitAsync(() => probe.Calls == 1);

        preview.Dispose();

        await WaitAsync(() => cancelled);
    }
}
