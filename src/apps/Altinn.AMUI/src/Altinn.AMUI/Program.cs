using Altinn.AccessManagement.Configuration;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Helpers;
using Altinn.AMUI.Authorization;
using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Configuration;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Services;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Extensions;
using Altinn.AMUI.Filters;
using Altinn.AMUI.Health;
using Altinn.AMUI.Integration.Clients;
using Altinn.AMUI.Integration.Configuration;
using Altinn.AMUI.Mocks.Mocks;
using Altinn.Common.AccessTokenClient.Services;
using Altinn.Common.PEP.Clients;
using Altinn.Common.PEP.Implementation;
using Altinn.Common.PEP.Interfaces;
using AltinnCore.Authentication.JwtCookie;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using Microsoft.ApplicationInsights.AspNetCore.Extensions;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.ApplicationInsights.WindowsServer.TelemetryChannel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.ApplicationInsights;
using Microsoft.FeatureManagement;
using Microsoft.IdentityModel.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.Filters;

ILogger logger;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string applicationInsightsKeySecretName = "ApplicationInsights--InstrumentationKey";

string applicationInsightsConnectionString = string.Empty;

bool appConfigurationEnabled = false;

ConfigureSetupLogging();

await SetConfigurationProviders(builder.Configuration);

ConfigureLogging(builder.Logging);

// setup frontend configuration
string frontendProdFolder = AppEnvironment.GetVariable("FRONTEND_PROD_FOLDER", "wwwroot/AccessManagement/");

builder.Configuration.AddJsonFile(frontendProdFolder + "manifest.json", true, true);

ConfigureServices(builder.Services, builder.Configuration);

builder.Services.AddControllers(opt =>
{
    opt.Filters.Add(new AutoValidateAntiforgeryTokenIfAuthCookieAttribute());
    opt.Filters.Add<TransientNetworkExceptionFilter>();
});

builder.Services.AddMemoryCache();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthzConstants.POLICY_ACCESS_MANAGEMENT_ENDUSER_READ_WITH_PASS_THROUGH, policy => policy.Requirements.Add(new EndUserResourceAccessRequirement("read", "altinn_access_management", true)))
    .AddPolicy(AuthzConstants.POLICY_ACCESS_MANAGEMENT_CLIENT_ADMINISTRATION_READ_WITH_PASS_THROUGH, policy => policy.Requirements.Add(new EndUserResourceAccessRequirement("read", "altinn_client_administration", true)))
    .AddPolicy(AuthzConstants.POLICY_ACCESS_MANAGEMENT_PROFIL_API_VARSLINGSDARESSER_FOR_VIRKSOMHETER_READ_WITH_PASS_THROUGH, policy => policy.Requirements.Add(new EndUserResourceAccessRequirement("read", "altinn-profil-api-varslingsdaresser-for-virksomheter", true)))
    .AddPolicy(AuthzConstants.POLICY_ACCESS_MANAGEMENT_HOVEDADMIN_READ_WITH_PASS_THROUGH, policy => policy.Requirements.Add(new EndUserResourceAccessRequirement("read", "altinn_access_management_hovedadmin", true)))
    .AddPolicy(AuthzConstants.POLICY_ACCESS_MANAGEMENT_INSTANCE_DELEGATION_READ_WITH_PASS_THROUGH, policy => policy.Requirements.Add(new EndUserResourceAccessRequirement("read", "altinn_instance_delegation", true)))
    .AddPolicy(AuthzConstants.POLICY_ACCESS_MANAGEMENT_MASKINPORTEN_SCOPE_DELEGATION_READ_WITH_PASS_THROUGH, policy => policy.Requirements.Add(new EndUserResourceAccessRequirement("read", "altinn_maskinporten_scope_delegation", true)));

builder.Services.AddScoped<IAuthorizationHandler, EndUserResourceAccessHandler>();

WebApplication app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseDefaultSecurityHeaders();

app.UseAuthentication();

app.UseAuthorization();

app.UseCors();

app.UseStaticFiles();

app.MapControllers();

app.MapHealthChecks("/health");

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.UseDeveloperExceptionPage();

    // Enable higher level of detail in exceptions related to JWT validation
    IdentityModelEventSource.ShowPII = true;
}
else
{
    app.UseExceptionHandler("/accessmanagement/api/v1/error");
}

app.Run();

