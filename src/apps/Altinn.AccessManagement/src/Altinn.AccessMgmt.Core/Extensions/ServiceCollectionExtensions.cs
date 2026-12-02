using Altinn.AccessManagement.Core.Configuration;
using Altinn.AccessManagement.Core.Repositories.Interfaces;
using Altinn.AccessManagement.Core.Services;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.AccessMgmt.Core.Appsettings;
using Altinn.AccessMgmt.Core.Audit;
using Altinn.AccessMgmt.Core.Authorization;
using Altinn.AccessMgmt.Core.HostedServices;
using Altinn.AccessMgmt.Core.HostedServices.Contracts;
using Altinn.AccessMgmt.Core.HostedServices.Outbox;
using Altinn.AccessMgmt.Core.HostedServices.Services;
using Altinn.AccessMgmt.Core.Outbox;
using Altinn.AccessMgmt.Core.Services;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.Core.Telemetry;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Queries.Connection;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using AMPartyService = Altinn.AccessMgmt.Core.Services.AMPartyService;

namespace Altinn.AccessMgmt.Core.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Core Telemetry
    /// </summary>
    public static TracerProviderBuilder AddCoreTelemetry(this TracerProviderBuilder builder) =>
        builder.AddSource(CoreTelemetry.SourceName);

    /// <summary>
    /// Adds Core Telemetry
    /// </summary>
    public static MeterProviderBuilder AddCoreTelemetry(this MeterProviderBuilder builder) =>
        builder.AddMeter(CoreTelemetry.SourceName);

    /// <summary>
    /// Enables Core Telemetry.
    /// </summary>
    public static IServiceCollection AddCoreOtel(this IServiceCollection services)
    {
        services.ConfigureOpenTelemetryMeterProvider(otel => otel.AddCoreTelemetry());
        services.ConfigureOpenTelemetryTracerProvider(otel => otel.AddCoreTelemetry());
        return services;
    }

    public static IServiceCollection AddAccessMgmtCore(this IServiceCollection services, IConfiguration configuration, Action<CoreAppsettings> configureAppsettings)
    {
        services.AddCoreOtel();
        services.AddSingleton<AppLifecycleFeatures>();
        services.AddHostedService<RegisterHostedService>();
        services.AddHostedService<OutboxHandlerJob>();
        services.AddHostedService<OutboxReaperJob>();
        services.AddScoped<RegisterHostedService>();
        services.AddScoped<IIngestService, IngestService>();
        services.AddScoped(sp => new ConnectionQuery(
            sp.GetRequiredService<AppDbContext>(),
            sp.GetRequiredService<AppLifecycleFeatures>().AdosSubunitInheritance,
            sp.GetRequiredService<AppLifecycleFeatures>().DisableAltinn2Roles));
        services.AddScoped<IConnectionService, ConnectionService>();
        services.AddScoped<IBankruptcyEstateDelegationService, BankruptcyEstateDelegationService>();
        services.AddScoped<IMaskinportenSupplierService, MaskinportenSupplierService>();
        services.AddScoped<IPartyService, PartyService>();
        services.AddScoped<IPackageService, PackageService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IAssignmentService, AssignmentService>();
        services.AddScoped<IDelegationService, DelegationService>();
        services.AddScoped<IResourceService, ResourceService>();
        services.AddScoped<IProviderService, ProviderService>();
        services.AddScoped<IEntityService, EntityService>();
        services.AddScoped<IAmPartyRepository, AMPartyService>();
        services.AddScoped<IErrorQueueService, ErrorQueueService>();
        services.AddScoped<IRightImportProgressService, RightImportProgressService>();
        services.AddScoped<IAuthorizedPartyRepoServiceEf, AuthorizedPartyRepoServiceEf>();
        services.AddScoped<IClientDelegationService, ClientDelegationService>();
        services.AddScoped<IRequestService, RequestService>();
        services.AddScoped<IAuthorizedPartiesService, AuthorizedPartiesServiceEf>();
        services.AddScoped<IServiceOwnerConnectionService, ServiceOwnerConnectionService>();
        services.AddScoped<IConsentDelegationCheckService, ConsentDelegationCheckService>();
        services.AddScoped<IActivityLogService, ActivityLogService>();

        services.AddScoped<IAuthorizationScopeProvider, DefaultAuthorizationScopeProvider>();
        services.AddScoped<IAuthorizationHandler, ScopeConditionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, PersonAccessManagerHandler>();

        // NOTE: can be removed once RequestReviewedNotificationHandler is in production.
        services.AddTransient<RightholderAddedNotificationHandler>();
        services.AddTransient<RightholderRemovedNotificationHandler>();

        services.AddTransient<AccessAddedNotificationHandler>();
        services.AddTransient<AccessRemovedNotificationHandler>();

        services.AddTransient<RequestReviewedNotificationHandler>();
        services.AddTransient<RequestPendingNotificationHandler>();

        services.AddTransient<AgentAddedNotificationHandler>();
        services.AddTransient<AgentRemovedNotificationHandler>();

        services.AddTransient<ClientAddedNotificationHandler>();
        services.AddTransient<ClientRemovedNotificationHandler>();

        services.AddTransient<InstanceAddedNotificationHandler>();
        services.AddTransient<InstanceRemovedNotificationHandler>();

        services.AddTransient<BankruptcyEstateAdministratorAddedNotificationHandler>();
        services.AddTransient<BankruptcyEstateAdministratorRemovedNotificationHandler>();
        services.AddTransient<BankruptcyEstateAccessAddedNotificationHandler>();
        services.AddTransient<BankruptcyEstateAccessRemovedNotificationHandler>();

        services.AddSingleton<AuditMiddleware>();

        services.AddOptions<CoreAppsettings>()
            .Configure(configureAppsettings);

        // Resource Owner Delegation - Configuration
        services.AddOptions<ServiceOwnerDelegationSettings>()
                .BindConfiguration("ServiceOwnerDelegation");

        AddJobs(services);
        return services;
    }

    private static void AddJobs(IServiceCollection services)
    {
        services.AddSingleton<IPartySyncService, PartySyncService>();
        services.AddSingleton<IRoleSyncService, RoleSyncService>();
        services.AddSingleton<IResourceSyncService, ResourceSyncService>();
    }
}
