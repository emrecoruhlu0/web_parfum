using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using WebParfum.Data;
using WebParfum.Models;
using WebParfum.ViewModels;

namespace WebParfum.Services;

// Katalog ve Keşfet sayfalarının paylaştığı sayfalama ve filtre listeleri.
public class CatalogQueryService(AppDbContext db, IMemoryCache cache)
{
    private const string FacetsKey = "catalog-facets";
    private static readonly TimeSpan FacetsLifetime = TimeSpan.FromMinutes(10);

    private sealed record Facets(List<FacetItem> Brands, List<FacetItem> Genders, List<FacetItem> Accords);

    public async Task FillPageAsync(PerfumeIndexViewModel filter, IOrderedQueryable<Perfume> query)
    {
        filter.Page = Math.Max(1, filter.Page);
        var skip = (filter.Page - 1) * filter.PageSize;

        if (string.IsNullOrWhiteSpace(filter.Search))
        {
            filter.TotalCount = await query.CountAsync();
            filter.Perfumes = await query.Skip(skip).Take(filter.PageSize).ToListAsync();
            return;
        }

        // Aramada pahalı olan eşleştirme: sayım ve sayfa için iki kez değil, bir kez çalışır.
        var ids = await query.Select(p => p.Id).ToListAsync();
        filter.TotalCount = ids.Count;

        var pageIds = ids.Skip(skip).Take(filter.PageSize).ToList();
        var byId = await db.Perfumes
            .Where(p => pageIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);
        filter.Perfumes = pageIds.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
    }

    public async Task FillFacetsAsync(PerfumeIndexViewModel filter)
    {
        var facets = await cache.GetOrCreateAsync(FacetsKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = FacetsLifetime;
            return LoadFacetsAsync();
        });

        filter.Brands = facets!.Brands;
        filter.Genders = facets.Genders;
        filter.Accords = facets.Accords;
    }

    // Parfüm eklenince veya düzenlenince çağrılır.
    public void InvalidateFacets() => cache.Remove(FacetsKey);

    private async Task<Facets> LoadFacetsAsync()
    {
        var brands = await db.Database.SqlQuery<FacetItem>($"""
            SELECT "Brand" AS "Value", count(*)::int AS "Count"
            FROM "Perfumes" GROUP BY "Brand" ORDER BY 2 DESC, 1
            """).ToListAsync();

        var genders = await db.Database.SqlQuery<FacetItem>($"""
            SELECT "Gender" AS "Value", count(*)::int AS "Count"
            FROM "Perfumes" WHERE "Gender" IS NOT NULL GROUP BY "Gender" ORDER BY 2 DESC, 1
            """).ToListAsync();

        var accords = await db.Database.SqlQuery<FacetItem>($"""
            SELECT a AS "Value", count(*)::int AS "Count"
            FROM "Perfumes", unnest(ARRAY["Accord1", "Accord2", "Accord3", "Accord4", "Accord5"]) AS a
            WHERE a <> '' GROUP BY a ORDER BY 2 DESC, 1
            """).ToListAsync();

        return new Facets(brands, genders, accords);
    }
}
