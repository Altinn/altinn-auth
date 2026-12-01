using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Altinn.AccessManagement.Api.Metadata.Controllers;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.Core.Utils.Models;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Altinn.AccessManagement.Tests.Unit.Controllers.Metadata;

[UnitTest]
public class PackagesSearchHttpTest
{
    [Fact]
    public void Search_TermHasNullableMetadata()
    {
        var method = typeof(PackagesController).GetMethod(nameof(PackagesController.Search));
        var parameter = Assert.Single(method.GetParameters(), p => p.Name == "term");

        Assert.Equal(NullabilityState.Nullable, new NullabilityInfoContext().Create(parameter).ReadState);
    }

    [Theory]
    [InlineData("?term=&searchInResources=true", true, null)]
    [InlineData("?searchInResources=true", true, null)]
    [InlineData("?term=%20%20&searchInResources=true", true, null)]
    [InlineData("?term=tax&searchInResources=true", true, "tax")]
    [InlineData("?term=&searchInResources=true&simpleSearch=false", false, null)]
    [InlineData("?searchInResources=true&simpleSearch=false", false, null)]
    public async Task Search_BindsOptionalTermAndForwardsIt(string query, bool simpleSearch, string expectedTerm)
    {
        var packageId = Guid.Parse("4c859601-9b2b-4662-af39-846f4117ad7a");
        var results = new[]
        {
            new SearchObject<PackageDto> { Object = new PackageDto { Id = packageId, Name = "Tax" }, Score = 0, Fields = [] },
        };
        var service = new Mock<IPackageService>(MockBehavior.Strict);
        service.Setup(s => s.SimpleSearch(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<List<string>>(), It.IsAny<bool>(), It.IsAny<Guid?>(), It.IsAny<TranslationOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(results);
        service.Setup(s => s.FuzzySearch(It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<bool>(), It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(results);

        using var server = new TestServer(new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddSingleton(service.Object);
                services.AddSingleton(Mock.Of<ITranslationService>());
                services.AddControllers().AddApplicationPart(typeof(PackagesController).Assembly);
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/accessmanagement/api/v1/meta/info/accesspackages/search" + query, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<SearchObject<PackageDto>[]>(TestContext.Current.CancellationToken);
        var item = Assert.Single(body);
        Assert.Equal(packageId, item.Object.Id);
        Assert.Equal(0, item.Score);
        Assert.Empty(item.Fields);

        if (simpleSearch)
        {
            service.Verify(s => s.SimpleSearch(expectedTerm, false, It.IsAny<List<string>>(), true, null, It.IsAny<TranslationOptions>(), It.IsAny<CancellationToken>()), Times.Once);
            service.Verify(s => s.FuzzySearch(It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<bool>(), It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        }
        else
        {
            service.Verify(s => s.FuzzySearch(expectedTerm, It.IsAny<List<string>>(), true, null, It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
            service.Verify(s => s.SimpleSearch(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<List<string>>(), It.IsAny<bool>(), It.IsAny<Guid?>(), It.IsAny<TranslationOptions>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
