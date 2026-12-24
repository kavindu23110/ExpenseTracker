namespace ExpenseTracker.Domain.Bills;

/// <summary>A filed bill; the aggregate root for its items, charges and original file.</summary>
public sealed class Bill
{
    private readonly List<BillItem> _items = [];
    private readonly List<BillCharge> _charges = [];
    private readonly List<BillPayment> _payments = [];

    private Bill()
    {
        Lang = BillLanguage.English;
        Merchant = string.Empty;
        Category = BillCategory.Other;
    }

    public int Id { get; private set; }
    public string Lang { get; private set; }
    public string Merchant { get; private set; }
    public string? MerchantSi { get; private set; }

    /// <summary>The shop name before it was merged into another shop; null when it was not.</summary>
    public string? OriginalMerchant { get; private set; }

    public string? Address { get; private set; }
    public string? AddressSi { get; private set; }
    public string? BillNo { get; private set; }
    public string Category { get; private set; }
    public DateOnly Date { get; private set; }
    public TimeOnly? Time { get; private set; }
    public string? Payment { get; private set; }
    public string? PaymentSi { get; private set; }
    public decimal? Paid { get; private set; }
    public decimal Amount { get; private set; }
    public bool Scanned { get; private set; }
    public string? FileName { get; private set; }
    public bool HasFile { get; private set; }
    public BillFile? File { get; private set; }
    public IReadOnlyList<BillItem> Items => _items;
    public IReadOnlyList<BillCharge> Charges => _charges;

    /// <summary>Corrects the shop, date, total and items; charges stay as they are.</summary>
    public void Edit(string merchant, DateOnly? date, decimal amount, IReadOnlyCollection<BillItem> items)
    {
        if (string.IsNullOrWhiteSpace(merchant)) throw new DomainException("Enter the shop name.");
        if (date is null) throw new DomainException("Enter the bill date.");
        if (amount < 0) throw new DomainException("The total cannot be negative.");
        if (items.Count == 0) throw new DomainException("A bill needs at least one line item.");
        if (merchant.Trim() != Merchant) MerchantSi = OriginalMerchant = null;
        if (DueOn is not null && Money.Round(amount) < PaidSoFar) throw new DomainException($"Rs {PaidSoFar:N2} of this bill is already paid, so the total can't be less.");
        // The one payment of a bill that is paid in full follows it.
        if (DueOn is null && MainPayment is { } main && _payments.Sum(p => p.Amount) == Amount) main.Change(main.Date == Date ? date.Value : main.Date, main.Amount + amount - Amount, main.Source);
        Merchant = merchant.Trim();
        Date = date.Value;
        Amount = Money.Round(amount);
        _items.Clear();
        _items.AddRange(items);
        FollowBill();
    }

    /// <summary>Files the bill under the shop its own was merged into, remembering its first name.</summary>
    public void MergeShop(string into)
    {
        if (Merchant == into) return;
        OriginalMerchant ??= Merchant;
        Merchant = into;
        if (OriginalMerchant == into) OriginalMerchant = null;
    }

    /// <summary>Gives a merged bill its own shop back, under the name that was merged.</summary>
    public void SeparateShop(string name)
    {
        if (OriginalMerchant is null) return;
        Merchant = name;
        OriginalMerchant = null;
    }

    /// <summary>The recurring bill this expense paid; null for any other bill.</summary>
    public int? RecurringBillId { get; private set; }

    /// <summary>Records which recurring bill this expense paid.</summary>
    public void LinkRecurring(int id) => RecurringBillId = id;

    /// <summary>True for a payment still as it was logged: one line and nothing else.</summary>
    public bool IsPlainPayment => _items is [{ Qty: 1 }] && _charges.Count == 0;

    /// <summary>Changes what a plain payment cost.</summary>
    public void CorrectAmount(decimal amount)
    {
        if (!IsPlainPayment) throw new DomainException("Only a bill with a single line can have its amount corrected.");
        var line = _items[0];
        Edit(Merchant, Date, amount, [new BillItem(line.Name, 1, Money.Round(amount), line.Unit, line.NameSi, line.MarkedPrice, line.MarketKey, line.Category)]);
    }

    /// <summary>Moves the bill to another category.</summary>
    public void ChangeCategory(string category)
    {
        if (!BillCategory.IsValid(category)) throw new DomainException($"'{category}' is not a category.");
        Category = category;
        FollowBill();
    }

    // An item set to the bill's own category has no category of its own.
    private void FollowBill()
    {
        foreach (var item in _items) item.FollowBill(Category);
    }

