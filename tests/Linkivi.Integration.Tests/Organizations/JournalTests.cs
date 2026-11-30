using System.Globalization;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

public class JournalTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Lucas = "lucas@horizon-sa.test";

    [Fact]
    public async Task Each_change_to_members_and_zones_is_written_with_its_author_and_shown_newest_first()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var owner = await host.SignedInClientAsync(Owner);
        await PostAsync(owner, "/organization/zones?new=true", "create-zone", ("Input.Name", "Accueil"));
        await PostAsync(owner, "/organization/zones?new=true", "create-zone", ("Input.Name", "Atelier"));
        var accueil = await ZoneAsync(host, horizon, "Accueil");
        var atelier = await ZoneAsync(host, horizon, "Atelier");
        await PostAsync(owner, $"/organization/zones?rename={accueil}", "rename-zone", ("Input.Name", "Hall"));
        await PostAsync(owner, "/organization/members?invite=true", "invite",
            ("Input.Email", Lucas), ("Input.Role", "Editor"), ("Input.Scope", "some"), ("zone", accueil.ToString()), ("zone", atelier.ToString()));
        var link = host.LastInvitationTo(Lucas);
        await PostAsync(host.CreateClient(), link, "create-join", ("Input.Name", "Lucas Bernard"), ("Input.Password", "horizon-2026"));
        var lucas = await InAsync(host, horizon, db => db.Memberships.SingleAsync(m => m.Role == MemberRole.Editor, TestContext.Current.CancellationToken));
        await PostAsync(owner, $"/organization/members?edit={lucas.Id}", "edit-member", ("version", lucas.Version.ToString(CultureInfo.InvariantCulture)),
            ("Input.Role", "Viewer"), ("Input.Scope", "some"), ("zone", atelier.ToString()));
        await PostAsync(owner, $"/organization/zones?delete={atelier}", "delete-zone");
        await PostAsync(owner, $"/organization/members?deactivate={lucas.Id}", "deactivate-member");

        var journal = await PageAsync(owner, "/organization/journal");
        var actions = await InAsync(host, horizon, db => db.JournalEntries.OrderBy(e => e.At).Select(e => e.Action).ToListAsync(TestContext.Current.CancellationToken));

        Assert.Equal(
            [JournalAction.ZoneCreated, JournalAction.ZoneCreated, JournalAction.ZoneRenamed, JournalAction.Invited, JournalAction.InvitationAccepted,
             JournalAction.MemberChanged, JournalAction.ZoneDeleted, JournalAction.MemberDeactivated],
            actions);
        Assert.Contains("Heures dans le fuseau de l'organisation (Europe/Zurich).", journal, StringComparison.Ordinal);
        Assert.Contains("Aujourd'hui", journal, StringComparison.Ordinal);
        Assert.Contains("a renommé la zone « Accueil » en « Hall »", journal, StringComparison.Ordinal);
        Assert.Contains($"a invité {Lucas}", journal, StringComparison.Ordinal);
        Assert.Contains("Éditeur · Atelier, Hall", journal, StringComparison.Ordinal);
        Assert.Contains("Lucas Bernard</span>", journal, StringComparison.Ordinal);
        Assert.Contains("a accepté l'invitation", journal, StringComparison.Ordinal);
        Assert.Contains("a modifié Lucas Bernard", journal, StringComparison.Ordinal);
        Assert.Contains("Rôle : Éditeur → Lecteur · Zones : Atelier, Hall → Atelier", journal, StringComparison.Ordinal);
        Assert.Contains("a supprimé la zone « Atelier »", journal, StringComparison.Ordinal);
        Assert.Contains("retirée des zones de Lucas Bernard", journal, StringComparison.Ordinal);
        Assert.True(journal.IndexOf("a désactivé Lucas Bernard", StringComparison.Ordinal) < journal.IndexOf("a créé la zone « Atelier »", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_journal_shows_fifty_lines_then_more_in_the_organization_time_and_only_its_own()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        var atlas = await OrganizationOfAsync(host, paul);
        var start = DateTimeOffset.UtcNow.AddDays(-10);
        await AddLinesAsync(host, horizon, claire, 60, start);
        await AddLinesAsync(host, atlas, paul, 1, start, "Entrepôt");
        var owner = await host.SignedInClientAsync(Owner);

        var first = await PageAsync(owner, "/organization/journal");
        var all = await PageAsync(owner, "/organization/journal?count=100");
        var local = TimeZoneInfo.ConvertTime(start, TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich"));

        Assert.Equal(50, Count(first, "a créé la zone"));
        Assert.Contains("Afficher plus", first, StringComparison.Ordinal);
        Assert.Equal(60, Count(all, "a créé la zone"));
        Assert.DoesNotContain("Afficher plus", all, StringComparison.Ordinal);
        Assert.Contains(local.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("fr")), all, StringComparison.Ordinal);
        Assert.Contains(local.ToString("t", CultureInfo.GetCultureInfo("fr")), all, StringComparison.Ordinal);
        Assert.DoesNotContain("Entrepôt", all, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lines_older_than_twelve_months_are_erased_and_never_shown()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        var atlas = await OrganizationOfAsync(host, paul);
        var now = DateTimeOffset.UtcNow;
        await AddLinesAsync(host, horizon, claire, 1, now.AddDays(-366), "Ancienne");
        await AddLinesAsync(host, horizon, claire, 1, now.AddDays(-364), "Récente");
        await AddLinesAsync(host, atlas, paul, 1, now.AddDays(-400), "Entrepôt");
        var owner = await host.SignedInClientAsync(Owner);

        var before = await PageAsync(owner, "/organization/journal");
        var erased = await InAsync(host, horizon, db => JournalCleanup.PurgeAsync(db, now, TestContext.Current.CancellationToken));
        var left = (await InAsync(host, horizon, db => db.JournalEntries.IgnoreQueryFilters().ToListAsync(TestContext.Current.CancellationToken)))
            .Select(e => e.Details.Name).ToList();

        Assert.DoesNotContain("Ancienne", before, StringComparison.Ordinal);
        Assert.Contains("Récente", before, StringComparison.Ordinal);
        Assert.Equal(2, erased);
        Assert.Equal(["Récente"], left);
    }

    [Theory]
    [InlineData(MemberRole.Editor)]
    [InlineData(MemberRole.Viewer)]
    public async Task Editors_and_viewers_cannot_read_the_journal(MemberRole role)
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        await AddMemberAsync(host, horizon, paul, role);
        await AddLinesAsync(host, horizon, claire, 1, DateTimeOffset.UtcNow.AddHours(-1), "Secrète");
        var client = await host.SignedInClientAsync("paul@atlas.test");
        await SelectAsync(client, horizon);

        var page = await PageAsync(client, "/organization/journal");

        Assert.Contains("Cette page est réservée aux administrateurs", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Secrète", page, StringComparison.Ordinal);
    }

    private static Task<int> AddLinesAsync(AccountsHost host, Guid organization, Guid actor, int count, DateTimeOffset from, string name = "Zone") =>
        InAsync(host, organization, db =>
        {
            db.JournalEntries.AddRange(Enumerable.Range(0, count).Select(i => new JournalEntry
            {
                Id = Guid.CreateVersion7(),
                At = from.AddMinutes(i),
                ActorId = actor,
                Action = JournalAction.ZoneCreated,
                Details = new JournalDetails { Name = name },
            }));
            return db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

    private static Task<Guid> ZoneAsync(AccountsHost host, Guid organization, string name) =>
        InAsync(host, organization, db => db.Zones.Where(z => z.Name == name).Select(z => z.Id).SingleAsync(TestContext.Current.CancellationToken));

    private static int Count(string text, string part)
    {
        var count = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
