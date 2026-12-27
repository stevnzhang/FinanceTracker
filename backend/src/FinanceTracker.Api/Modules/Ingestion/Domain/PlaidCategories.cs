namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>Turns Plaid's categories into the names of yours; one you renamed or archived finds nothing and is left for review</summary>
public static class PlaidCategories
{
    /// <summary>May be money between your own accounts, so it waits until you say where it went</summary>
    public const string Transfer = "Transfer";

    private const string CardPayment = "Credit card payment";
    private const string InternalTransfer = "Internal transfer";

    // Money sent to people often comes labeled as a transfer between your own accounts
    private static readonly string[] PaymentApps = ["ZELLE", "QUICKPAY", "VENMO", "CASH APP", "CASHAPP", "PAYPAL", "APPLE CASH"];

    /// <summary>Your category's name for Plaid's detailed one, Transfer, or null when none fits; the text is what the bank and Plaid say it was</summary>
    public static string? NameFor(string? detailed, string text) => detailed switch
    {
        null => null,
        "TRANSFER_OUT_WITHDRAWAL" => "Cash spending",
        _ when detailed.StartsWith("TRANSFER_", StringComparison.Ordinal) && PaymentApps.Any(a => text.Contains(a, StringComparison.OrdinalIgnoreCase)) => Transfer,
        "TRANSFER_IN_ACCOUNT_TRANSFER" or "TRANSFER_IN_SAVINGS" or "TRANSFER_IN_INVESTMENT_AND_RETIREMENT_FUNDS"
            or "TRANSFER_OUT_ACCOUNT_TRANSFER" or "TRANSFER_OUT_SAVINGS" or "TRANSFER_OUT_INVESTMENT_AND_RETIREMENT_FUNDS" => InternalTransfer,
        "INCOME_SALARY" or "INCOME_WAGES" or "INCOME_MILITARY" => "Paycheck",
        "INCOME_INTEREST_EARNED" => "Interest",
        // Plaid files some card autopays under its vague "other" loan payment
        "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT" or "LOAN_PAYMENTS_OTHER_PAYMENT" => CardPayment,
        "FOOD_AND_DRINK_GROCERIES" => "Groceries",
        "ENTERTAINMENT_MUSIC_AND_AUDIO" or "ENTERTAINMENT_TV_AND_MOVIES" => "Subscriptions",
        "GENERAL_MERCHANDISE_GIFTS_AND_NOVELTIES" => "Gifts",
        "PERSONAL_CARE_GYMS_AND_FITNESS_CENTERS" => "Health",
        "GENERAL_SERVICES_AUTOMOTIVE" => "Transportation",
        "GENERAL_SERVICES_EDUCATION" => "Education",
        "GOVERNMENT_AND_NON_PROFIT_DONATIONS" => "Donations",
        "GOVERNMENT_AND_NON_PROFIT_TAX_PAYMENT" => "Taxes",
        "RENT_AND_UTILITIES_RENT" => "Rent",
        _ => Groups.FirstOrDefault(g => detailed.StartsWith(g.Prefix, StringComparison.Ordinal)).Name,
    };

    private static readonly (string Prefix, string Name)[] Groups =
    [
        ("INCOME_", "Other income"), ("TRANSFER_", Transfer), ("BANK_FEES_", "Fees & interest"), ("FOOD_AND_DRINK_", "Restaurants"),
        ("ENTERTAINMENT_", "Leisure"), ("GENERAL_MERCHANDISE_", "Shopping"), ("HOME_IMPROVEMENT_", "Home"), ("MEDICAL_", "Health"),
        ("PERSONAL_CARE_", "Personal care"), ("GENERAL_SERVICES_", "Misc"), ("TRANSPORTATION_", "Transportation"),
        ("TRAVEL_", "Travel"), ("RENT_AND_UTILITIES_", "Utilities"),
    ];
}
