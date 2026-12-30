using FinanceTracker.Api.Modules.Ingestion.Domain;
using FinanceTracker.Api.Modules.Ledger.Domain;
using FinanceTracker.Api.Modules.Ledger.Public;

namespace FinanceTracker.Tests.Ingestion;

public class MatchingTests
{
    private static readonly Guid Food = Guid.NewGuid();
    private static readonly Guid Fun = Guid.NewGuid();
    private static readonly Guid Pay = Guid.NewGuid();

    private static readonly List<InboxCategory> Categories = [new(Food, "Dining Out", false), new(Fun, "Fun", false), new(Pay, "Salary", true)];

    private static InboxPayee Payee(string name, Guid? usual = null, params string[] bankNames) =>
        new(Guid.NewGuid(), name, usual, bankNames);

    private static readonly Guid Checking = Guid.NewGuid();
    private static readonly Guid Robinhood = Guid.NewGuid();

    private static Suggestion Suggest(string cleaned, string? bank = null, params InboxPayee[] payees) =>
        Matching.Suggest(cleaned, bank, payees, Categories, Checking, new HashSet<Guid> { Checking, Robinhood });

    [Fact]
    public void R42_A_payees_usual_transfer_account_is_suggested_when_it_is_active_and_another_account()
    {
        var usual = new InboxPayee(Guid.NewGuid(), "Robinhood", null, ["ROBINHOOD DEBITS"], Robinhood);
        var own = new InboxPayee(Guid.NewGuid(), "Self", null, ["SELF"], Checking);
        var gone = new InboxPayee(Guid.NewGuid(), "Old", null, ["OLD"], Guid.NewGuid());

        var s = Suggest("ROBINHOOD DEBITS", null, usual);
        Assert.Equal((Robinhood, null, SuggestionReason.UsualForPayee, InboxSection.LooksRight), (s.TransferAccountId, s.CategoryId, s.Reason, s.Section));
        Assert.Null(Suggest("SELF PAYMENT", null, own).TransferAccountId);
        Assert.Equal((null, SuggestionReason.None), (Suggest("OLD THING", null, gone).TransferAccountId, Suggest("OLD THING", null, gone).Reason));
        Assert.Equal(InboxSection.NeedsYou, Suggest("ROBINHOOD DEBITS 2", null, new InboxPayee(Guid.NewGuid(), "Robinhood", null, [], Robinhood)).Section);
    }

    [Theory]
    [InlineData("AMZN MKTP US*7Q1", "AMZN MKTP US")]
    [InlineData("UBER *TRIP HELP.UBER.COM", "UBER")]
    [InlineData("CHIPOTLE SF", "CHIPOTLE SF")]
    [InlineData("BLUE BOTTLE COFFEE", "BLUE BOTTLE COFFEE")]
    [InlineData("SHOP  A1  STORE", "SHOP STORE")]
    [InlineData("*ONLY AFTER", "ONLY AFTER")]
    [InlineData("STORE 42", "STORE")]
    [InlineData("1234 5678", "1234 5678")]
    public void R40_The_bank_name_is_the_part_before_a_star_without_words_holding_digits(string cleaned, string expected) =>
        Assert.Equal(expected, Descriptions.BankName(cleaned));

    [Fact]
    public void R40_The_bank_name_has_at_most_100_characters()
    {
        var long_ = string.Join(' ', Enumerable.Repeat("WORD", 40));
        Assert.Equal(99, Descriptions.BankName(long_).Length);
    }

    [Fact]
    public void R40_A_bank_name_found_in_the_text_on_word_boundaries_makes_the_payee_sure()
    {
        var uber = Payee("Uber", null, "UBER");
        var eats = Payee("Uber Eats", null, "UBER EATS");

        var trip = Suggest("UBER TRIP HELP.UBER.COM", null, uber, eats);
        Assert.Equal((uber.Id, true, false), (trip.PayeeId, trip.IsSure, trip.IsNewPayee));

        Assert.Equal(eats.Id, Suggest("UBER EATS HELP", null, uber, eats).PayeeId);
        Assert.True(Suggest("UBER EATS HELP", null, uber, eats).IsSure);
        Assert.False(Suggest("UBEREATS HELP", null, uber).IsSure);
        Assert.Equal(uber.Id, Suggest("UBEREATS HELP", null, uber).PayeeId);
    }

