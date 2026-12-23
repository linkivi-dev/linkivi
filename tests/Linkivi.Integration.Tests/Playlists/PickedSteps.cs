using Linkivi.Canva;
using Linkivi.Immich;
using Linkivi.Immich.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integration.Tests.Canva;
using Linkivi.Integration.Tests.Google;
using Linkivi.Integration.Tests.Immich;
using Linkivi.Playlists;
using Linkivi.Playlists.Contracts;
using Linkivi.Playlists.Picked;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Images and videos of the fake Immich, Google Drive and Canva chosen in the add window of the base applications (applications.md, rules 131 to 137).</summary>
internal static class PickedSteps
{
    public const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static IReadOnlyList<ImmichItem> ImmichItems { get; } = FakeImmichCatalog.Items(Guid.Parse("00000004-0000-4000-8000-0000ffffffff")).ToList();

    public static string Photo(int n) => $"immich:{ImmichItems.Where(i => i.Kind == ImmichItemKind.Photo).ElementAt(n).Id}";

    public static string ImmichVideo { get; } = $"immich:{ImmichItems.First(i => i.Kind == ImmichItemKind.Video).Id}";

    public static AccountsHost SourcesHost(string connectionString) => new(
        connectionString,
        ("Google:ClientId", "4242-fake.apps.googleusercontent.com"), ("Google:ClientSecret", "fake-google-secret"),
        ("Canva:ClientId", "OC-fake"), ("Canva:ClientSecret", "fake-canva-secret"));

    /// <summary>A company with the three sources installed and connected, four files already picked in Google Drive, and an empty list.</summary>
    public static async Task<(HttpClient Client, Guid Organization, Guid Playlist)> ReadyAsync(AccountsHost host, string owner = Owner, string company = "Horizon SA")
    {
        var organization = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(owner, company));
        var client = await host.SignedInClientAsync(owner);
        await CanvaSteps.ReadyAsync(client);
        await ImmichContentTests.ReadyAsync(client);
        using var installed = await GoogleSteps.InstallAsync(client, "google-drive");
        using var connected = await GoogleSteps.ConnectAsync(client);
        var playlist = await CreateAsync(client, "Accueil");
        using var picked = await PostAsync(client, $"/playlists/{playlist}?add=image&from=google-drive", "google-picked", ("FileIds", "drive-front,drive-hall,drive-visit,drive-plan"));
        return (client, organization, playlist);
    }

    /// <summary>These choices posted from the add window of <paramref name="app"/>, in their order.</summary>
    public static async Task<HttpResponseMessage> PickAsync(HttpClient client, Guid playlist, string app, params string[] values) =>
        await PostAsync(client, $"/playlists/{playlist}?add={app}", "add-images", [("Input.Version", await ShownVersionAsync(client, playlist)), .. values.Select(Field)]);

    private static (string, string) Field(string value) => value.StartsWith("page=", StringComparison.Ordinal) ? ("Page", value[5..]) : ("MediaId", value);

    public static Task<List<PickedFile>> FilesAsync(AccountsHost host, Guid organization) =>
        InPlaylistsAsync(host, organization, db => db.PickedFiles.AsNoTracking().OrderBy(f => f.Source).ThenBy(f => f.FileId).ThenBy(f => f.Page).ToListAsync(Ct));

    /// <summary>The files once none is copied or converted any more (40 seconds at most: the videos are converted for the screens).</summary>
    public static async Task<List<PickedFile>> SettledAsync(AccountsHost host, Guid organization)
    {
        for (var tries = 0; ; tries++)
        {
            var files = await FilesAsync(host, organization);
            if (files.All(f => !f.Running) || tries > 400)
            {
                return files;
            }

            await Task.Delay(100, Ct);
        }
    }

    /// <summary>What « Publier » would put on the screens.</summary>
    public static async Task<IReadOnlyList<PublishedContent>> DraftAsync(AccountsHost host, Guid organization, Guid playlist)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await scope.ServiceProvider.GetRequiredService<IPublishedPlaylists>().DraftAsync(playlist, Ct);
    }

    public static async Task<IReadOnlyList<Guid>> SlidesAsync(AccountsHost host, Guid organization, Guid playlist)
    {
        var item = Assert.Single(await ItemsAsync(host, organization, playlist));
        return Applications.ReadSlideshow(item.Application, item.Settings)!.Media.Select(m => m.MediaId).ToList();
    }

    /// <summary>Forgets what Canva said of the designs, then runs « Mise à jour automatique » once.</summary>
    public static async Task FollowCanvaAsync(AccountsHost host, Guid organization)
    {
        await CanvaSteps.InCanvaAsync(host, organization, db => db.DesignChecks.ExecuteDeleteAsync(Ct));
        await host.Service<CanvaAutoUpdater>().RunAsync(Ct);
    }
}
