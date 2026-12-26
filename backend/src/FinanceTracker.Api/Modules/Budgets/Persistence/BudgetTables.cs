using FinanceTracker.Api.Modules.Budgets.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Modules.Budgets.Persistence;

internal sealed class CategoryLimitTable : IEntityTypeConfiguration<CategoryLimit>
{
    public void Configure(EntityTypeBuilder<CategoryLimit> limit)
    {
        limit.ToTable("CategoryLimits", table =>
        {
            table.HasCheckConstraint("CK_CategoryLimits_MonthStart", "extract(day FROM \"Month\") = 1");
            table.HasCheckConstraint("CK_CategoryLimits_Amount", "\"Amount\" > 0 AND \"Amount\" = round(\"Amount\", 2)");
        });
        limit.ConfigureRecord();
        limit.Property(l => l.Amount).HasPrecision(19, 4);
        limit.HasIndex(l => new { l.CategoryId, l.Month }).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
    }
}
