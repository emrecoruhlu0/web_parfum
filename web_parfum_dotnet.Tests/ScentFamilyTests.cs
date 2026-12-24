using WebParfum.Helpers;
using WebParfum.Models;

namespace WebParfum.Tests;

public class ScentFamilyTests
{
    [Fact]
    public void All_lists_families_in_wheel_order()
    {
        Assert.Equal(
            ["Narenciye", "Meyvemsi", "Çiçeksi", "Pudralı, misk", "Tatlı", "Amber",
             "Baharatlı", "Odunsu", "Deri, duman", "Yeşil", "Ferah"],
            ScentFamily.All.Select(f => f.Name));
        Assert.Equal(
            ["#f5b441", "#e25c4a", "#e688b5", "#dbb5ad", "#e0c084", "#c97f2e",
             "#c84630", "#8b5e3c", "#6f6a75", "#7bb661", "#4aa3df"],
            ScentFamily.All.Select(f => f.Hex));
        Assert.Equal(Enumerable.Range(0, 11), ScentFamily.All.Select(f => f.Index));
    }

    [Theory]
    [InlineData("citrus", "Narenciye")]
    [InlineData("Fresh Spicy", "Baharatlı")]
    [InlineData("fresh", "Ferah")]
    [InlineData("white floral", "Çiçeksi")]
    [InlineData("patchouli", "Odunsu")]
    [InlineData("fougère", "Yeşil")]
    [InlineData("animalic", "Deri, duman")]
    [InlineData("floral amber fresher fruity", "Çiçeksi")]
    [InlineData("dry woods classical", "Odunsu")]
    public void Of_maps_accord(string accord, string family) => Assert.Equal(family, ScentFamily.Of(accord)!.Name);

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("qwerty")]
    public void Of_returns_null_when_unknown(string? accord) => Assert.Null(ScentFamily.Of(accord));

    [Fact]
    public void Accords_cleans_and_keeps_order()
    {
        var p = new Perfume { Accord1 = " Woody ", Accord2 = "", Accord3 = "citrus", Accord4 = "WOODY", Accord5 = null };
        Assert.Equal(["woody", "citrus"], ScentFamily.Accords(p));
    }

    [Theory]
    [InlineData(0, 1.00)]
    [InlineData(1, 0.84)]
    [InlineData(2, 0.68)]
    [InlineData(3, 0.52)]
    [InlineData(4, 0.36)]
    public void RankWeight_falls_with_rank(int rank, double weight) =>
        Assert.Equal(weight, ScentFamily.RankWeight(rank), 9);

    [Fact]
    public void Weights_sum_by_family()
    {
        var w = ScentFamily.Weights(["sweet", "vanilla", "qwerty", "woody"]);
        Assert.Equal(11, w.Length);
        Assert.Equal(1.84, w[4], 3);
        Assert.Equal(0.52, w[7], 3);
        Assert.Equal(2.36, w.Sum(), 3);
    }

    // Narenciye 0,84 + 0,36 = 1,20 ve Çiçeksi 0,68 + 0,52 = 1,20
    [Fact]
    public void Dominant_tie_goes_to_earlier_accord() =>
        Assert.Equal("Narenciye", ScentFamily.Dominant(["qwerty", "citrus", "rose", "floral", "citrus classical"])!.Name);

    [Fact]
    public void Dominant_is_null_without_known_accord() => Assert.Null(ScentFamily.Dominant(["qwerty"]));

    [Fact]
    public void Main_accord_coverage_is_at_least_98_percent()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "web_parfum.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir);

        var lines = File.ReadLines(Path.Combine(dir.FullName, "web_parfum_dotnet", "Data", "fra_unified_cleaned.csv"));
        var column = Array.IndexOf(lines.First().Split(';'), "mainaccord1");
        Assert.True(column >= 0, "mainaccord1 sütunu yok");

        var accords = lines.Skip(1)
            .Select(l => l.Split(';'))
            .Where(c => c.Length > column && !string.IsNullOrWhiteSpace(c[column]))
            .Select(c => c[column].Trim().ToLowerInvariant())
            .ToList();
        Assert.NotEmpty(accords);

        var unknown = accords.Where(a => ScentFamily.Of(a) == null).ToList();
        var coverage = (double)(accords.Count - unknown.Count) / accords.Count;
        var top = unknown.GroupBy(a => a).OrderByDescending(g => g.Count()).Take(20)
            .Select(g => $"{g.Key} ({g.Count()})");

        Console.WriteLine($"Kapsama: {coverage:P3} ({accords.Count - unknown.Count}/{accords.Count})");
        Assert.True(coverage >= 0.98, $"Kapsama {coverage:P3}. Tanınmayan: {string.Join(", ", top)}");
    }
}
