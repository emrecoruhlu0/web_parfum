using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebParfum.Data;
using WebParfum.Helpers;
using WebParfum.Services;
using WebParfum.ViewModels;

namespace WebParfum.Controllers;

/// <summary>
/// Giriş gerektirmeyen salt okunur parfüm kataloğu: arama ve inceleme.
/// </summary>
[AllowAnonymous]
public class KatalogController(AppDbContext db, ScentSimilarityService scentSimilarity, CatalogQueryService catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(PerfumeIndexViewModel filter)
    {
        ViewData["PublicCatalog"] = true;
        ViewData["Title"] = "Katalog";
        ViewData["ContentWidth"] = "wide";

        filter.Brand = filter.Brand.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        filter.Gender = filter.Gender.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        filter.Accord = filter.Accord.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();

        var query = await db.Perfumes.ApplySearchAsync(filter.Search);

        if (filter.Brand.Count > 0)
            query = query.Where(p => filter.Brand.Contains(p.Brand));

        if (filter.Gender.Count > 0)
            query = query.Where(p => p.Gender != null && filter.Gender.Contains(p.Gender));

        if (filter.Accord.Count > 0)
        {
            var accords = filter.Accord;
            query = query.Where(p =>
                (p.Accord1 != null && accords.Contains(p.Accord1)) ||
                (p.Accord2 != null && accords.Contains(p.Accord2)) ||
                (p.Accord3 != null && accords.Contains(p.Accord3)) ||
                (p.Accord4 != null && accords.Contains(p.Accord4)) ||
                (p.Accord5 != null && accords.Contains(p.Accord5)));
        }

        if (filter.Year.HasValue)
            query = query.Where(p => p.Year == filter.Year);

        var ordered = filter.Sort switch
        {
            "newest" => query.OrderByDescending(p => p.Year ?? 0).ThenByDescending(p => p.Id),
            "rating" => query.OrderByDescending(p => p.RatingValue ?? 0).ThenByDescending(p => p.RatingCount ?? 0).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.RatingCount ?? 0).ThenByDescending(p => p.RatingValue ?? 0).ThenBy(p => p.Id),
        };

        await catalog.FillPageAsync(filter, ordered);
        await catalog.FillFacetsAsync(filter);

        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
            return PartialView("_KatalogResults", filter);

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        ViewData["PublicCatalog"] = true;
        ViewData["ContentWidth"] = "wide";

        var perfume = await db.Perfumes.FirstOrDefaultAsync(p => p.Id == id);
        if (perfume == null) return NotFound();

        ViewData["Title"] = perfume.Name;

        var reviews = await db.Reviews
            .Include(r => r.User)
            .Where(r => r.PerfumeId == id)
            .OrderByDescending(r => r.CreatedAt)
            .Take(10)
            .ToListAsync();

        var vm = new PerfumeDetailViewModel
        {
            Perfume = perfume,
            Reviews = reviews,
            LikeCount = await db.Likes.CountAsync(l => l.PerfumeId == id),
            CollectionCount = await db.Collections.CountAsync(c => c.PerfumeId == id),
            SimilarPerfumes = await scentSimilarity.FindSimilarAsync(db, id, take: 6),
        };

        return View(vm);
    }
}
