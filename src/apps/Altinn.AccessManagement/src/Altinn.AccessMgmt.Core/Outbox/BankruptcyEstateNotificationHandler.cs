using System.Diagnostics;
using System.Text.Json;
using Altinn.AccessManagement.Core.Clients.Interfaces;
using Altinn.AccessManagement.Core.Models.Profile;
using Altinn.AccessMgmt.Core.Extensions;
using Altinn.AccessMgmt.Core.Notifications;
using Altinn.AccessMgmt.Core.Services;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Models.Base;
using Altinn.Authorization.Integration.Platform.Notification;
using Altinn.Authorization.Integration.Platform.Notification.Models;
using Altinn.Authorization.Integration.Platform.Notification.Models.Email;
using Altinn.Authorization.Integration.Platform.Notification.Models.Recipient;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;

namespace Altinn.AccessMgmt.Core.Outbox;

/// <summary>
/// Sends the e-mail notifications to bankruptcy estate administrators (konkursboadministratorer) scheduled by
/// <see cref="BankruptcyEstateNotification"/>, in the language of the recipient's profile. One subclass per kind.
/// </summary>
public abstract class BankruptcyEstateNotificationHandler(
    AppDbContext db,
    IAltinnNotification notification,
    IFeatureManager featureManager,
    IProfileClient profileClient) : IOutboxHandler
{
    /// <summary>The outbox handler name, used in the idempotency id.</summary>
    protected abstract string HandlerName { get; }

    /// <inheritdoc />
    public async Task<OutboxStatus> Handle(OutboxMessage message, CancellationToken cancellationToken)
    {
        if (await featureManager.IsDisabledAsync(AccessMgmtFeatureFlags.OutboxBankruptcyEstateNotify, cancellationToken))
        {
            return await Complete(message, $"Feature flag '{AccessMgmtFeatureFlags.OutboxBankruptcyEstateNotify}' is disabled.", cancellationToken);
        }

        var content = JsonSerializer.Deserialize<BankruptcyEstateNotificationMessage>(message.Data)
            ?? throw new InvalidOperationException("Data is empty. Can't send notification without content.");

        var admin = await GetEntity(content.AdminId, cancellationToken);

        // The API only makes persons administrators, so anything else is an error, not a notification to skip.
        if (admin.TypeId != EntityTypeConstants.Person || string.IsNullOrEmpty(admin.PersonIdentifier))
        {
            return await Fail(message, $"The administrator must be a person with a national identity number, not {admin.TypeId}.", cancellationToken);
        }

        // An administrator who has died is removed by the dead person cleanup, and is not told about anything.
        if (admin.DateOfDeath.HasValue || admin.IsDeleted)
        {
            return await Complete(message, "The administrator has died or is deleted.", cancellationToken);
        }

        var party = await GetEntity(content.PartyId, cancellationToken);
        var estate = content.EstateId is { } estateId ? await GetEntity(estateId, cancellationToken) : null;
        var language = await GetLanguage(admin, cancellationToken);
        var (subject, body) = await CreateText(language, party, estate, cancellationToken);

        var idempotencyId = $"auth_{BankruptcyEstateNotification.RefId(HandlerName, content)}_{message.CreatedAt.Ticks}";
        var request = new NotificationOrderChainRequestExt
        {
            IdempotencyId = idempotencyId,
            SendersReference = idempotencyId,
            Recipient = new NotificationRecipientExt
            {
                RecipientPerson = new RecipientPersonExt
                {
                    NationalIdentityNumber = admin.PersonIdentifier,
                    ChannelSchema = NotificationChannelExt.Email,
                    EmailSettings = new EmailSendingOptionsExt
                    {
                        Subject = subject,
                        Body = body,
                        ContentType = EmailContentTypeExt.Html,
                        SendingTimePolicy = SendingTimePolicyExt.Anytime,
                    },
                },
            },
        };

        var response = await notification.Send(request, cancellationToken);
        if (!response.IsProblem)
        {
            return OutboxStatus.Completed;
        }

        // Contact information for the person is missing.
        if (response.ProblemDetails?.ErrorCode.ToString() == "NOT-00001")
        {
            return await Complete(message, response.ProblemDetails?.Title ?? "Missing contact information for recipient(s)", cancellationToken);
        }

        // Log the outbox content (ids only), not the request: it holds the national identity number and the e-mail.
        var errorMessage = $@"Failed to send notification.
                Payload: {JsonSerializer.Serialize(content)}
                IdempotencyId: {idempotencyId}
                CorrelationId: {Activity.Current?.TraceId}
                Status Code: {response.StatusCode}
                Problem Title: {response.ProblemDetails?.Title}
                Problem Details: {response.ProblemDetails?.Detail}
                Problem Instance: {response.ProblemDetails?.Instance}
                Problem Type: {response.ProblemDetails?.Type}
                Problem Error Code: {response.ProblemDetails?.ErrorCode}";
        db.OutboxMessageLogs.Add(message, errorMessage);
        await db.SaveChangesAsync(cancellationToken);
        return OutboxStatus.Failed;
    }

    /// <summary>
    /// Creates the subject and body of the e-mail.
    /// </summary>
    /// <param name="language">The recipient's language.</param>
    /// <param name="party">The estate administrator party (bostyrer).</param>
    /// <param name="estate">The estate, for the notifications about a single estate; otherwise null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    protected abstract Task<(string Subject, string Body)> CreateText(NotificationLanguage language, Entity party, Entity? estate, CancellationToken cancellationToken);

    /// <summary>
    /// The database context, for the subclasses that read more than the entities.
    /// </summary>
    protected AppDbContext Db => db;

    /// <summary>
    /// The estate of a notification about a single estate, which always carries one.
    /// </summary>
    protected static Entity RequireEstate(Entity? estate) =>
        estate ?? throw new InvalidOperationException("The notification is about an estate, but the message has no estate.");

    /// <summary>
    /// The language in the recipient's profile, or bokmål if the profile cannot be read.
    /// </summary>
    private async Task<NotificationLanguage> GetLanguage(Entity admin, CancellationToken cancellationToken)
    {
        var profile = await profileClient.GetUser(new UserProfileLookup { Ssn = admin.PersonIdentifier }, cancellationToken);
        return BankruptcyEstateNotificationTexts.FromLanguageCode(profile?.ProfileSettingPreference?.Language);
    }

    private async Task<Entity> GetEntity(Guid id, CancellationToken cancellationToken) =>
        await db.Entities.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Entity with id '{id}' not found.");

    private async Task<OutboxStatus> Complete(OutboxMessage message, string reason, CancellationToken cancellationToken)
    {
        db.OutboxMessageLogs.Add(message, reason);
        await db.SaveChangesAsync(cancellationToken);
        return OutboxStatus.Completed;
    }

    private async Task<OutboxStatus> Fail(OutboxMessage message, string reason, CancellationToken cancellationToken)
    {
        db.OutboxMessageLogs.Add(message, reason);
        await db.SaveChangesAsync(cancellationToken);
        return OutboxStatus.Failed;
    }
}

