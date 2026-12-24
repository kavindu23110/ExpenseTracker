using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Models;

/// <summary>This month's budget position for one category.</summary>
public sealed record BudgetRowDto(string Category, decimal? Limit, decimal Spent, int Percent, bool Over);

/// <summary>A savings goal and what it needs each month.</summary>
public sealed record SavingsGoalDto(int Id, string Name, decimal Target, string DueDate, decimal Saved, decimal MonthlyNeeded, int Percent);

/// <summary>A recurring bill as it is this month, its later changes and the payments logged for it.</summary>
public sealed record RecurringBillDto(int Id, string Name, decimal Amount, int DayOfMonth, string Category, string DueDate, string Status, IReadOnlyList<RecurringTermsDto> Upcoming, IReadOnlyList<LoggedPaymentDto> Logged, bool AddsUnpaid = false);

/// <summary>A recurring bill's terms starting in a month; Month is yyyy-MM.</summary>
public sealed record RecurringTermsDto(string Month, decimal Amount, int DayOfMonth, string Category);

/// <summary>An expense logged by marking a recurring bill paid.</summary>
public sealed record LoggedPaymentDto(string Date, decimal Amount, string Category);

/// <summary>Changes a recurring bill for the months From to Until (yyyy-MM), or for good without Until. Payments already logged in those months change only when asked.</summary>
public sealed record EditRecurringBillRequest(string Name, decimal Amount, int DayOfMonth, string Category, string? From, string? Until, bool UpdateLoggedAmount = false, bool UpdateLoggedCategory = false, bool AddsUnpaid = false);

/// <summary>Everything on the planning page.</summary>
public sealed record PlanningDto(string Month, IReadOnlyList<string> Categories, IReadOnlyList<BudgetRowDto> Budgets, IReadOnlyList<SavingsGoalDto> Goals, IReadOnlyList<RecurringBillDto> Bills, int RemindersDue, IReadOnlyList<string> CustomCategories, IReadOnlyList<SubscriptionDto> Subscriptions);

/// <summary>A shop that looks like a monthly charge.</summary>
public sealed record SubscriptionDto(string Merchant, decimal Amount, int DayOfMonth, string Category, int Months);

/// <summary>Sets a budget; no limit removes it.</summary>
public sealed record AddCategoryRequest(string? Name);

/// <summary>Sets or clears a budget.</summary>
public sealed record SetBudgetRequest(string Category, decimal? Limit);

/// <summary>Creates a savings goal.</summary>
public sealed record AddGoalRequest(string Name, decimal Target, string DueDate);

/// <summary>Adds to or takes from a savings goal.</summary>
public sealed record GoalSavingRequest(decimal Amount);

/// <summary>Creates a recurring bill.</summary>
public sealed record AddRecurringBillRequest(string Name, decimal Amount, int DayOfMonth, string Category, bool AddsUnpaid = false);

/// <summary>Pays a recurring bill; the amount may differ from the usual one.</summary>
public sealed record PayBillRequest(decimal? Amount);

/// <summary>One purchase in a price history.</summary>
public sealed record PricePointDto(string Date, string Shop, decimal Price, int Percent);

/// <summary>A shop's price for a product on its latest purchase.</summary>
public sealed record ShopPriceDto(string Shop, decimal Price, string Date);

/// <summary>A product's price over the household's own bills.</summary>
public sealed record PriceHistoryDto(string Name, string? NameSi, string? Unit, IReadOnlyList<PricePointDto> Points, decimal ChangePercent, IReadOnlyList<ShopPriceDto> Shops);

/// <summary>A pantry line.</summary>
public sealed record PantryItemDto(int Id, string Name, decimal Qty, string? Unit, bool IsOut, string? Expiry, string? Location, decimal? LowAt, bool IsLow, bool ExpiresSoon);

/// <summary>A pantry item's expiry, place and low level; blanks clear them.</summary>
public sealed record SetPantryDetailsRequest(string? Expiry, string? Location, decimal? LowAt);

/// <summary>A shopping list line.</summary>
public sealed record ShoppingItemDto(int Id, string Name, bool Done, decimal? Qty, string? Unit);

/// <summary>The pantry and shopping list.</summary>
public sealed record PantryDto(IReadOnlyList<PantryItemDto> Pantry, IReadOnlyList<ShoppingItemDto> Shopping, IReadOnlyList<string> Categories, IReadOnlyList<string> PantryCategories);

/// <summary>The categories whose items should go into the pantry.</summary>
public sealed record SetPantryCategoriesRequest(IReadOnlyList<string> Categories);

/// <summary>Adds a pantry item.</summary>
public sealed record ToBuyLastMonthDto(string Month, decimal Total);

/// <summary>An item suggested for the shopping list.</summary>
public sealed record ToBuySuggestionDto(string Name, string? NameSi, decimal Qty, string? Unit);

/// <summary>Adds a pantry item by hand.</summary>
public sealed record AddPantryRequest(string Name, decimal Qty, string? Unit);

/// <summary>Changes a pantry quantity.</summary>
public sealed record AdjustPantryRequest(decimal Change);

/// <summary>An exact pantry quantity.</summary>
public sealed record SetPantryQtyRequest(decimal Qty);

/// <summary>Adds a shopping list line.</summary>
public sealed record AddShoppingRequest(string Name);

/// <summary>Ticks or unticks a shopping list line.</summary>
public sealed record SetDoneRequest(bool Done);

/// <summary>Sets how much of a shopping list line to buy.</summary>
public sealed record SetShoppingAmountRequest(decimal? Qty, string? Unit);

