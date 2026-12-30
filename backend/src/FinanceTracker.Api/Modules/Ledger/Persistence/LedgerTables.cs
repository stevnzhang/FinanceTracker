using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Platform.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Api.Modules.Ledger.Persistence;

// Names are unique per table, ignoring case, except that accounts may share one when their last 4 digits differ; those indexes are added in the migration since EF can't express lower(Name)

internal sealed class AccountTable : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> account)
    {
        account.ToTable("Accounts", table =>
        {
            table.HasCheckConstraint("CK_Accounts_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
            table.HasCheckConstraint("CK_Accounts_LastFour", "\"LastFour\" ~ '^[0-9]{4}$'");
        });
        account.ConfigureRecord();
        account.Property(a => a.Name).HasMaxLength(Names.MaxLength);
        account.Property(a => a.Institution).HasMaxLength(Names.MaxLength);
        account.Property(a => a.LastFour).HasMaxLength(4);
        account.Property(a => a.BankBalance).HasPrecision(19, 4);
        account.Property(a => a.Currency).HasMaxLength(3).IsFixedLength();
        account.StoreAsName(a => a.Type, nameof(Account.Type));
        account.StoreAsName(a => a.Class, nameof(Account.Class));
        account.StoreAsName(a => a.TrackedBy, nameof(Account.TrackedBy));
    }
}

internal sealed class CategoryTable : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> category)
    {
        category.ToTable("Categories", table =>
        {
            table.HasCheckConstraint("CK_Categories_FixedIsExpense", "NOT \"IsFixed\" OR \"Kind\" = 'Expense'");
            table.HasCheckConstraint("CK_Categories_BuiltInKinds", "CASE WHEN \"Role\" IS NULL THEN \"Kind\" <> 'Equity' ELSE \"Kind\" IN ('Transfer', 'Equity') END");
        });
        category.ConfigureRecord();
        category.Property(c => c.Name).HasMaxLength(Names.MaxLength);
        category.Property(c => c.Icon).HasMaxLength(40);
        category.StoreAsName(c => c.Kind, nameof(Category.Kind));
        category.StoreAsName(c => c.Role, nameof(Category.Role));
        category.HasIndex(c => c.Role).IsUnique().HasFilter("\"Role\" IS NOT NULL");
        category.HasOne<Category>().WithMany().HasForeignKey(c => c.MergedIntoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PayeeTable : IEntityTypeConfiguration<Payee>
{
    public void Configure(EntityTypeBuilder<Payee> payee)
    {
        payee.ToTable("Payees");
        payee.ConfigureRecord();
        payee.Property(p => p.Name).HasMaxLength(Names.MaxLength);
        payee.HasOne<Category>().WithMany().HasForeignKey(p => p.DefaultCategoryId).OnDelete(DeleteBehavior.Restrict);
        payee.HasOne<Account>().WithMany().HasForeignKey(p => p.TransferAccountId).OnDelete(DeleteBehavior.Restrict);
        payee.HasOne<Payee>().WithMany().HasForeignKey(p => p.MergedIntoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PayeeBankNameTable : IEntityTypeConfiguration<PayeeBankName>
{
    public void Configure(EntityTypeBuilder<PayeeBankName> bankName)
    {
        bankName.ToTable("PayeeBankNames");
        bankName.ConfigureRecord();
        bankName.Property(b => b.Name).HasMaxLength(PayeeBankName.MaxLength);
        bankName.HasOne<Payee>().WithMany().HasForeignKey(b => b.PayeeId).OnDelete(DeleteBehavior.Restrict);
        bankName.HasIndex(b => b.Name).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
        bankName.HasIndex(b => b.PayeeId);
    }
}

// Lines adding up to the amount and transfer legs cancelling out are checked by deferred triggers added in the migration

internal sealed class TransactionTable : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> transaction)
    {
        transaction.ToTable("Transactions", table =>
        {
            table.HasCheckConstraint("CK_Transactions_AmountInCents", "\"Amount\" = round(\"Amount\", 2)");
            table.HasCheckConstraint("CK_Transactions_OriginalAmount", "(\"OriginalAmount\" IS NULL) = (\"OriginalCurrency\" IS NULL)");
            table.HasCheckConstraint("CK_Transactions_OriginalCurrency", "\"OriginalCurrency\" ~ '^[A-Z]{3}$'");
            table.HasCheckConstraint("CK_Transactions_Transfer", "(\"TransferGroupId\" IS NULL) = (\"TransferAccountId\" IS NULL)");
            table.HasCheckConstraint("CK_Transactions_TransferToAnotherAccount", "\"TransferAccountId\" <> \"AccountId\"");
            table.HasCheckConstraint("CK_Transactions_TransferHasNoPayee", "\"TransferGroupId\" IS NULL OR \"PayeeId\" IS NULL");
            table.HasCheckConstraint("CK_Transactions_TransferNotIgnored", "\"TransferGroupId\" IS NULL OR \"Ignored\" = 'None'");
        });
        transaction.ConfigureRecord();
        transaction.Property(t => t.Amount).HasPrecision(19, 4);
        transaction.Property(t => t.IsWaiting).HasDefaultValue(false);
        transaction.Property(t => t.FromBank).HasDefaultValue(false);
        transaction.Property(t => t.IsPending).HasDefaultValue(false);
        transaction.StoreAsName(t => t.Review, nameof(Transaction.Review));
        transaction.StoreAsName(t => t.Ignored, nameof(Transaction.Ignored));
        transaction.Property(t => t.BankName).HasMaxLength(PayeeBankName.MaxLength);
        transaction.Property(t => t.OriginalAmount).HasPrecision(19, 4);
        transaction.Property(t => t.OriginalCurrency).HasMaxLength(3).IsFixedLength();
        transaction.Property(t => t.Notes).HasMaxLength(Transaction.MaxNotesLength);
        transaction.HasOne<Account>().WithMany().HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Restrict);
        transaction.HasOne<Account>().WithMany().HasForeignKey(t => t.TransferAccountId).OnDelete(DeleteBehavior.Restrict);
        transaction.HasOne<Payee>().WithMany().HasForeignKey(t => t.PayeeId).OnDelete(DeleteBehavior.Restrict);
        transaction.HasMany(t => t.AllLines).WithOne().HasForeignKey(l => l.TransactionId).OnDelete(DeleteBehavior.Restrict);
        transaction.Navigation(t => t.AllLines).HasField("_lines");
        transaction.HasIndex(t => new { t.Date, t.DayOrder });
        transaction.HasIndex(t => new { t.AccountId, t.Date });
        transaction.HasIndex(t => t.TransferGroupId);
        transaction.Ignore(t => t.Lines);
        transaction.Ignore(t => t.IsTransfer);
        transaction.Ignore(t => t.IsSynced);
        transaction.Ignore(t => t.NeedsReview);
    }
}

internal sealed class TagTable : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> tag)
    {
        tag.ToTable("Tags", table => table.HasCheckConstraint("CK_Tags_Color", $"\"Color\" BETWEEN 1 AND {Tag.Colors}"));
        tag.ConfigureRecord();
        tag.Property(t => t.Name).HasMaxLength(Tag.MaxNameLength);
    }
}

