using Altinn.AccessMgmt.PersistenceEF.Constants;

namespace Altinn.AccessMgmt.Core.Utils;

/// <summary>
/// The sentence templates for the activity log entry text, one per activity type catalog entry,
/// in bokmål, nynorsk and English. They live in code only: neither the catalog table nor the
/// translation table stores them.
/// </summary>
/// <remarks>
/// Placeholders are filled when the log is read: <c>{from}</c>, <c>{to}</c>, <c>{via}</c> and
/// <c>{by}</c> from the party name snapshots, and <c>{role}</c>, <c>{package}</c> and
/// <c>{resource}</c> from the current names in the reader's language. Every template names the
/// parties in the third person, so an event reads the same from either side of the relation.
/// From/to/via mean: assignment from = granting party, to = recipient; delegation from = client,
/// to = agent, via = facilitator; request from = the requester, the party that would get the
/// access, to = the party asked.
/// </remarks>
public static class ActivityLogTextTemplates
{
    private static readonly Dictionary<Guid, Templates> ById = new()
    {
        [ActivityTypeConstants.AssignmentCreated.Id] = new(
            "{to} fikk rollen «{role}» hos {from} tildelt av {by}",
            "{to} fekk rolla «{role}» hos {from} tildelt av {by}",
            "{to} was given the role “{role}” at {from} by {by}"),
        [ActivityTypeConstants.AssignmentDeleted.Id] = new(
            "Rollen «{role}» for {to} hos {from} ble fjernet av {by}",
            "Rolla «{role}» for {to} hos {from} vart fjerna av {by}",
            "The role “{role}” for {to} at {from} was removed by {by}"),
        [ActivityTypeConstants.AssignmentPackageCreated.Id] = new(
            "{to} fikk tilgangspakken «{package}» hos {from} tildelt av {by}",
            "{to} fekk tilgangspakken «{package}» hos {from} tildelt av {by}",
            "{to} was granted the access package “{package}” at {from} by {by}"),
        [ActivityTypeConstants.AssignmentPackageDeleted.Id] = new(
            "Tilgangspakken «{package}» for {to} hos {from} ble fjernet av {by}",
            "Tilgangspakken «{package}» for {to} hos {from} vart fjerna av {by}",
            "The access package “{package}” for {to} at {from} was removed by {by}"),
        [ActivityTypeConstants.AssignmentResourceCreated.Id] = new(
            "{to} fikk enkelttjenesten «{resource}» hos {from} tildelt av {by}",
            "{to} fekk enkelttenesta «{resource}» hos {from} tildelt av {by}",
            "{to} was granted the single service “{resource}” at {from} by {by}"),
        [ActivityTypeConstants.AssignmentResourceDeleted.Id] = new(
            "Enkelttjenesten «{resource}» for {to} hos {from} ble fjernet av {by}",
            "Enkelttenesta «{resource}» for {to} hos {from} vart fjerna av {by}",
            "The single service “{resource}” for {to} at {from} was removed by {by}"),
        [ActivityTypeConstants.AssignmentInstanceCreated.Id] = new(
            "{to} fikk tilgang til en instans av «{resource}» hos {from} tildelt av {by}",
            "{to} fekk tilgang til ein instans av «{resource}» hos {from} tildelt av {by}",
            "{to} was granted access to an instance of “{resource}” at {from} by {by}"),
        [ActivityTypeConstants.AssignmentInstanceUpdated.Id] = new(
            "Tilgangen til en instans av «{resource}» for {to} hos {from} ble flyttet av {by}",
            "Tilgangen til ein instans av «{resource}» for {to} hos {from} vart flytta av {by}",
            "Access to an instance of “{resource}” for {to} at {from} was moved by {by}"),
        [ActivityTypeConstants.AssignmentInstanceDeleted.Id] = new(
            "Tilgangen til en instans av «{resource}» for {to} hos {from} ble fjernet av {by}",
            "Tilgangen til ein instans av «{resource}» for {to} hos {from} vart fjerna av {by}",
            "Access to an instance of “{resource}” for {to} at {from} was removed by {by}"),
        [ActivityTypeConstants.DelegationCreated.Id] = new(
            "{to} ble koblet til klienten {from} via {via} av {by}",
            "{to} vart kopla til klienten {from} via {via} av {by}",
            "{to} was connected to the client {from} via {via} by {by}"),
        [ActivityTypeConstants.DelegationDeleted.Id] = new(
            "Koblingen mellom {to} og klienten {from} via {via} ble fjernet av {by}",
            "Koplinga mellom {to} og klienten {from} via {via} vart fjerna av {by}",
            "The connection between {to} and the client {from} via {via} was removed by {by}"),
        [ActivityTypeConstants.DelegationPackageCreated.Id] = new(
            "{to} fikk tilgangspakken «{package}» for klienten {from} delegert via {via} av {by}",
            "{to} fekk tilgangspakken «{package}» for klienten {from} delegert via {via} av {by}",
            "{to} was delegated the access package “{package}” for the client {from} via {via} by {by}"),
        [ActivityTypeConstants.DelegationPackageDeleted.Id] = new(
            "Den delegerte tilgangspakken «{package}» for klienten {from} ble fjernet fra {to} via {via} av {by}",
            "Den delegerte tilgangspakken «{package}» for klienten {from} vart fjerna frå {to} via {via} av {by}",
            "The delegated access package “{package}” for the client {from} was removed from {to} via {via} by {by}"),
        [ActivityTypeConstants.DelegationResourceCreated.Id] = new(
            "{to} fikk enkelttjenesten «{resource}» for klienten {from} delegert via {via} av {by}",
            "{to} fekk enkelttenesta «{resource}» for klienten {from} delegert via {via} av {by}",
            "{to} was delegated the single service “{resource}” for the client {from} via {via} by {by}"),
        [ActivityTypeConstants.DelegationResourceDeleted.Id] = new(
            "Den delegerte enkelttjenesten «{resource}» for klienten {from} ble fjernet fra {to} via {via} av {by}",
            "Den delegerte enkelttenesta «{resource}» for klienten {from} vart fjerna frå {to} via {via} av {by}",
            "The delegated single service “{resource}” for the client {from} was removed from {to} via {via} by {by}"),
        [ActivityTypeConstants.RequestCreated.Id] = new(
            "{by} opprettet en forespørsel om tilgang for {from} hos {to}",
            "{by} oppretta ein førespurnad om tilgang for {from} hos {to}",
            "{by} created a request for access for {from} at {to}"),
        [ActivityTypeConstants.RequestDeleted.Id] = new(
            "Forespørselen om tilgang for {from} hos {to} ble fjernet av {by}",
            "Førespurnaden om tilgang for {from} hos {to} vart fjerna av {by}",
            "The request for access for {from} at {to} was removed by {by}"),
        [ActivityTypeConstants.RequestPackageCreated.Id] = new(
            "{by} opprettet en forespørsel om tilgangspakken «{package}» for {from} hos {to}",
            "{by} oppretta ein førespurnad om tilgangspakken «{package}» for {from} hos {to}",
            "{by} created a request for the access package “{package}” for {from} at {to}"),
        [ActivityTypeConstants.RequestPackageCreatedDraft.Id] = new(
            "{by} opprettet et utkast til forespørsel om tilgangspakken «{package}» for {from} hos {to}",
            "{by} oppretta eit utkast til førespurnad om tilgangspakken «{package}» for {from} hos {to}",
            "{by} created a draft request for the access package “{package}” for {from} at {to}"),
        [ActivityTypeConstants.RequestPackageCreatedPending.Id] = new(
            "{by} sendte en forespørsel om tilgangspakken «{package}» for {from} hos {to}",
            "{by} sende ein førespurnad om tilgangspakken «{package}» for {from} hos {to}",
            "{by} sent a request for the access package “{package}” for {from} at {to}"),
        [ActivityTypeConstants.RequestPackageUpdated.Id] = new(
            "Forespørselen om tilgangspakken «{package}» for {from} hos {to} ble oppdatert av {by}",
            "Førespurnaden om tilgangspakken «{package}» for {from} hos {to} vart oppdatert av {by}",
            "The request for the access package “{package}” for {from} at {to} was updated by {by}"),
        [ActivityTypeConstants.RequestPackageUpdatedPending.Id] = new(
            "{by} sendte utkastet til forespørsel om tilgangspakken «{package}» for {from} hos {to}",
            "{by} sende utkastet til førespurnad om tilgangspakken «{package}» for {from} hos {to}",
            "{by} sent the draft request for the access package “{package}” for {from} at {to}"),
        [ActivityTypeConstants.RequestPackageUpdatedApproved.Id] = new(
            "{by} godkjente forespørselen om tilgangspakken «{package}» for {from} hos {to}",
            "{by} godkjende førespurnaden om tilgangspakken «{package}» for {from} hos {to}",
            "{by} approved the request for the access package “{package}” for {from} at {to}"),
        [ActivityTypeConstants.RequestPackageUpdatedApprovedWithAdjustments.Id] = new(
            "{by} godkjente forespørselen om tilgangspakken «{package}» for {from} hos {to} med justeringer",
            "{by} godkjende førespurnaden om tilgangspakken «{package}» for {from} hos {to} med justeringar",
            "{by} approved the request for the access package “{package}” for {from} at {to} with adjustments"),
        [ActivityTypeConstants.RequestPackageUpdatedRejected.Id] = new(
            "{by} avslo forespørselen om tilgangspakken «{package}» for {from} hos {to}",
            "{by} avslo førespurnaden om tilgangspakken «{package}» for {from} hos {to}",
            "{by} rejected the request for the access package “{package}” for {from} at {to}"),
        [ActivityTypeConstants.RequestPackageUpdatedWithdrawn.Id] = new(
            "{by} trakk tilbake forespørselen om tilgangspakken «{package}» for {from} hos {to}",
            "{by} trekte tilbake førespurnaden om tilgangspakken «{package}» for {from} hos {to}",
            "{by} withdrew the request for the access package “{package}” for {from} at {to}"),
        [ActivityTypeConstants.RequestPackageDeleted.Id] = new(
            "Forespørselen om tilgangspakken «{package}» for {from} hos {to} ble fjernet av {by}",
            "Førespurnaden om tilgangspakken «{package}» for {from} hos {to} vart fjerna av {by}",
            "The request for the access package “{package}” for {from} at {to} was removed by {by}"),
        [ActivityTypeConstants.RequestResourceCreated.Id] = new(
            "{by} opprettet en forespørsel om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} oppretta ein førespurnad om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} created a request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceCreatedDraft.Id] = new(
            "{by} opprettet et utkast til forespørsel om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} oppretta eit utkast til førespurnad om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} created a draft request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceCreatedPending.Id] = new(
            "{by} sendte en forespørsel om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} sende ein førespurnad om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} sent a request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceUpdated.Id] = new(
            "Forespørselen om enkelttjenesten «{resource}» for {from} hos {to} ble oppdatert av {by}",
            "Førespurnaden om enkelttenesta «{resource}» for {from} hos {to} vart oppdatert av {by}",
            "The request for the single service “{resource}” for {from} at {to} was updated by {by}"),
        [ActivityTypeConstants.RequestResourceUpdatedPending.Id] = new(
            "{by} sendte utkastet til forespørsel om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} sende utkastet til førespurnad om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} sent the draft request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceUpdatedApproved.Id] = new(
            "{by} godkjente forespørselen om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} godkjende førespurnaden om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} approved the request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceUpdatedApprovedWithAdjustments.Id] = new(
            "{by} godkjente forespørselen om enkelttjenesten «{resource}» for {from} hos {to} med justeringer",
            "{by} godkjende førespurnaden om enkelttenesta «{resource}» for {from} hos {to} med justeringar",
            "{by} approved the request for the single service “{resource}” for {from} at {to} with adjustments"),
        [ActivityTypeConstants.RequestResourceUpdatedRejected.Id] = new(
            "{by} avslo forespørselen om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} avslo førespurnaden om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} rejected the request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceUpdatedWithdrawn.Id] = new(
            "{by} trakk tilbake forespørselen om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} trekte tilbake førespurnaden om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} withdrew the request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceRightsChanged.Id] = new(
            "{by} endret rettighetene i forespørselen om enkelttjenesten «{resource}» for {from} hos {to}",
            "{by} endra rettane i førespurnaden om enkelttenesta «{resource}» for {from} hos {to}",
            "{by} changed the rights in the request for the single service “{resource}” for {from} at {to}"),
        [ActivityTypeConstants.RequestResourceDeleted.Id] = new(
            "Forespørselen om enkelttjenesten «{resource}» for {from} hos {to} ble fjernet av {by}",
            "Førespurnaden om enkelttenesta «{resource}» for {from} hos {to} vart fjerna av {by}",
            "The request for the single service “{resource}” for {from} at {to} was removed by {by}"),
    };

    /// <summary>
    /// The catalog entries that have templates.
    /// </summary>
    public static IReadOnlyCollection<Guid> ActivityTypeIds => ById.Keys;

    /// <summary>
    /// Returns the template for a catalog entry in the three-letter language code ("eng",
    /// "nno"), bokmål otherwise; <see langword="null"/> when the entry has no template.
    /// </summary>
    public static string? Get(Guid activityTypeId, string? languageCode)
        => ById.TryGetValue(activityTypeId, out var templates)
            ? languageCode switch
            {
                "eng" => templates.Eng,
                "nno" => templates.Nno,
                _ => templates.Nob,
            }
            : null;

    private sealed record Templates(string Nob, string Nno, string Eng);
}
