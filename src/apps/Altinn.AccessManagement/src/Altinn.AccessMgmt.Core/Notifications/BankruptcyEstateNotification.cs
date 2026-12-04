using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Models.Base;
using Microsoft.EntityFrameworkCore;

namespace Altinn.AccessMgmt.Core.Notifications;

/// <summary>
/// Schedules the e-mail notifications to bankruptcy estate administrators (konkursboadministratorer) in the outbox,
/// see https://github.com/Altinn/altinn-auth/issues/5054. The messages are added to the context and saved by the
/// caller, in the same transaction as the change they describe.
/// </summary>
/// <remarks>
/// The callers schedule a notification only when the change actually happened: an administrator relationship or an
/// estate assignment that was created or removed. Doing it again, as when the ER import processes the same page twice,
/// changes nothing and schedules nothing.
/// Each kind has an opposite. Scheduling one while the opposite is still pending for the same recipient removes the
/// pending message and schedules nothing, because the change was undone before anyone was told about it.
/// </remarks>
public static class BankruptcyEstateNotification
{
    /// <summary>Varsel 1: a person has been made administrator for a bostyrer.</summary>
    public const string AdministratorAddedHandler = "bankruptcy_estate_administrator_added";

    /// <summary>Varsel 3: a person is no longer administrator for a bostyrer.</summary>
    public const string AdministratorRemovedHandler = "bankruptcy_estate_administrator_removed";

    /// <summary>Varsel 2: the ER import has given an administrator access to a new estate of the bostyrer.</summary>
    public const string EstateAccessAddedHandler = "bankruptcy_estate_access_added";

    /// <summary>Varsel 3: the ER import has removed an administrator's access to an estate of the bostyrer.</summary>
    public const string EstateAccessRemovedHandler = "bankruptcy_estate_access_removed";

    public const int DefaultNotifyInSeconds = 60 * 2;

    /// <summary>
    /// Schedules varsel 1 to <paramref name="adminId"/>, made administrator by the bostyrer <paramref name="partyId"/>.
    /// </summary>
    public static Task AdministratorAdded(AppDbContext db, Guid partyId, Guid adminId, CancellationToken cancellationToken = default) =>
        Schedule(db, AdministratorAddedHandler, AdministratorRemovedHandler, new() { PartyId = partyId, AdminId = adminId }, cancellationToken);

    /// <summary>
    /// Schedules varsel 3 to <paramref name="adminId"/>, no longer administrator for the bostyrer <paramref name="partyId"/>.
    /// </summary>
    public static Task AdministratorRemoved(AppDbContext db, Guid partyId, Guid adminId, CancellationToken cancellationToken = default) =>
        Schedule(db, AdministratorRemovedHandler, AdministratorAddedHandler, new() { PartyId = partyId, AdminId = adminId }, cancellationToken);

    /// <summary>
    /// Schedules varsel 2 to <paramref name="adminId"/>, given access to <paramref name="estateId"/> as administrator
    /// for the bostyrer <paramref name="partyId"/>.
    /// </summary>
    public static Task EstateAccessAdded(AppDbContext db, Guid estateId, Guid partyId, Guid adminId, CancellationToken cancellationToken = default) =>
        Schedule(db, EstateAccessAddedHandler, EstateAccessRemovedHandler, new() { EstateId = estateId, PartyId = partyId, AdminId = adminId }, cancellationToken);

    /// <summary>
    /// Schedules varsel 3 to <paramref name="adminId"/>, who has lost access to <paramref name="estateId"/> because
    /// <paramref name="partyId"/> is no longer its bostyrer.
    /// </summary>
    public static Task EstateAccessRemoved(AppDbContext db, Guid estateId, Guid partyId, Guid adminId, CancellationToken cancellationToken = default) =>
        Schedule(db, EstateAccessRemovedHandler, EstateAccessAddedHandler, new() { EstateId = estateId, PartyId = partyId, AdminId = adminId }, cancellationToken);

    /// <summary>
    /// The reference id of a message. It identifies the recipient and what the message is about, not the handler, so
    /// a message and its opposite share it.
    /// </summary>
    /// <remarks>
    /// A message about a single estate is keyed by the estate and the administrator only. The access is one assignment
    /// whichever bostyrer it came through, and an administrator of two bostyrere for the same estate can get the grant
    /// through one and the revoke through the other. <see cref="BankruptcyEstateNotificationMessage.PartyId"/> stays in
    /// the payload for the e-mail.
    /// </remarks>
    public static string RefId(BankruptcyEstateNotificationMessage message) =>
        message.EstateId is { } estateId
            ? $"bankruptcy_estate_access_{estateId}_{message.AdminId}"
            : $"bankruptcy_estate_{message.PartyId}_{message.AdminId}";

    private static async Task Schedule(
        AppDbContext db,
        string handler,
        string oppositeHandler,
        BankruptcyEstateNotificationMessage content,
        CancellationToken cancellationToken)
    {
        var refId = RefId(content);

        var opposite = db.OutboxMessages.Local.FirstOrDefault(o => IsPending(o, refId, oppositeHandler))
            ?? await db.OutboxMessages
                .AsTracking()
                .FirstOrDefaultAsync(o => o.RefId == refId && o.Handler == oppositeHandler && o.Status == OutboxStatus.Pending, cancellationToken);

        if (opposite is { })
        {
            db.OutboxMessages.Remove(opposite);
            return;
        }

        await db.OutboxMessages.UpsertOutboxAsync(
            refId: refId,
            handler: handler,
            updateValueFactory: (_, data) => data,
            addValueFactory: msg =>
            {
                msg.Schedule = DateTime.UtcNow.AddSeconds(DefaultNotifyInSeconds);
                msg.Timeout = TimeSpan.FromMinutes(1);
                return content;
            },
            cancellationToken: cancellationToken);
    }

    private static bool IsPending(OutboxMessage message, string refId, string handler) =>
        message.RefId == refId && message.Handler == handler && message.Status == OutboxStatus.Pending;
}

/// <summary>
/// The payload of a bankruptcy estate notification.
/// </summary>
public class BankruptcyEstateNotificationMessage
{
    /// <summary>The estate administrator party (bostyrer).</summary>
    public Guid PartyId { get; set; }

    /// <summary>The bankruptcy estate administrator, the recipient.</summary>
    public Guid AdminId { get; set; }

    /// <summary>The estate (konkursbo), for the notifications about a single estate.</summary>
    public Guid? EstateId { get; set; }
}
