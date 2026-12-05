using Linkivi.Feeds.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Feeds;

/// <summary>The RSS and Atom feeds (ADR 0024): read through protected outgoing calls, kept in memory.</summary>
public sealed class FeedsModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(FeedOptions.Section);
        services.Configure<FeedOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<FeedCache>();
        services.AddScoped<IFeeds, FeedService>();
        switch (section.GetValue<string>(nameof(FeedOptions.Source)) ?? "Web")
        {
            case "Web":
                services.AddSingleton<IFeedSource, WebFeedSource>();
                break;
            case "Fake":
                services.AddSingleton<FakeFeedSource>();
                services.AddSingleton<IFeedSource>(sp => sp.GetRequiredService<FakeFeedSource>());
                break;
            case var other:
                throw new InvalidOperationException($"Feeds:Source '{other}' is unknown: use 'Web' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => FeedEndpoints.Map(endpoints);
}