void ConfigureSetupLogging()
{
    // Setup logging for the web host creation
    ILoggerFactory logFactory = LoggerFactory.Create(builder =>
    {
        builder
            .AddFilter("Microsoft", LogLevel.Warning)
            .AddFilter("System", LogLevel.Warning)
            .AddFilter("Altinn.AMUI.Program", LogLevel.Debug)
            .AddConsole();
    });

    logger = logFactory.CreateLogger<Program>();
}

void ConfigureLogging(ILoggingBuilder logging)
{
    // Clear log providers
    logging.ClearProviders();

    // Setup up application insight if ApplicationInsightsConnectionString is available
    if (!string.IsNullOrEmpty(applicationInsightsConnectionString))
    {
        // Add application insights https://docs.microsoft.com/en-us/azure/azure-monitor/app/ilogger
        logging.AddApplicationInsights(
            configureTelemetryConfiguration: config => config.ConnectionString = applicationInsightsConnectionString,
            configureApplicationInsightsLoggerOptions: options => { });

        // Optional: Apply filters to control what logs are sent to Application Insights.
        // The following configures LogLevel Information or above to be sent to
        // Application Insights for all categories.
        logging.AddFilter<ApplicationInsightsLoggerProvider>(string.Empty, LogLevel.Warning);

        // Adding the filter below to ensure logs of all severity from Program.cs
        // is sent to ApplicationInsights.
        logging.AddFilter<ApplicationInsightsLoggerProvider>(typeof(Program).FullName, LogLevel.Trace);
    }
    else
    {
        // If not application insight is available log to console
        logging.AddFilter("Microsoft", LogLevel.Warning);
        logging.AddFilter("System", LogLevel.Warning);
        logging.AddConsole();
    }
}

async Task SetConfigurationProviders(ConfigurationManager config)
{
    config.AddEnvironmentVariables();

    config.AddCommandLine(args);

    await ConnectToKeyVaultAndSetApplicationInsights(config);

    appConfigurationEnabled = config.AddAltinnAppConfiguration(logger);
}

async Task ConnectToKeyVaultAndSetApplicationInsights(ConfigurationManager config)
{
    logger.LogInformation("Program // Connect to key vault and set up application insights");

    KeyVaultSettings keyVaultSettings = new KeyVaultSettings();

    config.GetSection("KeyVaultSettings").Bind(keyVaultSettings);
    try
    {
        SecretClient client = new SecretClient(new Uri(keyVaultSettings.SecretUri), new DefaultAzureCredential());
        KeyVaultSecret secret = await client.GetSecretAsync(applicationInsightsKeySecretName);
        applicationInsightsConnectionString = string.Format("InstrumentationKey={0}", secret.Value);
    }
    catch (Exception vaultException)
    {
        logger.LogError(vaultException, "Unable to read application insights key.");
    }

    try
    {
        config.AddAzureKeyVault(new Uri(keyVaultSettings.SecretUri), new DefaultAzureCredential());
    }
    catch (Exception vaultException)
    {
        logger.LogError(vaultException, "Unable to add key vault secrets to config.");
    }
}

