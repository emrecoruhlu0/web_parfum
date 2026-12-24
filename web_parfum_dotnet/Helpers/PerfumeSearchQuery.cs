using Microsoft.EntityFrameworkCore;
using Npgsql;
using WebParfum.Models;

namespace WebParfum.Helpers;

// Search ve Index action'larının paylaştığı arama mantığı.
// pg_trgm + unaccent destekli SearchKey kolonu üzerinden çalışır.
// Her token için (ILIKE substring) OR (token <% SearchKey); tokenlar AND'lenir.
// <% operatörü GIN indeksini kullanır, word_similarity() > x karşılaştırması kullanamaz.
// Eşik bağlantı ayarından gelir: WithSearchThreshold.
// word_similarity, token'ı uzun SearchKey içindeki en yakın "kelime" ile karşılaştırır
// — kısa query'lerde standart similarity'den çok daha doğru.
public static class PerfumeSearchQuery
{
    private const string ThresholdOption = "-c pg_trgm.word_similarity_threshold=0.4";

    public static string WithSearchThreshold(string? connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        builder.Options = $"{builder.Options} {ThresholdOption}".Trim();
        return builder.ConnectionString;
    }

    public static IQueryable<Perfume> ApplySearch(this IQueryable<Perfume> source, string? raw)
    {
        var tokens = SearchNormalizer.Tokenize(raw);
        if (tokens.Length == 0) return source;

        var query = source;
        foreach (var t in tokens)
        {
            var like = $"%{t}%";
            var token = t;
            query = query.Where(p =>
                EF.Functions.ILike(p.SearchKey!, like) ||
                EF.Functions.TrigramsAreWordSimilar(token, p.SearchKey!));
        }
        return query;
    }
}
