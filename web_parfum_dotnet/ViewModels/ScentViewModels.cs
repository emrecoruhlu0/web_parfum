using WebParfum.Helpers;
using WebParfum.Models;

namespace WebParfum.ViewModels;

public record ScentAccordDto(string Name, int? Family);

public record NoteLayerDto(string Label, List<string> Colors);

// Parfüm sayfasındaki koku profili kartı (_ScentProfile).
public class ScentProfileViewModel
{
    private const int MaxStripes = 5;

    public required Perfume Perfume { get; init; }
    public bool LinkAccords { get; init; }
    public required List<ScentAccordDto> Accords { get; init; }
    public required double[] Families { get; init; }
    public required List<NoteLayerDto> Layers { get; init; }
    public required IReadOnlyList<string> Views { get; init; }

    public static ScentProfileViewModel From(Perfume p, bool linkAccords)
    {
        var names = ScentFamily.Accords(p);
        var families = ScentFamily.Weights(names);
        var layers = new[] { ("Üst notalar", p.TopNotes), ("Kalp notaları", p.MiddleNotes), ("Baz notalar", p.BaseNotes) }
            .Select(t => new NoteLayerDto(t.Item1,
                NoteVisual.Split(t.Item2).Take(MaxStripes).Select(n => NoteVisual.Get(n).Hex).ToList()))
            .Where(l => l.Colors.Count > 0)
            .ToList();

        // Çark ve İmza en az bir tanınan aile ister.
        string[] views = layers.Count == 0 && names.Count == 0 ? []
            : families.Any(w => w > 0) ? ["sise", "cark", "imza"]
            : ["sise"];

        return new ScentProfileViewModel
        {
            Perfume = p,
            LinkAccords = linkAccords,
            Accords = names.Select(a => new ScentAccordDto(a, ScentFamily.Of(a)?.Index)).ToList(),
            Families = families,
            Layers = layers,
            Views = views,
        };
    }
}