void ConfigureServices(IServiceCollection services, IConfiguration config)
{
    services.AddControllersWithViews();
    services.ConfigureDataProtection();
    services.AddMvc();
    services.AddHealthChecks().AddCheck<HealthCheck>("accessmanagement_ui_health_check");
    services.Configure<PlatformSettings>(config.GetSection("PlatformSettings"));
    services.Configure<Altinn.Common.PEP.Configuration.PlatformSettings>(config.GetSection("PlatformSettings"));

    services.Configure<CacheConfig>(config.GetSection("CacheConfig"));
    services.Configure<GeneralSettings>(config.GetSection("GeneralSettings"));
    services.Configure<KeyVaultSettings>(config.GetSection("KeyVaultSettings"));
    services.Configure<ClientSettings>(config.GetSection("ClientSettings"));
    services.AddSingleton(config);

    services.AddFeatureManagement();
    if (appConfigurationEnabled)
    {
        services.AddAzureAppConfiguration();
        services.TryAddSingleton(TimeProvider.System);
        services.AddHostedService<RefreshAppConfigurationHostedService>();
    }

    services.AddHttpClient<IAuthenticationClient, AuthenticationClient>();
    services.AddHttpClient<AuthorizationApiClient>();
    ConfigureMockableClients(services, config);

    services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();
    services.AddSingleton<ILookupService, LookupService>();
    services.AddSingleton<ISettingsService, SettingsService>();
    services.AddSingleton<IResourceService, ResourceService>();
    services.AddSingleton<IUserService, UserService>();
    services.AddSingleton<IConnectionService, ConnectionService>();
    services.AddSingleton<IClientService, ClientService>();
    services.AddSingleton<IBankruptcyEstateService, BankruptcyEstateService>();
    services.AddSingleton<IAccessTokenGenerator, AccessTokenGenerator>();
    services.AddSingleton<IAccessTokenProvider, AccessTokenProvider>();
    services.AddSingleton<ISingleRightService, SingleRightService>();
    services.AddSingleton<IRequestService, RequestService>();
    services.AddSingleton<IInstanceService, InstanceService>();
    services.AddSingleton<IAccessPackageService, AccessPackageService>();
    services.AddSingleton<ISystemRegisterService, SystemRegisterService>();
    services.AddSingleton<ISystemUserService, SystemUserService>();
    services.AddSingleton<ISystemUserRightsResolver, SystemUserRightsResolver>();
    services.AddSingleton<ISystemUserRequestService, SystemUserRequestService>();
    services.AddSingleton<ISystemUserChangeRequestService, SystemUserChangeRequestService>();
    services.AddSingleton<ISystemUserAgentRequestService, SystemUserAgentRequestService>();
    services.AddSingleton<ISystemUserAgentDelegationService, SystemUserAgentDelegationService>();
    services.AddSingleton<IConsentService, ConsentService>();
    services.AddSingleton<ISelfIdentifiedUserService, SelfIdentifiedUserService>();
    services.AddSingleton<IEncryptionService, EncryptionService>();
    services.AddSingleton<IRoleService, RoleService>();
    services.AddSingleton<IDelegationExportService, DelegationExportService>();
    services.AddSingleton<IMaskinportenService, MaskinportenService>();
    services.AddSingleton<IActivityLogService, ActivityLogService>();
    services.AddSingleton<IIdPortenAuthorizationService, IdPortenAuthorizationService>();
    services.AddTransient<ISigningCredentialsResolver, SigningCredentialsResolver>();
    services.AddTransient<ResourceHelper, ResourceHelper>();
    services.AddTransient<IAltinnCdnService, AltinnCdnService>();

    PlatformSettings platformSettings = config.GetSection("PlatformSettings").Get<PlatformSettings>();
    services.AddAuthentication(JwtCookieDefaults.AuthenticationScheme)
        .AddJwtCookie(JwtCookieDefaults.AuthenticationScheme, configureOptions: options =>
        {
            options.JwtCookieName = platformSettings.JwtCookieName;
            options.MetadataAddress = platformSettings.OpenIdWellKnownEndpoint;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                ValidateIssuer = false,
                ValidateAudience = false,
                RequireExpirationTime = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
            };

            if (builder.Environment.IsDevelopment())
            {
                options.RequireHttpsMetadata = false;
            }
        });

    services.AddAntiforgery(options =>
    {
        // asp .net core expects two types of tokens: One that is attached to the request as header, and the other one as cookie.
        // The values of the tokens are not the same and both need to be present and valid in a "unsafe" request.

        // We use this for OIDC state validation. See authentication controller. 
        // https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-6.0
        // https://github.com/axios/axios/blob/master/lib/defaults.js
        options.Cookie.Name = "AS-XSRF-TOKEN";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.HeaderName = "X-XSRF-TOKEN";
    });
    services.TryAddSingleton<ValidateAntiforgeryTokenIfAuthCookieAuthorizationFilter>();

    services.AddSwaggerGen(options =>
    {
        // Several models declare nested types that share a name with a top-level model
        // (e.g. DelegationBatchInputDto.Permission vs AccessPackage.Permission). Swashbuckle's
        // default schema id is the plain type name, which makes those collide and fails generation.
        options.CustomSchemaIds(SwaggerSchemaId);

        // Summaries, parameter descriptions and the <response> codes come from the XML
        // documentation of the controllers and of the models in Core.
        foreach (string xmlFile in new[] { "Altinn.AMUI.xml", "Altinn.AMUI.Core.xml" })
        {
            string xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
            {
                options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
            }
        }

        options.AddSecurityDefinition("oauth2", new OpenApiSecurityScheme
        {
            Description = "Standard Authorization header using the Bearer scheme. Example: \"bearer {token}\"",
            In = ParameterLocation.Header,
            Name = "Authorization",
            Type = SecuritySchemeType.ApiKey,
        });
        options.OperationFilter<SecurityRequirementsOperationFilter>();
    });

    if (!string.IsNullOrEmpty(applicationInsightsConnectionString))
    {
        services.AddSingleton(typeof(ITelemetryChannel), new ServerTelemetryChannel
        { StorageFolder = "/tmp/logtelemetry" });
        services.AddApplicationInsightsTelemetry(new ApplicationInsightsServiceOptions
        {
            ConnectionString = applicationInsightsConnectionString,
        });

        services.AddApplicationInsightsTelemetryProcessor<HealthTelemetryFilter>();
        services.AddApplicationInsightsTelemetryProcessor<IdentityTelemetryFilter>();
        services.AddSingleton<ITelemetryInitializer, CustomTelemetryInitializer>();

        logger.LogInformation("Startup // ApplicationInsightsConnectionString = {applicationInsightsConnectionString}", applicationInsightsConnectionString);
    }
}

