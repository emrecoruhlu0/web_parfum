using WebParfum.Models;

namespace WebParfum.Helpers;

public record ScentFamilyInfo(int Index, string Name, string Hex);

// Akorları 11 koku ailesine bağlar. Koku profili, benzerlik ve yakınlık
// sayfasının ortak kaynağı; akor başına renk/ikon için AccordVisual kullanılır.
public static class ScentFamily
{
    // Sıra çarktaki sıradır; her yerde sabit kalır.
    public static IReadOnlyList<ScentFamilyInfo> All { get; } = Array.AsReadOnly(new ScentFamilyInfo[]
    {
        new(0, "Narenciye", "#f5b441"),
        new(1, "Meyvemsi", "#e25c4a"),
        new(2, "Çiçeksi", "#e688b5"),
        new(3, "Pudralı, misk", "#dbb5ad"),
        new(4, "Tatlı", "#e0c084"),
        new(5, "Amber", "#c97f2e"),
        new(6, "Baharatlı", "#c84630"),
        new(7, "Odunsu", "#8b5e3c"),
        new(8, "Deri, duman", "#6f6a75"),
        new(9, "Yeşil", "#7bb661"),
        new(10, "Ferah", "#4aa3df"),
    });

    private static readonly Dictionary<string, ScentFamilyInfo> Map = BuildMap(
        ["citrus"],
        ["fruity", "tropical", "cherry"],
        ["floral", "white floral", "yellow floral", "rose", "violet", "tuberose"],
        ["powdery", "musky", "musk", "iris"],
        ["sweet", "vanilla", "gourmand", "caramel", "honey", "cacao", "chocolate", "coffee", "creamy",
         "almond", "nutty", "lactonic", "coconut"],
        ["amber", "oriental", "resinous", "balsamic"],
        ["cinnamon", "spicy"],
        ["woody", "woods", "oud", "earthy", "patchouli"],
        ["leather", "leathery", "smoky", "tobacco", "animal", "animalic"],
        ["green", "herbal", "aromatic", "lavender", "fougère", "anis", "mossy", "chypre"],
        ["fresh", "aquatic", "marine", "ozonic", "salty", "aldehydic"]);

    // Akor ağırlıkları, sıraya göre.
    private static readonly double[] RankWeights = [1.00, 0.84, 0.68, 0.52, 0.36];

    private static Dictionary<string, ScentFamilyInfo> BuildMap(params string[][] keysByFamily)
    {
        var map = new Dictionary<string, ScentFamilyInfo>(StringComparer.Ordinal);
        for (var i = 0; i < keysByFamily.Length; i++)
            foreach (var key in keysByFamily[i])
                map.Add(key, All[i]);
        return map;
    }

    public static ScentFamilyInfo? Of(string? accord)
    {
        if (string.IsNullOrWhiteSpace(accord)) return null;
        var name = accord.Trim().ToLowerInvariant();

        // "fresh spicy" Ferah değil Baharatlı sayılır.
        if (name.Contains("spicy", StringComparison.Ordinal)) return Map["spicy"];
        if (Map.TryGetValue(name, out var family)) return family;

        // Birleşik adlar: tanınan ilk kelimenin ailesi.
        foreach (var word in name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (Map.TryGetValue(word, out family)) return family;
        return null;
    }

    public static List<string> Accords(Perfume p) =>
        new[] { p.Accord1, p.Accord2, p.Accord3, p.Accord4, p.Accord5 }
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => a!.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

    // rank 0 tabanlıdır; beşinciden sonrası hesaba girmez.
    public static double RankWeight(int rank) =>
        rank >= 0 && rank < RankWeights.Length ? RankWeights[rank] : 0;

    // Aile sırasına göre 11 toplam. Tanınmayan akor atlanır ama sırasını korur.
    public static double[] Weights(IReadOnlyList<string> accords)
    {
        var weights = new double[All.Count];
        for (var rank = 0; rank < accords.Count; rank++)
            if (Of(accords[rank]) is { } family)
                weights[family.Index] += RankWeight(rank);
        return weights;
    }

    // En ağır aile; eşitlikte akoru önde olan kazanır.
    public static ScentFamilyInfo? Dominant(IReadOnlyList<string> accords)
    {
        var weights = Weights(accords);
        ScentFamilyInfo? best = null;
        foreach (var accord in accords)
        {
            // 1e-9: eşit toplamlar kayan noktada birebir aynı çıkmayabilir.
            if (Of(accord) is { } family && (best == null || weights[family.Index] > weights[best.Index] + 1e-9))
                best = family;
        }
        return best;
    }
}
