using k8s;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RepoCtl.Daemon;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Services.AddOptions<KustomizationWatchOptions>()
    .BindConfiguration("KustomizationWatch")
    .Validate(options => options.IsValid(), "KustomizationWatch:Namespaces and nested Kustomizations must use valid Kubernetes names as keys and non-null configuration objects as values.")
    .ValidateOnStart();
builder.Services.AddSingleton<IKubernetes>(_ => new Kubernetes(KubernetesClientConfiguration.BuildDefaultConfig()));
builder.Services.AddHostedService<KustomizationWatcher>();

using IHost host = builder.Build();
await host.RunAsync();
