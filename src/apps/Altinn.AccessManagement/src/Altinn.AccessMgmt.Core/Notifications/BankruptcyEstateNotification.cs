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
/// The callers schedule a notification only when the change actually happened: an administrator relationship that
/// was created or removed, estate access that the administrator gained (none of the estate packages before) or an
/// estate assignment that was removed. Doing it again, as when the ER import processes the same page twice,
/// changes nothing and schedules nothing.
/// Each kind has an opposite. Scheduling one while the opposite is still pending for the same recipient removes the
/// pending message and schedules nothing, because the change was undone before anyone was told about it.
/// Each kind has its own reference id, as in the other notifications, so a message and its opposite never compete for
/// the one pending message per reference id that the outbox allows.
/// The callers run in a transaction. A pending message that is to be removed is locked first, so the outbox worker,
/// which claims messages with <c>FOR UPDATE SKIP LOCKED</c>, cannot send it before the removal is committed. A
/// message the worker has already claimed is no longer pending: it is sent, and the opposite is scheduled after it.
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

    /// <summary>
    /// How long a notification waits before it is sent, so a change that is undone in that time sends nothing.
    /// </summary>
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
    /// Removes a pending varsel 2 to <paramref name="adminId"/> about <paramref name="estateId"/>, for an access that is
    /// removed without varsel 3 about the estate, as when the administrator is removed and told so in one message.
    /// </summary>
    public static Task CancelEstateAccessAdded(AppDbContext db, Guid estateId, Guid adminId, CancellationToken cancellationToken = default) =>
        Cancel(db, EstateAccessAddedHandler, estateId, adminId, cancellationToken);

    /// <summary>
    /// Removes a pending varsel 3 to <paramref name="adminId"/> about <paramref name="estateId"/>, for an access that is
    /// given back without varsel 2 about the estate, as when the administrator is added and told so in one message.
    /// </summary>
    public static Task CancelEstateAccessRemoved(AppDbContext db, Guid estateId, Guid adminId, CancellationToken cancellationToken = default) =>
        Cancel(db, EstateAccessRemovedHandler, estateId, adminId, cancellationToken);

    /// <summary>
    /// The reference id of a message: the handler, and the recipient and what the message is about.
    /// </summary>
    /// <remarks>
    /// A message about a single estate is keyed by the estate and the administrator, not the bostyrer. The access is
    /// one assignment whichever bostyrer it came through, and an administrator of two bostyrere for the same estate can
    /// get the grant through one and the revoke through the other. <see cref="BankruptcyEstateNotificationMessage.PartyId"/>
    /// stays in the payload for the e-mail.
    /// </remarks>
    public static string RefId(string handler, BankruptcyEstateNotificationMessage message) =>
        message.EstateId is { } estateId
            ? $"{handler}_{estateId}_{message.AdminId}"
            : $"{handler}_{message.PartyId}_{message.AdminId}";

    private static async Task Schedule(
        AppDbContext db,
        string handler,
        string oppositeHandler,
        BankruptcyEstateNotificationMessage content,
        CancellationToken cancellationToken)
    {
        var refId = RefId(handler, content);
        var oppositeRefId = RefId(oppositeHandler, content);

        var opposite = await FindPendingAndLock(db, oppositeRefId, oppositeHandler, cancellationToken);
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

    private static async Task Cancel(AppDbContext db, string handler, Guid estateId, Guid adminId, CancellationToken cancellationToken)
    {
        var message = await FindPendingAndLock(
            db,
            RefId(handler, new() { EstateId = estateId, AdminId = adminId }),
            handler,
            cancellationToken);

        if (message is { })
        {
            db.OutboxMessages.Remove(message);
        }
    }

    /// <summary>
    /// Finds the pending message with the reference id and handler: one added in this context and not saved yet, or
    /// one in the database, which is locked until the caller's transaction ends.
    /// </summary>
    /// <remarks>
    /// Only added messages are taken from the context. A message read from the database earlier may have been claimed
    /// by the outbox worker since, so the database is asked again. The status is checked under the lock, which waits
    /// for a worker that is claiming the message, and the worker skips the message while it is locked here.
    /// </remarks>
    private static async Task<OutboxMessage?> FindPendingAndLock(AppDbContext db, string refId, string handler, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Bankruptcy estate notifications must be scheduled in a transaction.");
        }

        var added = db.ChangeTracker.Entries<OutboxMessage>()
            .FirstOrDefault(e => e.State == EntityState.Added
                && e.Entity.RefId == refId
                && e.Entity.Handler == handler
                && e.Entity.Status == OutboxStatus.Pending);
        if (added is { })
        {
            return added.Entity;
        }

        var locked = await db.OutboxMessages
            .FromSql($"""
                SELECT *
                FROM dbo.outboxmessage
                WHERE refid = {refId} AND handler = {handler} AND status = 'Pending'
                FOR UPDATE
                """)
            .AsTracking()
            .ToListAsync(cancellationToken);

        return locked.SingleOrDefault();
    }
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
