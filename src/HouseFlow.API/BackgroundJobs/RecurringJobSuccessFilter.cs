using Hangfire.States;
using Hangfire.Storage;

namespace HouseFlow.API.BackgroundJobs;

/// <summary>
/// Global Hangfire filter: when a job started by a recurring job reaches <c>Succeeded</c>, records the
/// time in <see cref="JobWatch"/>, in the same transaction as the state change. A failed, retried or
/// running pass writes nothing, so the date simply ages until a pass succeeds.
/// </summary>
public sealed class RecurringJobSuccessFilter(TimeProvider timeProvider) : IApplyStateFilter
{
    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        if (context.NewState.Name != SucceededState.StateName)
            return;

        var recurringJobId = context.GetJobParameter<string>("RecurringJobId");
        if (string.IsNullOrEmpty(recurringJobId))
            return;

        transaction.SetRangeInHash(JobWatch.HashKey,
            [new KeyValuePair<string, string>(recurringJobId, JobWatch.Format(timeProvider.GetUtcNow()))]);
    }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
    }
}