    /// <summary>Same shop, date and total, unless a bill number or time recorded on both differs.</summary>
    public bool IsDuplicateOf(Bill other) =>
        string.Equals(Merchant, other.Merchant, StringComparison.OrdinalIgnoreCase)
        && Date == other.Date
        && Amount + Refunded == other.Amount + other.Refunded
        && (string.IsNullOrWhiteSpace(BillNo) || string.IsNullOrWhiteSpace(other.BillNo) || string.Equals(BillNo.Trim(), other.BillNo.Trim(), StringComparison.OrdinalIgnoreCase))
        && (Time is null || other.Time is null || Time == other.Time);

    /// <summary>Files a bill after checking the required fields.</summary>
    public static Bill Create(BillContent content, string merchant, DateOnly? date, decimal amount, string category, bool scanned, string? fileName, BillFile? file = null)
    {
        if (!BillLanguage.IsValid(content.Lang)) throw new DomainException("Bill language must be English or Sinhala.");
        if (string.IsNullOrWhiteSpace(merchant)) throw new DomainException("Enter the shop name.");
        if (date is null) throw new DomainException("Enter the bill date.");
        if (amount < 0) throw new DomainException("The total cannot be negative.");
        if (!BillCategory.IsValid(category)) throw new DomainException($"'{category}' is not a category.");
        if (content.Items.Count == 0) throw new DomainException("A bill needs at least one line item.");

        var bill = new Bill
        {
            Lang = content.Lang,
            Merchant = merchant.Trim(),
            MerchantSi = content.MerchantSi,
            Address = content.Address,
            AddressSi = content.AddressSi,
            BillNo = content.BillNo,
            Category = category,
            Date = date.Value,
            Time = content.Time,
            Payment = content.Payment,
            PaymentSi = content.PaymentSi,
            Paid = content.Paid,
            Amount = Money.Round(amount),
            Scanned = scanned,
            FileName = fileName,
            HasFile = file is not null,
            File = file,
        };
        bill._items.AddRange(content.Items);
        bill._charges.AddRange(content.Charges);
        bill.FollowBill();
        return bill;
    }

    /// <summary>The member who paid; null when not recorded.</summary>
    public string? PaidBy { get; private set; }

    /// <summary>Records who paid; blank clears it.</summary>
    public void SetPaidBy(string? member) => PaidBy = string.IsNullOrWhiteSpace(member) ? null : member.Trim();

    /// <summary>What was paid, and from where; empty when that is not recorded.</summary>
    public IReadOnlyList<BillPayment> Payments => _payments;

    /// <summary>Where the money came from; null when not recorded or from several places.</summary>
    public PaidFrom? PaidFrom => _payments.Select(p => p.From).Distinct().ToList() is [var from] ? from : null;

    /// <summary>The payment that is not a refund; null when there is none or more than one.</summary>
    public BillPayment? MainPayment => _payments.Where(p => p.Amount >= 0).ToList() is [var main] ? main : null;

    /// <summary>Records that the whole bill was paid from one place; null clears it.</summary>
    public void SetPaidFrom(PaymentSource? source)
    {
        if (DueOn is not null) throw new DomainException("Record a payment on this bill instead.");
        if (source is null ? _payments.Count == 0 : MainPayment?.Source == source) return;
        if (_payments.Count > 1) throw new DomainException("This bill has several payments or a refund, so where the money came from can't be changed.");
        if (source is null) _payments.Clear();
        else if (_payments is [{ } only]) only.Change(only.Date, only.Amount, source);
        else _payments.Add(new BillPayment(Date, Amount, source));
    }

    /// <summary>What shops gave back; the bill's amount is already less by this.</summary>
    public decimal Refunded { get; private set; }

    /// <summary>Records money a shop gave back, which lowers what was spent.</summary>
    public void Refund(decimal amount, DateOnly date, PaymentSource? to)
    {
        if (!Counts) throw new DomainException("Only an approved bill can have a refund.");
        if (amount <= 0) throw new DomainException("The amount must be above zero.");
        if (amount > Amount) throw new DomainException("The refund can't be more than the bill.");
        if (date < Date) throw new DomainException("The refund can't be before the bill.");
        if (DueOn is not null && amount > PaidSoFar) throw new DomainException("The refund can't be more than what was paid. Record a credit note instead.");
        Lower(amount, $"Refund on {date:yyyy-MM-dd}");
        if (to is not null) _payments.Add(new BillPayment(date, -Money.Round(amount), to));
    }

    private void Lower(decimal amount, string label)
    {
        amount = Money.Round(amount);
        if (Tax is { } tax && Amount > 0) Tax = Money.Round(tax * (Amount - amount) / Amount);
        Amount -= amount;
        Refunded += amount;
        _charges.Add(new BillCharge(label, -amount));
    }

