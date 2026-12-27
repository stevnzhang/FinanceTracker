using FinanceTracker.Api.Modules.Ingestion.Domain;

namespace FinanceTracker.Tests.Ingestion;

public class ImportParsingTests
{
    // Made-up rows in the layout of a Chase card file
    private const string CardFile =
        "Transaction Date,Post Date,Description,Category,Type,Amount,Memo\r\n" +
        "01/28/2026,01/29/2026,TRADER JOE S #552 SF,Groceries,Sale,-45.2,\r\n" +
        "1/9/2026,1/10/2026,SQ *BLUE BOTTLE COFFEE 0423,Food & Drink,Sale,-6.5,\r\n" +
        "1/5/2026,1/6/2026,\"AMAZON, MKTP US\",Shopping,Sale,-24.1\r\n" +
        "1/2/2026,1/3/2026,PAYMENT THANK YOU,,Payment,185.1,,extra\r\n";

    // Made-up rows in the layout of a Chase checking file
    private const string CheckingFile =
        "Details,Posting Date,Description,Amount,Type,Balance,Check or Slip #\r\n" +
        "DEBIT,1/15/2026,\"SP SMOKE SHOP 5741\",-185.1,DEBIT_CARD,4814.9,\r\n" +
        "CREDIT,1/14/2026,ACME CORP PAYROLL PPD ID: 9000000001,3000,ACH_CREDIT,5000,\r\n" +
        "DEBIT,1/12/2026,CHECK 1042,-60,CHECK_PAID,2000\r\n";

    private const string DebitCreditFile =
        "Posting Date,Description,Debit,Credit,Balance\n" +
        "2026-01-02,RENT,1200.00,,800.00\n" +
        "2026-01-03,REFUND,,15.5,815.50\n";

    private static ColumnMapping Mapping(params ColumnRole[] roles) => new(roles, false, DateLayouts.MonthFirst);

    [Fact]
    public void Chase_card_columns_are_guessed_with_the_bank_category()
    {
        var mapping = ColumnGuess.Guess(CsvReader.Read(CardFile));

        Assert.Equal(
            [ColumnRole.Date, ColumnRole.Ignore, ColumnRole.Description, ColumnRole.Category, ColumnRole.Ignore, ColumnRole.Amount, ColumnRole.Ignore],
            mapping.Roles);
        Assert.False(mapping.PurchasesPositive);
        Assert.Equal("M/d/yyyy", mapping.DateLayout);
        Assert.True(mapping.IsComplete);
    }

    [Fact]
    public void Chase_checking_columns_are_guessed_and_Details_is_ignored()
    {
        var mapping = ColumnGuess.Guess(CsvReader.Read(CheckingFile));

        Assert.Equal(
            [ColumnRole.Ignore, ColumnRole.Date, ColumnRole.Description, ColumnRole.Amount, ColumnRole.Ignore, ColumnRole.Ignore, ColumnRole.Ignore],
            mapping.Roles);
        Assert.True(mapping.IsComplete);
    }

    [Fact]
    public void Debit_and_Credit_columns_are_ignored_by_the_guess()
    {
        var mapping = ColumnGuess.Guess(CsvReader.Read(DebitCreditFile));

        Assert.Equal(
            [ColumnRole.Date, ColumnRole.Description, ColumnRole.Ignore, ColumnRole.Ignore, ColumnRole.Ignore],
            mapping.Roles);
        Assert.Equal("yyyy-MM-dd", mapping.DateLayout);
        Assert.False(mapping.IsComplete);
    }

    [Fact]
    public void A_Category_header_is_guessed_as_Category_in_any_case()
    {
        var mapping = ColumnGuess.Guess(CsvReader.Read("Date, CATEGORY ,Description,Amount\n1/2/2026,Food,SHOP,-5\n"));

        Assert.Equal([ColumnRole.Date, ColumnRole.Category, ColumnRole.Description, ColumnRole.Amount], mapping.Roles);
        Assert.True(mapping.IsComplete);
    }

    [Fact]
    public void More_than_one_Category_column_makes_the_mapping_incomplete()
    {
        Assert.False(Mapping(ColumnRole.Date, ColumnRole.Description, ColumnRole.Amount, ColumnRole.Category, ColumnRole.Category).IsComplete);
        Assert.True(Mapping(ColumnRole.Date, ColumnRole.Description, ColumnRole.Amount, ColumnRole.Category).IsComplete);
    }

