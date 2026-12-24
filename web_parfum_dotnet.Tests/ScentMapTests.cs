using WebParfum.Services;

namespace WebParfum.Tests;

public class ScentMapTests
{
    private static readonly string[] Pool =
        ["citrus", "woody", "rose", "amber", "leather", "green", "fresh", "sweet", "powdery", "fruity", "cinnamon"];

    private static ScentSource Source(int id, string[] accords, int votes = 0, params string[] notes) =>
        new(id, votes, [.. accords], [.. notes]);

    // Birbirinden farklı akor üçlüleri; oy sayısı Id ile artar.
    private static List<ScentSource> Varied(int count) => Enumerable.Range(1, count)
        .Select(id => Source(id,
            [Pool[id % 11], Pool[(id / 11 + 3) % 11], Pool[(id * 7 + 5) % 11]],
            votes: id, $"note{id % 17}"))
        .ToList();

    private static double Distance(MapPoint a, MapPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    [Fact]
    public void Map_has_the_400_most_voted()
    {
        var sources = Varied(450);
        // Akorsuz parfüm ne kadar oy alırsa alsın haritaya girmez.
        sources.Add(Source(999, [], votes: 100_000, "cedar"));

        var index = ScentIndex.Build(sources);

        Assert.Equal(Enumerable.Range(51, 400), index.Map.Select(p => p.Id).Order());
    }

    [Fact]
    public void Map_is_repeatable()
    {
        var sources = Varied(120);

        Assert.Equal(ScentIndex.Build(sources).Map, ScentIndex.Build(sources).Map);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(400)]
    public void Coordinates_are_finite_and_in_range(int count)
    {
        var map = ScentIndex.Build(Varied(count)).Map;

        Assert.Equal(count, map.Count);
        Assert.All(map, p =>
        {
            Assert.True(double.IsFinite(p.X) && double.IsFinite(p.Y), $"{p.Id}: {p.X}, {p.Y}");
            Assert.InRange(p.X, 0, 1);
            Assert.InRange(p.Y, 0, 1);
        });
        if (count == 1) Assert.Equal(new MapPoint(1, 0.5, 0.5), map[0]);
    }

    [Fact]
    public void Identical_perfumes_do_not_break_the_layout()
    {
        var map = ScentIndex.Build(Enumerable.Range(1, 8).Select(id => Source(id, ["citrus"]))).Map;

        Assert.All(map, p => Assert.True(p.X is >= 0 and <= 1 && p.Y is >= 0 and <= 1));
        Assert.Equal(8, map.Select(p => (p.X, p.Y)).Distinct().Count());
    }

    [Fact]
    public void Similar_perfumes_are_nearer()
    {
        string[][] families =
        [
            ["woody", "oud", "earthy", "patchouli"],
            ["floral", "rose", "violet", "tuberose"],
            ["leather", "smoky", "tobacco", "animal"],
        ];
        var sources = Enumerable.Range(0, 60)
            .Select(i => Source(i + 1,
                [families[i / 20][i % 4], families[i / 20][(i % 4 + 1 + i / 4 % 3) % 4]],
                votes: i))
            .ToList();

        var map = ScentIndex.Build(sources).Map;

        double within = 0, between = 0;
        int withinCount = 0, betweenCount = 0;
        foreach (var a in map)
            foreach (var b in map.Where(b => b.Id > a.Id))
            {
                if ((a.Id - 1) / 20 == (b.Id - 1) / 20) { within += Distance(a, b); withinCount++; }
                else { between += Distance(a, b); betweenCount++; }
            }
        Assert.True(within / withinCount < between / betweenCount,
            $"aile içi {within / withinCount}, aileler arası {between / betweenCount}");
    }

    // Aynı aile, aynı başlangıç yeri: grupları yalnız kuvvet yerleşimi ayırabilir.
    [Fact]
    public void Simulation_separates_groups_that_start_in_the_same_place()
    {
        var sources = Enumerable.Range(1, 40)
            .Select(id => id % 2 == 0
                ? Source(id, ["woody"], votes: id, "cedar", "vetiver", "pine")
                : Source(id, ["oud"], votes: id, "saffron", "incense", "myrrh"))
            .ToList();

        var map = ScentIndex.Build(sources).Map;

        var pairs = map.SelectMany(a => map.Where(b => b.Id > a.Id), (a, b) => (Same: a.Id % 2 == b.Id % 2, Distance: Distance(a, b))).ToList();
        var within = pairs.Where(p => p.Same).Average(p => p.Distance);
        var between = pairs.Where(p => !p.Same).Average(p => p.Distance);
        Assert.True(between > 1.5 * within, $"grup içi {within}, gruplar arası {between}");
    }

    [Fact]
    public void Outsider_lands_between_its_three_closest()
    {
        var sources = Varied(400);
        sources.Add(Source(1000, ["leather", "citrus", "rose"], votes: 0, "note3"));
        var index = ScentIndex.Build(sources);
        var map = index.Map.ToDictionary(p => p.Id);
        Assert.DoesNotContain(1000, map.Keys);

        var closest = index.Nearest(1000, sources.Count).Where(n => map.ContainsKey(n.Id)).Take(3).ToList();
        var total = closest.Sum(n => n.Similarity);
        var point = Assert.Single(index.Locate([1000]));

        Assert.Equal(1000, point.Id);
        Assert.Equal(closest.Sum(n => map[n.Id].X * n.Similarity) / total, point.X, 9);
        Assert.Equal(closest.Sum(n => map[n.Id].Y * n.Similarity) / total, point.Y, 9);
    }

    [Fact]
    public void Locate_keeps_map_points_and_skips_unplaceable_ids()
    {
        var sources = Varied(5);
        sources.Add(Source(50, [], votes: 1, "note1"));
        var index = ScentIndex.Build(sources);

        // Bilinmeyen ve akorsuz Id yerleştirilmez.
        Assert.Equal([index.Map.Single(p => p.Id == 3)], index.Locate([77, 3, 50]));
    }
}
