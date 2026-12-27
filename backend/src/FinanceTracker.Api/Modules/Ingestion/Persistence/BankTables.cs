using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Modules.Ingestion.Persistence;

internal sealed class BankConnectionTable : IEntityTypeConfiguration<BankConnection>
{
    public void Configure(EntityTypeBuilder<BankConnection> connection)
    {
        connection.ToTable("BankConnections");
        connection.ConfigureRecord();
        connection.Property(c => c.PlaidItemId).HasMaxLength(BankConnection.MaxNameLength);
        connection.Property(c => c.InstitutionName).HasMaxLength(BankConnection.MaxNameLength);
        connection.HasIndex(c => c.PlaidItemId).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
    }
}

internal sealed class BankAccountTable : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> account)
    {
        account.ToTable("BankAccounts");
        account.ConfigureRecord();
        account.Property(a => a.PlaidAccountId).HasMaxLength(BankConnection.MaxNameLength);
        account.Property(a => a.Name).HasMaxLength(BankConnection.MaxNameLength);
        account.Property(a => a.Mask).HasMaxLength(20);
        account.HasOne<BankConnection>().WithMany().HasForeignKey(a => a.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        account.HasIndex(a => a.PlaidAccountId).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
        account.HasIndex(a => a.AccountId).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
    }
}

internal sealed class BankPendingTable : IEntityTypeConfiguration<BankPending>
{
    public void Configure(EntityTypeBuilder<BankPending> pending)
    {
        pending.ToTable("BankPendings");
        pending.ConfigureRecord();
        pending.Property(p => p.ExternalId).HasMaxLength(BankConnection.MaxNameLength);
        pending.Property(p => p.Amount).HasPrecision(19, 4);
        pending.HasOne<BankAccount>().WithMany().HasForeignKey(p => p.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        pending.HasIndex(p => p.ExternalId).IsUnique();
    }
}
