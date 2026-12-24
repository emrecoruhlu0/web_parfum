using System.Text.RegularExpressions;
using WebParfum.Helpers;
using WebParfum.Models;
using WebParfum.ViewModels;

namespace WebParfum.Tests;

public class ScentProfileTests
{
    private static Perfume Make(string? top = null, string? middle = null, string? basis = null,
                                params string[] accords) => new()
    {
        TopNotes = top,
        MiddleNotes = middle,
        BaseNotes = basis,
        Accord1 = accords.ElementAtOrDefault(0),
        Accord2 = accords.ElementAtOrDefault(1),
        Accord3 = accords.ElementAtOrDefault(2),
        Accord4 = accords.ElementAtOrDefault(3),
        Accord5 = accords.ElementAtOrDefault(4),
    };

    private static ScentProfileViewModel From(Perfume p) => ScentProfileViewModel.From(p, false);

    [Fact]
    public void Three_note_layers()
    {
        var vm = From(Make("bergamot", "lavender", "cedar", "citrus", "amber"));

        Assert.Equal(["Üst notalar", "Kalp notaları", "Baz notalar"], vm.Layers.Select(l => l.Label));
        Assert.Equal(["sise", "cark", "imza"], vm.Views);
    }

    [Fact]
    public void Missing_layer_is_skipped()
    {
        var vm = From(Make("bergamot", "  ", "cedar", "citrus"));

        Assert.Equal(["Üst notalar", "Baz notalar"], vm.Layers.Select(l => l.Label));
    }

    [Fact]
    public void At_most_five_stripes()
    {
        var vm = From(Make("rose, lemon, apple, pear, peach, plum, lime, yuzu"));

        var layer = Assert.Single(vm.Layers);
        Assert.Equal(5, layer.Colors.Count);
        Assert.Equal(NoteVisual.Get("rose").Hex, layer.Colors[0]);
    }

    [Fact]
    public void Notes_without_accords()
    {
        var vm = From(Make("bergamot"));

        Assert.Equal(["sise"], vm.Views);
    }

    [Fact]
    public void Accords_without_notes()
    {
        var vm = From(Make(accords: ["citrus", "Woody"]));

        Assert.Empty(vm.Layers);
        Assert.Equal(["sise", "cark", "imza"], vm.Views);
        Assert.Equal([new ScentAccordDto("citrus", 0), new ScentAccordDto("woody", 7)], vm.Accords);
    }

    [Fact]
    public void No_scent_data()
    {
        Assert.Empty(From(Make()).Views);
    }

    [Fact]
    public void Only_unknown_accords()
    {
        var vm = From(Make(accords: ["qwerty"]));

        Assert.Equal(["sise"], vm.Views);
        Assert.Null(Assert.Single(vm.Accords).Family);
    }

    [Fact]
    public void Js_families_match()
    {
        var pairs = Regex.Matches(VisualsScript(), @"name:\s*'([^']+)',\s*hex:\s*'(#[0-9a-f]{6})'")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value));

        Assert.Equal(ScentFamily.All.Select(f => (f.Name, f.Hex)), pairs);
    }

    [Fact]
    public void Js_rank_weights_match()
    {
        var list = Regex.Match(VisualsScript(), @"RANK_WEIGHTS\s*=\s*\[([^\]]+)\]").Groups[1].Value;
        var weights = list.Split(',')
            .Select(w => double.Parse(w, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(Enumerable.Range(0, 5).Select(ScentFamily.RankWeight), weights);
    }

    private static string VisualsScript()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "web_parfum_dotnet", "wwwroot", "js", "scent-visuals.js");
            if (File.Exists(path)) return File.ReadAllText(path);
        }
        throw new FileNotFoundException("scent-visuals.js");
    }
}
