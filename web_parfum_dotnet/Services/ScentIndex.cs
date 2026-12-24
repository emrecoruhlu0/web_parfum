using WebParfum.Helpers;

namespace WebParfum.Services;

public record ScentSource(int Id, int RatingCount, List<string> Accords, List<string> Notes);

public record ScentNeighbor(int Id, double Similarity);

// Haritadaki yer; X ve Y 0-1 arasındadır.
public record MapPoint(int Id, double X, double Y);

// Parfümlerin koku vektörleri: kurulduktan sonra değişmez, istekler arasında paylaşılır.
public class ScentIndex
{
    private const double FamilyFactor = 0.6;
    private const double NoteWeight = 0.25;

    private const int MapSize = 400;
    private const int MapLinks = 6;
    private const int MapRounds = 420;
    // Bağsız kümeler sonsuza dek uzaklaşmasın diye merkeze hafif çekim.
    private const double Gravity = 0.05;

    // Features artan sıralı; Values aynı sırada ve vektör birim uzunlukta.
    private sealed record Entry(int Id, int RatingCount, bool HasAccord, int[] Features, float[] Values);

    private readonly Entry[] entries;
    private readonly Dictionary<int, int> positions;
    private readonly int featureCount;
    // Özellik numarası -> aile sırası.
    private readonly Dictionary<int, int> familyFeatures;
    private readonly Lazy<MapLayout> map;

    private sealed record MapLayout(Entry[] Entries, MapPoint[] Points, Dictionary<int, MapPoint> ById);

    private ScentIndex(Entry[] entries, int featureCount, Dictionary<int, int> familyFeatures)
    {
        this.entries = entries;
        this.featureCount = featureCount;
        this.familyFeatures = familyFeatures;
        // Dizin isteklerce paylaşılır; yerleşim ilk istekte, tek iş parçacığında hesaplanır.
        map = new Lazy<MapLayout>(LayOut, LazyThreadSafetyMode.ExecutionAndPublication);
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

    // En çok oy alan 400 akorlu parfümün yerleşimi.
    public IReadOnlyList<MapPoint> Map => map.Value.Points;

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

        var familyFeatures = new Dictionary<int, int>();
        foreach (var family in ScentFamily.All)
            if (featureIds.TryGetValue("f:" + family.Name, out var id))
                familyFeatures.Add(id, family.Index);

        return new ScentIndex([.. entries], featureIds.Count, familyFeatures);
    }

    // Kosinüs benzerliğine göre en yakınlar; eşitlikte oy sayısı, sonra küçük Id.
    public List<ScentNeighbor> Nearest(int id, int take)
    {
        if (take <= 0 || !positions.TryGetValue(id, out var position)) return [];

        return Closest(entries[position], entries, take);
    }

    // Haritadaki parfüm kendi yerinde; dışarıdaki, en benzer üç harita parfümünün
    // benzerlik ağırlıklı ortasında durur. Diğer noktalar oynamaz.
    public List<MapPoint> Locate(IEnumerable<int> ids)
    {
        var layout = map.Value;
        var result = new List<MapPoint>();
        foreach (var id in ids)
        {
            if (layout.ById.TryGetValue(id, out var point))
            {
                result.Add(point);
                continue;
            }
            if (!positions.TryGetValue(id, out var position) || !entries[position].HasAccord) continue;

            var anchors = Closest(entries[position], layout.Entries, 3);
            var total = anchors.Sum(a => a.Similarity);
            if (total <= 0) continue;

            result.Add(new MapPoint(id,
                anchors.Sum(a => layout.ById[a.Id].X * a.Similarity) / total,
                anchors.Sum(a => layout.ById[a.Id].Y * a.Similarity) / total));
        }
        return result;
    }

