namespace ExpenseTracker.Application.Models;

/// <summary>A line read from a statement by the page.</summary>
public sealed record NewBankLine(string? Date, string? Description, decimal Amount);

/// <summary>The lines of a statement; the file itself is never sent.</summary>
public sealed record UploadBankLinesRequest(IReadOnlyList<NewBankLine>? Lines);

/// <summary>How many lines were new, and how many were already there.</summary>
public sealed record BankUploadResult(int Added, int Skipped);

/// <summary>A payment or cash movement that went through the bank. Kind is payment or movement.</summary>
public sealed record BankTargetDto(string Kind, int Id, string Date, decimal Amount, string Text, int? BillId);

/// <summary>A statement line. State is open, matched or ignored; suggestions are only given for open ones.</summary>
public sealed record BankLineDto(int Id, string Date, string Description, decimal Amount, string State, BankTargetDto? Match, string? Reason, string? By, IReadOnlyList<BankTargetDto> Suggestions);

/// <summary>One upload, with how many of its lines are still open.</summary>
public sealed record BankUploadDto(int No, string By, DateTimeOffset On, int Lines, int Open);

/// <summary>The bank page. Missing lists payments in the uploaded period that no line was matched to.</summary>
public sealed record BankPageDto(IReadOnlyList<BankLineDto> Lines, IReadOnlyList<BankTargetDto> Missing, IReadOnlyList<BankUploadDto> Uploads);

/// <summary>What to match a line to.</summary>
public sealed record MatchBankLineRequest(string? Kind, int Id);

/// <summary>A bill started from a line.</summary>
public sealed record BillFromBankLineRequest(string? Shop, string? Category, string? Item);

/// <summary>What is still unfinished in a month.</summary>
public sealed record MonthChecksDto(int Waiting, int OpenAdvances, IReadOnlyList<string> UncountedBoxes, int OpenBankLines);

/// <summary>One time a month was closed, and opened again.</summary>
public sealed record MonthClosingDto(string ClosedBy, DateTimeOffset ClosedOn, string? ReopenedBy, DateTimeOffset? ReopenedOn, string? Reason);

/// <summary>A month that is over.</summary>
public sealed record MonthDto(string Month, bool IsClosed, int Bills, decimal Total, MonthChecksDto? Checks, IReadOnlyList<MonthClosingDto> History);
