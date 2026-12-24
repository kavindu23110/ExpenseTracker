using System.Globalization;
using System.Text;

namespace ExpenseTracker.Application.Services;

/// <summary>Writes spreadsheet files that are safe to open.</summary>
public static class Csv
{
    /// <summary>A number the same way everywhere.</summary>
    public static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Adds a row.</summary>
    public static void Row(StringBuilder csv, string[] cells) => csv.Append(string.Join(',', cells.Select(Cell))).Append("\r\n");

    // Quotes cells that need it, and defuses values a spreadsheet would run as a formula.
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _)) value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
