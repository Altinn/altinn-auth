using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Altinn.AccessMgmt.FFB.Services;

/// <summary>
/// The roles of a unit, as the Enhetsregisteret roles API returns them.
/// </summary>
public sealed record BrregRolesResponse(List<BrregRoleGroup>? Rollegrupper);

/// <summary>
/// A group of roles of one kind, such as the board.
/// </summary>
public sealed record BrregRoleGroup(BrregCode? Type, List<BrregRole>? Roller);

/// <summary>
/// One role: held by a person or by a unit. Resigned or deregistered roles are not current.
/// </summary>
public sealed record BrregRole(BrregCode? Type, BrregPerson? Person, BrregUnit? Enhet, bool Fratraadt, bool Avregistrert);

/// <summary>
/// A code and its description, e.g. DAGL.
/// </summary>
public sealed record BrregCode(string Kode, string? Beskrivelse);

/// <summary>
/// A person holding a role. The open API gives no national identity number.
/// </summary>
public sealed record BrregPerson(string? Fodselsdato, BrregName? Navn, bool ErDoed);

/// <summary>
/// The name of a person.
/// </summary>
public sealed record BrregName(string? Fornavn, string? Mellomnavn, string? Etternavn);

/// <summary>
/// A unit holding a role, such as an auditor firm.
/// </summary>
public sealed record BrregUnit(string? Organisasjonsnummer, List<string>? Navn, bool ErSlettet);

/// <summary>
/// Client for the open Enhetsregisteret API at data.brreg.no. Needs no key; callers should
/// keep the request rate low.
/// </summary>
public sealed class BrregClient(HttpClient http)
{
    /// <summary>
    /// The name of the configured <see cref="HttpClient"/>, see <see cref="Configure"/>.
    /// </summary>
    public const string HttpClientName = "brreg";

    private const int MaxAttempts = 3;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Configures the named client: base address, timeout and a generic user agent.
    /// </summary>
    public static void Configure(HttpClient client)
    {
        client.BaseAddress = new Uri("https://data.brreg.no/enhetsregisteret/api/");
        client.Timeout = TimeSpan.FromSeconds(30);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Altinn-AccessMgmt-FFB");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    /// <summary>
    /// Creates a client on the named <see cref="HttpClient"/>.
    /// </summary>
    public static BrregClient Create(IHttpClientFactory factory) => new(factory.CreateClient(HttpClientName));

    /// <summary>
    /// Gets the roles of a main unit. Returns null when Enhetsregisteret does not know the
    /// organization number as a main unit (404 or 410). Retries on 429 and 5xx.
    /// </summary>
    public async Task<BrregRolesResponse?> GetRolesAsync(string orgNo, CancellationToken ct)
    {
        if (orgNo.Length != 9 || !orgNo.All(char.IsAsciiDigit))
        {
            throw new ArgumentException($"Ugyldig organisasjonsnummer '{orgNo}'.", nameof(orgNo));
        }

        for (var attempt = 1; ; attempt++)
        {
            using var response = await http.GetAsync($"enheter/{orgNo}/roller", ct);

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return null;
            }

            var retryable = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
            if (retryable && attempt < MaxAttempts)
            {
                var wait = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(5 * attempt);
                await Task.Delay(wait, ct);
                continue;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<BrregRolesResponse>(JsonOptions, ct)
                ?? new BrregRolesResponse([]);
        }
    }
}
