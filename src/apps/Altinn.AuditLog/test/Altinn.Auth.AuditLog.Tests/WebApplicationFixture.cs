#nullable enable

using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Altinn.Auth.AuditLog.Tests;

public class WebApplicationFixture
    : IAsyncLifetime
{
    private readonly WebApplicationFactory _factory = new();

    Task IAsyncLifetime.InitializeAsync()
    {
        return Task.CompletedTask;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _factory.DisposeAsync();
    }

    public WebApplicationFactory<Program> CreateServer(
        Action<IConfigurationBuilder>? configureConfiguration = null,
        Action<IServiceCollection>? configureServices = null)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            if (configureConfiguration is not null)
            {
                var settings = new ConfigurationBuilder();
                configureConfiguration(settings);
                builder.UseConfiguration(settings.Build());
            }

            if (configureServices is not null)
            {
                builder.ConfigureTestServices(configureServices);
            }
        });
    }

    private class WebApplicationFactory : WebApplicationFactory<Program>
    {
        /// <summary>
        /// Makes the test hosts poll for file changes instead of watching files.
        /// </summary>
        /// <remarks>
        /// Every test builds its own host, and the hosts live until the fixture is disposed. Each one
        /// would hold inotify instances for its <c>reloadOnChange</c> config files, and Linux allows
        /// only 128 per user on the CI runners. This must run before the first host is built.
        /// </remarks>
        static WebApplicationFactory()
        {
            Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "true");
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(services =>
            {
                var timeProvider = new FakeTimeProvider();
                services.AddSingleton<TimeProvider>(timeProvider);
                services.AddSingleton<FakeTimeProvider>(timeProvider);
            });

            base.ConfigureWebHost(builder);
        }
    }
}
