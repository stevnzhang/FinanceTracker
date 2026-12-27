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
        connection.HasIndex(c => c.PlaidItemId).IsUnique();
    }
}
