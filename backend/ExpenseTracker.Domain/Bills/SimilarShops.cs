using System.Text.RegularExpressions;

namespace ExpenseTracker.Domain.Bills;

/// <summary>Spots shop names that are probably the same shop, for the user to decide.</summary>
public static partial class SimilarShops
{
    // Words that say what kind of business it is, not which one.
    private static readonly HashSet<string> Generic =
        ["the", "and", "n", "pvt", "ltd", "limited", "plc", "co", "company", "store", "stores", "shop", "shops", "super", "market", "supermarket", "mart"];

    /// <summary>Groups similar names, each group with its most used name first. Names the user said are different never share a group.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Find(IEnumerable<string> billShops, IReadOnlyCollection<ShopDifference> differences)
    {
        var names = billShops.GroupBy(n => n).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase).Select(g => g.Key).ToList();
        var groups = new List<List<string>>();
        foreach (var name in names)
        {
            var group = new List<string> { name };
            foreach (var other in groups.Where(g => g.Any(n => AreSimilar(n, name))).ToList())
            {
                if (other.Any(a => group.Any(b => differences.Any(d => d.IsAbout(a, b))))) continue;
                group = [.. other, .. group];
                groups.Remove(other);
            }
            groups.Add(group);
        }
        return groups.Where(g => g.Count > 1)
            .Select(g => (IReadOnlyList<string>)g.OrderBy(names.IndexOf).ToList())
            .OrderBy(g => g[0], StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>True when the names differ only by case, punctuation, a small misspelling, or extra words after the shop's name.</summary>
    public static bool AreSimilar(string first, string second)
    {
        var (allA, allB) = (Words(first), Words(second));
        if (string.Concat(allA) is { Length: > 0 } joined && joined == string.Concat(allB)) return true;
        var a = allA.Where(w => !Generic.Contains(w)).ToList();
        var b = allB.Where(w => !Generic.Contains(w)).ToList();
        if (a.Count == 0 || b.Count == 0) return false;
        if (a.SequenceEqual(b)) return true;
        // The first word is the shop's name; sharing only a later word, such as a town, means nothing.
        if (a[0].Length < 3 || !Near(a[0], b[0])) return false;
        var (few, many) = a.Count <= b.Count ? (a, b) : (b, a);
        return few.All(w => many.Any(m => Near(w, m)));
    }

    private static List<string> Words(string name) => NotPartOfWord().Split(name.ToLowerInvariant()).Where(w => w.Length > 0).ToList();

    // Short words are too easily a different word, so only longer ones may be misspelt.
    private static bool Near(string a, string b)
    {
        var allowed = Math.Min(a.Length, b.Length) switch { >= 9 => 2, >= 5 => 1, _ => 0 };
        return a == b || Math.Abs(a.Length - b.Length) <= allowed && Distance(a, b) <= allowed;
    }

    // How many letters must be added, removed or replaced to turn one word into the other.
    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var replaced = diagonal + (a[i - 1] == b[j - 1] ? 0 : 1);
                diagonal = row[j];
                row[j] = Math.Min(replaced, Math.Min(row[j], row[j - 1]) + 1);
            }
        }
        return row[b.Length];
    }

    [GeneratedRegex(@"[^\p{L}\p{M}\p{N}]+")]
    private static partial Regex NotPartOfWord();
}
