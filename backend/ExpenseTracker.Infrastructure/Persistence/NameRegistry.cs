using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>
/// Maps the names in one table to their Ids. The domain works with names, while other tables
/// store an Id foreign key; this map translates between the two.
/// </summary>
/// <remarks>
/// EF Core builds a value converter once per model, so the maps last as long as the app, one set per
/// organization (<see cref="NameRegistries"/>). A map loads from the
/// database on first use, reloads whenever a name or Id is unknown (another copy of the app may have
/// added one), and is updated straight away when this app saves a change to its table.
/// </remarks>
public sealed class NameRegistry
{
    private readonly string? connectionString;
    private readonly Lock gate = new();
    private readonly string table, column, order;
    private Dictionary<string, int> ids;
    private Dictionary<int, string> names = [];

    public NameRegistry(string? connectionString, string table, string column, StringComparer comparer, string order = "Id")
    {
        this.connectionString = connectionString;
        (this.table, this.column, this.order) = (table, column, order);
        ids = new(comparer);
        Converter = new ValueConverter<string, int>(name => IdOf(name), id => NameOf(id));
    }

    /// <summary>Stores a name as its Id.</summary>
    public ValueConverter Converter { get; }

    /// <summary>The Id of a name; throws when it is not in the table.</summary>
    public int IdOf(string name) => Knows(name, out var id) ? id : throw new InvalidOperationException($"'{name}' is not in the {table} table.");

    /// <summary>True when the name is in the table.</summary>
    public bool Knows(string name, out int id)
    {
        if (TryId(name, out id)) return true;
        Reload();
        return TryId(name, out id);
    }

    /// <summary>The name of an Id; throws when it is not in the table.</summary>
    public string NameOf(int id)
    {
        lock (gate) if (names.TryGetValue(id, out var name)) return name;
        Reload();
        lock (gate) return names.TryGetValue(id, out var name) ? name : throw new InvalidOperationException($"Id {id} is not in the {table} table.");
    }

    /// <summary>Adds the name to the table when it is new. Only for tables that hold nothing but names.</summary>
    /// <remarks>Saved at once on its own connection: a name left unused by a failed save does no harm.</remarks>
    public async Task EnsureAsync(string name, CancellationToken ct)
    {
        name = name.Trim();
        if (TryId(name, out _) || connectionString is null) return;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new SqlCommand($"INSERT INTO dbo.{table} ({column}) SELECT @name WHERE NOT EXISTS (SELECT 1 FROM dbo.{table} WHERE {column} = @name)", connection);
        command.Parameters.AddWithValue("@name", name);
        try { await command.ExecuteNonQueryAsync(ct); }
        catch (SqlException e) when (e.Number is 2601 or 2627) { } // Another request added it first.
        command.CommandText = $"SELECT Id FROM dbo.{table} WHERE {column} = @name";
        Remember((int)(await command.ExecuteScalarAsync(ct))!, name);
    }

    /// <summary>Reads every name again.</summary>
    private void Reload()
    {
        if (connectionString is null) return;
        var nextIds = new Dictionary<string, int>(ids.Comparer);
        var nextNames = new Dictionary<int, string>();
        using (var connection = new SqlConnection(connectionString))
        {
            connection.Open();
            using var command = new SqlCommand($"SELECT Id, {column} FROM dbo.{table} ORDER BY {order}", connection);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                nextIds[reader.GetString(1)] = reader.GetInt32(0);
                nextNames[reader.GetInt32(0)] = reader.GetString(1);
            }
        }
        lock (gate) { ids = nextIds; names = nextNames; }
    }

    /// <summary>Records a name this app just saved.</summary>
    public void Remember(int id, string name)
    {
        lock (gate)
        {
            if (names.TryGetValue(id, out var old)) ids.Remove(old);
            ids[name] = id;
            names[id] = name;
        }
    }

    /// <summary>Drops a name this app just deleted.</summary>
    public void Forget(int id)
    {
        lock (gate)
        {
            if (names.Remove(id, out var old)) ids.Remove(old);
        }
    }

    private bool TryId(string name, out int id)
    {
        lock (gate) return ids.TryGetValue(name.Trim(), out id);
    }
}

/// <summary>Every name map of one organization's database.</summary>
public sealed class NameRegistries(string? connectionString)
{
    public NameRegistry Categories { get; } = new(connectionString, "Categories", "Name", StringComparer.OrdinalIgnoreCase);

    /// <summary>Shop names; ones that differ only in capitals are separate until the user merges them.</summary>
    public NameRegistry Shops { get; } = new(connectionString, "Shops", "Name", StringComparer.Ordinal);

    /// <summary>Item keys, as made by ItemTotals.KeyOf.</summary>
    public NameRegistry Items { get; } = new(connectionString, "Items", "[Key]", StringComparer.Ordinal);

    public NameRegistry MarketPrices { get; } = new(connectionString, "MarketPrices", "[Key]", StringComparer.OrdinalIgnoreCase);

    /// <summary>Members, read with removed ones first so a name reused by a new member means the new one.</summary>
    public NameRegistry Members { get; } = new(connectionString, "Users", "Name", StringComparer.OrdinalIgnoreCase, "IsRemoved DESC, Id");
}
