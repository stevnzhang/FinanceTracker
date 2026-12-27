using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Modules.Ingestion.Persistence;

internal sealed class ImportFormatTable : IEntityTypeConfiguration<ImportFormat>
{
    public void Configure(EntityTypeBuilder<ImportFormat> format)
    {
        format.ToTable("ImportFormats");
        format.ConfigureRecord();
        format.Property(f => f.HeaderSignature).HasMaxLength(2000);
        format.Property(f => f.Roles).HasMaxLength(1000);
        format.Property(f => f.DateLayout).HasMaxLength(20);
        format.HasIndex(f => f.AccountId).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
        format.HasIndex(f => f.HeaderSignature);
    }
}

internal sealed class ImportBatchTable : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> batch)
    {
        batch.ToTable("ImportBatches");
        batch.ConfigureRecord();
        batch.Property(b => b.FileName).HasMaxLength(ImportBatch.MaxFileNameLength);
        batch.HasIndex(b => b.AccountId);
    }
}

internal sealed class ImportRecordTable : IEntityTypeConfiguration<ImportRecord>
{
    public void Configure(EntityTypeBuilder<ImportRecord> record)
    {
        record.ToTable("ImportRecords", table =>
            table.HasCheckConstraint("CK_ImportRecords_AmountInCents", "\"Amount\" = round(\"Amount\", 2)"));
        record.ConfigureRecord();
        record.Property(r => r.Amount).HasPrecision(19, 4);
        record.Property(r => r.BankCategory).HasMaxLength(ImportRecord.MaxBankCategoryLength);
        record.Property(r => r.PreviousAmount).HasPrecision(19, 4);
        record.Property(r => r.KeptSeparate).HasDefaultValue(false);
        record.StoreAsName(r => r.Outcome, nameof(ImportRecord.Outcome));
        record.HasOne<ImportBatch>().WithMany().HasForeignKey(r => r.BatchId).OnDelete(DeleteBehavior.Restrict);
        record.HasOne<ImportRecord>().WithMany().HasForeignKey(r => r.DuplicateOfRecordId).OnDelete(DeleteBehavior.Restrict);
        record.Property(r => r.ExternalId).HasMaxLength(200);
        record.Property(r => r.MerchantName).HasMaxLength(Matching.MaxPayeeNameLength);
        record.Property(r => r.BankNewAmount).HasPrecision(19, 4);
        record.HasIndex(r => r.ExternalId);
        record.StoreAsName(r => r.BankChange, nameof(ImportRecord.BankChange));
        record.HasIndex(r => r.BatchId);
        record.HasIndex(r => r.TransactionId);
        record.HasIndex(r => new { r.Date, r.Amount });
    }
}
