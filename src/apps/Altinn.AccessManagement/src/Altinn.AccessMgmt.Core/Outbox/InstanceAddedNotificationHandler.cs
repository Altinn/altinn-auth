using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Altinn.AccessMgmt.Core.Extensions;
using Altinn.AccessMgmt.Core.Notifications;
using Altinn.AccessMgmt.Core.Services.Contracts;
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
/// Handles outbox messages for instance added notifications by sending email notifications to recipients
/// when instances have been shared with them.
/// </summary>
public class InstanceAddedNotificationHandler(
    AppDbContext db,
    IAltinnNotification notification,
    IFeatureManager featureManager,
    IEntityService entityService) : IOutboxHandler
{
    public async Task<OutboxStatus> Handle(OutboxMessage message, CancellationToken cancellationToken)
    {
        if (await featureManager.IsDisabledAsync(AccessMgmtFeatureFlags.OutboxInstanceAddedNotify, cancellationToken))
        {
            db.OutboxMessageLogs.Add(message, $"Feature flag '{AccessMgmtFeatureFlags.OutboxInstanceAddedNotify}' is disabled.");
            await db.SaveChangesAsync(cancellationToken);
            return OutboxStatus.Completed;
        }

        var (from, to, instances, idempotencyId) = await UnwrapMessage(message, cancellationToken);

        if (!instances.Any())
        {
            db.OutboxMessageLogs.Add(message, $"Lists of instances are empty. Access was most likely added and immediately removed.");
            await db.SaveChangesAsync(cancellationToken);
            return OutboxStatus.Completed;
        }

        if (to.TypeId != EntityTypeConstants.Person && to.TypeId != EntityTypeConstants.Organization)
        {
            db.OutboxMessageLogs.Add(message, $"to entity type must be of type <Person | Organization>, not {to.Name}");
            await db.SaveChangesAsync(cancellationToken);
            return OutboxStatus.Completed;
        }

        if (from.TypeId != EntityTypeConstants.Person && from.TypeId != EntityTypeConstants.Organization)
        {
            db.OutboxMessageLogs.Add(message, $"from entity type must be of type <Person | Organization>, not {from.Name}");
            await db.SaveChangesAsync(cancellationToken);
            return OutboxStatus.Completed;
        }

        var content = new NotificationOrderChainRequestExt()
        {
            IdempotencyId = idempotencyId,
            SendersReference = idempotencyId,
            Recipient = CreateRecipient(from, to, instances),
        };

        var response = await notification.Send(content, cancellationToken);

        if (response.IsProblem)
        {
            // Contact information for organization / person is missing
            if (response.ProblemDetails?.ErrorCode.ToString() == "NOT-00001")
            {
                db.OutboxMessageLogs.Add(
                    message,
                    response.ProblemDetails?.Title ?? "Missing contact information for recipient(s)"
                );

                await db.SaveChangesAsync(cancellationToken);
                return OutboxStatus.Completed;
            }

            var errorMessage = $@"Failed to send notification.
                Payload: {JsonSerializer.Serialize(content)}
                CorrelationId: {Activity.Current?.TraceId}
                Status Code: {response.StatusCode}
                Problem Title: {response.ProblemDetails?.Title}
                Problem Details: {response.ProblemDetails?.Detail}
                Problem Instance: {response.ProblemDetails?.Instance}
                Problem Type: {response.ProblemDetails?.Type}
                Problem Error Code: {response.ProblemDetails?.ErrorCode}
                Problem Extensions: {JsonSerializer.Serialize(response.ProblemDetails?.Extensions ?? new Dictionary<string, object?>())}";

            db.OutboxMessageLogs.Add(
                message,
                errorMessage
            );

            await db.SaveChangesAsync(cancellationToken);

            return OutboxStatus.Failed;
        }

        return OutboxStatus.Completed;
    }

    private async Task<(Entity From, Entity To, IEnumerable<Instance> Instances, string IdempotencyId)> UnwrapMessage(OutboxMessage message, CancellationToken cancellationToken)
    {
        var content = JsonSerializer.Deserialize<InstanceAddedNotificationMessage>(message.Data);
        if (content is null)
        {
            throw new InvalidOperationException("Data is empty. Can't send notification without content.");
        }

        var entityFrom = await entityService.GetEntity(content.FromId, cancellationToken);
        if (entityFrom is null)
        {
            throw new InvalidOperationException($"From entity with id '{content.FromId}' not found.");
        }

        var entityTo = await entityService.GetEntity(content.ToId, cancellationToken);
        if (entityTo is null)
        {
            throw new InvalidOperationException($"To entity with id '{content.ToId}' not found.");
        }

        return (
            entityFrom,
            entityTo,
            await GetInstances(content, cancellationToken),
            $"auth_{InstanceAddedNotification.Handler}_{entityFrom.Id}_{entityTo.Id}_{message.CreatedAt.Ticks}"
        );

        async Task<List<Instance>> GetInstances(InstanceAddedNotificationMessage content, CancellationToken cancellationToken)
        {
            if (content.Instances is { } && content.Instances.Any())
            {
                var resourceIds = content.Instances.Select(i => i.ResourceId).ToList();
                var resources = await db.Resources
                    .AsNoTracking()
                    .Where(r => resourceIds.Contains(r.Id))
                    .ToListAsync(cancellationToken);

                return resources.Select(r => new Instance
                {
                    Resource = r,
                    InstanceIds = content.Instances.First(i => i.ResourceId == r.Id).InstanceIds
                }).ToList();
            }

            return [];
        }
    }

    private static NotificationRecipientExt CreateRecipient(Entity from, Entity to, IEnumerable<Instance> instances)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        var pronoun = to.TypeId == EntityTypeConstants.Person ? "Du" : "Dere";
        var subject = $"{pronoun} har fått fullmakt i Altinn";

        if (to.TypeId == EntityTypeConstants.Person)
        {
            return new NotificationRecipientExt
            {
                RecipientPerson = new RecipientPersonExt
                {
                    NationalIdentityNumber = to.PersonIdentifier,
                    ChannelSchema = NotificationChannelExt.Email,
                    EmailSettings = new EmailSendingOptionsExt
                    {
                        Subject = subject,
                        Body = MailContent(from, to, instances),
                        ContentType = EmailContentTypeExt.Html,
                        SendingTimePolicy = SendingTimePolicyExt.Anytime,
                    }
                }
            };
        }
        else if (to.TypeId == EntityTypeConstants.Organization)
        {
            return new NotificationRecipientExt
            {
                RecipientOrganization = new RecipientOrganizationExt
                {
                    OrgNumber = to.OrganizationIdentifier,
                    ChannelSchema = NotificationChannelExt.Email,
                    ResourceId = "urn:altinn:resource:altinn_keyrole_access",
                    EmailSettings = new()
                    {
                        Subject = subject,
                        Body = MailContent(from, to, instances),
                        ContentType = EmailContentTypeExt.Html,
                        SendingTimePolicy = SendingTimePolicyExt.Anytime,
                    }
                }
            };
        }

        throw new UnreachableException();
    }

    private static string MailContent(Entity from, Entity to, IEnumerable<Instance> instances)
    {
        var access = new StringBuilder();
        if (instances is { } && instances.Any())
        {
            access.Append(@"
                <p>
                    <strong>Delt fra innboks:</strong>
                </p>
            ");
            access.Append("<ul>");
            foreach (var instance in instances)
            {
                access.Append($"<li>{instance.Resource.Name}</li>");
                access.Append($"<ul>");
                foreach (var instanceId in instance.InstanceIds)
                {
                    var instanceSuffix = instanceId
                        .Split("-")
                        .Last();

                    access.Append($"<li>ID: {instanceSuffix}</li>");
                }

                access.Append($"</ul>");
            }

            access.Append("</ul>");
        }

        var ingress = Ingress(from, to);

        return @$"
            <p>
                Hei,
            </p>
            {ingress}
            {access}
            <p>
                Logg inn på Altinn, gå til innboks for å finne meldingen.
            </p>
            <p>
                Med vennlig hilsen,<br>
                Altinn
            </p>
            <em>
                Denne meldingen er automatisk generert. Svar til denne adressen vil ikke bli behandlet.
            </em>";

        static string Ingress(Entity from, Entity to)
        {
            if (from.TypeId == EntityTypeConstants.Person && to.TypeId == EntityTypeConstants.Person)
            {
                return /*HTML*/ $@"
                <p>
                    Du har fått følgende fullmakter i Altinn på vegne av {from.Name}, fødselsdato {from.DateOfBirth}
                </p>";
            }

            if (from.TypeId == EntityTypeConstants.Organization && to.TypeId == EntityTypeConstants.Person)
            {
                return /*HTML*/ $@"
                <p>
                    Du har fått følgende fullmakter i Altinn på vegne av {from.Name}, organisasjonsnummer {from.OrganizationIdentifier}
                </p>
            ";
            }

            if (from.TypeId == EntityTypeConstants.Person && to.TypeId == EntityTypeConstants.Organization)
            {
                return /*HTML*/ $@"
                <p>
                    {to.Name} har fått følgende fullmakter i Altinn på vegne av {from.Name}, fødselsdato {from.DateOfBirth}
                </p>
            ";
            }

            if (from.TypeId == EntityTypeConstants.Organization && to.TypeId == EntityTypeConstants.Organization)
            {
                return /*HTML*/ $@"
                <p>
                    {to.Name} har fått følgende fullmakter i Altinn på vegne av {from.Name}, organisasjonsnummer {from.OrganizationIdentifier}
                </p>
            ";
            }

            throw new InvalidOperationException("from and to entity type must be of type <Person | Organization>");
        }
    }

    /// <summary>
    /// Represents an instance with its associated resource information.
    /// </summary>
    public class Instance
    {
        /// <summary>
        /// Gets or sets the list of instance identifiers.
        /// </summary>
        public List<string> InstanceIds { get; set; } = [];

        /// <summary>
        /// Gets or sets the resource associated with the instances.
        /// </summary>
        public required Resource Resource { get; set; }
    }
}

/// <summary>
/// Represents the notification message payload for instance added notifications.
/// </summary>
public class InstanceAddedNotificationMessage
{
    /// <summary>
    /// Gets or sets the identifier of the entity sharing the instances.
    /// </summary>
    public Guid FromId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the entity receiving the shared instances.
    /// </summary>
    public Guid ToId { get; set; }

    /// <summary>
    /// Gets or sets the list of instances being shared, grouped by resource.
    /// </summary>
    public List<Instance> Instances { get; set; } = [];

    /// <summary>
    /// Gets or sets the number of times this notification has been updated (used for scheduling).
    /// </summary>
    public int Updated { get; set; }

    /// <summary>
    /// Represents a group of instances for a specific resource.
    /// </summary>
    public class Instance
    {
        /// <summary>
        /// Gets or sets the list of instance identifiers for this resource.
        /// </summary>
        public List<string> InstanceIds { get; set; } = [];

        /// <summary>
        /// Gets or sets the resource identifier.
        /// </summary>
        public Guid ResourceId { get; set; }
    }
}