    /// <summary>When a supplier bill has to be paid; null for a bill that was paid when it was entered.</summary>
    public DateOnly? DueOn { get; private set; }

    /// <summary>The tax inside the total.</summary>
    public decimal? Tax { get; private set; }
    public int? ProjectId { get; private set; }

    /// <summary>Used instead of the category's own code.</summary>
    public string? AccountCode { get; private set; }

    /// <summary>The currency the bill was in, with its amount and the rupees for one unit; null for rupees.</summary>
    public string? Currency { get; private set; }
    public decimal? ForeignAmount { get; private set; }
    public decimal? Rate { get; private set; }

    /// <summary>The subscription this bill renewed.</summary>
    public int? SubscriptionId { get; private set; }

    /// <summary>Records which subscription this bill renewed.</summary>
    public void LinkSubscription(int id) => SubscriptionId = id;

    /// <summary>What an organization also records about the bill.</summary>
    public BillExtras Extras => new(DueOn, BillNo, Tax, ProjectId, AccountCode, Currency, ForeignAmount, Rate);

    /// <summary>Changes what an organization also records. A bill turns into one to pay later, or back, only while no payments are recorded for it.</summary>
    public void SetExtras(BillExtras extras)
    {
        var e = extras.Check(Amount);
        if (DueOn is null != e.DueOn is null)
        {
            if (DueOn is null ? _payments.Count > 1 : _payments.Count > 0) throw new DomainException(DueOn is null ? "This bill has several payments, so it can't be marked as unpaid." : "This bill has payments. Remove them first.");
            _payments.Clear();
        }
        if (e.DueOn < Date) throw new DomainException("The bill can't be due before its date.");
        (DueOn, BillNo, Tax, ProjectId, AccountCode, Currency, ForeignAmount, Rate) = (e.DueOn, e.BillNo, e.Tax, e.ProjectId, e.AccountCode, e.Currency, e.ForeignAmount, e.Rate);
    }

    private decimal PaidSoFar => _payments.Sum(p => p.Amount);

    /// <summary>What still has to be paid to the supplier.</summary>
    public decimal Unpaid => DueOn is null ? 0 : Money.Round(Amount - PaidSoFar);

    /// <summary>Records a payment of a supplier bill, in full or in part.</summary>
    public void Pay(decimal amount, DateOnly date, PaymentSource source)
    {
        if (DueOn is null) throw new DomainException("This bill is already paid.");
        if (!Counts) throw new DomainException("This bill has to be approved before it is paid.");
        if (amount <= 0) throw new DomainException("The amount must be above zero.");
        if (Money.Round(amount) > Unpaid) throw new DomainException($"Only Rs {Unpaid:N2} still has to be paid.");
        if (source.From == Bills.PaidFrom.OwnMoney) throw new DomainException("Choose a cash box or the bank.");
        _payments.Add(new BillPayment(date, amount, source));
    }

    /// <summary>Takes a payment recorded by mistake off a supplier bill.</summary>
    public void RemovePayment(int id)
    {
        if (DueOn is null || _payments.FirstOrDefault(p => p.Id == id) is not { Amount: > 0 } payment) throw new DomainException("That payment can't be removed.");
        if (PaidSoFar - payment.Amount < 0) throw new DomainException("Part of this payment was refunded, so it can't be removed.");
        _payments.Remove(payment);
    }

    /// <summary>Records a credit from the supplier, which lowers what is owed and what was spent.</summary>
    public void Credit(decimal amount, DateOnly date, string? number)
    {
        if (!Counts) throw new DomainException("Only an approved bill can have a credit note.");
        if (amount <= 0) throw new DomainException("The amount must be above zero.");
        if (Money.Round(amount) > Unpaid) throw new DomainException(Unpaid > 0 ? $"Only Rs {Unpaid:N2} is still owed. Record money that came back as a refund." : "Nothing is owed on this bill. Record money that came back as a refund.");
        if (date < Date) throw new DomainException("The credit note can't be before the bill.");
        if (number?.Trim().Length > 50) throw new DomainException("The credit note number can have up to 50 characters.");
        Lower(amount, $"Credit note {(string.IsNullOrWhiteSpace(number) ? "" : number.Trim() + " ")}on {date:yyyy-MM-dd}");
    }

    /// <summary>Who got the money; printed on the voucher.</summary>
    public string? Recipient { get; private set; }

    /// <summary>What the bill was for.</summary>
    public string? Note { get; private set; }

    public const int MaxRecipientLength = 100;
    public const int MaxNoteLength = 500;