    [Fact]
    public void The_bank_category_is_read_trimmed_and_blank_means_none()
    {
        var table = CsvReader.Read(CardFile);
        var rows = RowReader.Read(table, ColumnGuess.Guess(table));

        Assert.Equal(["Groceries", "Food & Drink", "Shopping", null], rows.Select(r => r.BankCategory));
        var noCategory = CsvReader.Read(CheckingFile);
        Assert.All(RowReader.Read(noCategory, ColumnGuess.Guess(noCategory)), r => Assert.Null(r.BankCategory));
    }

    [Fact]
    public void R12_The_card_file_uses_the_transaction_date_not_the_post_date()
    {
        var table = CsvReader.Read(CardFile);
        var rows = RowReader.Read(table, ColumnGuess.Guess(table));

        Assert.Equal(new DateOnly(2026, 1, 28), rows[0].Date);
        Assert.Equal(new DateOnly(2026, 1, 9), rows[1].Date);
    }

    [Fact]
    public void Chase_files_with_a_field_more_or_fewer_are_read()
    {
        var card = CsvReader.Read(CardFile);
        var cardRows = RowReader.Read(card, ColumnGuess.Guess(card));
        var checking = CsvReader.Read(CheckingFile);
        var checkingRows = RowReader.Read(checking, ColumnGuess.Guess(checking));

        Assert.Equal([-45.2m, -6.5m, -24.1m, 185.1m], cardRows.Select(r => r.Amount));
        Assert.Equal("AMAZON, MKTP US", cardRows[2].Description);
        Assert.Equal([-185.1m, 3000m, -60m], checkingRows.Select(r => r.Amount));
        Assert.Equal([2, 3, 4], checkingRows.Select(r => r.Line));
    }

    [Theory]
    [InlineData("D&amp;PCAFE", "D&PCAFE", "D&PCAFE")]
    [InlineData("TRADER JOE&#39;S", "TRADER JOE'S", "TRADER JOE'S")]
    [InlineData("SQ *L?INDUSTRIE PIZZERIA", "SQ *L'INDUSTRIE PIZZERIA", "L'INDUSTRIE PIZZERIA")]
    [InlineData("SQ *CYBER CAFE ?", "SQ *CYBER CAFE", "CYBER CAFE")]
    [InlineData("A ? B", "A B", "A B")]
    [InlineData("WHO KNEW? BAR", "WHO KNEW? BAR", "WHO KNEW? BAR")]
    public void R40_Characters_the_bank_garbled_are_repaired(string sent, string description, string cleaned)
    {
        var table = CsvReader.Read($"Date,Description,Amount\n1/5/2026,{sent},-4.00\n");
        var row = RowReader.Read(table, ColumnGuess.Guess(table)).Single();

        Assert.Equal((description, cleaned), (row.Description, Descriptions.Clean(row.Description)));
        Assert.Contains(sent, row.Raw);
    }

    [Fact]
    public void Raw_keeps_the_row_as_received()
    {
        var table = CsvReader.Read(CardFile);
        var rows = RowReader.Read(table, ColumnGuess.Guess(table));

        Assert.Equal("1/5/2026,1/6/2026,\"AMAZON, MKTP US\",Shopping,Sale,-24.1", rows[2].Raw);
        Assert.Equal("1/2/2026,1/3/2026,PAYMENT THANK YOU,,Payment,185.1,,extra", rows[3].Raw);
    }

    [Fact]
    public void R03_Amount_column_keeps_the_file_sign()
    {
        var table = CsvReader.Read("Date,Description,Amount\n1/2/2026,SHOP,-5.00\n1/3/2026,PAY,7.25\n");
        var rows = RowReader.Read(table, ColumnGuess.Guess(table));

        Assert.Equal([-5.00m, 7.25m], rows.Select(r => r.Amount));
    }

    [Fact]
    public void R03_Purchases_positive_flips_the_sign()
    {
        var table = CsvReader.Read("Date,Description,Amount\n1/2/2026,SHOP,5.00\n1/3/2026,PAYMENT,-7.25\n");
        var mapping = ColumnGuess.Guess(table) with { PurchasesPositive = true };
        var rows = RowReader.Read(table, mapping);

        Assert.Equal([-5.00m, 7.25m], rows.Select(r => r.Amount));
    }

    [Fact]
    public void R03_Money_out_column_becomes_negative_and_money_in_positive()
    {
        var table = CsvReader.Read(DebitCreditFile);
        var rows = RowReader.Read(table, Mapping(ColumnRole.Date, ColumnRole.Description, ColumnRole.MoneyOut, ColumnRole.MoneyIn, ColumnRole.Ignore) with { DateLayout = "yyyy-MM-dd" });

        Assert.Equal([-1200.00m, 15.5m], rows.Select(r => r.Amount));
    }

