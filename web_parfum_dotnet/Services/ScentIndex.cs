using WebParfum.Helpers;

namespace WebParfum.Services;

public record ScentSource(int Id, int RatingCount, List<string> Accords, List<string> Notes);

public record ScentNeighbor(int Id, double Similarity);

// Parfümlerin koku vektörleri: kurulduktan sonra değişmez, istekler arasında paylaşılır.
public class ScentIndex
{
    private const double FamilyFactor = 0.6;
    private const double NoteWeight = 0.25;

    // Features artan sıralı; Values aynı sırada ve vektör birim uzunlukta.
    private sealed record Entry(int Id, int RatingCount, bool HasAccord, int[] Features, float[] Values);

    private readonly Entry[] entries;
    private readonly Dictionary<int, int> positions;
    private readonly int featureCount;

    private ScentIndex(Entry[] entries, int featureCount)
    {
        this.entries = entries;
        this.featureCount = featureCount;
        positions = new Dictionary<int, int>(entries.Length);
        for (var i = 0; i < entries.Length; i++) positions[entries[i].Id] = i;

        MostRatedId = entries
            .Where(e => e.HasAccord)
            .OrderByDescending(e => e.RatingCount)
            .ThenBy(e => e.Id)
            .Select(e => (int?)e.Id)
            .FirstOrDefault();
    }

    public int Count => entries.Length;

    public int? MostRatedId { get; }

    public static ScentIndex Build(IEnumerable<ScentSource> sources)
    {
        var featureIds = new Dictionary<string, int>(StringComparer.Ordinal);
        var vector = new SortedDictionary<int, double>();
        var entries = new List<Entry>();

        void Add(string feature, double weight)
        {
            if (weight <= 0) return;
            if (!featureIds.TryGetValue(feature, out var id))
                featureIds.Add(feature, id = featureIds.Count);
            vector.TryAdd(id, weight);
        }

        foreach (var source in sources)
        {
            vector.Clear();

            for (var rank = 0; rank < source.Accords.Count; rank++)
                Add("a:" + source.Accords[rank], ScentFamily.RankWeight(rank));

            var families = ScentFamily.Weights(source.Accords);
            for (var i = 0; i < families.Length; i++)
                Add("f:" + ScentFamily.All[i].Name, families[i] * FamilyFactor);

            foreach (var note in source.Notes)
                Add("n:" + note, NoteWeight);

            var length = Math.Sqrt(vector.Values.Sum(v => v * v));
            entries.Add(new Entry(
                source.Id,
                source.RatingCount,
                source.Accords.Count > 0,
                [.. vector.Keys],
                [.. vector.Values.Select(v => (float)(v / length))]));
        }

        return new ScentIndex([.. entries], featureIds.Count);
    }

    // Kosinüs benzerliğine göre en yakınlar; eşitlikte oy sayısı, sonra küçük Id.
    public List<ScentNeighbor> Nearest(int id, int take)
    {
        if (take <= 0 || !positions.TryGetValue(id, out var position)) return [];

        var target = entries[position];
        var dense = new float[featureCount];
        for (var k = 0; k < target.Features.Length; k++)
            dense[target.Features[k]] = target.Values[k];

        // En kötü aday kuyruğun başında durur, dolunca o düşer.
        var best = new PriorityQueue<ScentNeighbor, (double Similarity, int RatingCount, int NegativeId)>(take + 1);
        foreach (var entry in entries)
        {
            if (!entry.HasAccord || entry.Id == id) continue;

            var dot = 0.0;
            var features = entry.Features;
            var values = entry.Values;
            for (var k = 0; k < features.Length; k++)
                dot += dense[features[k]] * values[k];

            // Yuvarlama: kayan nokta farkı eşitliği bozmasın.
            var similarity = Math.Round(dot, 6);
            if (similarity <= 0) continue;

            var neighbor = new ScentNeighbor(entry.Id, similarity);
            var priority = (similarity, entry.RatingCount, -entry.Id);
            if (best.Count < take) best.Enqueue(neighbor, priority);
            else best.EnqueueDequeue(neighbor, priority);
        }

        var result = new List<ScentNeighbor>(best.Count);
        while (best.Count > 0) result.Add(best.Dequeue());
        result.Reverse();
        return result;
    }
}
