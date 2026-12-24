using WebParfum.Services;

namespace WebParfum.Tests;

public class ScentIndexTests
{
    private static ScentSource Source(int id, string[] accords, string[]? notes = null, int votes = 0) =>
        new(id, votes, [.. accords], [.. notes ?? []]);

    private static List<int> Ids(ScentIndex index, int id, int take = 10) =>
        index.Nearest(id, take).Select(n => n.Id).ToList();

    [Fact]
    public void Excludes_itself()
    {
        var index = ScentIndex.Build([Source(1, ["citrus"]), Source(2, ["citrus"])]);

        Assert.Equal([2], Ids(index, 1));
    }

    [Fact]
    public void Accord_order_matters()
    {
        var index = ScentIndex.Build([
            Source(1, ["citrus", "woody", "musky"]),
            Source(2, ["musky", "woody", "citrus"], votes: 100),
            Source(3, ["citrus", "woody", "musky"]),
        ]);

        Assert.Equal([3, 2], Ids(index, 1));
    }

    [Fact]
    public void Same_family_is_closer()
    {
        var index = ScentIndex.Build([Source(1, ["rose"]), Source(2, ["violet"]), Source(3, ["leather"])]);

        Assert.Equal([2], Ids(index, 1));
    }

    [Fact]
    public void Middle_and_base_notes_count()
    {
        // Servis üç nota katmanını tek listede verir; ortak nota öne geçirmeli.
        var index = ScentIndex.Build([
            Source(1, ["citrus"], ["bergamot", "jasmine", "cedar"]),
            Source(2, ["citrus"], ["pear"], votes: 100),
            Source(3, ["citrus"], ["cedar"]),
        ]);

        Assert.Equal([3, 2], Ids(index, 1));
    }

    [Fact]
    public void Accord_and_note_names_do_not_mix()
    {
        var index = ScentIndex.Build([Source(1, [], ["vanilla"]), Source(2, ["vanilla"])]);

        Assert.Empty(Ids(index, 1));
    }

    [Fact]
    public void Ties_use_votes_then_id()
    {
        var index = ScentIndex.Build([
            Source(1, ["citrus"]),
            Source(2, ["citrus"], votes: 50),
            Source(4, ["citrus"], votes: 90),
            Source(3, ["citrus"], votes: 90),
        ]);

        Assert.Equal([3, 4, 2], Ids(index, 1));
        Assert.Equal([3, 4], Ids(index, 1, take: 2));
    }

    [Fact]
    public void Candidates_need_an_accord()
    {
        var index = ScentIndex.Build([
            Source(1, ["citrus"], ["bergamot"]),
            Source(2, [], ["bergamot"]),
        ]);

        Assert.Empty(Ids(index, 1));
        Assert.Equal([1], Ids(index, 2));
    }

    [Fact]
    public void Unknown_accords_still_make_a_candidate()
    {
        var index = ScentIndex.Build([Source(1, ["mineral"]), Source(2, ["mineral"])]);

        Assert.Equal([2], Ids(index, 1));
    }

    [Fact]
    public void Unknown_id_is_empty()
    {
        var index = ScentIndex.Build([Source(1, ["citrus"])]);

        Assert.Empty(index.Nearest(99, 10));
    }

    [Fact]
    public void Similarity_value()
    {
        var index = ScentIndex.Build([Source(1, ["citrus"]), Source(2, ["citrus", "woody"])]);

        var neighbor = Assert.Single(index.Nearest(1, 10));
        var expected = (1 + 0.36) / (Math.Sqrt(1.36) * Math.Sqrt(1 + 0.36 + 0.7056 + 0.254016));
        Assert.Equal(expected, neighbor.Similarity, 4);
    }

    [Fact]
    public void Most_rated_needs_an_accord_and_prefers_small_id()
    {
        var index = ScentIndex.Build([
            Source(1, [], ["vanilla"], votes: 500),
            Source(4, ["citrus"], votes: 90),
            Source(3, ["rose"], votes: 90),
            Source(2, ["rose"], votes: 10),
        ]);

        Assert.Equal(3, index.MostRatedId);
        Assert.Null(ScentIndex.Build([]).MostRatedId);
    }
}
