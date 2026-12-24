using ExpenseTracker.Application.Models;
using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Application.Services;

/// <summary>Files checked bills and retrieves them.</summary>
public interface IBillFilingService
{
    /// <summary>Saves a checked draft and returns its id.</summary>
    Task<int> SaveAsync(SaveBillRequest request, UploadedFile? file, CancellationToken ct);

    /// <summary>Corrects a saved bill, refusing a result that duplicates another; false when there is no such bill.</summary>
    Task<bool> EditAsync(int id, EditBillRequest request, CancellationToken ct);

    /// <summary>Changes a saved bill's category; false when there is no such bill.</summary>
    Task<bool> ChangeCategoryAsync(int id, string? category, CancellationToken ct);

    /// <summary>Deletes a saved bill; false when there is no such bill.</summary>
    Task<bool> RemoveAsync(int id, CancellationToken ct);

    /// <summary>Records money the shop gave back; false when there is no such bill.</summary>
    Task<bool> RefundAsync(int id, RefundRequest request, CancellationToken ct);

    /// <summary>Returns one bill's details.</summary>
    Task<BillDetailDto?> GetAsync(int id, CancellationToken ct);

    /// <summary>Returns a bill's original file.</summary>
    Task<BillFile?> GetFileAsync(int id, CancellationToken ct);

    /// <summary>Every bill line in a date range as CSV, one row per item or charge.</summary>
    Task<string> ExportCsvAsync(DateOnly? from, DateOnly? to, CancellationToken ct);
}