    private List<ScentNeighbor> Closest(Entry target, Entry[] pool, int take)
    {
        var dense = new float[featureCount];
        for (var k = 0; k < target.Features.Length; k++)
            dense[target.Features[k]] = target.Values[k];

        // En kötü aday kuyruğun başında durur, dolunca o düşer.
        var best = new PriorityQueue<ScentNeighbor, (double Similarity, int RatingCount, int NegativeId)>(take + 1);
        foreach (var entry in pool)
        {
            if (!entry.HasAccord || entry.Id == target.Id) continue;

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

    // Kuvvet yönlendirmeli yerleşim: en yakın 6'ya çekim, bütün çiftler arasında
    // itme, azalan adım. Rastgele sayı yok, aynı kaynak aynı haritayı verir.
    private MapLayout LayOut()
    {
        var chosen = entries
            .Where(e => e.HasAccord)
            .OrderByDescending(e => e.RatingCount)
            .ThenBy(e => e.Id)
            .Take(MapSize)
            .ToArray();
        var count = chosen.Length;
        var x = new double[count];
        var y = new double[count];
        var order = new Dictionary<int, int>(count);
        for (var i = 0; i < count; i++)
        {
            (x[i], y[i]) = Start(chosen[i]);
            order[chosen[i].Id] = i;
        }

        var links = new List<(int From, int To, double Weight)>(count * MapLinks);
        for (var i = 0; i < count; i++)
            foreach (var neighbor in Closest(chosen[i], chosen, MapLinks))
                links.Add((i, order[neighbor.Id], neighbor.Similarity));

        // İdeal aralık: birim yarıçaplı alana yayılmış nokta başına düşen kenar.
        var spacing = Math.Sqrt(Math.PI / Math.Max(count, 1));
        var repulsion = spacing * spacing;
        var moveX = new double[count];
        var moveY = new double[count];
        for (var round = 0; round < MapRounds; round++)
        {
            for (var i = 0; i < count; i++)
            {
                moveX[i] = -x[i] * Gravity;
                moveY[i] = -y[i] * Gravity;
            }

            for (var i = 0; i < count; i++)
                for (var j = i + 1; j < count; j++)
                {
                    var dx = x[i] - x[j];
                    var dy = y[i] - y[j];
                    var force = repulsion / Math.Max(dx * dx + dy * dy, 1e-6);
                    moveX[i] += dx * force;
                    moveY[i] += dy * force;
                    moveX[j] -= dx * force;
                    moveY[j] -= dy * force;
                }

            foreach (var (from, to, weight) in links)
            {
                var dx = x[from] - x[to];
                var dy = y[from] - y[to];
                var force = Math.Sqrt(dx * dx + dy * dy) / spacing * weight;
                moveX[from] -= dx * force;
                moveY[from] -= dy * force;
                moveX[to] += dx * force;
                moveY[to] += dy * force;
            }

            var step = 0.1 * (MapRounds - round) / MapRounds;
            for (var i = 0; i < count; i++)
            {
                var length = Math.Sqrt(moveX[i] * moveX[i] + moveY[i] * moveY[i]);
                if (length <= 0) continue;

                var scale = Math.Min(step, length) / length;
                x[i] += moveX[i] * scale;
                y[i] += moveY[i] * scale;
            }
        }

        // Tek ölçek: iki eksende uzaklıklar aynı oranda kalır.
        double midX = 0, midY = 0, span = 0;
        if (count > 0)
        {
            midX = (x.Min() + x.Max()) / 2;
            midY = (y.Min() + y.Max()) / 2;
            span = Math.Max(x.Max() - x.Min(), y.Max() - y.Min());
        }
        double Scale(double value, double mid) => span > 0 ? Math.Clamp(0.5 + (value - mid) / span, 0, 1) : 0.5;

        var points = new MapPoint[count];
        for (var i = 0; i < count; i++)
            points[i] = new MapPoint(chosen[i].Id, Scale(x[i], midX), Scale(y[i], midY));

        return new MapLayout(chosen, points, points.ToDictionary(p => p.Id));
    }

    // Başlangıç: aile ağırlıklarının çarktaki yönleri toplamı ve Id'den gelen küçük kayma.
    private (double X, double Y) Start(Entry entry)
    {
        double sumX = 0, sumY = 0, total = 0;
        for (var k = 0; k < entry.Features.Length; k++)
        {
            if (!familyFeatures.TryGetValue(entry.Features[k], out var family)) continue;

            var angle = 2 * Math.PI * family / ScentFamily.All.Count;
            sumX += Math.Sin(angle) * entry.Values[k];
            sumY -= Math.Cos(angle) * entry.Values[k];
            total += entry.Values[k];
        }
        if (total > 0)
        {
            sumX /= total;
            sumY /= total;
        }

        // Altın açı: ardışık Id'ler birbirinden uzağa kayar.
        var turn = entry.Id * 2.399963229728653;
        var radius = 0.02 + 0.08 * (entry.Id * 0.6180339887498949 % 1);
        return (sumX + radius * Math.Cos(turn), sumY + radius * Math.Sin(turn));
    }
}
