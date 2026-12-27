using FinanceTracker.Api.Modules.Ledger.Public;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>Finds a card payment's two sides: the money leaving one account and the same amount arriving on a card</summary>
public static class CardPayments
{
    /// <summary>Each payment with its arrival, when neither could belong to another within the days a transfer may take</summary>
    public static List<(WaitingTransaction Payment, WaitingTransaction Arrival)> Pair(
        IReadOnlyList<WaitingTransaction> payments, IReadOnlyList<WaitingTransaction> arrivals)
    {
        var possible = payments.SelectMany(p => arrivals.Where(a => Fits(p, a)).Select(a => (Payment: p, Arrival: a))).ToList();
        return possible
            .Where(x => possible.Count(y => y.Payment.Id == x.Payment.Id) == 1 && possible.Count(y => y.Arrival.Id == x.Arrival.Id) == 1)
            .ToList();
    }

    private static bool Fits(WaitingTransaction payment, WaitingTransaction arrival) =>
        arrival.Amount == -payment.Amount
        && Math.Abs(arrival.Date.DayNumber - payment.Date.DayNumber) <= LedgerInbox.TransferWindowDays;
}
