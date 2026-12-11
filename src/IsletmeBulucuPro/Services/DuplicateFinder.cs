using System.Globalization;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed record DuplicateGroup(IReadOnlyList<Customer> Customers)
{
    public override string ToString() => string.Join("  ≈  ", Customers.Select(c => c.Name));
}

public static class DuplicateFinder
{
    public static IReadOnlyList<DuplicateGroup> Find(IReadOnlyList<Customer> customers, double threshold = 0.86)
    {
        var parent = Enumerable.Range(0, customers.Count).ToArray();
        int Root(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
        void Union(int a, int b) => parent[Root(a)] = Root(b);
        var names = customers.Select(c => Key(c.Name)).ToArray();
        var phones = customers.Select(c => Phone10(c.Phone)).ToArray();

        var byPhone = new Dictionary<string, int>();
        for (var i = 0; i < customers.Count; i++)
        {
            if (phones[i].Length == 0) continue;
            if (byPhone.TryGetValue(phones[i], out var first)) Union(first, i); else byPhone[phones[i]] = i;
        }
        var blocks = new Dictionary<string, List<int>>();
        for (var i = 0; i < customers.Count; i++)
        {
            if (names[i].Length < 3) continue;
            var block = names[i][..2];
            if (!blocks.TryGetValue(block, out var list)) blocks[block] = list = [];
            foreach (var j in list)
            {
                var sameArea = string.IsNullOrWhiteSpace(customers[i].District) || string.IsNullOrWhiteSpace(customers[j].District) ||
                               string.Equals(customers[i].District, customers[j].District, StringComparison.CurrentCultureIgnoreCase);
                if (sameArea && Similarity(names[i], names[j]) >= threshold) Union(i, j);
            }
            list.Add(i);
        }
        return Enumerable.Range(0, customers.Count).GroupBy(Root).Where(g => g.Count() > 1)
            .Select(g => new DuplicateGroup(g.Select(i => customers[i]).OrderBy(c => c.CreatedUtc).ToArray())).ToArray();
    }

    public static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            previous = current;
        }
        return 1.0 - (double)previous[b.Length] / Math.Max(a.Length, b.Length);
    }

    public static string Key(string name) =>
        new string(name.ToLower(new CultureInfo("tr-TR")).Where(char.IsLetterOrDigit).ToArray());

    private static string Phone10(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length >= 10 ? digits[^10..] : "";
    }
}
