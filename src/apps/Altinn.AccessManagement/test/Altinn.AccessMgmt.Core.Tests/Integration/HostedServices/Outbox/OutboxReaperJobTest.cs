using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.Core.HostedServices.Outbox;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Models.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Altinn.AccessMgmt.Core.Tests.Integration.HostedServices.Outbox;

/// <summary>
/// <see cref="OutboxReaperJob"/>
/// </summary>
[IntegrationTest]
public class OutboxReaperJobTest : IClassFixture<ApiFixture>
{
    public ApiFixture Fixture { get; }

    public OutboxReaperJobTest(ApiFixture fixture)
    {
        Fixture = fixture;
        Fixture.ConfigureServices(services =>
        {
            services.AddSingleton<SuccessHandler>();
            services.AddSingleton<FailureHandler>();
            services.AddSingleton<TimeoutHandler>();
            services.AddSingleton<OutboxHandlerJob>();
            services.AddSingleton<OutboxReaperJob>();
            services.PostConfigure<AccessManagementDatabaseOptions>(opts =>
            {
                opts.AddOutboxHandler<SuccessHandler>(nameof(SuccessHandler));
                opts.AddOutboxHandler<FailureHandler>(nameof(FailureHandler));
                opts.AddOutboxHandler<TimeoutHandler>(nameof(TimeoutHandler));
            });
        });
    }

