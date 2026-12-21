using Altinn.AMUI.Controllers;
using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Configuration;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Core.Services;
using Altinn.AMUI.Mocks.Mocks;
using AltinnCore.Authentication.JwtCookie;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Altinn.AMUI.Tests.Utils
{
    /// <summary>
    ///     Utility class for usefull common operations for setup for unittests
    /// </summary>
    public static class SetupUtils
    {
        /// <summary>
        ///     Overrides feature flag values for a test client, taking precedence over the
        ///     FeatureManagement section in appsettings
        /// </summary>
        /// <param name="builder">Web host builder for the test server</param>
        /// <param name="featureFlags">Flag values keyed by flag name (see <see cref="FeatureFlags" />)</param>
        public static void SetFeatureFlags(IWebHostBuilder builder, Dictionary<string, bool> featureFlags)
        {
            foreach ((string flag, bool enabled) in featureFlags)
            {
                builder.UseSetting($"FeatureManagement:{flag}", enabled.ToString());
            }
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetSingleRightTestClient(CustomWebApplicationFactory<SingleRightController> customFactory)
        {
            WebApplicationFactory<SingleRightController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton<ISingleRightClient, SingleRightClientMock>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
            };
            factory.Server.AllowSynchronousIO = true;
            var client = factory.CreateClient(opts);
            client.DefaultRequestHeaders.Add("Cookie", "altinnPersistentContext=UL=1044");
            client.DefaultRequestHeaders.Add("Cookie", "selectedLanguage=no_nb");

            return client;
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<InstanceController> customFactory)
        {
            WebApplicationFactory<InstanceController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton<IAuthenticationClient, AuthenticationMock>();
                    services.AddSingleton<IDialogportClient, DialogportClientMock>();
                    services.AddSingleton<IInstanceClient, InstanceClientMock>();
                    services.AddSingleton<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
            };
            factory.Server.AllowSynchronousIO = true;
            var client = factory.CreateClient(opts);
            client.DefaultRequestHeaders.Add("Cookie", "altinnPersistentContext=UL=1044");
            client.DefaultRequestHeaders.Add("Cookie", "selectedLanguage=no_nb");

            return client;
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for UserController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<UserController> customFactory)
        {
            WebApplicationFactory<UserController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IProfileClient, ProfileClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for ConnectionController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<ConnectionController> customFactory)
        {
            WebApplicationFactory<ConnectionController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IProfileClient, ProfileClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for RoleController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<RoleController> customFactory)
        {
            WebApplicationFactory<RoleController> factory = customFactory.WithWebHostBuilder(builder =>
           {
               builder.ConfigureTestServices(services =>
               {
                   services.AddTransient<IAccessPackageClient, AccessPackageClientMock>();
                   services.AddTransient<IProfileClient, ProfileClientMock>();
                   services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                   services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
               });
           });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for AccessPackageController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<AccessPackageController> customFactory)
        {
            WebApplicationFactory<AccessPackageController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IAccessPackageClient, AccessPackageClientMock>();
                    services.AddTransient<IProfileClient, ProfileClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for SettingController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SettingsController> customFactory)
        {
            WebApplicationFactory<SettingsController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IProfileClient, ProfileClientMock>();
                    services.AddTransient<IAccessManagementClientV0, AccessManagementClientV0Mock>();
                    services.AddTransient<IConnectionClient, ConnectionClientMock>();
                    services.AddTransient<IUserService, UserService>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for SystemRegisterController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SystemRegisterController> customFactory)
        {
            WebApplicationFactory<SystemRegisterController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<ISystemRegisterClient, SystemRegisterClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("Cookie", "altinnPersistentContext=UL=1044");
            client.DefaultRequestHeaders.Add("Cookie", "selectedLanguage=no_nb");
            return client;
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for SystemUserController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SystemUserController> customFactory)
        {
            WebApplicationFactory<SystemUserController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<ISystemUserClient, SystemUserClientMock>();
                    services.AddTransient<ISystemRegisterClient, SystemRegisterClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for SystemUserRequestController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SystemUserRequestController> customFactory)
        {
            WebApplicationFactory<SystemUserRequestController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<ISystemUserRequestClient, SystemUserRequestClientMock>();
                    services.AddTransient<ISystemRegisterClient, SystemRegisterClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for SystemUserChangeRequestController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SystemUserChangeRequestController> customFactory)
        {
            WebApplicationFactory<SystemUserChangeRequestController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<ISystemUserChangeRequestClient, SystemUserChangeRequestClientMock>();
                    services.AddTransient<ISystemRegisterClient, SystemRegisterClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for SystemUserAgentRequestController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SystemUserAgentRequestController> customFactory)
        {
            WebApplicationFactory<SystemUserAgentRequestController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<ISystemUserAgentRequestClient, SystemUserAgentRequestClientMock>();
                    services.AddTransient<ISystemRegisterClient, SystemRegisterClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for SystemUserAgentDelegationController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SystemUserAgentDelegationController> customFactory)
        {
            WebApplicationFactory<SystemUserAgentDelegationController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<ISystemUserAgentDelegationClient, SystemUserAgentDelegationClientMock>();
                    services.AddTransient<ISystemRegisterClient, SystemRegisterClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for ConsentController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<ConsentController> customFactory)
        {
            WebApplicationFactory<ConsentController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IEncryptionService, EncryptionServiceMock>();
                    services.AddTransient<IConsentClient, ConsentClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for ConsentController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<LogoutRedirectController> customFactory)
        {
            WebApplicationFactory<LogoutRedirectController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IEncryptionService, EncryptionServiceMock>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Adds an auth cookie to the request message
        /// </summary>
        /// <param name="requestMessage">the request message</param>
        /// <param name="token">the tijen to be added in the cookie</param>
        /// <param name="cookieName">the name of the cookie</param>
        /// <param name="xsrfToken">the xsrf token</param>
        public static void AddAuthCookie(HttpRequestMessage requestMessage, string token, string cookieName, string xsrfToken = null)
        {
            requestMessage.Headers.Add("Cookie", cookieName + "=" + token);
            if (xsrfToken != null)
            {
                requestMessage.Headers.Add("X-XSRF-TOKEN", xsrfToken);
            }
        }

        /// <summary>
        ///     Adds an the altinnPersistentContext language cookie to the request (with norwegian bokmål as language)
        /// </summary>
        /// <param name="requestMessage">the request message</param>
        public static void AddLanguageCookie(HttpRequestMessage requestMessage)
        {
            requestMessage.Headers.Add("Cookie", "altinnPersistentContext=UL=1044");

        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for</param>
        /// <param name="allowRedirect">allow redirect flag</param>
        /// <param name="featureFlags">Override feature flag values (see <see cref="FeatureFlags" />)</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<HomeController> customFactory, bool allowRedirect = false, Dictionary<string, bool> featureFlags = null)
        {
            WebApplicationFactory<HomeController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                if (featureFlags != null)
                {
                    SetFeatureFlags(builder, featureFlags);
                }

                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();
                    services.AddTransient<IAuthenticationClient, AuthenticationMock>();
                    services.AddTransient<IProfileClient, ProfileClientMock>();
                    services.AddTransient<IAccessManagementClientV0, AccessManagementClientV0Mock>();
                    services.AddTransient<IConnectionClient, ConnectionClientMock>();
                    services.AddTransient<IUserService, UserService>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();

                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = allowRedirect,
            };
            factory.Server.AllowSynchronousIO = true;
            var client = factory.CreateClient(opts);
            client.DefaultRequestHeaders.Add("Cookie", "altinnPersistentContext=UL=1044");

            return client;
        }

        /// <summary>
        /// Gets a HttpClient for unittests testing for ClientController
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for ClientController tests</param>
        /// <returns>HttpClient</returns>
        internal static HttpClient GetTestClient(CustomWebApplicationFactory<ClientController> customFactory)
        {
            WebApplicationFactory<ClientController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IClientDelegationClient, ClientDelegationClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing for ReporteeController
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for ReporteeController tests</param>
        /// <returns>HttpClient (auto-redirect disabled)</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<ReporteeController> customFactory)
        {
            WebApplicationFactory<ReporteeController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IAccessManagementClientV0, AccessManagementClientV0Mock>();
                    services.AddTransient<IProfileClient, ProfileClientMock>();
                    services.AddTransient<IConnectionClient, ConnectionClientMock>();
                    services.AddTransient<IUserService, UserService>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,

                // The tests inspect the Set-Cookie header directly, so don't let the client's
                // cookie container consume the reportee cookies written by the controller.
                HandleCookies = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing for ActivityLogController
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for ActivityLogController tests</param>
        /// <returns>HttpClient</returns>
        internal static HttpClient GetTestClient(CustomWebApplicationFactory<ActivityLogController> customFactory)
        {
            WebApplicationFactory<ActivityLogController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IActivityLogClient, ActivityLogClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        /// Gets a HttpClient for unittests testing for MaskinportenController
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for MaskinportenController tests</param>
        /// <returns>HttpClient</returns>
        internal static HttpClient GetTestClient(CustomWebApplicationFactory<MaskinportenController> customFactory)
        {
            WebApplicationFactory<MaskinportenController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IMaskinportenClient, MaskinportenClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing for IdPortenAuthorizationController
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for IdPortenAuthorizationController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<IdPortenAuthorizationController> customFactory)
        {
            WebApplicationFactory<IdPortenAuthorizationController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddHttpClient<IIdPortenAuthorizationClient, IdPortenAuthorizationClientMock>();
                    services.AddTransient<IRegisterClient, RegisterClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing for DelegationExportController
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for DelegationExportController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<DelegationExportController> customFactory)
        {
            WebApplicationFactory<DelegationExportController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    // Reportee resolution (UserService -> these clients).
                    services.AddTransient<IAccessManagementClientV0, AccessManagementClientV0Mock>();
                    services.AddTransient<IConnectionClient, ConnectionClientMock>();
                    services.AddTransient<IProfileClient, ProfileClientMock>();

                    // Right-type sources.
                    services.AddTransient<IRoleClient, RoleClientMock>();
                    services.AddTransient<IAccessPackageClient, AccessPackageClientMock>();
                    services.AddTransient<ISingleRightClient, SingleRightClientMock>();
                    services.AddTransient<IInstanceClient, InstanceClientMock>();
                    services.AddTransient<IAuthenticationClient, AuthenticationMock>();
                    services.AddTransient<IDialogportClient, DialogportClientMock>();
                    services.AddTransient<IResourceRegistryClient, ResourceRegistryClientMock>();

                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
            };
            factory.Server.AllowSynchronousIO = true;
            var client = factory.CreateClient(opts);
            client.DefaultRequestHeaders.Add("Cookie", "altinnPersistentContext=UL=1044");
            client.DefaultRequestHeaders.Add("Cookie", "selectedLanguage=no_nb");

            return client;
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for RequestController tests</param>
        /// <param name="featureFlags">Feature flag values to override for the test client</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<RequestController> customFactory, Dictionary<string, bool> featureFlags = null)
        {
            WebApplicationFactory<RequestController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                if (featureFlags != null)
                {
                    SetFeatureFlags(builder, featureFlags);
                }

                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IRequestClient, RequestClientMock>();
                    services.AddTransient<IAccessPackageClient, AccessPackageClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        ///     Gets a HttpClient for unittests testing
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for RequestController tests</param>
        /// <returns>HttpClient</returns>
        public static HttpClient GetTestClient(CustomWebApplicationFactory<SelfIdentifiedUserController> customFactory)
        {
            WebApplicationFactory<SelfIdentifiedUserController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<ISelfIdentifiedUserClient, SelfIdentifiedUserClientMock>();
                    services.AddTransient<IConnectionClient, ConnectionClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient();
        }

        /// <summary>
        /// Gets a HttpClient for unittests testing for BankruptcyEstateController
        /// </summary>
        /// <param name="customFactory">Web app factory to configure test services for BankruptcyEstateController tests</param>
        /// <returns>HttpClient</returns>
        internal static HttpClient GetTestClient(CustomWebApplicationFactory<BankruptcyEstateController> customFactory)
        {
            WebApplicationFactory<BankruptcyEstateController> factory = customFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.AddTransient<IBankruptcyEstateClient, BankruptcyEstateClientMock>();
                    services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
                    services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
                });
            });
            WebApplicationFactoryClientOptions opts = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
            };
            factory.Server.AllowSynchronousIO = true;
            return factory.CreateClient(opts);
        }
    }
}
