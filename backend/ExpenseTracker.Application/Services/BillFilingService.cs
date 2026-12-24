using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Records;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Application.Services;

/// <inheritdoc />
public sealed class BillFilingService(IBillRepository bills, PantryService pantry, CategoryService categories, IStore<ItemCategoryRule> rules, IStore<AppUser> members, IStore<ShopAlias> shopAliases, OrganizationRecords records, PettyCashService cash, RecordListService lists, IStore<Project> projects, IStore<Account> accounts, CurrentOrganization organization, CurrentMember member, ApprovalNotices notices, TimeProvider clock, IOptions<BillOptions> options) : IBillFilingService
{
    /// <inheritdoc />
    public async Task<int> SaveAsync(SaveBillRequest r, UploadedFile? file, CancellationToken ct)
    {
        await categories.RequireAsync(r.Category, ct);
        await RequireItemCategoriesAsync(r.Items, ct);
        var saved = await bills.GetRecordsAsync(ct);
        r = r with { Merchant = ShopAlias.SavedSpelling(saved.Select(b => b.Merchant), r.Merchant) };
        var stored = file is null ? null : new BillFile(UploadGuard.Check(file, options.Value), file.Data);
        var content = new BillContent(
            r.Lang, r.Merchant, r.MerchantSi, r.Address, r.AddressSi, r.BillNo, ParseDate(r.Date), ParseTime(r.Time), r.Payment, r.PaymentSi, r.Paid,
            r.Items.Select(i => i.ToDomain()).ToList(), r.Charges.Select(c => c.ToDomain()).ToList());
        var bill = Bill.Create(content, r.Merchant, content.Date, r.Amount, r.Category, scanned: !r.Manual, file?.FileName ?? r.FileName, stored);
        bill.MergeShop(ShopAlias.Resolve(await shopAliases.ListAsync(ct), bill.Merchant));
        bill.SetPaidBy(await MemberNameAsync(r.PaidBy, ct));
        var extras = await ExtrasAsync(bill.Extras, r.Extra, ct);
        var source = records.Available && extras.DueOn is null ? await cash.ChooseAsync(r.PaidFrom, r.CashBoxId, r.AdvanceId, bill.PaidBy, null, ct) : null;
        Record(bill, extras, source, r.Recipient, r.Note, null, await LimitAsync(source, ct));
        if (saved.Any(bill.IsDuplicateOf)) throw new DomainException($"This bill is already saved: {bill.Merchant}, {bill.Date:yyyy-MM-dd}.");
        await cash.RequireCashAsync(bill, ct);
        await bills.AddAsync(bill, r.Category != r.SuggestedCategory ? r.Category : null, ct);
        await RememberAsync(r.Items, bill.Category, ct);
        await pantry.StockBillAsync(bill, ct);
        if (bill.Status == BillStatus.Waiting) notices.Waiting(organization.Info, bill.Id);
        return bill.Id;
    }

    /// <inheritdoc />
    public async Task<bool> EditAsync(int id, EditBillRequest r, CancellationToken ct)
    {
        var date = ParseDate(r.Date);
        await RequireItemCategoriesAsync(r.Items, ct);
        var paidBy = await MemberNameAsync(r.PaidBy, ct);
        var preview = await bills.FindAsync(id, ct);
        if (preview is null) return false;
        var known = await shopAliases.ListAsync(ct);
        var others = (await bills.GetRecordsAsync(ct)).Where(b => b.Id != id).ToList();
        if (r.Merchant != preview.Merchant) r = r with { Merchant = ShopAlias.SavedSpelling(others.Select(b => b.Merchant), r.Merchant) };
        void Change(Bill b)
        {
            b.Edit(r.Merchant, date, r.Amount, r.Items.Select(i => i.ToDomain()).ToList());
            b.MergeShop(ShopAlias.Resolve(known, b.Merchant));
        }
        var (before, status, paid) = (preview.Amount, preview.Status, preview.MainPayment);
        // Several payments are changed one by one, never from here.
        var extras = await ExtrasAsync(preview.Extras, r.Extra, ct);
        var source = !records.Available || extras.DueOn is not null ? null : paid is null && preview.Payments.Count > 0 ? preview.Payments[0].Source : await cash.ChooseAsync(r.PaidFrom, r.CashBoxId, r.AdvanceId, paidBy, paid, ct);
        var limit = await LimitAsync(source, ct);
        if (r.Amount != before || paid?.Source != source) await cash.RequireOpenAdvanceAsync(preview, ct);
        Change(preview);
        Record(preview, extras, source, r.Recipient, r.Note, before, limit);
        if (others.Any(b => b.IsDuplicateOf(preview))) throw new DomainException($"This would match a bill already saved: {preview.Merchant}, {preview.Date:yyyy-MM-dd}.");
        await cash.RequireCashAsync(preview, ct);
        var updated = await bills.UpdateAsync(id, b =>
        {
            Change(b);
            b.SetPaidBy(paidBy);
            Record(b, extras, source, r.Recipient, r.Note, before, limit);
        }, ct);
        if (updated && preview.Status == BillStatus.Waiting && status != BillStatus.Waiting) notices.Waiting(organization.Info, id);
        if (updated) await RememberAsync(r.Items, preview.Category, ct);
        return updated;
    }

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(int id, CancellationToken ct)
    {
        if (!records.Available) return await bills.RemoveAsync(id, ct);
        if (await bills.FindAsync(id, ct) is not { } bill) return false;
        await cash.RequireOpenAdvanceAsync(bill, ct);
        await cash.RequireCashAsync(bill, ct, deleting: true);
        return await bills.UpdateAsync(id, b => b.Delete(member.Name, clock.GetUtcNow()), ct);
    }

