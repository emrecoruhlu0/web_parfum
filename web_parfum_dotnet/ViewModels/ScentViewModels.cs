using System.Text.Json;
using WebParfum.Helpers;
using WebParfum.Models;
using WebParfum.Services;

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

// Koku yakınlığı sayfasının ve JSON adreslerinin verisi.
public record ScentPerfumeDto(
    int Id, string Name, string Brand, List<ScentAccordDto> Accords, double[] Families,
    int? Dominant, double? X, double? Y);

public record ScentNeighborDto(ScentPerfumeDto Perfume, double Similarity, List<string> Shared);

public record ScentProximityDto(ScentPerfumeDto Selected, List<ScentNeighborDto> Neighbors);

public record MapPerfumeDto(int Id, string Name, string Brand, int? Dominant, double X, double Y);

public static class ScentJson
{
    // Kaçışlama varsayılan kalır: veri sayfaya <script> içinde de gömülür.
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}

public static class ScentProximity
{
    public const int NeighborCount = 12;

    // Akorsuz parfümde yalnız nota benzerliği kalır; yakın gösterilmez.
    public static List<ScentNeighbor> Neighbors(ScentIndex index, Perfume selected) =>
        ScentFamily.Accords(selected).Count == 0 ? [] : index.Nearest(selected.Id, NeighborCount);

    // perfumes komşuların kayıtlarıdır; dizinden sonra silinmiş olan atlanır.
    public static ScentProximityDto Build(
        ScentIndex index, Perfume selected, IReadOnlyList<ScentNeighbor> neighbors,
        IReadOnlyDictionary<int, Perfume> perfumes)
    {
        var points = index.Locate(neighbors.Select(n => n.Id).Prepend(selected.Id))
            .ToDictionary(p => p.Id);

        ScentPerfumeDto Dto(Perfume p)
        {
            var accords = ScentFamily.Accords(p);
            var point = points.GetValueOrDefault(p.Id);
            return new ScentPerfumeDto(
                p.Id, p.Name, p.Brand,
                accords.Select(a => new ScentAccordDto(a, ScentFamily.Of(a)?.Index)).ToList(),
                ScentFamily.Weights(accords),
                ScentFamily.Dominant(accords)?.Index,
                point?.X, point?.Y);
        }

        var selectedAccords = ScentFamily.Accords(selected).ToHashSet();
        var result = new List<ScentNeighborDto>(neighbors.Count);
        foreach (var neighbor in neighbors)
        {
            if (!perfumes.TryGetValue(neighbor.Id, out var perfume)) continue;

            result.Add(new ScentNeighborDto(
                Dto(perfume), neighbor.Similarity,
                ScentFamily.Accords(perfume).Where(selectedAccords.Contains).ToList()));
        }
        return new ScentProximityDto(Dto(selected), result);
    }

    public static List<MapPerfumeDto> MapEntries(ScentIndex index, IReadOnlyDictionary<int, Perfume> perfumes) =>
        index.Map
            .Where(point => perfumes.ContainsKey(point.Id))
            .Select(point =>
            {
                var p = perfumes[point.Id];
                return new MapPerfumeDto(
                    p.Id, p.Name, p.Brand, ScentFamily.Dominant(ScentFamily.Accords(p))?.Index, point.X, point.Y);
            })
            .ToList();
}