internal sealed class CategorizationRuleTable : IEntityTypeConfiguration<CategorizationRule>
{
    public void Configure(EntityTypeBuilder<CategorizationRule> rule)
    {
        rule.ToTable("CategorizationRules", table =>
        {
            table.HasCheckConstraint("CK_CategorizationRules_Amount", "\"Amount\" >= 0 AND \"Amount\" = round(\"Amount\", 2)");
            table.HasCheckConstraint("CK_CategorizationRules_AmountTo", "(\"AmountMatch\" = 'Between') = (\"AmountTo\" IS NOT NULL) AND \"AmountTo\" >= \"Amount\" AND \"AmountTo\" = round(\"AmountTo\", 2)");
            table.HasCheckConstraint("CK_CategorizationRules_NameOrAmount", "\"Keyword\" IS NOT NULL OR \"Amount\" IS NOT NULL");
            table.HasCheckConstraint("CK_CategorizationRules_SetsSomething", "\"CategoryId\" IS NOT NULL OR \"PayeeId\" IS NOT NULL OR \"Ignore\" <> 'None' OR cardinality(\"TagIds\") > 0");
        });
        rule.ConfigureRecord();
        rule.Property(r => r.Keyword).HasMaxLength(CategorizationRule.MaxKeywordLength);
        rule.Property(r => r.Amount).HasPrecision(19, 4);
        rule.Property(r => r.AmountTo).HasPrecision(19, 4);
        rule.Property(r => r.TagIds).HasDefaultValueSql("'{}'");
        rule.StoreAsName(r => r.NameMatch, nameof(CategorizationRule.NameMatch));
        rule.StoreAsName(r => r.AmountMatch, nameof(CategorizationRule.AmountMatch));
        rule.StoreAsName(r => r.Direction, nameof(CategorizationRule.Direction));
        rule.StoreAsName(r => r.Ignore, nameof(CategorizationRule.Ignore));
        rule.HasOne<Account>().WithMany().HasForeignKey(r => r.AccountId).OnDelete(DeleteBehavior.Restrict);
        rule.HasOne<Category>().WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
        rule.HasOne<Payee>().WithMany().HasForeignKey(r => r.PayeeId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TransactionLineTable : IEntityTypeConfiguration<TransactionLine>
{
    public void Configure(EntityTypeBuilder<TransactionLine> line)
    {
        line.ToTable("TransactionLines", table =>
            table.HasCheckConstraint("CK_TransactionLines_AmountInCents", "\"Amount\" = round(\"Amount\", 2)"));
        line.ConfigureRecord();
        line.Property(l => l.Amount).HasPrecision(19, 4);
        line.Property(l => l.TagIds).HasDefaultValueSql("'{}'");
        line.HasOne<Category>().WithMany().HasForeignKey(l => l.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