/// <summary>A household member, as sent over the API.</summary>
public sealed record MemberDto(int Id, string Name, bool IsOwner, string? WhatsAppNumber, AccessDto Access, ThemeDto Theme, IReadOnlyList<string> FeaturesOff, string? Photo, MemberRole Role = MemberRole.Member);

/// <summary>A signed-in member, the session version their cookie must match, and the email only they see.</summary>
public sealed record SessionMember(MemberDto Member, int Version, string? Email);

/// <summary>Changes a member's own details; a new email needs the current password.</summary>
public sealed record SaveProfileRequest(string? Name, string? WhatsAppNumber, string? Email, string? CurrentPassword);

/// <summary>Asks for a link to choose a new password.</summary>
public sealed record ForgotPasswordRequest(string? Organization, string? Email);

/// <summary>Chooses a new password from an emailed link.</summary>
public sealed record ResetPasswordRequest(string? Token, string? Password);

/// <summary>Leaves the household.</summary>
public sealed record LeaveRequest(string? Password);

/// <summary>Changes a member's own password.</summary>
public sealed record ChangePasswordRequest(string? Current, string? New);

/// <summary>The features to turn off for a member; all others are on.</summary>
public sealed record SetFeaturesRequest(IReadOnlyList<string>? Off);

/// <summary>What a member may do in each area: 0 nothing, 1 view, 2 edit.</summary>
public sealed record AccessDto(AccessLevel Expenses, AccessLevel Budgets, AccessLevel Shopping)
{
    /// <summary>The level for one area.</summary>
    public AccessLevel For(AppArea area) => area switch
    {
        AppArea.Expenses => Expenses,
        AppArea.Budgets => Budgets,
        AppArea.Shopping => Shopping,
        _ => AccessLevel.None,
    };
}

/// <summary>The colours a theme is built from; null follows the next default.</summary>
public sealed record ThemeDto(string? Main, string? Highlight);

/// <summary>The household's name, colours and logo address.</summary>
public sealed record BrandingDto(string Name, ThemeDto Theme, string? Logo);

/// <summary>Changes the household's name and colours.</summary>
public sealed record SaveBrandingRequest(string? Name, ThemeDto? Theme);

/// <summary>Who is signed in, and whether the first account still has to be created.</summary>
public sealed record SessionDto(bool NeedsSetup, MemberDto? User, string? Email = null, string? Organization = null, IReadOnlyList<string>? Parts = null, IReadOnlyList<string>? ViewOnly = null);

/// <summary>Signs in to an organization, or asks to join it; a blank organization means the first.</summary>
public sealed record SignInRequest(string? Organization, string? Name, string? Password)
{
    /// <summary>The name and password.</summary>
    public CredentialsRequest Credentials => new(Name, Password);
}

/// <summary>Starts a new organization with its owner.</summary>
public sealed record RegisterOrganizationRequest(string? Organization, string? Name, string? Password);

/// <summary>A name and password.</summary>
public sealed record LinkWhatsAppRequest(string? Number);

/// <summary>A name and password.</summary>
public sealed record CredentialsRequest(string? Name, string? Password);

/// <summary>Someone waiting for the owner to let them in.</summary>
public sealed record JoinRequestDto(int Id, string Name, DateTimeOffset RequestedOn);

/// <summary>Invites an email address.</summary>
public sealed record InviteRequest(string? Email);

/// <summary>An invitation nobody has used yet.</summary>
public sealed record InviteDto(int Id, string Email, DateTimeOffset ExpiresOn, bool Expired);

/// <summary>Creates an account from an invitation's link.</summary>
public sealed record AcceptInviteRequest(string? Token, string? Name, string? Password);

/// <summary>The email account invitations are sent from, without its password.</summary>
public sealed record EmailSettingsDto(bool Configured, string? Host, int? Port, string? Address, string? Site);

/// <summary>Saves the email account; a blank password keeps the current one.</summary>
public sealed record SaveEmailConfigRequest(string? Host, int? Port, string? Address, string? Password, string? Site);

/// <summary>One line of a statistics breakdown.</summary>
public sealed record StatisticsRowDto(string Name, string? NameSi, decimal Amount);

/// <summary>One month on the statistics page.</summary>
public sealed record StatisticsMonthDto(string Month, decimal Total, int BillCount, IReadOnlyList<StatisticsRowDto> Categories, IReadOnlyList<StatisticsRowDto> Shops, IReadOnlyList<StatisticsRowDto> Items);

/// <summary>The statistics page.</summary>
public sealed record StatisticsDto(decimal? AveragePerMonth, IReadOnlyList<StatisticsMonthDto> Months);

/// <summary>One member's paid amount, fair share and balance.</summary>
public sealed record MemberBalanceDto(string Member, decimal Paid, decimal Share, decimal Balance);

/// <summary>A payment that would even everyone up.</summary>
public sealed record SuggestedPaymentDto(string From, string To, decimal Amount);

/// <summary>A recorded payment between members.</summary>
public sealed record SettlementDto(int Id, string From, string To, decimal Amount, string Date);

/// <summary>Who owes whom.</summary>
public sealed record BalancesDto(IReadOnlyList<MemberBalanceDto> Members, IReadOnlyList<SuggestedPaymentDto> Payments, IReadOnlyList<SettlementDto> Settlements);

/// <summary>Records money given from one member to another.</summary>
public sealed record AddSettlementRequest(string From, string To, decimal Amount);

/// <summary>Something that needs attention.</summary>
public sealed record AlertDto(string Kind, string Text, [property: System.Text.Json.Serialization.JsonIgnore] string? Holder = null);
