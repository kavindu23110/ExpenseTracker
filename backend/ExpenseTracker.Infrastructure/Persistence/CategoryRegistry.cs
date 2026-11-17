using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>
/// Maps category names to their Ids in the Categories table. The domain works with names,
/// while every table stores a CategoryId foreign key; this map translates between the two.
/// </summary>
/// <remarks>
/// EF Core builds a value converter once per model, so the map is process-wide. It loads from the
/// database on first use, reloads whenever a name or Id is unknown (another copy of the app may have
/// added one), and is updated straight away when this app saves a change to the Categories table.
/// </remarks>
public static class CategoryRegistry
{
    private static readonly Lock Gate = new();
    private static string? connectionString;
    private static Dictionary<string, int> ids = new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<int, string> names = [];

    /// <summary>Stores a category name as its Id.</summary>
    public static readonly ValueConverter<string, int> Converter = new(name => IdOf(name), id => NameOf(id));

    /// <summary>Sets the database the map is read from.</summary>
    public static void UseDatabase(string? connection) => connectionString = connection;

    /// <summary>The Id of a category name; throws when no such category exists.</summary>
    public static int IdOf(string name)
    {
        if (TryId(name, out var id)) return id;
        Reload();
        return TryId(name, out id) ? id : throw new InvalidOperationException($"'{name}' is not in the Categories table.");
    }

    /// <summary>The name of a category Id; throws when no such category exists.</summary>
    public static string NameOf(int id)
    {
        lock (Gate) if (names.TryGetValue(id, out var name)) return name;
        Reload();
        lock (Gate) return names.TryGetValue(id, out var name) ? name : throw new InvalidOperationException($"Category {id} is not in the Categories table.");
    }

    /// <summary>Reads every category again.</summary>
    public static void Reload()
    {
        if (connectionString is null) return;
        var nextIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var nextNames = new Dictionary<int, string>();
        using (var connection = new SqlConnection(connectionString))
        {
            connection.Open();
            using var command = new SqlCommand("SELECT Id, Name FROM dbo.Categories", connection);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                nextIds[reader.GetString(1)] = reader.GetInt32(0);
                nextNames[reader.GetInt32(0)] = reader.GetString(1);
            }
        }
        lock (Gate) { ids = nextIds; names = nextNames; }
    }

    /// <summary>Records a category this app just saved.</summary>
    public static void Remember(int id, string name)
    {
        lock (Gate)
        {
            if (names.TryGetValue(id, out var old)) ids.Remove(old);
            ids[name] = id;
            names[id] = name;
        }
    }

    /// <summary>Drops a category this app just deleted.</summary>
    public static void Forget(int id)
    {
        lock (Gate)
        {
            if (names.Remove(id, out var old)) ids.Remove(old);
        }
    }

    private static bool TryId(string name, out int id)
    {
        lock (Gate) return ids.TryGetValue(name.Trim(), out id);
    }
}
