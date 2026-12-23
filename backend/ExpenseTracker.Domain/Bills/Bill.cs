namespace ExpenseTracker.Domain.Bills;

/// <summary>A filed bill; the aggregate root for its items, charges and original file.</summary>
public sealed class Bill
{
    private readonly List<BillItem> _items = [];
    private readonly List<BillCharge> _charges = [];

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
        && Amount == other.Amount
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