    /// <inheritdoc />
    public async Task<bool> RefundAsync(int id, RefundRequest r, CancellationToken ct)
    {
        if (await bills.FindAsync(id, ct) is not { } bill) return false;
        var date = ParseDate(r.Date) ?? throw new DomainException("Enter the date of the refund.");
        var to = await cash.ChooseRefundAsync(bill, r.To, r.CashBoxId, ct);
        return await bills.UpdateAsync(id, b => b.Refund(r.Amount, date, to), ct);
    }

    // A picked category is remembered for the item; setting a remembered item back to the bill's category forgets it.
    // A category that matches the bill teaches nothing, so it never creates or changes a rule.
    private async Task RememberAsync(IEnumerable<BillItemDto> items, string billCategory, CancellationToken ct)
    {
        var known = (await rules.ListAsync(ct)).ToDictionary(x => x.Key);
        foreach (var item in items.DistinctBy(i => ItemTotals.KeyOf(i.NameSi ?? i.Name)))
        {
            var key = ItemTotals.KeyOf(item.NameSi ?? item.Name);
            if (key.Length == 0) continue;
            var category = string.IsNullOrWhiteSpace(item.Category) ? null : item.Category.Trim();
            if (known.TryGetValue(key, out var rule))
            {
                if (category is null) { if (item.Remembered) rules.Remove(rule); }
                else if (category != billCategory) rule.ChangeTo(category);
            }
            else if (category is not null && category != billCategory) rules.Add(new ItemCategoryRule(key, category));
        }
        await rules.SaveAsync(ct);
    }

