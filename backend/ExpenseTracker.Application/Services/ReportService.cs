using System.Globalization;
using System.Text;
using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Application.Services;

/// <summary>An organization's reports, all as tables, and the file for accounting software.</summary>
public sealed class ReportService(IBillRepository bills, IStore<Project> projects, IStore<CashMovement> movements, IStore<CashAdvance> advances, RecordListService lists, OrganizationRecords records, ITodayProvider today)
{
    /// <summary>The parts of which one has to be on for each report; none means every organization has it.</summary>
    private static readonly Dictionary<string, OrganizationPart> Needs = new()
    {
        ["member"] = OrganizationPart.None,
        ["project"] = OrganizationPart.Projects,
        ["tax"] = OrganizationPart.TaxAndSuppliers,
        ["supplier"] = OrganizationPart.TaxAndSuppliers | OrganizationPart.SupplierBills,
        ["unpaid"] = OrganizationPart.SupplierBills,
        ["account"] = OrganizationPart.AccountCodes,
        ["accounting"] = OrganizationPart.AccountCodes,
    };

    /// <summary>The reports that can be opened now.</summary>
    public async Task<IReadOnlyList<string>> KindsAsync(CancellationToken ct)
    {
        var on = await records.ShownAsync(ct);
        return Needs.Where(n => n.Value == OrganizationPart.None || (n.Value & on) != 0).Select(n => n.Key).ToList();
    }

    /// <summary>Builds a report; null when it is not available.</summary>
    public async Task<ReportDto?> GetAsync(string kind, DateOnly? from, DateOnly? to, string? shop, CancellationToken ct)
    {
        if (!(await KindsAsync(ct)).Contains(kind)) return null;
        var all = await bills.GetAllAsync(ct);
        bool InPeriod(DateOnly date) => (from is null || date >= from) && (to is null || date <= to);
        var shown = all.Where(b => InPeriod(b.Date)).ToList();
        switch (kind)
        {
            case "member":
                return Spending("Spending by member", "Paid by", shown.GroupBy(b => b.PaidBy ?? "Not recorded"));
            case "project":
                var names = (await projects.ListAsync(ct)).ToDictionary(p => p.Id, p => p.Name);
                return Spending("Spending by project", "Project", shown.GroupBy(b => b.ProjectId is { } id ? names[id] : "No project"));
            case "tax":
                return Table("Tax by month", [new("Month"), new("Bills"), new("Without tax", true), new("Tax", true), new("Total", true)],
                    shown.GroupBy(b => b.Date.ToString("yyyy-MM")).OrderBy(g => g.Key).Select(g => new object?[] { g.Key, g.Count(), g.Sum(b => b.Amount - (b.Tax ?? 0)), g.Sum(b => b.Tax ?? 0), g.Sum(b => b.Amount) }));
            case "unpaid":
                string[] ages = ["notDue", "to30", "to60", "older"];
                return Table($"Unpaid bills on {today.Today:yyyy-MM-dd}", [new("Supplier"), new("Not due yet", true), new("Up to 30 days", true), new("31 to 60 days", true), new("Older", true), new("Total", true)],
                    all.Where(b => b.Unpaid > 0).GroupBy(b => b.Merchant).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(g => (object?[])[g.Key, .. ages.Select(a => (object?)g.Where(b => SupplierBillService.Age(b.DueOn!.Value, today.Today) == a).Sum(b => b.Unpaid)), g.Sum(b => b.Unpaid)]));
            case "supplier":
                return Statement(all.Where(b => b.Merchant == shop).ToList(), shop, from, to);
            case "account":
                var (codes, _) = await AccountsAsync(ct);
                return Table("Spending by account", [new("Code"), new("Category"), new("Amount", true)],
                    shown.SelectMany(b => b.AmountByCategory().Select(c => (Code: b.AccountCode ?? codes.GetValueOrDefault(c.Category), c.Category, c.Amount)))
                        .GroupBy(x => (x.Code, x.Category)).OrderBy(g => g.Key.Code ?? "~").ThenBy(g => g.Key.Category).Select(g => new object?[] { g.Key.Code, g.Key.Category, g.Sum(x => x.Amount) }));
            default:
                var (byCategory, byKind) = await AccountsAsync(ct);
                var lines = Journal.Build(all, await movements.ListAsync(ct), await advances.ListAsync(ct)).Where(l => InPeriod(l.Date));
                return Table("Accounting entries", [new("Date"), new("Entry"), new("Reference"), new("Account code"), new("Account"), new("Debit", true), new("Credit", true), new("Description")],
                    lines.Select(l => new object?[]
                    {
                        Day(l.Date), l.Entry, l.Reference, l.Code ?? (l.Category is { } c ? byCategory.GetValueOrDefault(c) : byKind.GetValueOrDefault(l.Kind!.Value)), l.Category ?? NameOf(l.Kind!.Value),
                        l.Amount > 0 ? l.Amount : 0m, l.Amount < 0 ? -l.Amount : 0m, l.Text,
                    }));
        }
    }

