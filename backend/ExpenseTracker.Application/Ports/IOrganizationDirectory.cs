using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Ports;

/// <summary>What is needed to work in an organization.</summary>
public sealed record OrganizationInfo(int Id, string Name, string DatabaseName)
{
    /// <summary>True for the organization the server was set up for.</summary>
    public bool IsFirst => Id == Organization.FirstId;

    /// <summary>True for organizations that registered, which keep fuller records than the household.</summary>
    public bool HasOrganizationRecords => !IsFirst;
}

/// <summary>The list of organizations.</summary>
public interface IOrganizationDirectory
{
    /// <summary>Finds an organization people can use; null when there is none.</summary>
    Task<OrganizationInfo?> FindAsync(int id, CancellationToken ct);

    /// <summary>Finds an organization by name; a blank name means the first one.</summary>
    Task<OrganizationInfo?> FindAsync(string? name, CancellationToken ct);

    /// <summary>True when a name is taken, also by an organization still being made.</summary>
    Task<bool> ExistsAsync(string? name, CancellationToken ct);

    /// <summary>Lists the organizations people can use.</summary>
    Task<IReadOnlyList<OrganizationInfo>> ListAsync(CancellationToken ct);

    /// <summary>Keeps a name for a new organization, refusing a taken name or one too many. It stays closed until opened.</summary>
    Task<OrganizationInfo> ReserveAsync(string? name, CancellationToken ct);

    /// <summary>Opens a new organization for use.</summary>
    Task OpenAsync(int id, CancellationToken ct);

    /// <summary>Takes a new organization that was never opened off the list.</summary>
    Task ReleaseAsync(int id, CancellationToken ct);

    /// <summary>Changes a name, refusing a taken one.</summary>
    Task RenameAsync(int id, string name, CancellationToken ct);

    /// <summary>Counts a scan towards the day's limit; false when the limit is reached.</summary>
    Task<bool> CountScanAsync(int id, DateOnly day, int limit, CancellationToken ct);
}

/// <summary>The database of the current organization.</summary>
public interface IOrganizationDatabase
{
    /// <summary>Creates or updates it, with its reference data.</summary>
    Task PrepareAsync(CancellationToken ct);

    /// <summary>Deletes it. Only for an organization that was never opened.</summary>
    Task DeleteAsync(CancellationToken ct);
}
