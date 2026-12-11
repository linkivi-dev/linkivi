using Linkivi.Accounts.Contracts;
using Linkivi.Folders;
using Linkivi.Folders.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Folders;

/// <summary>The rules of folders (interface.md, rules 17 to 30) in the service, on a real database, and their isolation between organizations.</summary>
public class FolderServiceTests(PostgresFixture postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Names_are_unique_per_page_whatever_the_case_and_a_second_new_folder_is_numbered()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        await using var scope = host.Request();
        var folders = Folders(scope, horizon, MemberRole.Editor);

        var first = await folders.CreateAsync(FolderKind.Media, "Nouveau dossier", [], Token);
        var second = await folders.CreateAsync(FolderKind.Media, "Nouveau dossier", [], Token);
        var hiver = await folders.CreateAsync(FolderKind.Media, "Campagne hiver", [], Token);
        var otherPage = await folders.CreateAsync(FolderKind.Playlist, "campagne HIVER", [], Token);

        Assert.Equal("Nouveau dossier 2", second.Name);
        Assert.Equal("campagne HIVER", otherPage.Name);
        Assert.Equal(FolderOutcome.NameTaken, await folders.RenameAsync(FolderKind.Media, first.Id, "CAMPAGNE hiver", Token));
        Assert.Equal(FolderOutcome.NameTooLong, await folders.RenameAsync(FolderKind.Media, first.Id, new string('a', IFolders.NameMaxLength + 1), Token));
        Assert.Equal(FolderOutcome.NameMissing, await folders.RenameAsync(FolderKind.Media, first.Id, "  ", Token));
        Assert.Equal(FolderOutcome.Done, await folders.RenameAsync(FolderKind.Media, hiver.Id, "Campagne Hiver", Token));
        Assert.Equal(["Campagne Hiver", "Nouveau dossier", "Nouveau dossier 2"], (await folders.ShelfAsync(FolderKind.Media, Token)).Folders.Select(f => f.Name));
    }

    [Fact]
    public async Task Dropping_on_an_item_makes_a_folder_and_deleting_it_gives_its_items_back_until_undone()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        await using var scope = host.Request();
        var folders = Folders(scope, horizon, MemberRole.Editor);
        var (neige, sapin, facade) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        var made = await folders.DropAsync(FolderKind.Media, [neige], sapin, "Nouveau dossier", Token);
        var moved = await folders.DropAsync(FolderKind.Media, [facade], made.FolderId, "Nouveau dossier", Token);
        Assert.Equal(DropEffect.Created, made.Effect);
        Assert.Equal(2, made.Count);
        Assert.Equal(DropEffect.Moved, moved.Effect);
        Assert.Equal(new[] { sapin, neige, facade }.Order(), (await folders.ShelfAsync(FolderKind.Media, Token)).Find(made.FolderId)!.Items.Order());

        var gone = await folders.DeleteAsync(FolderKind.Media, made.FolderId!.Value, Token);
        Assert.Equal(3, gone!.Items.Count);
        Assert.Empty((await folders.ShelfAsync(FolderKind.Media, Token)).Folders);
        Assert.Equal(FolderOutcome.Done, await folders.RestoreAsync(FolderKind.Media, made.FolderId.Value, Token));
        Assert.Equal(3, (await folders.ShelfAsync(FolderKind.Media, Token)).Find(made.FolderId)!.Items.Count);

        var outside = await folders.DropAsync(FolderKind.Media, [neige], null, "Nouveau dossier", Token);
        Assert.Equal(DropEffect.Out, outside.Effect);
        Assert.Null((await folders.ShelfAsync(FolderKind.Media, Token)).Of(neige));
    }

    [Fact]
    public async Task A_viewer_reads_folders_but_changes_none()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        await using var scope = host.Request();
        await Folders(scope, horizon, MemberRole.Editor).CreateAsync(FolderKind.Scene, "Siège", [], Token);
        var viewer = Folders(scope, horizon, MemberRole.Viewer);

        Assert.Single((await viewer.ShelfAsync(FolderKind.Scene, Token)).Folders);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => viewer.CreateAsync(FolderKind.Scene, "Accueil", [], Token));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => viewer.MoveAsync(FolderKind.Scene, [Guid.CreateVersion7()], null, Token));
    }

    [Fact]
    public async Task Another_organization_neither_sees_nor_fills_the_folders()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"));
        Guid hiver;
        await using (var scope = host.Request())
        {
            hiver = (await Folders(scope, horizon, MemberRole.Owner).CreateAsync(FolderKind.Media, "Campagne hiver", [Guid.CreateVersion7()], Token)).Id;
        }

        await using (var scope = host.Request())
        {
            var paul = Folders(scope, atlas, MemberRole.Owner);
            Assert.Empty((await paul.ShelfAsync(FolderKind.Media, Token)).Folders);
            Assert.Equal(FolderOutcome.Gone, await paul.MoveAsync(FolderKind.Media, [Guid.CreateVersion7()], hiver, Token));
            Assert.Equal(FolderOutcome.Gone, await paul.RenameAsync(FolderKind.Media, hiver, "Pris", Token));
            Assert.Null(await paul.DeleteAsync(FolderKind.Media, hiver, Token));
        }

        await using (var scope = host.Request())
        {
            scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
            var db = scope.ServiceProvider.GetRequiredService<FoldersDbContext>();
            Assert.Equal("Campagne hiver", (await db.Folders.SingleAsync(Token)).Name);
            Assert.Single(await db.Items.ToListAsync(Token));
        }
    }

    private static FolderService Folders(AsyncServiceScope scope, Guid organization, MemberRole role)
    {
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        var person = new Person(new AccountSummary(Guid.CreateVersion7(), "Claire Martin", "claire@horizon-sa.test", "fr"), new MembershipSummary(organization, "Horizon SA", role));
        return new FolderService(scope.ServiceProvider.GetRequiredService<FoldersDbContext>(), person, TimeProvider.System);
    }

    private sealed class Person(AccountSummary account, MembershipSummary organization) : ISignedInPerson
    {
        public AccountSummary? Account => account;

        public IReadOnlyList<MembershipSummary> Memberships => [organization];

        public MembershipSummary? Organization => organization;

        public MembershipSummary? Suspended => null;
    }
}