    [Fact]
    public void R03_Money_out_written_with_a_minus_is_still_negative()
    {
        var table = CsvReader.Read("Date,Description,Debit,Credit\n1/2/2026,RENT,-1200.00,\n");
        var rows = RowReader.Read(table, Mapping(ColumnRole.Date, ColumnRole.Description, ColumnRole.MoneyOut, ColumnRole.MoneyIn));

        Assert.Equal(-1200.00m, rows[0].Amount);
    }

    [Fact]
    public void A_row_with_no_amount_names_its_line()
    {
        var table = CsvReader.Read("Date,Description,Amount\n1/2/2026,SHOP,\n");
        var e = Assert.Throws<ImportFileException>(() => RowReader.Read(table, ColumnGuess.Guess(table)));

        Assert.Contains("Line 2", e.Message);
    }

    [Fact]
    public void A_bad_date_or_amount_names_its_line()
    {
        var badDate = CsvReader.Read("Date,Description,Amount\n1/2/2026,A,1\nnot a date,B,1\n");
        var badAmount = CsvReader.Read("Date,Description,Amount\n1/2/2026,A,1\n1/3/2026,B,1.234\n");

        Assert.Contains("Line 3", Assert.Throws<ImportFileException>(() => RowReader.Read(badDate, ColumnGuess.Guess(badDate))).Message);
        Assert.Contains("Line 3", Assert.Throws<ImportFileException>(() => RowReader.Read(badAmount, ColumnGuess.Guess(badAmount))).Message);
    }

    [Fact]
    public void A_row_of_only_empty_fields_is_skipped()
    {
        var table = CsvReader.Read("Date,Description,Amount\n,,\n1/2/2026,A,1\n");

        Assert.Single(RowReader.Read(table, ColumnGuess.Guess(table)));
    }

    [Fact]
    public void An_incomplete_mapping_is_refused()
    {
        var table = CsvReader.Read(CardFile);
        var mapping = Mapping(ColumnRole.Date, ColumnRole.Ignore, ColumnRole.Description);

        Assert.False(mapping.IsComplete);
        Assert.Throws<ImportFileException>(() => RowReader.Read(table, mapping));
    }

    [Fact]
    public void A_role_picked_twice_makes_the_mapping_incomplete()
    {
        Assert.False(Mapping(ColumnRole.Date, ColumnRole.Date, ColumnRole.Description, ColumnRole.Amount).IsComplete);
        Assert.False(Mapping(ColumnRole.Date, ColumnRole.Description, ColumnRole.MoneyOut).IsComplete);
        Assert.False(Mapping(ColumnRole.Date, ColumnRole.Description, ColumnRole.Amount, ColumnRole.MoneyOut, ColumnRole.MoneyIn).IsComplete);
    }

    [Theory]
    [InlineData("1/2/2026", "M/d/yyyy", 2026, 1, 2)]
    [InlineData("01/02/2026", "M/d/yyyy", 2026, 1, 2)]
    [InlineData("12/31/2026", "M/d/yyyy", 2026, 12, 31)]
    [InlineData("2026-03-04", "yyyy-MM-dd", 2026, 3, 4)]
    [InlineData("31/12/2026", "d/M/yyyy", 2026, 12, 31)]
    public void Dates_are_read_in_each_layout(string text, string layout, int y, int m, int d) =>
        Assert.Equal(new DateOnly(y, m, d), DateLayouts.Parse(text, layout));

    [Fact]
    public void Layout_detection_prefers_month_first_and_falls_to_day_first_when_needed()
    {
        Assert.Equal("M/d/yyyy", DateLayouts.Detect(["1/2/2026", "3/4/2026"]));
        Assert.Equal("d/M/yyyy", DateLayouts.Detect(["1/2/2026", "31/3/2026"]));
        Assert.Equal("yyyy-MM-dd", DateLayouts.Detect(["2026-01-02"]));
        Assert.Equal("M/d/yyyy", DateLayouts.Detect([]));
    }

    [Fact]
    public void A_date_in_the_wrong_layout_is_an_error() =>
        Assert.Throws<ImportFileException>(() => DateLayouts.Parse("31/12/2026", "M/d/yyyy"));