/// <summary>
/// Varsel 1: <see cref="BankruptcyEstateNotification.AdministratorAddedHandler"/>. The number of active estates is
/// counted when the e-mail is sent.
/// </summary>
public class BankruptcyEstateAdministratorAddedNotificationHandler(
    AppDbContext db,
    IAltinnNotification notification,
    IFeatureManager featureManager,
    IProfileClient profileClient) : BankruptcyEstateNotificationHandler(db, notification, featureManager, profileClient)
{
    /// <inheritdoc />
    protected override string HandlerName => BankruptcyEstateNotification.AdministratorAddedHandler;

    /// <inheritdoc />
    protected override async Task<(string Subject, string Body)> CreateText(NotificationLanguage language, Entity party, Entity? estate, CancellationToken cancellationToken)
    {
        var count = await BankruptcyEstateDelegationService.ActiveBankruptcyEstateIds(Db, party.Id).CountAsync(cancellationToken);
        return BankruptcyEstateNotificationTexts.AdministratorAdded(language, party.Name, count);
    }
}

/// <summary>
/// Varsel 3: <see cref="BankruptcyEstateNotification.AdministratorRemovedHandler"/>.
/// </summary>
public class BankruptcyEstateAdministratorRemovedNotificationHandler(
    AppDbContext db,
    IAltinnNotification notification,
    IFeatureManager featureManager,
    IProfileClient profileClient) : BankruptcyEstateNotificationHandler(db, notification, featureManager, profileClient)
{
    /// <inheritdoc />
    protected override string HandlerName => BankruptcyEstateNotification.AdministratorRemovedHandler;

    /// <inheritdoc />
    protected override Task<(string Subject, string Body)> CreateText(NotificationLanguage language, Entity party, Entity? estate, CancellationToken cancellationToken) =>
        Task.FromResult(BankruptcyEstateNotificationTexts.AdministratorRemoved(language, party.Name));
}

/// <summary>
/// Varsel 2: <see cref="BankruptcyEstateNotification.EstateAccessAddedHandler"/>.
/// </summary>
public class BankruptcyEstateAccessAddedNotificationHandler(
    AppDbContext db,
    IAltinnNotification notification,
    IFeatureManager featureManager,
    IProfileClient profileClient) : BankruptcyEstateNotificationHandler(db, notification, featureManager, profileClient)
{
    /// <inheritdoc />
    protected override string HandlerName => BankruptcyEstateNotification.EstateAccessAddedHandler;

    /// <inheritdoc />
    protected override Task<(string Subject, string Body)> CreateText(NotificationLanguage language, Entity party, Entity? estate, CancellationToken cancellationToken) =>
        Task.FromResult(BankruptcyEstateNotificationTexts.EstateAccessAdded(language, party.Name, RequireEstate(estate).OrganizationIdentifier, RequireEstate(estate).Name));
}

/// <summary>
/// Varsel 3 from the ER import: <see cref="BankruptcyEstateNotification.EstateAccessRemovedHandler"/>.
/// </summary>
public class BankruptcyEstateAccessRemovedNotificationHandler(
    AppDbContext db,
    IAltinnNotification notification,
    IFeatureManager featureManager,
    IProfileClient profileClient) : BankruptcyEstateNotificationHandler(db, notification, featureManager, profileClient)
{
    /// <inheritdoc />
    protected override string HandlerName => BankruptcyEstateNotification.EstateAccessRemovedHandler;

    /// <inheritdoc />
    protected override Task<(string Subject, string Body)> CreateText(NotificationLanguage language, Entity party, Entity? estate, CancellationToken cancellationToken) =>
        Task.FromResult(BankruptcyEstateNotificationTexts.EstateAccessRemoved(language, party.Name, RequireEstate(estate).OrganizationIdentifier, RequireEstate(estate).Name));
}
