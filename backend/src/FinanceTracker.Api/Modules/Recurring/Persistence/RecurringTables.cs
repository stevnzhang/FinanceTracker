using FinanceTracker.Api.Modules.Recurring.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Modules.Recurring.Persistence;

internal sealed class RecurringSettingTable : IEntityTypeConfiguration<RecurringSetting>
{
    public void Configure(EntityTypeBuilder<RecurringSetting> setting)
    {
        setting.ToTable("RecurringSettings", table =>
            table.HasCheckConstraint("CK_RecurringSettings_Amount", "\"Amount\" > 0 AND \"Amount\" = round(\"Amount\", 2)"));
        setting.ConfigureRecord();
        setting.Property(s => s.Key).HasMaxLength(120);
        setting.Property(s => s.Amount).HasPrecision(19, 4);
        setting.StoreAsName(s => s.Type, "Type");
        setting.StoreAsName(s => s.Frequency, "Frequency");
        setting.HasIndex(s => s.Key).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
    }
}
