using Linkivi.Modularity;
using Linkivi.Weather.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Weather;

/// <summary>The weather of the Météo application (ADR 0030): MET Norway's forecasts and Nominatim's places, kept in memory.</summary>
public sealed class WeatherModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(WeatherOptions.Section);
        services.Configure<WeatherOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<WeatherCache>();
        services.AddSingleton<IWeather, WeatherService>();
        switch (section.GetValue<string>(nameof(WeatherOptions.Source)) ?? "Web")
        {
            case "Web":
                services.AddSingleton<WebWeatherSource>();
                break;
            case "Fake":
                services.AddSingleton<FakeWeatherSource>();
                services.AddSingleton<IWeatherSource>(sp => sp.GetRequiredService<FakeWeatherSource>());
                services.AddSingleton<IPlaceSource>(sp => sp.GetRequiredService<FakeWeatherSource>());
                return;
            case var other:
                throw new InvalidOperationException($"Weather:Source '{other}' is unknown: use 'Web' or 'Fake'.");
        }

        services.AddSingleton<IWeatherSource>(sp => sp.GetRequiredService<WebWeatherSource>());
        services.AddSingleton<IPlaceSource>(sp => sp.GetRequiredService<WebWeatherSource>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => WeatherEndpoints.Map(endpoints);
}
