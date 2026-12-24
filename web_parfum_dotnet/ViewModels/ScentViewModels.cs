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

    // Dolu nota katmanları; hem şişe hem yazılı piramit bu listeyi kullanır.
    public static List<(string Css, string Label, string Notes)> NoteTiers(Perfume p) =>
        new[] { ("top", "Üst notalar", p.TopNotes), ("heart", "Kalp notaları", p.MiddleNotes), ("base", "Baz notalar", p.BaseNotes) }
            .Where(t => NoteVisual.Split(t.Item3).Any())
            .Select(t => (t.Item1, t.Item2, t.Item3!))
            .ToList();

    public static ScentProfileViewModel From(Perfume p, bool linkAccords)
    {
        var names = ScentFamily.Accords(p);
        var families = ScentFamily.Weights(names);
        var layers = NoteTiers(p)
            .Select(t => new NoteLayerDto(t.Label,
                NoteVisual.Split(t.Notes).Take(MaxStripes).Select(n => NoteVisual.Get(n).Hex).ToList()))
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
