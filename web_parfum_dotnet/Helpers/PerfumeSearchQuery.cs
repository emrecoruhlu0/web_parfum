using Microsoft.EntityFrameworkCore;
using Npgsql;
using WebParfum.Models;

namespace WebParfum.Helpers;

// Search ve Index action'larının paylaştığı arama mantığı.
// pg_trgm + unaccent destekli SearchKey kolonu üzerinden çalışır.
// Önce tüm token'ların aynen geçtiği (ILIKE substring) parfümler aranır; hiç yoksa
// yazım hatası toleransı devreye girer: (ILIKE) OR (token <% SearchKey). Tokenlar AND'lenir.
// <% operatörü GIN indeksini kullanır, word_similarity() > x karşılaştırması kullanamaz.
// Eşik bağlantı ayarından gelir: WithSearchThreshold.
public static class PerfumeSearchQuery
{
    private const int SuggestionCandidateLimit = 200;
    private const string ThresholdOption = "-c pg_trgm.word_similarity_threshold=0.4";

    public static string WithSearchThreshold(string? connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        builder.Options = $"{builder.Options} {ThresholdOption}".Trim();
        return builder.ConnectionString;
    }

    public static async Task<IQueryable<Perfume>> ApplySearchAsync(this IQueryable<Perfume> source, string? raw) =>
        (await source.MatchAsync(raw)).Query;

    // Autocomplete için: birebir eşleşme on binlerce satır olabilir, benzerlik sıralaması
    // hepsinde hesaplanmasın diye adı/markası eşleşen en popüler adaylara indirilir.
    // Yazım hatalı aramada eleme yapılmaz; doğru sonucu benzerlik belirler.
    public static async Task<IQueryable<Perfume>> SuggestionCandidatesAsync(this IQueryable<Perfume> source, string raw)
    {
        var (query, isExact) = await source.MatchAsync(raw);
        if (!isExact) return query;

        var prefix = SearchNormalizer.Normalize(raw) + "%";
        var patterns = SearchNormalizer.Tokenize(raw).Select(t => $"%{t}%").ToArray();
        return query
            .OrderByDescending(p => EF.Functions.ILike(p.SearchKeyName!, prefix))
            .ThenByDescending(p => patterns.All(x => EF.Functions.ILike(p.SearchKeyName!, x)))
            .ThenByDescending(p => p.RatingCount ?? 0)
            .ThenBy(p => p.Id)
            .Take(SuggestionCandidateLimit);
    }

    private static async Task<(IQueryable<Perfume> Query, bool IsExact)> MatchAsync(this IQueryable<Perfume> source, string? raw)
    {
        var tokens = SearchNormalizer.Tokenize(raw);
        if (tokens.Length == 0) return (source, false);

        var exact = source;
        var fuzzy = source;
        foreach (var token in tokens)
        {
            var like = $"%{token}%";
            exact = exact.Where(p => EF.Functions.ILike(p.SearchKey!, like));
            fuzzy = fuzzy.Where(p =>
                EF.Functions.ILike(p.SearchKey!, like) ||
                EF.Functions.TrigramsAreWordSimilar(token, p.SearchKey!));
        }
        return await exact.AnyAsync() ? (exact, true) : (fuzzy, false);
    }
}
