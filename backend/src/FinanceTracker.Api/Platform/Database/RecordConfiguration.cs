using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Platform.Database;

public static class RecordConfiguration
{
    /// <summary>Key from the client, and soft-deleted rows hidden from every query</summary>
    public static void ConfigureRecord<T>(this EntityTypeBuilder<T> entity) where T : Record
    {
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).ValueGeneratedNever();
        entity.HasQueryFilter(e => e.DeletedAt == null);
    }

    /// <summary>Stores an enum as its name, with a check that only known names are written</summary>
    public static void StoreAsName<T, TEnum>(this EntityTypeBuilder<T> entity, Expression<Func<T, TEnum>> property, string column)
        where T : class where TEnum : struct, Enum
    {
        entity.Property(property).HasConversion<string>().HasMaxLength(40);
        entity.ToTable(table => table.HasCheckConstraint($"CK_{entity.Metadata.GetTableName()}_{column}", $"\"{column}\" IN ({Names<TEnum>()})"));
    }

    /// <summary>Stores an optional enum as its name, with the same check</summary>
    public static void StoreAsName<T, TEnum>(this EntityTypeBuilder<T> entity, Expression<Func<T, TEnum?>> property, string column)
        where T : class where TEnum : struct, Enum
    {
        entity.Property(property).HasConversion<string>().HasMaxLength(40);
        entity.ToTable(table => table.HasCheckConstraint($"CK_{entity.Metadata.GetTableName()}_{column}", $"\"{column}\" IS NULL OR \"{column}\" IN ({Names<TEnum>()})"));
    }

    private static string Names<TEnum>() where TEnum : struct, Enum =>
        string.Join(", ", Enum.GetNames<TEnum>().Select(name => $"'{name}'"));
}
