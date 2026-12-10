using System.Net;
using Altinn.ResourceRegistry.Tests.Utils;
using Altinn.ResourceRegistry.TestUtils;

namespace Altinn.ResourceRegistry.Tests
{
    public class ExportControllerTest(DbFixture dbFixture, WebApplicationFixture webApplicationFixture)
        : WebApplicationTests(dbFixture, webApplicationFixture)
    {
        [Fact]
        public async Task Export_OK()
        {
            HttpClient client = CreateClient();
            string requestUri = "resourceregistry/api/v1/resource/export";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, TestContext.Current.CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            // System.IO.File.WriteAllText("rdf.ttl", responseContent);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // The export returns error text with status 200 when a resource fails to map, so parse it
            RdfTestHelper.ParseTurtle(responseContent);
        }
    }
}
