using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;
using HouseFlow.API.BackgroundJobs;
using Moq;

namespace HouseFlow.UnitTests.BackgroundJobs;

public class RecurringJobSuccessFilterTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 3, 5, 0, TimeSpan.Zero);

    private readonly Mock<IStorageConnection> _connection = new();
    private readonly Mock<IWriteOnlyTransaction> _transaction = new();

    private void Apply(IState newState, string? recurringJobId)
    {
        _connection.Setup(c => c.GetJobParameter("job-1", "RecurringJobId"))
            .Returns(recurringJobId is null ? null : $"\"{recurringJobId}\"");
        var job = new BackgroundJob("job-1", Job.FromExpression(() => Console.WriteLine()), Now.UtcDateTime);
        var context = new ApplyStateContext(
            new Mock<JobStorage>().Object, _connection.Object, _transaction.Object, job, newState, "Processing");

        new RecurringJobSuccessFilter(new FixedTimeProvider(Now)).OnStateApplied(context, _transaction.Object);
    }

    private static IState Named(string name)
    {
        var state = new Mock<IState>();
        state.SetupGet(s => s.Name).Returns(name);
        return state.Object;
    }

    private static IState Failed() => new FailedState(new InvalidOperationException("boom"));

    [Fact]
    public void Succeeded_recurring_job_writes_the_date_of_the_success()
    {
        Apply(new SucceededState(null, 0, 0), "data-retention");

        _transaction.Verify(t => t.SetRangeInHash(JobWatch.HashKey,
            It.Is<IEnumerable<KeyValuePair<string, string>>>(p =>
                p.Single().Key == "data-retention" && p.Single().Value == JobWatch.Format(Now))), Times.Once);
    }

    [Fact]
    public void Written_date_is_utc_and_round_trips()
    {
        JobWatch.TryParse(JobWatch.Format(Now.ToOffset(TimeSpan.FromHours(1))), out var parsed).Should().BeTrue();

        parsed.Should().Be(Now);
    }

    [Fact]
    public void Failed_state_writes_nothing()
    {
        Apply(Failed(), "data-retention");

        _transaction.Verify(t => t.SetRangeInHash(It.IsAny<string>(), It.IsAny<IEnumerable<KeyValuePair<string, string>>>()), Times.Never);
    }

    [Fact]
    public void Scheduled_and_processing_states_write_nothing()
    {
        Apply(new ScheduledState(TimeSpan.FromMinutes(5)), "data-retention");
        Apply(Named(ProcessingState.StateName), "data-retention");

        _transaction.Verify(t => t.SetRangeInHash(It.IsAny<string>(), It.IsAny<IEnumerable<KeyValuePair<string, string>>>()), Times.Never);
    }

    [Fact]
    public void Succeeded_job_that_is_not_recurring_writes_nothing()
    {
        Apply(new SucceededState(null, 0, 0), null);

        _transaction.Verify(t => t.SetRangeInHash(It.IsAny<string>(), It.IsAny<IEnumerable<KeyValuePair<string, string>>>()), Times.Never);
    }
}
