using Linkivi.Monitoring.Probes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>The Linkivi team reads « État du serveur », notes a copy, cancels then starts a video again reads an error and sets the alerts (administration.md, rules 28 to 35).
/// It has a Linkivi of its own: the page shows the videos of every client, and a long conversion holds those of the other tests.</summary>
[Trait("Category", "E2E")]
public partial class ConsoleHealthTests
{
    [Fact]
    public async Task The_team_sees_what_is_wrong_and_repairs_it()
    {
        await using var linkivi = new RunningLinkivi { OnAnotherPort = true };
        await linkivi.InitializeAsync();
        var fake = linkivi.Services.GetRequiredService<FakeServerProbe>();
        var good = fake.Reading;
        fake.Reading = good with
        {
            Disk = new DiskReading(67L << 30, 13L << 30),
            Backup = new BackupReading(new BackupSuccess(DateTimeOffset.UtcNow.AddHours(-45), 152L << 20, 14, 2200L << 20), new BackupTry(DateTimeOffset.UtcNow.AddHours(-3), false)),
        };
        Broken(linkivi.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Linkivi.Screens.ScheduledPublisher"),
            new InvalidOperationException("No list named 'Rachat confidentiel'"));
        var owner = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, owner, AccountJourneys.NewEmail());
        await owner.GotoAsync("/media?import=true");
        await owner.GetByRole(AriaRole.Dialog).GetByLabel("Choisir des fichiers").SetInputFilesAsync(
            [Video("Visite", "duration=272 wait=120000"), Video("Accueil", "duration=260"), Video("Siège", "duration=45")]);
        await owner.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Status).First).ToContainTextAsync("3 fichiers importés");

        var team = await linkivi.NewPageAsync("fr-CH");
        await team.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await team.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        await team.GetByRole(AriaRole.Link, new() { Name = "État du serveur" }).ClickAsync();
        await team.GetByRole(AriaRole.Button, new() { Name = "Vérifier à nouveau" }).ClickAsync();
        await Assertions.Expect(team.Locator("[data-summary] h2")).ToHaveTextAsync("1 problème, 2 points à surveiller");
        await Assertions.Expect(team.Locator("[data-health-count]")).ToHaveTextAsync("1");
        await Assertions.Expect(team.Locator("[data-card]")).ToHaveCountAsync(6);
        await Assertions.Expect(team.Locator("[data-card=Backup]")).ToContainTextAsync("sans réussite");
        await RunningLinkivi.AssertFitsTheWindowAsync(team);
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur");
        await team.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-sombre");
        await team.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await team.SetViewportSizeAsync(375, 800);
        await RunningLinkivi.AssertFitsAPhoneAsync(team);
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-telephone");
        await team.SetViewportSizeAsync(1440, 900);

        var dialog = team.GetByRole(AriaRole.Dialog);
        var close = dialog.GetByRole(AriaRole.Link, new() { Name = "Fermer" }).First;
        await team.Locator("[data-point=Backup]").GetByRole(AriaRole.Link, new() { Name = "Voir la commande" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("#Backup")).ToContainTextAsync("sudo linkivi-sauvegarde");
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-sauvegardes");
        await close.ClickAsync();
        foreach (var card in new[] { "Server", "Outside", "Screens" })
        {
            await team.Locator($"[data-card={card}]").ClickAsync();
            await RunningLinkivi.AssertFitsTheWindowAsync(team);
            await RunningLinkivi.CaptureAsync(team, $"console-etat-serveur-{card}");
            await close.ClickAsync();
        }

        await team.Locator("[data-point=PcCopy]").GetByRole(AriaRole.Link, new() { Name = "Noter une copie" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-copie");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Noter la copie" }).ClickAsync();
        await Assertions.Expect(team.Locator("[data-point=PcCopy]")).ToHaveCountAsync(0);

        await team.Locator("[data-card=Videos]").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-conversion]")).ToHaveCountAsync(3);
        await Assertions.Expect(dialog).Not.ToContainTextAsync("Visite");
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-videos");
        await dialog.Locator("[data-conversion=Running]").GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-annuler");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Annuler la conversion" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("La conversion est annulée.");
        await team.Locator("[data-card=Videos]").ClickAsync();
        await dialog.Locator("[data-conversion=Failed]").GetByRole(AriaRole.Button, new() { Name = "Relancer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("La conversion est relancée.");
        await Assertions.Expect(team.Locator("[data-card=Videos]")).ToContainTextAsync("1 en cours");

        await team.Locator("[data-card=Errors]").ClickAsync();
        await Assertions.Expect(dialog).Not.ToContainTextAsync("Rachat");
        await team.Locator("[data-error]").GetByRole(AriaRole.Link, new() { Name = "Détail" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("System.InvalidOperationException: No list named '***'");
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-erreur");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Copier pour Claude" }).ClickAsync();
        await Assertions.Expect(dialog.GetByText("Copié")).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Fermer" }).Last.ClickAsync();
        await close.ClickAsync();

        await team.GetByRole(AriaRole.Link, new() { Name = "Alertes" }).ClickAsync();
        await dialog.GetByLabel("Envoyer à").FillAsync("garde@linkivi.test");
        await dialog.GetByLabel("Conversion").UncheckAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Envoyer une alerte de test" }).ClickAsync();
        await Assertions.Expect(team.Locator("[data-alert-tested]")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.GetByLabel("Conversion")).Not.ToBeCheckedAsync();
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-alertes");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Les alertes sont enregistrées.");

        await team.Locator("[data-card=Videos]").ClickAsync();
        await team.Locator("[data-conversion=Running]").GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Annuler la conversion" }).ClickAsync();
        fake.Reading = good;
        await team.GetByRole(AriaRole.Button, new() { Name = "Vérifier à nouveau" }).ClickAsync();
        await Assertions.Expect(team.Locator("[data-summary] h2")).ToHaveTextAsync("Tout va bien");
        await RunningLinkivi.CaptureAsync(team, "console-etat-serveur-bien");
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The scheduled publication of {Screen} failed.")]
    private static partial void LogPublication(ILogger logger, string screen, Exception error);

    private static void Broken(ILogger logger, Exception error)
    {
        try
        {
            throw error;
        }
        catch (InvalidOperationException thrown)
        {
            LogPublication(logger, "Accueil", thrown);
        }
    }

    private static FilePayload Video(string name, string description) => new()
    {
        Name = name + ".mp4",
        MimeType = "video/mp4",
        Buffer = [0, 0, 0, 0x18, .. "ftypisom"u8.ToArray(), 0, 0, 2, 0, .. System.Text.Encoding.ASCII.GetBytes($" fake-video {description} ")],
    };
}
