using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using WebParfum.Data;
using WebParfum.Helpers;
using WebParfum.Models;

namespace WebParfum.Services;

// Tek bir değeri bellekte tutar; aynı anda gelen istekler tek yükleme bekler.
public class RefreshableCache<T>(Func<Task<T>> load, TimeSpan lifetime, TimeProvider time)
{
    private sealed record Entry(T Value, int Version, DateTimeOffset LoadedAt);

    private readonly SemaphoreSlim gate = new(1);
    private volatile Entry? entry;
    private int version;

    public async Task<T> GetAsync()
    {
        if (Fresh() is { } hit) return hit.Value;

        await gate.WaitAsync();
        try
        {
            if (Fresh() is { } loaded) return loaded.Value;

            // Yükleme sürerken Invalidate gelirse bu sonuç eski sürümle kalır, tekrar kullanılmaz.
            var started = Volatile.Read(ref version);
            var value = await load();
            entry = new Entry(value, started, time.GetUtcNow());
            return value;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Invalidate() => Interlocked.Increment(ref version);

    private Entry? Fresh() =>
        entry is { } e && e.Version == Volatile.Read(ref version) && time.GetUtcNow() - e.LoadedAt < lifetime
            ? e
            : null;
}

// "Benzer parfümler" ve yakınlık hesabının tek kaynağı.
public class ScentSimilarityService(IServiceScopeFactory scopes, ILogger<ScentSimilarityService> logger)
{
    private readonly RefreshableCache<ScentIndex> cache =
        new(() => LoadAsync(scopes, logger), TimeSpan.FromHours(6), TimeProvider.System);

    public Task<ScentIndex> GetIndexAsync() => cache.GetAsync();

    public void Invalidate() => cache.Invalidate();

    // İlk ziyaretçi beklemesin diye açılıştan sonra arka planda çağrılır. Hata uygulamayı
    // etkilemez, dizini sonraki istek kurar.
    public async Task WarmUpAsync()
    {
        try
        {
            var index = await GetIndexAsync();
            _ = index.Map; // harita yerleşimi de ilk istekte hesaplanmasın
        }
        catch (Exception e)
        {
            logger.LogError(e, "Koku dizini açılışta kurulamadı, sonraki istekte yeniden denenecek.");
        }
    }

    public async Task<List<PerfumeRecommendation>> FindSimilarAsync(AppDbContext db, int perfumeId, int take = 6)
    {
        var index = await GetIndexAsync();
        var neighbors = index.Nearest(perfumeId, take);
        if (neighbors.Count == 0) return [];

        // Hedef de aynı sorguda gelir; ortak akorlar için gerekli.
        var ids = neighbors.Select(n => n.Id).Append(perfumeId).ToList();
        var perfumes = await db.Perfumes
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        if (!perfumes.TryGetValue(perfumeId, out var target)) return [];
        var targetAccords = ScentFamily.Accords(target).ToHashSet();

        var result = new List<PerfumeRecommendation>(neighbors.Count);
        foreach (var neighbor in neighbors)
        {
            // Dizin kurulduktan sonra silinmiş kayıt atlanır.
            if (!perfumes.TryGetValue(neighbor.Id, out var perfume)) continue;

            var matching = ScentFamily.Accords(perfume).Where(targetAccords.Contains).Take(3).ToList();
            result.Add(new PerfumeRecommendation(perfume, neighbor.Similarity, neighbor.Similarity, 0, matching));
        }
        return result;
    }

    private static async Task<ScentIndex> LoadAsync(IServiceScopeFactory scopes, ILogger logger)
    {
        var watch = Stopwatch.StartNew();
        var index = await BuildIndexAsync(scopes);

        logger.LogInformation(
            "Koku dizini kuruldu: {Elapsed} ms, {Count} parfüm.", watch.ElapsedMilliseconds, index.Count);
        return index;
    }

    private static async Task<ScentIndex> BuildIndexAsync(IServiceScopeFactory scopes)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rows = db.Perfumes
            .AsNoTracking()
            .Select(p => new Perfume
            {
                Id = p.Id,
                RatingCount = p.RatingCount,
                TopNotes = p.TopNotes,
                MiddleNotes = p.MiddleNotes,
                BaseNotes = p.BaseNotes,
                Accord1 = p.Accord1,
                Accord2 = p.Accord2,
                Accord3 = p.Accord3,
                Accord4 = p.Accord4,
                Accord5 = p.Accord5,
            })
            .AsAsyncEnumerable();

        var sources = new List<ScentSource>();
        await foreach (var p in rows)
        {
            var accords = ScentFamily.Accords(p);
            var notes = new[] { p.TopNotes, p.MiddleNotes, p.BaseNotes }
                .SelectMany(NoteVisual.Split)
                .Select(n => n.ToLowerInvariant())
                .Distinct()
                .ToList();
            if (accords.Count == 0 && notes.Count == 0) continue;

            sources.Add(new ScentSource(p.Id, p.RatingCount ?? 0, accords, notes));
        }

        return ScentIndex.Build(sources);
    }
}
