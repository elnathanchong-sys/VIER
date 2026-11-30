using System.Text;

namespace VierHotel.Web.Services;

public static class Csv
{
    public static byte[] Write(IEnumerable<string[]> rows)
    {
        string Escape(string value)
        {
            string trimmed = value.TrimStart();
            if ((trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) || value.StartsWith('\t') || value.StartsWith('\r')) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", rows.Select(row => string.Join(",", row.Select(Escape)))))).ToArray();
    }
}