    [Fact]
    public async Task OutboxMessage_ProcessFailedJobs_RetriesAtLeastThreeTimes()
    {
        await Fixture.QueryDb(async db =>
        {
            await db.OutboxMessages.UpsertOutboxAsync(nameof(OutboxMessage_ProcessFailedJobs_RetriesAtLeastThreeTimes), nameof(FailureHandler), _ => new TestMessage { Content = "fail" }, null, TestContext.Current.CancellationToken);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        using var scope = Fixture.Services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<OutboxHandlerJob>();
        var reaper = scope.ServiceProvider.GetRequiredService<OutboxReaperJob>();

        // 1. Fail once
        await handler.HandlerJob(TestContext.Current.CancellationToken);
        await Fixture.QueryDb(async db =>
        {
            var outbox = await db.OutboxMessages.FirstOrDefaultAsync(f => f.RefId == nameof(OutboxMessage_ProcessFailedJobs_RetriesAtLeastThreeTimes));
            Assert.Equal(OutboxStatus.Failed, outbox.Status);
        });
        await reaper.ReaperJob(TestContext.Current.CancellationToken);

        await Fixture.QueryDb(async db =>
        {
            var outbox = await db.OutboxMessages.FirstOrDefaultAsync(f => f.RefId == nameof(OutboxMessage_ProcessFailedJobs_RetriesAtLeastThreeTimes));
            Assert.Equal(OutboxStatus.Pending, outbox.Status);
            Assert.Null(outbox.CompletedAt);
            Assert.Equal(1, outbox.Retries);
        });

        // 2. Fail twice
        await handler.HandlerJob(TestContext.Current.CancellationToken);
        await Fixture.QueryDb(async db =>
        {
            var outbox = await db.OutboxMessages.FirstOrDefaultAsync(f => f.RefId == nameof(OutboxMessage_ProcessFailedJobs_RetriesAtLeastThreeTimes));
            Assert.Equal(OutboxStatus.Failed, outbox.Status);
        });
        await reaper.ReaperJob(TestContext.Current.CancellationToken);
        await Fixture.QueryDb(async db =>
        {
            var outbox = await db.OutboxMessages.FirstOrDefaultAsync(f => f.RefId == nameof(OutboxMessage_ProcessFailedJobs_RetriesAtLeastThreeTimes));
            Assert.Equal(OutboxStatus.Pending, outbox.Status);
            Assert.Null(outbox.CompletedAt);
            Assert.Equal(2, outbox.Retries);
        });

        // 3. fail last time. Should not be set to pending again.
        await handler.HandlerJob(TestContext.Current.CancellationToken);
        await reaper.ReaperJob(TestContext.Current.CancellationToken);
        await Fixture.QueryDb(async db =>
        {
            var outbox = await db.OutboxMessages.FirstOrDefaultAsync(f => f.RefId == nameof(OutboxMessage_ProcessFailedJobs_RetriesAtLeastThreeTimes));
            Assert.Equal(OutboxStatus.Failed, outbox.Status);
        });
    }

    /// <summary>
    /// A failed message and a pending one share a reference id, as when a notification fails and the same change is
    /// notified again before the retry. Only one message per reference id may be pending. Expects the reaper to run without error and leave the failed message
    /// alone, and to retry it once the pending one is no longer pending.
    /// </summary>
    [Fact]
    public async Task OutboxMessage_ProcessFailedJobs_SkipsWhileSameRefIdIsPending()
    {
        const string refId = nameof(OutboxMessage_ProcessFailedJobs_SkipsWhileSameRefIdIsPending);
        var failed = NewMessage(refId, OutboxStatus.Failed);
        var pending = NewMessage(refId, OutboxStatus.Pending);
        await Fixture.QueryDb(async db =>
        {
            db.OutboxMessages.AddRange(failed, pending);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        using var scope = Fixture.Services.CreateScope();
        var reaper = scope.ServiceProvider.GetRequiredService<OutboxReaperJob>();

        await reaper.ReaperJob(TestContext.Current.CancellationToken);
        Assert.Equal((OutboxStatus.Failed, 0), await StatusAndRetries(failed.Id));

        await Fixture.QueryDb(async db =>
        {
            var message = await db.OutboxMessages.AsTracking().SingleAsync(o => o.Id == pending.Id, TestContext.Current.CancellationToken);
            message.Status = OutboxStatus.Completed;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        await reaper.ReaperJob(TestContext.Current.CancellationToken);
        Assert.Equal((OutboxStatus.Pending, 1), await StatusAndRetries(failed.Id));
    }

    /// <summary>
    /// Two failed messages share a reference id. Making both pending would break the constraint. Expects the reaper
    /// to retry the older one only.
    /// </summary>
    [Fact]
    public async Task OutboxMessage_ProcessFailedJobs_RetriesOneMessagePerRefId()
    {
        const string refId = nameof(OutboxMessage_ProcessFailedJobs_RetriesOneMessagePerRefId);
        var older = NewMessage(refId, OutboxStatus.Failed, DateTimeOffset.UtcNow.AddMinutes(-2));
        var newer = NewMessage(refId, OutboxStatus.TimedOut, DateTimeOffset.UtcNow.AddMinutes(-1));
        await Fixture.QueryDb(async db =>
        {
            db.OutboxMessages.AddRange(older, newer);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        using var scope = Fixture.Services.CreateScope();
        var reaper = scope.ServiceProvider.GetRequiredService<OutboxReaperJob>();
        await reaper.ReaperJob(TestContext.Current.CancellationToken);

        Assert.Equal((OutboxStatus.Pending, 1), await StatusAndRetries(older.Id));
        Assert.Equal((OutboxStatus.TimedOut, 0), await StatusAndRetries(newer.Id));
    }

    /// <summary>
    /// A message for a handler nobody processes in these tests, scheduled far ahead so
    /// <see cref="OutboxHandlerJob"/> never picks it up. The id is a UUID v7 from <paramref name="createdAt"/>, so
    /// the order of two messages does not depend on how fast they are created.
    /// </summary>
    private static OutboxMessage NewMessage(string refId, OutboxStatus status, DateTimeOffset? createdAt = null) => new()
    {
        Id = Guid.CreateVersion7(createdAt ?? DateTimeOffset.UtcNow),
        RefId = refId,
        Handler = refId,
        Status = status,
        Schedule = DateTime.UtcNow.AddYears(1),
        Data = "{ }",
    };

    private async Task<(OutboxStatus Status, int Retries)> StatusAndRetries(Guid id)
    {
        (OutboxStatus, int) result = default;
        await Fixture.QueryDb(async db =>
        {
            var message = await db.OutboxMessages.AsNoTracking().SingleAsync(o => o.Id == id, TestContext.Current.CancellationToken);
            result = (message.Status, message.Retries);
        });

        return result;
    }

    [Fact]
    public async Task OutboxMessage_RemoveOldJobs_DeleteAfterOneDayOldAsync()
    {
        await Fixture.QueryDb(async db =>
        {
            db.OutboxMessages.Add(new()
            {
                CompletedAt = DateTime.UtcNow.AddDays(-1),
                Data = "{ }",
                Handler = nameof(OutboxMessage_RemoveOldJobs_DeleteAfterOneDayOldAsync),
                Status = OutboxStatus.Completed,
                StartedAt = DateTime.UtcNow.AddDays(-1),
            });

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        using var scope = Fixture.Services.CreateScope();
        var reaper = scope.ServiceProvider.GetRequiredService<OutboxReaperJob>();
        await reaper.ReaperJob(TestContext.Current.CancellationToken);

        await Fixture.QueryDb(async db =>
        {
            var outbox = await db.OutboxMessages.FirstOrDefaultAsync(f => f.RefId == nameof(OutboxMessage_RemoveOldJobs_DeleteAfterOneDayOldAsync));
            Assert.Null(outbox);

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
    }
}