    [Theory]
    [InlineData("-185.1", -185.1)]
    [InlineData("−185.10", -185.10)]
    [InlineData("(12.00)", -12.00)]
    [InlineData("$1,234.50", 1234.50)]
    [InlineData("-$5", -5)]
    [InlineData("$-12.50", -12.50)]
    [InlineData("+3000", 3000)]
    [InlineData("185.100", 185.1)]
    public void Amounts_are_read_in_common_formats(string text, double expected) =>
        Assert.Equal((decimal)expected, Amounts.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void A_blank_amount_is_null(string? text) => Assert.Null(Amounts.Parse(text));

    [Theory]
    [InlineData("1.234")]
    [InlineData("abc")]
    [InlineData("-")]
    public void A_bad_amount_is_an_error(string text) =>
        Assert.Throws<ImportFileException>(() => Amounts.Parse(text));

    [Fact]
    public void R40_Checkout_prefixes_and_store_numbers_are_removed()
    {
        Assert.Equal("BLUE BOTTLE COFFEE", Descriptions.Clean("SQ *BLUE BOTTLE COFFEE 0423"));
        Assert.Equal("SMOKE SHOP", Descriptions.Clean("SP SMOKE SHOP 5741"));
        Assert.Equal("CAFE", Descriptions.Clean("TST* CAFE"));
        Assert.Equal("CAFE", Descriptions.Clean("tst*cafe"));
        Assert.Equal("TRADER JOE S SF", Descriptions.Clean("TRADER JOE S #552 SF"));
        Assert.Equal("HARDWARE", Descriptions.Clean("Hardware 8830"));
    }

    [Fact]
    public void R40_Reference_tails_are_removed()
    {
        Assert.Equal("ACME CORP PAYROLL", Descriptions.Clean("ACME CORP PAYROLL PPD ID: 9000000001"));
        Assert.Equal("ONLINE TRANSFER", Descriptions.Clean("Online Transfer WEB ID: 123"));
        Assert.Equal("ZELLE PAYMENT FROM ALEX K", Descriptions.Clean("Zelle payment from Alex K transaction#: 99887766"));
    }

    [Theory]
    [InlineData("Online Transfer from SAV ...5139 transaction#: 99887766", "ONLINE TRANSFER FROM SAV ...5139")]
    [InlineData("Online Transfer to  SAV ...6978 transaction#: 99887766 08/18", "ONLINE TRANSFER TO SAV ...6978")]
    [InlineData("Payment to Chase card ending in 5500", "PAYMENT TO CHASE CARD ENDING IN 5500")]
    public void R40_An_accounts_last_4_digits_stay_so_two_accounts_are_two_payees(string description, string cleaned)
    {
        Assert.Equal(cleaned, Descriptions.Clean(description));
        Assert.Equal(cleaned, Descriptions.BankName(cleaned));
    }

    [Fact]
    public void R40_A_payment_to_a_phone_number_is_a_payee_of_its_own()
    {
        var cleaned = Descriptions.Clean("Zelle payment to  5550100123 99887766554");

        Assert.Equal("ZELLE PAYMENT TO 5550100123", cleaned);
        Assert.Equal(cleaned, Descriptions.LearnedName(cleaned));
        Assert.Equal("CAFE", Descriptions.Clean("CAFE 5550100123"));
    }

    [Theory]
    [InlineData("ZELLE PAYMENT TO")]
    [InlineData("ZELLE PAYMENT FROM")]
    public void R40_A_payment_naming_nobody_teaches_no_bank_name(string cleaned) =>
        Assert.Equal("", Descriptions.LearnedName(cleaned));

    [Theory]
    [InlineData("Blaze Pizza #31 Sig Pur 9906", "BLAZE PIZZA")]
    [InlineData("5 PURCHASE-SIG DENNY'S 366992", "DENNY'S")]
    [InlineData("SHELL OIL PIN PURCHASE", "SHELL OIL")]
    public void R40_How_the_card_was_used_is_not_part_of_the_name(string description, string name) =>
        Assert.Equal(name, Descriptions.BankName(Descriptions.Clean(description)));

    [Fact]
    public void R40_Extra_spaces_collapse_and_short_numbers_stay()
    {
        Assert.Equal("CAFE 22", Descriptions.Clean("  cafe    22  "));
        Assert.Equal("", Descriptions.Clean(null));
    }

    [Fact]
    public void R39_The_same_description_cleans_to_the_same_text()
    {
        // Pairs that differ only in store number, prefix, case or spacing
        Assert.Equal(Descriptions.Clean("TRADER JOE S #552 SF"), Descriptions.Clean("Trader Joe S  #552  SF"));
        Assert.Equal(Descriptions.Clean("BLUE BOTTLE COFFEE"), Descriptions.Clean("SQ *BLUE BOTTLE COFFEE 0423"));
        Assert.NotEqual(Descriptions.Clean("TRADER JOE S #552 SF"), Descriptions.Clean("FARMERS MKT"));
    }
}
