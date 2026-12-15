using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Platform.Auth;

/// <summary>The single user, created by reset-password; no row means no password yet</summary>
public sealed class Owner
{
    public const int SingleId = 1;

    public int Id { get; init; } = SingleId;
    public string? PasswordHash { get; set; }

    /// <summary>Wrong passwords since the last success or pause</summary>
    public int FailedSignIns { get; set; }

    /// <summary>Sign-in is paused until this time</summary>
    public DateTimeOffset? LockedUntil { get; set; }

    /// <summary>Stored in each cookie; raising it signs out every device</summary>
    public int SessionVersion { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class OwnerConfiguration : IEntityTypeConfiguration<Owner>
{
    public void Configure(EntityTypeBuilder<Owner> owner)
    {
        owner.ToTable("Owner", table =>
        {
            table.HasCheckConstraint("CK_Owner_Single", $"\"Id\" = {Owner.SingleId}");
            table.HasCheckConstraint("CK_Owner_FailedSignIns", "\"FailedSignIns\" >= 0");
        });
        owner.HasKey(o => o.Id);
        owner.Property(o => o.Id).ValueGeneratedNever();
    }
}
