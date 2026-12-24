using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebParfum.Data;
using WebParfum.Models;
using WebParfum.Services;
using WebParfum.ViewModels;

namespace WebParfum.Controllers;

/// <summary>
/// Koku yakınlığı: seçilen parfüme en yakın parfümler. Katalog gibi girişsiz açılır.
/// </summary>
[AllowAnonymous]
public class YakinlikController(AppDbContext db, ScentSimilarityService scentSimilarity) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? id)
    {
        ViewData["PublicCatalog"] = true;
        ViewData["Title"] = "Koku yakınlığı";
        ViewData["ContentWidth"] = "wide";
        ViewData["ActivePage"] = "Yakinlik";

        if (!ModelState.IsValid) return NotFound();

        var index = await scentSimilarity.GetIndexAsync();
        var selected = await FindSelectedAsync(index, id);
        if (selected == null)
            return id == null ? View((ScentProximityDto?)null) : NotFound();

        return View(await BuildAsync(index, selected));
    }

    [HttpGet]
    public async Task<IActionResult> Data(int? id)
    {
        if (!ModelState.IsValid) return NotFound();

        var index = await scentSimilarity.GetIndexAsync();
        var selected = await FindSelectedAsync(index, id);
        if (selected == null) return NotFound();

        return Json(await BuildAsync(index, selected), ScentJson.Options);
    }

    // id verilirse yalnız denetlenir; harita seçime göre değişmez.
    [HttpGet]
    public async Task<IActionResult> Map(int? id)
    {
        if (!ModelState.IsValid || (id != null && !await db.Perfumes.AnyAsync(p => p.Id == id)))
            return NotFound();

        var index = await scentSimilarity.GetIndexAsync();
        var perfumes = await LoadAsync(index.Map.Select(p => p.Id).ToList());

        return Json(ScentProximity.MapEntries(index, perfumes), ScentJson.Options);
    }

    // id yoksa en çok oy alan; dizinde yoksa (akorsuz ya da silinmiş) veritabanından.
    private async Task<Perfume?> FindSelectedAsync(ScentIndex index, int? id)
    {
        var wanted = id ?? index.MostRatedId;
        var selected = wanted == null
            ? null
            : await db.Perfumes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == wanted);
        if (selected != null || id != null) return selected;

        return await db.Perfumes.AsNoTracking()
            .OrderByDescending(p => p.RatingCount ?? 0)
            .ThenBy(p => p.Id)
            .FirstOrDefaultAsync();
    }

    private async Task<ScentProximityDto> BuildAsync(ScentIndex index, Perfume selected)
    {
        var neighbors = ScentProximity.Neighbors(index, selected);
        var perfumes = await LoadAsync(neighbors.Select(n => n.Id).ToList());
        return ScentProximity.Build(index, selected, neighbors, perfumes);
    }

    private Task<Dictionary<int, Perfume>> LoadAsync(List<int> ids) =>
        db.Perfumes.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
}