// Unique swagger schema id for a model type. Non-generic top-level types keep their plain name,
// and generics keep Swashbuckle's "XOfY" shape, so existing schema names are unchanged. Nested
// types are prefixed with their declaring type to keep them distinct from same-named models.
// The system user agent delegation shares its name with the client delegation one, which keeps
// the plain name.
static string SwaggerSchemaId(Type type)
{
    if (type == typeof(Altinn.AMUI.Core.Models.SystemUser.Frontend.AgentDelegationFE))
    {
        return "SystemUserAgentDelegationFE";
    }

    string name = type.Name;

    if (type.IsGenericType)
    {
        name = string.Concat(
            name.AsSpan(0, name.IndexOf('`')),
            "Of",
            string.Join("And", type.GetGenericArguments().Select(SwaggerSchemaId)));
    }

    return type.DeclaringType is null ? name : SwaggerSchemaId(type.DeclaringType) + name;
}

void ConfigureMockableClients(IServiceCollection services, IConfiguration config)
{
    MockSettings mockSettings = config.GetSection("MockSettings").Get<MockSettings>() ?? new MockSettings(false);

    if (mockSettings.PDP)
    {
        services.AddTransient<IPDP, MockPDP>();
    }
    else
    {
        services.AddTransient<IPDP, PDPAppSI>();
    }

    if (mockSettings.AccessManagement_V0)
    {
        services.AddHttpClient<IAccessManagementClientV0, AccessManagementClientV0Mock>();
    }
    else
    {
        services.AddHttpClient<IAccessManagementClientV0, AccessManagementClientV0>();
    }

    if (mockSettings.Profile)
    {
        services.AddHttpClient<IProfileClient, ProfileClientMock>();
    }
    else
    {
        services.AddHttpClient<IProfileClient, ProfileClient>();
    }

    if (mockSettings.AccessPackage)
    {
        services.AddHttpClient<IAccessPackageClient, AccessPackageClientMock>();
    }
    else
    {
        services.AddHttpClient<IAccessPackageClient, AccessPackageClient>();
    }

    if (mockSettings.SingleRights)
    {
        services.AddHttpClient<ISingleRightClient, SingleRightClientMock>();
    }
    else
    {
        services.AddHttpClient<ISingleRightClient, SingleRightClient>();
    }

    if (mockSettings.Request)
    {
        services.AddHttpClient<IRequestClient, RequestClientMock>();
    }
    else
    {
        services.AddHttpClient<IRequestClient, RequestClient>();
    }

    if (mockSettings.Dialogporten)
    {
        services.AddSingleton<IDialogportClient, DialogportClientMock>();
    }
    else
    {
        services.AddHttpClient<IDialogportClient, DialogportClient>();
    }

    if (mockSettings.Instance)
    {
        services.AddHttpClient<IInstanceClient, InstanceClientMock>();
    }
    else
    {
        services.AddHttpClient<IInstanceClient, InstanceClient>();
    }

    if (mockSettings.Role)
    {
        services.AddHttpClient<IRoleClient, RoleClientMock>();
    }
    else
    {
        services.AddHttpClient<IRoleClient, RoleClient>();
    }

    if (mockSettings.RightHolder)
    {
        services.AddHttpClient<IConnectionClient, ConnectionClientMock>();
    }
    else
    {
        services.AddHttpClient<IConnectionClient, ConnectionClient>();
    }

    if (mockSettings.ClientDelegation)
    {
        services.AddHttpClient<IClientDelegationClient, ClientDelegationClientMock>();
    }
    else
    {
        services.AddHttpClient<IClientDelegationClient, ClientDelegationClient>();
    }

    if (mockSettings.Register)
    {
        services.AddHttpClient<IRegisterClient, RegisterClientMock>();
    }
    else
    {
        services.AddHttpClient<IRegisterClient, RegisterClient>();
    }

    if (mockSettings.ResourceRegistry)
    {
        services.AddSingleton<IResourceRegistryClient, ResourceRegistryClientMock>();
    }
    else
    {
        services.AddSingleton<IResourceRegistryClient, ResourceRegistryClient>();
    }

    if (mockSettings.KeyVault)
    {
        services.AddSingleton<IKeyVaultService, LocalKeyVaultService>();
    }
    else
    {
        services.AddSingleton<IKeyVaultService, KeyVaultService>();
    }

    if (mockSettings.SystemRegister)
    {
        services.AddSingleton<ISystemRegisterClient, SystemRegisterClientMock>();
    }
    else
    {
        services.AddSingleton<ISystemRegisterClient, SystemRegisterClient>();
    }

    if (mockSettings.AltinnCdn)
    {
        services.AddSingleton<IAltinnCdnClient, AltinnCdnClientMock>();
    }
    else
    {
        services.AddSingleton<IAltinnCdnClient, AltinnCdnClient>();
    }

    if (mockSettings.SystemUser)
    {
        services.AddSingleton<ISystemUserClient, SystemUserClientMock>();
        services.AddSingleton<ISystemUserRequestClient, SystemUserRequestClientMock>();
        services.AddSingleton<ISystemUserChangeRequestClient, SystemUserChangeRequestClientMock>();
    }
    else
    {
        services.AddSingleton<ISystemUserClient, SystemUserClient>();
        services.AddSingleton<ISystemUserRequestClient, SystemUserRequestClient>();
        services.AddSingleton<ISystemUserChangeRequestClient, SystemUserChangeRequestClient>();
    }

    if (mockSettings.SystemUserAgentDelegation)
    {
        services.AddSingleton<ISystemUserAgentRequestClient, SystemUserAgentRequestClientMock>();
        services.AddSingleton<ISystemUserAgentDelegationClient, SystemUserAgentDelegationClientMock>();
    }
    else
    {
        services.AddSingleton<ISystemUserAgentRequestClient, SystemUserAgentRequestClient>();
        services.AddSingleton<ISystemUserAgentDelegationClient, SystemUserAgentDelegationClient>();
    }

    if (mockSettings.Consent)
    {
        services.AddSingleton<IConsentClient, ConsentClientMock>();
    }
    else
    {
        services.AddSingleton<IConsentClient, ConsentClient>();
    }

    if (mockSettings.SelfIdentifiedUser)
    {
        services.AddSingleton<ISelfIdentifiedUserClient, SelfIdentifiedUserClientMock>();
    }
    else
    {
        services.AddHttpClient<ISelfIdentifiedUserClient, SelfIdentifiedUserClient>();
    }

    if (mockSettings.Maskinporten)
    {
        services.AddSingleton<IMaskinportenClient, MaskinportenClientMock>();
    }
    else
    {
        services.AddHttpClient<IMaskinportenClient, MaskinportenClient>();
    }

    if (mockSettings.ActivityLog)
    {
        services.AddSingleton<IActivityLogClient, ActivityLogClientMock>();
    }
    else
    {
        services.AddHttpClient<IActivityLogClient, ActivityLogClient>();
    }

    if (mockSettings.IdPortenAuthorization)
    {
        services.AddHttpClient<IIdPortenAuthorizationClient, IdPortenAuthorizationClientMock>();
    }
    else
    {
        services.AddHttpClient<IIdPortenAuthorizationClient, IdPortenAuthorizationClient>();
    }

    if (mockSettings.BankruptcyEstateAdministration)
    {
        services.AddTransient<IBankruptcyEstateClient, BankruptcyEstateClientMock>();
    }
    else
    {
        services.AddHttpClient<IBankruptcyEstateClient, BankruptcyEstateClient>();
    }
}
