using System.Globalization;
using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>People making scenes on the Scènes page and showing them on screens (scenes.md).</summary>
internal static class SceneSteps
{
    /// <summary>« Installer » or « Désinstaller » for « Découpage d'écran » in the Store of Réglages › Applications.</summary>
    public static Task<HttpResponseMessage> SplitAsync(HttpClient client, bool install) =>
        PostAsync(client, "/settings/apps?add=true&app=Split", "install-app", ("app", install ? "screen-split" : "screen-split:uninstall"));

    /// <summary>The switch of « Découpage d'écran » once installed.</summary>
    public static Task<HttpResponseMessage> SplitSwitchAsync(HttpClient client, bool on) =>
        PostAsync(client, "/settings/apps", "apps", ("app", $"screen-split:{(on ? "on" : "off")}"));

    public static Task<HttpResponseMessage> WidgetSwitchAsync(HttpClient client, string kind, bool on) =>
        PostAsync(client, "/settings/widgets", "widget-switch", ("act", $"{kind}:{(on ? "on" : "off")}"));

    /// <summary>« Créer la scène »: its name, format, layout and the playlist of each part.</summary>
    public static Task<HttpResponseMessage> CreateSceneAsync(
        HttpClient client, string name, string layout, string orientation = "Landscape", Guid?[]? parts = null, params (string Key, string Value)[] more) =>
        PostAsync(client, "/scenes?new=true", "scene-settings", [.. Fields(name, layout, orientation, parts, "0"), .. more]);

    public static async Task<HttpResponseMessage> SaveSceneAsync(
        AccountsHost host, HttpClient client, Guid organization, Guid scene, string name, string layout, string orientation = "Landscape", Guid?[]? parts = null,
        params (string Key, string Value)[] more) =>
        await PostAsync(client, $"/scenes?open={scene}", "scene-settings", [.. Fields(name, layout, orientation, parts, await SceneVersionAsync(host, organization, scene)), .. more]);

    public static Task<HttpResponseMessage> DeleteSceneAsync(HttpClient client, Guid scene) =>
        PostAsync(client, $"/scenes?delete={scene}", "scene-delete");

    /// <summary>The scene of that name.</summary>
    public static Task<Guid> SceneAsync(AccountsHost host, Guid organization, string name) =>
        InScreensAsync(host, organization, db => db.Scenes.Where(s => s.Name == name).Select(s => s.Id).SingleAsync(TestContext.Current.CancellationToken));

    /// <summary>The screen's window saved with this scene.</summary>
    public static async Task<HttpResponseMessage> ShowSceneAsync(
        AccountsHost host, HttpClient client, Guid organization, Guid screen, string name, Guid zone, Guid scene, params (string Key, string Value)[] format) =>
        await PostAsync(client, $"/screens?open={screen}", "screen-settings",
            [("Input.Version", await ScreenVersionAsync(host, organization, screen)), ("Input.Name", name), ("Input.ZoneId", zone.ToString()),
             ("Input.PlaylistId", $"scene:{scene}"), .. format]);

    private static (string Key, string Value)[] Fields(string name, string layout, string orientation, Guid?[]? parts, string version) =>
        [("Input.Version", version), ("Input.Name", name), ("Input.Orientation", orientation), ("Input.Layout", layout),
         .. (parts ?? []).Select((p, i) => ($"Input.Part{i + 1}", p?.ToString() ?? ""))];

    private static async Task<string> SceneVersionAsync(AccountsHost host, Guid organization, Guid scene) =>
        (await InScreensAsync(host, organization, db => db.Scenes.SingleAsync(s => s.Id == scene, TestContext.Current.CancellationToken)))
            .Version.ToString(CultureInfo.InvariantCulture);
}