    /// <summary>The same report as a spreadsheet file.</summary>
    public async Task<string?> CsvAsync(string kind, DateOnly? from, DateOnly? to, string? shop, CancellationToken ct)
    {
        if (await GetAsync(kind, from, to, shop, ct) is not { } report) return null;
        var csv = new StringBuilder();
        Csv.Row(csv, report.Columns.Select(c => c.Name).ToArray());
        foreach (var row in report.Rows) Csv.Row(csv, row.Select(Text).ToArray());
        // Accounting software reads every row as an entry, so that file has no total.
        if (report.Total is not null && kind != "accounting") Csv.Row(csv, report.Total.Select(Text).ToArray());
        return csv.ToString();
    }

    private static ReportDto Spending(string title, string by, IEnumerable<IGrouping<string, Bill>> groups) =>
        Table(title, [new(by), new("Bills"), new("Amount", true)], groups.OrderByDescending(g => g.Sum(b => b.Amount)).Select(g => new object?[] { g.Key, g.Count(), g.Sum(b => b.Amount) }));

    // What a supplier billed and was paid, with what was still owed after each line.
    private static ReportDto Statement(List<Bill> bills, string? shop, DateOnly? from, DateOnly? to)
    {
        var lines = bills.SelectMany(b =>
        {
            var paid = b.Payments.Select(p => (p.Date, Order: 1, Text: p.Amount < 0 ? "Refund" : "Payment", b.BillNo, Billed: 0m, Paid: p.Amount)).ToList();
            // A bill with nothing recorded about its payment was paid when it was entered.
            if (b.DueOn is null && b.Payments.Count == 0) paid.Add((b.Date, 1, "Payment", b.BillNo, 0m, b.Amount));
            return paid.Prepend((b.Date, Order: 0, Text: b.Refunded > 0 ? "Bill, after credits and refunds" : "Bill", b.BillNo, Billed: b.Amount, Paid: 0m));
        }).OrderBy(l => l.Date).ThenBy(l => l.Order).ToList();
        var balance = lines.Where(l => l.Date < from).Sum(l => l.Billed - l.Paid);
        var rows = new List<object?[]>();
        if (from is not null) rows.Add([Day(from.Value), "Owed before", null, 0m, 0m, balance]);
        foreach (var l in lines.Where(l => (from is null || l.Date >= from) && (to is null || l.Date <= to))) rows.Add([Day(l.Date), l.Text, l.BillNo, l.Billed, l.Paid, balance += l.Billed - l.Paid]);
        ReportColumnDto[] columns = [new("Date"), new("What"), new("Bill no."), new("Billed", true), new("Paid", true), new("Owed", true)];
        return new($"Statement: {shop}", columns, rows, ["Total", null, null, rows.Sum(r => (decimal)r[3]!), rows.Sum(r => (decimal)r[4]!), balance]);
    }

    private static ReportDto Table(string title, ReportColumnDto[] columns, IEnumerable<object?[]> rows)
    {
        var all = rows.ToList();
        return new(title, columns, all, [.. columns.Select((c, i) => c.IsMoney ? (object?)all.Sum(r => (decimal)r[i]!) : i == 0 ? "Total" : null)]);
    }

    private async Task<(Dictionary<string, string> Categories, Dictionary<AccountKind, string> Kinds)> AccountsAsync(CancellationToken ct)
    {
        var known = (await lists.AccountsAsync(ct)).Where(a => a.Code is not null).ToList();
        return (known.Where(a => a.Category is not null).ToDictionary(a => a.Category!, a => a.Code!), known.Where(a => a.Kind is not null).ToDictionary(a => a.Kind!.Value, a => a.Code!));
    }

    private static string NameOf(AccountKind kind) => kind switch
    {
        AccountKind.Bank => "Bank or card",
        AccountKind.PettyCash => "Petty cash",
        AccountKind.OwedToMembers => "Owed to members",
        AccountKind.OwedToSuppliers => "Owed to suppliers",
        AccountKind.Tax => "Tax",
        AccountKind.Advances => "Advances",
        AccountKind.CashDifferences => "Cash differences",
        _ => "Not recorded",
    };

    private static string Text(object? cell) => cell switch { null => "", decimal d => Csv.Number(d), IFormattable f => f.ToString(null, CultureInfo.InvariantCulture), _ => cell.ToString()! };

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd");
}