    /// <summary>Records who got the money and what it was for; blank clears either.</summary>
    public void Describe(string? recipient, string? note)
    {
        string? Clean(string? text, int max, string name) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length <= max ? text.Trim() : throw new DomainException($"The {name} can have up to {max} characters.");
        (Recipient, Note) = (Clean(recipient, MaxRecipientLength, "recipient"), Clean(note, MaxNoteLength, "note"));
    }

    /// <summary>The part members share between them: all of it, except what the organization paid or pays back.</summary>
    public decimal SharedAmount(bool paysBack) => DueOn is not null ? 0 : Money.Round(Amount - _payments.Where(p => paysBack || p.From != Bills.PaidFrom.OwnMoney).Sum(p => p.Amount));

    public BillStatus Status { get; private set; }

    /// <summary>The member who approved or rejected the bill, and when.</summary>
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedOn { get; private set; }
    public string? RejectedReason { get; private set; }

    /// <summary>The member who entered the bill; null when not recorded.</summary>
    public string? EnteredBy { get; private set; }
    public DateTimeOffset? EnteredOn { get; private set; }

    /// <summary>When the bill went to the bin; null while it is in use.</summary>
    public DateTimeOffset? DeletedOn { get; private set; }
    public string? DeletedBy { get; private set; }

    /// <summary>True when the bill is part of the totals.</summary>
    public bool Counts => Status == BillStatus.Counted && DeletedOn is null;

    /// <summary>Notes who entered the bill.</summary>
    public void Entered(string? by, DateTimeOffset on) => (EnteredBy, EnteredOn) = (by, on);

    /// <summary>Makes a new bill above the limit wait, unless whoever entered it needs no approval.</summary>
    public void CheckLimit(decimal? limit, bool trusted) => Status = !trusted && Amount > limit ? BillStatus.Waiting : BillStatus.Counted;

    /// <summary>Checks the limit again after a change: a higher amount needs approval again, and a rejected bill goes back to the approvers.</summary>
    public void RecheckLimit(decimal? limit, bool trusted, decimal before)
    {
        if (Status == BillStatus.Rejected) Wait();
        else if (!(Amount > limit)) Status = BillStatus.Counted;
        else if (Status == BillStatus.Counted && !trusted && Amount > before) Wait();
    }

    /// <summary>Approves a waiting bill.</summary>
    public void Approve(string by, DateTimeOffset on)
    {
        RequireWaiting();
        (Status, DecidedBy, DecidedOn, RejectedReason) = (BillStatus.Counted, by, on, null);
    }

    /// <summary>Rejects a waiting bill, with the reason.</summary>
    public void Reject(string by, DateTimeOffset on, string? reason)
    {
        RequireWaiting();
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > MaxReasonLength) throw new DomainException($"Enter the reason, in up to {MaxReasonLength} characters.");
        (Status, DecidedBy, DecidedOn, RejectedReason) = (BillStatus.Rejected, by, on, reason.Trim());
    }

    public const int MaxReasonLength = 300;

    /// <summary>Moves the bill to the bin.</summary>
    public void Delete(string? by, DateTimeOffset on) => (DeletedBy, DeletedOn) = (by, on);

    /// <summary>Takes the bill out of the bin.</summary>
    public void Restore() => (DeletedBy, DeletedOn) = (null, null);

    private void Wait() => (Status, DecidedBy, DecidedOn, RejectedReason) = (BillStatus.Waiting, null, null, null);

    private void RequireWaiting()
    {
        if (Status != BillStatus.Waiting || DeletedOn is not null) throw new DomainException("This bill is no longer waiting for approval.");
    }

    /// <summary>Sum of the line items.</summary>
    public decimal Subtotal => Money.Round(_items.Sum(i => i.LineAmount));

    /// <summary>Total saved against marked prices.</summary>
    public decimal Saved => Money.Round(_items.Sum(i => i.Saved));

    /// <summary>The bill's amount split by category: items with their own category count there, the rest stays with the bill.</summary>
    public IReadOnlyList<(string Category, decimal Amount)> AmountByCategory()
    {
        var own = _items.Where(i => i.Category is not null && i.Category != Category)
            .GroupBy(i => i.Category!).Select(g => (Category: g.Key, Amount: Money.Round(g.Sum(i => i.LineAmount)))).ToList();
        var rest = Money.Round(Amount - own.Sum(o => o.Amount));
        return rest == 0 && own.Count > 0 ? own : [(Category, rest), .. own];
    }

    /// <summary>Change returned, when the cash given is known.</summary>
    public decimal? Change => Paid is null ? null : Money.Round(Paid.Value - Amount);
}