    [Fact]
    public void R40_Without_a_bank_name_a_payee_whose_name_starts_the_text_is_guessed_and_the_longest_wins()
    {
        var joes = Payee("Trader Joe's");
        var trader = Payee("Trader");
        var short_ = Payee("Joe");

        var guess = Suggest("TRADER JOSE SF", null, trader, joes, short_);
        Assert.Equal((trader.Id, false, false), (guess.PayeeId, guess.IsSure, guess.IsNewPayee));
        var longer = Suggest("TRADER JOES SF", null, trader, joes, short_);
        Assert.Equal(joes.Id, longer.PayeeId);
        Assert.False(longer.IsSure);
        Assert.True(Suggest("JOE S DELI", null, short_).IsNewPayee);
    }

    [Fact]
    public void R40_Without_any_match_the_payee_is_new_with_a_title_case_name_and_no_id()
    {
        var s = Suggest("FARMERS MKT FERRY BLDG", null, Payee("Shell"));

        Assert.Equal((null, "Farmers Mkt Ferry Bldg", true, false), (s.PayeeId, s.PayeeName, s.IsNewPayee, s.IsSure));
        Assert.Equal("Amzn Mktp Us", Suggest("AMZN MKTP US*7Q1").PayeeName);
        Assert.Equal(60, Suggest(string.Join(' ', Enumerable.Repeat("ABCDEFGH", 12))).PayeeName.Length);
    }

    [Fact]
    public void R16_The_category_is_the_payees_usual_one_then_the_banks_then_none()
    {
        var usual = Payee("Chipotle", Food, "CHIPOTLE");
        var plain = Payee("Cinema", null, "CINEMA");

        var fromPayee = Suggest("CHIPOTLE SF", "Fun", usual);
        Assert.Equal((Food, SuggestionReason.UsualForPayee), (fromPayee.CategoryId, fromPayee.Reason));
        var fromBank = Suggest("CINEMA 5", "  dining OUT ", plain);
        Assert.Equal((Food, SuggestionReason.FromBank), (fromBank.CategoryId, fromBank.Reason));
        var none = Suggest("CINEMA 5", "Entertainment", plain);
        Assert.Equal((null, SuggestionReason.None), (none.CategoryId, none.Reason));
    }

    [Fact]
    public void R16_A_rule_comes_before_the_payees_usual_category_and_the_banks()
    {
        var usual = Payee("Chipotle", Food, "CHIPOTLE");
        var saved = CategorizationRule.Create(Guid.NewGuid());
        saved.SetConditions("chipotle", null, null, null);
        var rules = new RuleBook([(saved, Fun, null, [])]);

        var (guess, rule) = Matching.WithRules(Suggest("CHIPOTLE SF", "Dining Out", usual), rules, "CHIPOTLE SF", -5m, Guid.NewGuid(), new(2027, 1, 5), [usual], Categories);

        Assert.Equal((Fun, SuggestionReason.Rule, InboxSection.LooksRight), (guess.CategoryId, guess.Reason, guess.Section));
        Assert.Equal(Fun, rule.CategoryId);
    }

    [Fact]
    public void R16_A_usual_category_that_is_not_active_is_skipped_and_the_bank_category_is_not_a_manual_choice()
    {
        var archived = Payee("Chipotle", Guid.NewGuid(), "CHIPOTLE");

        var s = Suggest("CHIPOTLE SF", "Fun", archived);

        Assert.Equal((Fun, SuggestionReason.FromBank), (s.CategoryId, s.Reason));
        Assert.Equal(SuggestionReason.None, Suggest("CHIPOTLE SF", null, archived).Reason);
    }

    [Fact]
    public void R40_A_new_payee_without_a_category_says_so_and_with_a_bank_category_uses_it()
    {
        Assert.Equal((SuggestionReason.NewPayee, null), (Suggest("CORNER DELI").Reason, Suggest("CORNER DELI").CategoryId));
        var s = Suggest("CORNER DELI", "salary");
        Assert.Equal((SuggestionReason.FromBank, Pay), (s.Reason, s.CategoryId));
        Assert.Equal(SuggestionReason.NewPayee, Suggest("CORNER DELI", "").Reason);
    }

    [Fact]
    public void R40_Only_a_sure_payee_with_its_usual_category_looks_right()
    {
        var usual = Payee("Chipotle", Food, "CHIPOTLE");
        var guessed = Payee("Cinema", Fun);
        var noCategory = Payee("Shell", null, "SHELL");

        Assert.Equal(InboxSection.LooksRight, Suggest("CHIPOTLE SF", null, usual).Section);
        Assert.Equal(InboxSection.NeedsYou, Suggest("CINEMA 5", null, guessed).Section);
        Assert.Equal(InboxSection.NeedsYou, Suggest("SHELL 12", "Fun", noCategory).Section);
        Assert.Equal(InboxSection.NeedsYou, Suggest("NEW PLACE", "Fun").Section);
    }
}
