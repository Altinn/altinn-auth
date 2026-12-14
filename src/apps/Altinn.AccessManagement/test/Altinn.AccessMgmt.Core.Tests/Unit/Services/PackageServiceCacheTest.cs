using Altinn.AccessMgmt.Core.Services;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Services;

/// <summary>
/// How <see cref="PackageService"/> caches its search lists when several requests miss at the same time.
/// </summary>
[UnitTest]
public class PackageServiceCacheTest
{
    private const string Key = "package:test";

    private readonly PackageService _sut = new(
        appDbContext: null,
        translationService: null,
        new ServiceCollection().AddHybridCache().Services.BuildServiceProvider().GetRequiredService<HybridCache>());

    /// <summary>
    /// The first request is cancelled and its DbContext disposed while a second request waits for the same list.
    /// </summary>
    [Fact]
    public async Task GetCachedListAsync_FirstCallerCancelled_SecondCallerUsesItsOwnQuery()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using CancellationTokenSource firstRequest = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using CancellationTokenSource secondRequest = CancellationTokenSource.CreateLinkedTokenSource(ct);
        TaskCompletionSource firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<List<string>> firstQuery = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<List<string>> first = _sut.GetCachedListAsync(
            Key,
            _ =>
            {
                firstStarted.SetResult();
                return firstQuery.Task;
            },
            firstRequest.Token);
        await firstStarted.Task.WaitAsync(ct);

        Task<List<string>> second = _sut.GetCachedListAsync(Key, _ => Task.FromResult<List<string>>(["second"]), secondRequest.Token);

        await firstRequest.CancelAsync();
        firstQuery.SetException(new ObjectDisposedException("AppDbContext"));

        Assert.Equal(["second"], await second.WaitAsync(ct));
        await Assert.ThrowsAnyAsync<Exception>(() => first);
    }

    [Fact]
    public async Task GetCachedListAsync_SecondCall_ReturnsTheSameInstanceWithoutAQuery()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        List<string> first = await _sut.GetCachedListAsync(Key, _ => Task.FromResult<List<string>>(["first"]), ct);
        List<string> second = await _sut.GetCachedListAsync<string>(Key, _ => throw new InvalidOperationException("The list is cached"), ct);

        Assert.Same(first, second);
    }
}