    private async Task<string?> MemberNameAsync(string? name, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var member = (await members.ListAsync(ct)).FirstOrDefault(m => string.Equals(m.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        return member?.Name ?? throw new DomainException($"{name} is not a household member.");
    }

    /// <inheritdoc />
    public async Task<string> ExportCsvAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        // Organizations get more columns, after the ones everyone has.
        var csv = new StringBuilder($"Date,Shop,Bill category,Item,Item category,Qty,Unit,Price,Amount,Paid by,Bill total{(records.Available ? ",Entered by,Paid from,Voucher,Recipient,Note,Bill no.,Tax,Project,Account code,Currency,Original amount,Rate,Due,Unpaid" : "")}\r\n");
        var all = (await bills.GetAllAsync(ct)).Where(b => (from is null || b.Date >= from) && (to is null || b.Date <= to)).OrderBy(b => b.Date).ThenBy(b => b.Id);
        var names = records.Available ? (await projects.ListAsync(ct)).ToDictionary(p => p.Id, p => p.Name) : [];
        var codes = records.Available ? (await accounts.ListAsync(ct)).Where(a => a.Category is not null).ToDictionary(a => a.Category!, a => a.Code) : [];
        foreach (var b in all)
        {
            var date = b.Date.ToString("yyyy-MM-dd");
            string[] more = records.Available ? [b.EnteredBy ?? "", PaidFromText(b), string.Join(" + ", b.Payments.Select(p => p.VoucherNo).OfType<int>()), b.Recipient ?? "", b.Note ?? "", b.BillNo ?? "", Number(b.Tax), b.ProjectId is { } project ? names[project] : "",
                b.AccountCode ?? codes.GetValueOrDefault(b.Category) ?? "", b.Currency ?? "", Number(b.ForeignAmount), Number(b.Rate), b.DueOn?.ToString("yyyy-MM-dd") ?? "", b.DueOn is null ? "" : Csv.Number(b.Unpaid)] : [];
            foreach (var i in b.Items)
                Csv.Row(csv, [date, b.Merchant, b.Category, i.NameSi is null ? i.Name : $"{i.Name} ({i.NameSi})", i.Category ?? b.Category, Csv.Number(i.Qty), i.Unit ?? "", Csv.Number(i.Price), Csv.Number(i.LineAmount), b.PaidBy ?? "", Csv.Number(b.Amount), .. more]);
            foreach (var c in b.Charges)
                Csv.Row(csv, [date, b.Merchant, b.Category, c.Label, b.Category, "", "", "", Csv.Number(c.Amount), b.PaidBy ?? "", Csv.Number(b.Amount), .. more]);
        }
        return csv.ToString();
        static string Number(decimal? value) => value is { } v ? Csv.Number(v) : "";
    }

    /// <summary>Where a bill's money came from, in words.</summary>
    public static string PaidFromText(Bill b) => string.Join(" + ", b.Payments.Select(p => p.From).Distinct().Select(f => f switch
    {
        PaidFrom.PettyCash => "Petty cash",
        PaidFrom.OwnMoney => "Own money",
        _ => "Bank or card",
    }));

    // Records where an organization's money came from, and whether the bill needs approval. Before is the amount of a saved bill.
    private void Record(Bill bill, BillExtras extras, PaymentSource? source, string? recipient, string? note, decimal? before, decimal? limit)
    {
        if (!records.Available) return;
        bill.SetExtras(extras);
        if (extras.DueOn is null && (bill.Payments.Count == 0 || bill.MainPayment is not null)) bill.SetPaidFrom(source);
        bill.Describe(recipient, note);
        if (before is null) bill.CheckLimit(limit, member.IsOwner);
        else bill.RecheckLimit(limit, member.IsOwner, before.Value);
    }

    // Takes what was sent for the parts that are on; the rest stays as it was.
    private async Task<BillExtras> ExtrasAsync(BillExtras now, BillExtrasDto? sent, CancellationToken ct)
    {
        if (!records.Available || sent is null) return now;
        var on = await records.PartsAsync(ct);
        now = now with { BillNo = sent.BillNo };
        if (on.HasFlag(OrganizationPart.SupplierBills)) now = now with { DueOn = ParseDate(sent.DueOn) };
        if (on.HasFlag(OrganizationPart.TaxAndSuppliers)) now = now with { Tax = sent.Tax };
        if (on.HasFlag(OrganizationPart.AccountCodes)) now = now with { AccountCode = sent.AccountCode };
        if (on.HasFlag(OrganizationPart.ForeignCurrency)) now = now with { Currency = sent.Currency, ForeignAmount = sent.ForeignAmount, Rate = sent.Rate };
        if (!on.HasFlag(OrganizationPart.Projects) || sent.ProjectId == now.ProjectId) return now;
        if (sent.ProjectId is { } id) await lists.RequireProjectAsync(id, ct);
        return now with { ProjectId = sent.ProjectId };
    }

    private async Task<decimal?> LimitAsync(PaymentSource? source, CancellationToken ct) => records.Available ? await cash.LimitAsync(source, ct) : null;

    private async Task RequireItemCategoriesAsync(IEnumerable<BillItemDto> items, CancellationToken ct)
    {
        foreach (var category in items.Select(i => i.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct())
            await categories.RequireAsync(category!.Trim(), ct);
    }

    /// <inheritdoc />
    public async Task<bool> ChangeCategoryAsync(int id, string? category, CancellationToken ct)
    {
        await categories.RequireAsync(category, ct);
        return await bills.ChangeCategoryAsync(id, category!, ct);
    }

    /// <inheritdoc />
    public async Task<BillDetailDto?> GetAsync(int id, CancellationToken ct)
    {
        var b = await bills.FindAsync(id, ct);
        if (b is null) return null;
        var file = b.HasFile ? await bills.FindFileAsync(id, ct) : null;
        return new BillDetailDto(
            b.Id, b.Lang, b.Merchant, b.MerchantSi, b.Address, b.BillNo, b.Category, b.Date.ToString("yyyy-MM-dd"), b.Time?.ToString("HH:mm"),
            b.Payment, b.Paid, b.Change, b.Subtotal, b.Amount, b.Saved, b.Scanned, b.FileName, file?.ContentType,
            b.Items.Select(BillItemDto.From).ToList(), b.Charges.Select(BillChargeDto.From).ToList(), b.PaidBy,
            records.Available ? BillRecordDto.From(b, BillReviewService.CanDecide(member, b), await cash.BoxNamesAsync(ct), await bills.GetAttachmentsAsync(ct)) : null);
    }

    /// <inheritdoc />
    public async Task<BillFile?> GetFileAsync(int id, CancellationToken ct) => await bills.FindAsync(id, ct) is { HasFile: true } ? await bills.FindFileAsync(id, ct) : null;

    private static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", out var d) ? d : throw new DomainException("Enter the date as YYYY-MM-DD.");
    }

    private static TimeOnly? ParseTime(string? value) => TimeOnly.TryParse(value, out var t) ? t : null;
}
