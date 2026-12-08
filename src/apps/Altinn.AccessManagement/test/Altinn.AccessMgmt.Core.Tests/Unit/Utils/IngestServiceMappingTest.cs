using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Microsoft.EntityFrameworkCore;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Utils;

[UnitTest]
public class IngestServiceMappingTest
{
    [Fact]
    public async Task IngestData_UnmappedType_ReportsMissingMapping()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options);
        var service = new IngestService(db);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.IngestData([new Unmapped()], TestContext.Current.CancellationToken));

        Assert.Contains("No entity mapping found", error.Message);
    }

    private sealed class Unmapped;
}
