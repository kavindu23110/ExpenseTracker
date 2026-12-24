namespace ExpenseTracker.Domain.Bills;

/// <summary>Specification for the dashboard filters, excluding the category chip.</summary>
/// <param name="PaidFrom">A place money came from, or "none" for not recorded.</param>
/// <param name="Status">counted, waiting, rejected, unpaid or overdue.</param>
public sealed record BillFilter(string? Query, BillPeriod Period, string? Shop, string? Lang, bool? Scanned, string? PaidFrom = null, string? Status = null, int? ProjectId = null, string? EnteredBy = null, DateOnly? Today = null)
{
    /// <summary>True when the bill passes every active filter.</summary>
    public bool Matches(Bill b)
    {
        if (!Period.Contains(b.Date)) return false;
        if (!string.IsNullOrEmpty(Shop) && b.Merchant != Shop) return false;
        if (!string.IsNullOrEmpty(Lang) && b.Lang != Lang) return false;
        if (Scanned is not null && b.Scanned != Scanned) return false;
        if (!string.IsNullOrEmpty(PaidFrom) && !(PaidFrom == "none" ? b.Payments.Count == 0 : b.Payments.Any(p => string.Equals(p.From.ToString(), PaidFrom, StringComparison.OrdinalIgnoreCase)))) return false;
        if (!string.IsNullOrEmpty(Status) && !(Status switch { "unpaid" => b.Unpaid > 0, "overdue" => b.Unpaid > 0 && b.DueOn < Today, _ => string.Equals(b.Status.ToString(), Status, StringComparison.OrdinalIgnoreCase) })) return false;
        if (ProjectId is not null && b.ProjectId != ProjectId) return false;
        if (!string.IsNullOrEmpty(EnteredBy) && !string.Equals(b.EnteredBy, EnteredBy, StringComparison.OrdinalIgnoreCase)) return false;
        return string.IsNullOrWhiteSpace(Query) || MatchesQuery(b, Query.Trim());
    }

    private static bool MatchesQuery(Bill b, string q)
    {
        var parts = new[] { b.Merchant, b.OriginalMerchant, b.MerchantSi, b.BillNo, b.Category, b.Recipient, b.Note }.Concat(b.Items.SelectMany(i => new[] { i.Name, i.NameSi }));
        return parts.Any(p => p is not null && p.Contains(q, StringComparison.OrdinalIgnoreCase));
    }
}
