using System.Text.Json;
using WebParfum.Models;
using WebParfum.Services;
using WebParfum.ViewModels;

namespace WebParfum.Tests;

public class ProximityJsonTests
{
    private static Perfume Perfume(int id, params string[] accords) => new()
    {
        Id = id,
        Name = $"Parfüm {id}",
        Brand = "Marka",
        Accord1 = accords.ElementAtOrDefault(0),
        Accord2 = accords.ElementAtOrDefault(1),
        Accord3 = accords.ElementAtOrDefault(2),
        Accord4 = accords.ElementAtOrDefault(3),
        Accord5 = accords.ElementAtOrDefault(4),
    };

    private static ScentIndex IndexOf(IEnumerable<Perfume> perfumes, params string[] notes) =>
        ScentIndex.Build(perfumes.Select(p =>
            new ScentSource(p.Id, p.Id, WebParfum.Helpers.ScentFamily.Accords(p), [.. notes])));

    [Fact]
    public void Script_tag_in_a_name_cannot_close_the_data_block()
    {
        const string name = "L'Eau \"</script>\"";
        var selected = new ScentPerfumeDto(1, name, "Marka", [new("citrus", 0)], new double[11], 0, 0.5, 0.5);

        var json = JsonSerializer.Serialize(new ScentProximityDto(selected, []), ScentJson.Options);

        Assert.DoesNotContain("</script", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"selected\"", json);
        Assert.Equal(name, JsonSerializer.Deserialize<ScentProximityDto>(json, ScentJson.Options)!.Selected.Name);
    }

    [Fact]
    public void Neighbours_follow_the_index_and_list_every_shared_accord_in_their_own_order()
    {
        var perfumes = Enumerable.Range(2, 15).Select(id => Perfume(id, "woody"))
            .Prepend(Perfume(1, "citrus", "woody", "rose", "amber", "green"))
            .Append(Perfume(20, "green", "leather", "amber", "rose", "citrus"))
            .ToDictionary(p => p.Id);
        var index = IndexOf(perfumes.Values);

        var neighbors = ScentProximity.Neighbors(index, perfumes[1]);
        var dto = ScentProximity.Build(index, perfumes[1], neighbors, perfumes);

        Assert.Equal(12, dto.Neighbors.Count);
        Assert.Equal(index.Nearest(1, 12).Select(n => n.Id), dto.Neighbors.Select(n => n.Perfume.Id));
        Assert.Equal(["green", "amber", "rose", "citrus"], dto.Neighbors.Single(n => n.Perfume.Id == 20).Shared);
        Assert.Equal(0, dto.Selected.Dominant);
        Assert.NotNull(dto.Selected.X);
        Assert.All(dto.Neighbors, n => Assert.NotNull(n.Perfume.Y));
    }

    [Fact]
    public void Perfume_without_accords_has_no_neighbours_even_with_shared_notes()
    {
        var perfumes = new[] { Perfume(1), Perfume(2, "citrus"), Perfume(3, "woody") }.ToDictionary(p => p.Id);
        var index = IndexOf(perfumes.Values, "cedar");

        var dto = ScentProximity.Build(index, perfumes[1], ScentProximity.Neighbors(index, perfumes[1]), perfumes);

        Assert.Empty(dto.Neighbors);
        Assert.Empty(dto.Selected.Accords);
        Assert.Null(dto.Selected.Dominant);
    }

    [Fact]
    public void Map_entries_skip_perfumes_that_are_gone()
    {
        var perfumes = new[] { Perfume(1, "rose"), Perfume(2, "oud") }.ToDictionary(p => p.Id);
        var index = IndexOf(perfumes.Values);
        perfumes.Remove(2);

        var entry = Assert.Single(ScentProximity.MapEntries(index, perfumes));

        Assert.Equal((1, "Parfüm 1", "Marka", 2), (entry.Id, entry.Name, entry.Brand, entry.Dominant));
    }
}
