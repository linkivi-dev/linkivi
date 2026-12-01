using Linkivi.Modularity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Accounts.Data;

/// <summary>
/// Identity's tables and the session encryption keys, in the « accounts » schema. Accounts belong
/// to people, not to an organization, so this context has no organization filter.
/// </summary>
public sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options)
    : IdentityUserContext<Account, Guid>(options), IModuleSchema, IDataProtectionKeyContext
{
    public static string Schema => "accounts";

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.Entity<Account>(account =>
        {
            account.Property(a => a.DisplayName).HasMaxLength(Account.DisplayNameMaxLength);
            account.Property(a => a.Language).HasMaxLength(8);
            account.Property(a => a.Theme).HasMaxLength(8).HasDefaultValue("system");
        });
        ModuleModel.EnsureOwnSchema(builder.Model, Schema);
    }
}
