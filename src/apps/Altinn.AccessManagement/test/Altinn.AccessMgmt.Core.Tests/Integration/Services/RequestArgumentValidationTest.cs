using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessManagement.TestUtils.Mocks;
using Altinn.AccessMgmt.Core.Appsettings;
using Altinn.AccessMgmt.Core.Services;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

namespace Altinn.AccessMgmt.Core.Tests.Integration.Services;

[IntegrationTest]
public class RequestArgumentValidationTest(EfDatabaseFixture fixture) : IClassFixture<EfDatabaseFixture>
{
    [Fact]
    public async Task CreatePackageRequest_MissingParties_ReturnsValidationProblem()
    {
        await using var db = CreateContext();
        var service = CreateService(db);

        var result = await service.CreatePackageRequest(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            RoleConstants.Rightholder, PackageConstants.MainAdministrator.Entity.Urn,
            ct: TestContext.Current.CancellationToken);

        Assert.True(result.IsProblem);
        Assert.NotNull(result.Problem);
    }

    [Fact]
    public async Task CreateResourceRequest_MissingResource_ReturnsInvalidResource()
    {
        await using var db = CreateContext();
        var service = CreateService(db);

        var result = await service.CreateResourceRequest(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            RoleConstants.Rightholder, Guid.CreateVersion7(), requestedRightKeys: null,
            ct: TestContext.Current.CancellationToken);

        Assert.True(result.IsProblem);
        Assert.Equal(Problems.InvalidResource.ErrorCode, result.Problem.ErrorCode);
    }

    private AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(fixture.Db.Admin.ToString())
        .Options);

    private static RequestService CreateService(AppDbContext db) => new(
        db, Options.Create(new CoreAppsettings()), new DisabledFeatureManager(), new PolicyRetrievalPointMock());

    private sealed class DisabledFeatureManager : IFeatureManager
    {
        public async IAsyncEnumerable<string> GetFeatureNamesAsync()
        {
            await Task.CompletedTask;
            yield break;
        }

        public Task<bool> IsEnabledAsync(string feature) => Task.FromResult(false);

        public Task<bool> IsEnabledAsync<TContext>(string feature, TContext context) => Task.FromResult(false);
    }
}
