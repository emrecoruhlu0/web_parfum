# Koku Ailesi Görselleri Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Parfüm sayfasına seçilebilir koku profili çizimleri, ayrıca parfümlerin koku ailelerine göre yakınlığını gösteren bir sayfa eklemek.

**Architecture:** `ScentFamily` akorları 11 aileye bağlar. Saf ve test edilebilir `ScentIndex` bütün benzerliği hesaplar, tekil `ScentSimilarityService` onu bellekte tutar. Sayfalar veriyi JSON olarak gömer, `scent-visuals.js` SVG çizer. JavaScript yoksa sunucudan gelen yazılar okunur.

**Tech Stack:** ASP.NET Core MVC (net9.0), EF Core 9 + PostgreSQL, xUnit, kütüphanesiz JavaScript ve SVG, `node --test`

**Spec:** `docs/superpowers/specs/2026-12-24-koku-ailesi-gorselleri-design.md`

## Global Constraints

- Yollar depo köküne göredir, komutlar depo kökünden çalışır.
- Uygulamaya yeni paket ve veritabanı migration'ı eklenmez. xUnit yalnızca test projesindedir.
- İş `koku-gorselleri` dalında yapılır. `production` dalına push siteyi yayınlar: bu plan hiçbir yere push etmez.
- Commit'e yalnızca görevin dosyaları eklenir (`git add -A` yok), çalışma klasöründe başka iş olabilir. Mesajlar depodaki gibi İngilizce ve emir kipinde, sonunda `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- Arayüz metni Türkçe. Yüzde ya da benzerlik puanı gösterilmez.
- Aile sırası (0-10): Narenciye, Meyvemsi, Çiçeksi, Pudralı misk, Tatlı, Amber, Baharatlı, Odunsu, Deri duman, Yeşil, Ferah. Adların tam yazımı ve renkler spec bölüm 4'teki tablodan.
- Akor ağırlıkları: 1,00 / 0,84 / 0,68 / 0,52 / 0,36. Vektörde aile çarpanı 0,6, nota ağırlığı 0,25.
- Çark 12, diğer görünümler 8 yakın parfüm gösterir. Harita en çok oy alan 400 parfümdür.
- 375 px'te yatay kaydırma yok, SVG yazısı en az 11 px, dokunma alanı en az 40 px görünür.
- Parfüm adı ve notalar DOM'a `textContent` ile, JSON sayfaya `System.Text.Json` varsayılan kaçışlamasıyla yazılır.
- Yeni stiller `scent-visuals.css` dosyasına gider, `koku-theme.css` değişmez.

## Review Focus

1. **Tanınmayan akorlu yakın parfüm:** hiçbir dilime konmaz, çarkın altında "Ailesi belirsiz" satırında numarasıyla durur (Görev 5).
2. **Aynı akorlara sahip çok sayıda parfüm:** benzerlikler eşitken çark `NaN` üretmez, noktalar üst üste binmez (Görev 5).
3. **Art arda hızlı seçim:** geç gelen eski yanıt yeni seçimi ezmez (Görev 5).
4. **Adında tırnak ya da `</script>` olan parfüm:** sayfa bozulmaz, ad olduğu gibi okunur (Görev 4).
5. **Hesap kurulurken parfüm düzenlenmesi:** eski veriyle kurulan sonuç saklanmaz (Görev 3).

## Dosyalar

| Dosya | Görev |
|---|---|
| `web_parfum_dotnet/Helpers/ScentFamily.cs` | Akor → aile, ağırlıklar, baskın aile |
| `web_parfum_dotnet/Services/ScentIndex.cs` | Saf hesap: vektörler, en yakınlar, harita yerleşimi |
| `web_parfum_dotnet/Services/ScentSimilarityService.cs` | Veritabanından kurma, bellekte tutma, yenileme |
| `web_parfum_dotnet/ViewModels/ScentViewModels.cs` | Sayfa ve JSON modelleri |
| `web_parfum_dotnet/Views/Shared/_ScentProfile.cshtml` | Parfüm sayfası kartı |
| `web_parfum_dotnet/Controllers/YakinlikController.cs`, `Views/Yakinlik/Index.cshtml` | Yakınlık sayfası |
| `web_parfum_dotnet/wwwroot/js/scent-geometry.js` | DOM'suz çizim hesapları |
| `web_parfum_dotnet/wwwroot/js/scent-visuals.js` | SVG çizimleri |
| `web_parfum_dotnet/wwwroot/js/scent-profile.js`, `scent-proximity.js` | İki sayfanın davranışı |
| `web_parfum_dotnet/wwwroot/css/scent-visuals.css` | Stiller |
| `web_parfum_dotnet.Tests/` | xUnit ve `js/` altında node testleri. Docker build klasörünün dışında kalır. |

---

### Task 1: Koku aileleri ve test projesi

**Files:**
- Create: `web_parfum_dotnet/Helpers/ScentFamily.cs`, `web_parfum_dotnet.Tests/WebParfum.Tests.csproj`
- Modify: `web_parfum.sln`, `.gitignore`
- Test: `web_parfum_dotnet.Tests/ScentFamilyTests.cs`

**Interfaces:**
- Produces:
  - `record ScentFamilyInfo(int Index, string Name, string Hex)`
  - `ScentFamily.All : IReadOnlyList<ScentFamilyInfo>`
  - `ScentFamily.Of(string? accord) : ScentFamilyInfo?`
  - `ScentFamily.Accords(Perfume p) : List<string>`: boşları atar, kırpar, küçük harfe çevirir, tekrarları siler, sırayı korur
  - `ScentFamily.RankWeight(int rank) : double` (0 tabanlı)
  - `ScentFamily.Weights(IReadOnlyList<string> accords) : double[]` (11 eleman)
  - `ScentFamily.Dominant(IReadOnlyList<string> accords) : ScentFamilyInfo?`

- [ ] **Step 1: Dalı ve test projesini oluştur**

```bash
git switch -c koku-gorselleri
dotnet new xunit -n WebParfum.Tests -o web_parfum_dotnet.Tests -f net9.0
dotnet add web_parfum_dotnet.Tests reference web_parfum_dotnet/WebParfum.csproj
dotnet sln web_parfum.sln add web_parfum_dotnet.Tests/WebParfum.Tests.csproj
```

Şablonun `UnitTest1.cs` dosyasını sil. `.gitignore` dosyasına `web_parfum_dotnet.Tests/bin/` ve `web_parfum_dotnet.Tests/obj/` satırlarını ekle.

- [ ] **Step 2: Başarısız testleri yaz**

```csharp
[Theory]
[InlineData("citrus", "Narenciye")]
[InlineData("Fresh Spicy", "Baharatlı")]
[InlineData("fresh", "Ferah")]
[InlineData("white floral", "Çiçeksi")]
[InlineData("patchouli", "Odunsu")]
[InlineData("fougère", "Yeşil")]
[InlineData("animalic", "Deri, duman")]
[InlineData("floral amber fresher fruity", "Çiçeksi")]
[InlineData("dry woods classical", "Odunsu")]
public void Of_maps_accord(string accord, string family) => Assert.Equal(family, ScentFamily.Of(accord)!.Name);

[Theory] [InlineData(null)] [InlineData(" ")] [InlineData("qwerty")]
public void Of_returns_null_when_unknown(string? accord) => Assert.Null(ScentFamily.Of(accord));

[Fact] public void Weights_sum_by_family()
{
    var w = ScentFamily.Weights(["sweet", "vanilla", "qwerty", "woody"]);
    Assert.Equal(1.84, w[4], 3);
    Assert.Equal(0.52, w[7], 3);
    Assert.Equal(2.36, w.Sum(), 3);
}

// Narenciye 0,84 + 0,36 = 1,20 ve Çiçeksi 0,68 + 0,52 = 1,20
[Fact] public void Dominant_tie_goes_to_earlier_accord() =>
    Assert.Equal("Narenciye", ScentFamily.Dominant(["qwerty", "citrus", "rose", "floral", "citrus classical"])!.Name);

[Fact] public void Dominant_is_null_without_known_accord() => Assert.Null(ScentFamily.Dominant(["qwerty"]));
```

Ayrıca `Main_accord_coverage_is_at_least_98_percent`: `AppContext.BaseDirectory`'den yukarı çıkarak `web_parfum.sln` klasörünü bulur, `web_parfum_dotnet/Data/fra_unified_cleaned.csv` dosyasında (`;` ayraç) dolu `mainaccord1` değerlerini `Of` ile dener ve `bulunan / dolu >= 0.98` ister. Hata mesajı en sık 20 tanınmayan adı yazar.

- [ ] **Step 3: Testlerin düştüğünü gör**

Run: `dotnet test web_parfum_dotnet.Tests`
Expected: `ScentFamily` bulunamadığı için derleme hatası

- [ ] **Step 4: `ScentFamily`'yi yaz**

`Dominant` eşitliği `1e-9` payla karşılaştırır, çünkü iki toplam kayan noktada birebir aynı çıkmaz. `Of` sırası: (1) kırp, küçük harf; (2) "spicy" geçiyorsa Baharatlı; (3) tam ad; (4) kelimelerden sözlükte olan ilki. Sözlük:

| Aile | Anahtarlar |
|---|---|
| Narenciye | citrus |
| Meyvemsi | fruity, tropical, cherry |
| Çiçeksi | floral, white floral, yellow floral, rose, violet, tuberose |
| Pudralı, misk | powdery, musky, musk, iris |
| Tatlı | sweet, vanilla, gourmand, caramel, honey, cacao, chocolate, coffee, creamy, almond, nutty, lactonic, coconut |
| Amber | amber, oriental, resinous, balsamic |
| Baharatlı | cinnamon, spicy |
| Odunsu | woody, woods, oud, earthy, patchouli |
| Deri, duman | leather, leathery, smoky, tobacco, animal, animalic |
| Yeşil | green, herbal, aromatic, lavender, fougère, anis, mossy, chypre |
| Ferah | fresh, aquatic, marine, ozonic, salty, aldehydic |

Kapsama testi düşerse mesajdaki adları uygun aileye ekle, eşiği düşürme.

- [ ] **Step 5: Testleri geçir**

Run: `dotnet test web_parfum_dotnet.Tests`
Expected: hepsi PASS

- [ ] **Step 6: Commit**

```bash
git add .gitignore web_parfum.sln web_parfum_dotnet/Helpers/ScentFamily.cs web_parfum_dotnet.Tests
git commit -m "Map accords to eleven scent families."
```

---

### Task 2: Parfüm sayfasında koku profili

**Files:**
- Create: `ViewModels/ScentViewModels.cs`, `Views/Shared/_ScentProfile.cshtml`, `wwwroot/js/scent-geometry.js`, `wwwroot/js/scent-visuals.js`, `wwwroot/js/scent-profile.js`, `wwwroot/css/scent-visuals.css` (hepsi `web_parfum_dotnet/` altında)
- Modify: `web_parfum_dotnet/Views/Perfumes/Details.cshtml`, `web_parfum_dotnet/Views/Katalog/Details.cshtml` ("Koku piramidi" kartı ve `RenderNoteChips`), `web_parfum_dotnet/Views/Shared/_Layout.cshtml` (head'e CSS)
- Test: `web_parfum_dotnet.Tests/ScentProfileTests.cs`, `web_parfum_dotnet.Tests/js/geometry.test.mjs`

**Interfaces:**
- Consumes: Task 1
- Produces (C#):
  - `record ScentAccordDto(string Name, int? Family)`
  - `record NoteLayerDto(string Label, List<string> Colors)`
  - `class ScentProfileViewModel { Perfume Perfume; bool LinkAccords; List<ScentAccordDto> Accords; double[] Families; List<NoteLayerDto> Layers; IReadOnlyList<string> Views; static ScentProfileViewModel From(Perfume p, bool linkAccords) }`. `Views` değerleri: `sise`, `cark`, `imza`
- Produces (JS): `globalThis.ScentGeometry` ve `globalThis.ScentVisuals`
  - `ScentGeometry.sectorAngle(family)`: radyan, 0. aile yukarıda, saat yönünde
  - `ScentGeometry.fillRadii(weights, inner, outer)`: 11 yarıçap, `inner + (outer-inner) * sqrt(w/max)`, ağırlık 0 ise `inner`
  - `ScentVisuals.noteBottle(layers)`, `.accordBottle(accords)`, `.wheel(families)`, `.signature(families)`: her biri bir `SVGElement` döndürür
  - `ScentVisuals.FAMILIES`: `[{name, hex}]`, `ScentFamily.All` ile aynı sırada

- [ ] **Step 1: Başarısız C# testlerini yaz**

`ScentProfileViewModel.From` için, `Perfume` nesnesini bellekte kurarak:

| Test | Beklenen |
|---|---|
| `Three_note_layers` (üç katman dolu, akor var) | `Layers` etiketleri `Üst notalar`, `Kalp notaları`, `Baz notalar`; `Views` = `sise, cark, imza` |
| `Missing_layer_is_skipped` (kalp boş) | iki katman |
| `At_most_five_stripes` (üstte 8 nota) | `Colors.Count == 5`, ilk renk ilk notanın `NoteVisual` rengi |
| `Notes_without_accords` | `Views` = `sise` |
| `Accords_without_notes` | `Layers` boş, `Views` üçü de |
| `No_scent_data` | `Views` boş |
| `Only_unknown_accords` (`qwerty`, nota yok) | `Views` = `sise` (çark ve imza çizecek aile bulamaz) |
| `Js_families_match` | `scent-visuals.js` metni her `ScentFamily.All` ögesinin adını ve rengini aynı sırada içerir |

- [ ] **Step 2: Başarısız JS testini yaz**

```js
import test from 'node:test';
import assert from 'node:assert/strict';
import '../../web_parfum_dotnet/wwwroot/js/scent-geometry.js';
const G = globalThis.ScentGeometry;

test('first family points up and order is clockwise', () => {
  assert.ok(Math.abs(G.sectorAngle(0) + Math.PI / 2) < 1e-9);
  assert.ok(G.sectorAngle(1) > G.sectorAngle(0));
});
test('fill radii', () => {
  assert.deepEqual(G.fillRadii([4, 1, 0], 20, 100), [100, 60, 20]);
  assert.deepEqual(G.fillRadii([0, 0], 20, 100), [20, 20]);
});
```

- [ ] **Step 3: İkisinin de düştüğünü gör**

Run: `dotnet test web_parfum_dotnet.Tests` ve `node --test web_parfum_dotnet.Tests/js/geometry.test.mjs`
Expected: derleme hatası, dosya bulunamadı hatası

- [ ] **Step 4: `ScentProfileViewModel.From` ve `scent-geometry.js` dosyasını yaz, testleri geçir**

- [ ] **Step 5: `_ScentProfile.cshtml` parçasını yaz**

- Başlık "Koku profili". `RenderNoteChips` buraya taşınır, iki sayfadan silinir.
- Var olan `.note-pyramid` yazıları ve "Ana akorlar" etiketleri sunucuda basılır ve her görünümde kalır. `LinkAccords` doğruysa etiket bugünkü gibi `Perfumes/Index?Accord=` bağlantısıdır.
- Görünüm düğmeleri `<div role="group" aria-label="Görünüm" hidden>` içindedir, JS açar. Tek görünüm varsa açılmaz.
- Veri: `<script type="application/json" data-scent-profile>` (`{views, layers, accords, families}`, camelCase).
- Metinler: Çark ve İmza altında "Büyüklükler akor sırasından gelir, oran değildir". Notasız şişenin başlığı "Akorlar". Veri yoksa yalnızca "Bu parfüm için koku bilgisi yok."
- `scent-geometry.js`, `scent-visuals.js`, `scent-profile.js` parçanın sonunda `defer` ve `asp-append-version` ile yüklenir.
- Üye sayfası `From(Model.Perfume, true)`, katalog sayfası `From(Model.Perfume, false)` geçirir.

- [ ] **Step 6: `scent-visuals.js`, `scent-profile.js` ve CSS'i yaz**

- SVG `createElementNS` ile kurulur, `role="img"` ve içeriği anlatan `aria-label` taşır.
- Şişe: dolu katmanlar eşit yükseklikte, her katman `Colors` kadar eşit dikey şerit. Akor şişesinde yükseklik akor ağırlığıyla orantılı, ailesiz akor `#b9b3c6`.
- Çark: soluk 11 dilim, üstüne `fillRadii`. İmza: yaprak yönü `sectorAngle`, boyu `fillRadii`.
- Seçim `localStorage['koku.profilGorunumu']` içinde. Değer yoksa, `views` içinde değilse ya da `localStorage` hata verirse `views[0]`.
- Dar ekranda çizim yazıların üstüne geçer. 11 px'in altına inecek aile adları SVG'den kalkar, renk listesi görünür.

- [ ] **Step 7: Tarayıcıda doğrula**

Run: `docker compose up -d --build` (adres: `http://localhost:<.env içindeki APP_PORT>`)
1200 px ve 375 px'te, `/Katalog/Details/{id}` ve `/Perfumes/Details/{id}` için: tam veri, notasız, akorsuz ve boş birer parfüm. Beklenen: Step 1 tablosundaki görünümler, konsolda hata yok, yenileyince seçim duruyor, `document.documentElement.scrollWidth <= innerWidth`, düğmeler klavyeyle çalışıyor.

- [ ] **Step 8: Commit**

`git commit -m "Show a switchable scent profile on perfume pages."`

Bu noktada parfüm sayfası tek başına yayınlanabilir.

---

### Task 3: Ortak benzerlik hesabı

**Files:**
- Create: `web_parfum_dotnet/Services/ScentIndex.cs`, `web_parfum_dotnet/Services/ScentSimilarityService.cs`
- Modify: `web_parfum_dotnet/Program.cs`, `web_parfum_dotnet/Controllers/PerfumesController.cs` (Details, Create, Edit), `web_parfum_dotnet/Controllers/KatalogController.cs` (Details), `web_parfum_dotnet/Services/UserTasteProfileService.cs` (`FindSimilarAsync` silinir)
- Test: `web_parfum_dotnet.Tests/ScentIndexTests.cs`, `web_parfum_dotnet.Tests/RefreshableCacheTests.cs`

**Interfaces:**
- Consumes: Task 1
- Produces:
  - `record ScentSource(int Id, int RatingCount, List<string> Accords, List<string> Notes)`
  - `record ScentNeighbor(int Id, double Similarity)`
  - `ScentIndex.Build(IEnumerable<ScentSource> sources) : ScentIndex`
  - `ScentIndex.Nearest(int id, int take) : List<ScentNeighbor>`: bilinmeyen `id` için boş
  - `ScentIndex.MostRatedId : int?` (akoru olanlar arasında, eşitlikte küçük `Id`)
  - `class RefreshableCache<T>(Func<Task<T>> load, TimeSpan lifetime, TimeProvider time) { Task<T> GetAsync(); void Invalidate(); }` (`ScentSimilarityService.cs` içinde)
  - `ScentSimilarityService` (singleton): `Task<ScentIndex> GetIndexAsync()`, `void Invalidate()`, `Task<List<PerfumeRecommendation>> FindSimilarAsync(AppDbContext db, int perfumeId, int take = 6)`

- [ ] **Step 1: Başarısız `ScentIndex` testlerini yaz**

| Test | Beklenen |
|---|---|
| `Excludes_itself` | `Nearest(1, 10)` içinde 1 yok |
| `Accord_order_matters` | hedef `[citrus, woody, musky]`; aynı sıradaki parfüm, ters sıradakinden önce |
| `Same_family_is_closer` | hedef `[rose]`; `[violet]` listede, `[leather]` değil (benzerliği 0) |
| `Middle_and_base_notes_count` | akorları aynı iki adaydan ortak notası olan önce |
| `Accord_and_note_names_do_not_mix` | hedef yalnızca `vanilla` notası; yalnızca `vanilla` akoru olan aday listede yok |
| `Ties_use_votes_then_id` | aynı akorlu üç aday: oy 50 / 90 / 90, sıra oyu 90 ve küçük `Id`, 90, 50 |
| `Candidates_need_an_accord` | yalnızca notası olan parfüm aday değil, ama hedef olunca sonuç alır |
| `Unknown_id_is_empty` | boş liste |
| `Similarity_value` | `[citrus]` ile `[citrus, woody]`: `(1 + 0.36) / (sqrt(1.36) * sqrt(1 + 0.36 + 0.7056 + 0.254016))`, 4 basamak |

Son satırın açılımı: hedef vektörü akor 1 ve aile 0,6; aday akor 1 ve 0,84, aile 0,6 ve 0,504.

- [ ] **Step 2: Başarısız `RefreshableCache` testlerini yaz**

- `Concurrent_calls_load_once`: 20 eşzamanlı `GetAsync`, `load` 1 kez
- `Expires_after_lifetime`: elle ilerletilen `TimeProvider` alt sınıfıyla 6 saat sonra ikinci yükleme
- `Invalidate_during_load_is_not_lost`: ilk `load` bir `TaskCompletionSource` ile bekletilir, `Invalidate()` çağrılır, sonra bitirilir; sonraki `GetAsync` yeniden yükler
- `Failed_load_is_retried`: ilk `load` hata atar, ikinci çağrı değeri döndürür

- [ ] **Step 3: Düştüklerini gör**

Run: `dotnet test web_parfum_dotnet.Tests`
Expected: derleme hatası

- [ ] **Step 4: `ScentIndex`'i yaz**

Özellik adları `a:`, `f:`, `n:` önekiyle bir sözlükte `int`'e çevrilir. Her parfüm, özelliğe göre sıralı `int[]` ve birim uzunluğa bölünmüş `float[]` tutar. `Nearest` hedefi özellik boyunda bir diziye açar ve adayları bir kez tarar. Benzerliği 0 olan aday alınmaz. Karşılaştırmadan önce benzerlik 6 basamağa yuvarlanır, böylece kayan nokta farkı eşitliği bozmaz.

- [ ] **Step 5: `RefreshableCache` ve `ScentSimilarityService`'i yaz**

- `RefreshableCache`: `SemaphoreSlim(1)` ve sürüm sayacı. Yükleme başındaki sürüm sonunda aynı değilse sonuç döner ama saklanmaz.
- Servis, veriyi `IServiceScopeFactory` ile açtığı `AppDbContext`'ten `AsNoTracking` ve yalnızca gereken sütunlarla okur. Notalar üç alandan `NoteVisual.Split` ile, küçük harf ve tekrarsız. Akoru da notası da olmayanlar alınmaz. Ömür 6 saat.
- `FindSimilarAsync`: `Nearest` sonucundaki `Perfume` kayıtlarını tek sorguda alır, sırayı korur. `MatchingAccords` adayın sırasıyla en çok 3 ortak akor. `Score` ve `ContentScore` benzerlik, `CollaborativeScore` 0. Marka eki yok.

- [ ] **Step 6: Bağla**

`Program.cs`: `AddSingleton<ScentSimilarityService>()`. İki `Details` yeni servisi çağırır. `InvalidateFacets()` çağrılan iki yere `Invalidate()` eklenir. Eski `FindSimilarAsync` silinir. `KatalogController` artık `UserTasteProfileService` kullanmıyorsa parametresi kalkar. `RecommendAsync` ve yardımcıları değişmez.

- [ ] **Step 7: Testleri geçir ve hedefleri ölç**

Run: `dotnet test web_parfum_dotnet.Tests`
Expected: hepsi PASS

Servis ilk kurulumda süreyi, parfüm sayısını ve `GC.GetTotalMemory` farkını `ILogger` ile bir satır yazar. `docker compose up -d --build` sonrası bir parfüm sayfasını bir kez aç, sonra:
Run: `curl -s -o /dev/null -w "%{time_total}\n" http://localhost:<APP_PORT>/Katalog/Details/{id}` (5 kez)
Hedef: `Nearest(id, 12)` 100 ms altında (geçici `Stopwatch` ile ölç, sonra sil), ek bellek 100 MB altında. Tutmazsa sayıları bildir ve `Nearest` sonuçlarını dizinle birlikte saklayan bir sözlük ekle.

- [ ] **Step 8: Commit**

`git commit -m "Rank similar perfumes with a shared in-memory scent index."`

---

### Task 4: Yakınlık sayfası, liste ve harita verisi

**Files:**
- Create: `web_parfum_dotnet/Controllers/YakinlikController.cs`, `web_parfum_dotnet/Views/Yakinlik/Index.cshtml`
- Modify: `Services/ScentIndex.cs`, `ViewModels/ScentViewModels.cs`, `Views/Shared/_Layout.cshtml`, `Views/Katalog/Index.cshtml`, `Views/Shared/_ScentProfile.cshtml`, `wwwroot/css/scent-visuals.css` (hepsi `web_parfum_dotnet/` altında)
- Test: `web_parfum_dotnet.Tests/ScentMapTests.cs`, `web_parfum_dotnet.Tests/ProximityJsonTests.cs`

**Interfaces:**
- Consumes: Task 1, Task 3, Task 2'deki `ScentAccordDto`
- Produces:
  - `record MapPoint(int Id, double X, double Y)`: 0-1 arası
  - `ScentIndex.Map : IReadOnlyList<MapPoint>`: ilk istekte bir kez hesaplanır (`Lazy`)
  - `ScentIndex.Locate(IEnumerable<int> ids) : List<MapPoint>`
  - `record ScentPerfumeDto(int Id, string Name, string Brand, List<ScentAccordDto> Accords, double[] Families, int? Dominant, double? X, double? Y)`
  - `record ScentNeighborDto(ScentPerfumeDto Perfume, double Similarity, List<string> Shared)`
  - `record ScentProximityDto(ScentPerfumeDto Selected, List<ScentNeighborDto> Neighbors)`: 12 yakın
  - `record MapPerfumeDto(int Id, string Name, string Brand, int? Dominant, double X, double Y)`
  - `ScentJson.Options : JsonSerializerOptions`: camelCase, varsayılan kaçışlama
  - `GET /Yakinlik?id=` sayfa, `GET /Yakinlik/Data?id=` → `ScentProximityDto`, `GET /Yakinlik/Map` → `List<MapPerfumeDto>`

- [ ] **Step 1: Başarısız harita testlerini yaz**

| Test | Beklenen |
|---|---|
| `Map_has_the_400_most_voted` | akorlu 450 kaynaktan oyu en yüksek 400'ü |
| `Map_is_repeatable` | aynı kaynaktan iki `Build`, aynı koordinatlar |
| `Coordinates_are_finite_and_in_range` | 1, 2 ve 400 kaynakla her X, Y 0-1 arasında ve sonlu |
| `Similar_perfumes_are_nearer` | üç ayrı aileden 20'şer parfümde aile içi ortalama uzaklık, aileler arası ortalamadan küçük |
| `Outsider_lands_between_its_three_closest` | haritada olmayan parfüm, en benzer üç harita parfümünün benzerlik ağırlıklı ortalaması |

- [ ] **Step 2: Başarısız JSON testini yaz**

`ScentProximityDto` içinde adı `L'Eau "</script>"` olan parfüm `ScentJson.Options` ile yazılır. Sonuçta `</script` geçmez, geri okununca ad aynıdır.

- [ ] **Step 3: Düştüklerini gör, sonra `Map`, `Locate` ve modelleri yaz**

Run: `dotnet test web_parfum_dotnet.Tests`

Yerleşim: başlangıç noktası aile ağırlıklarının çarktaki yön vektörleri toplamı ve `Id`'den türeyen küçük kayma. Ardından her parfümün haritadaki en yakın 6'sına çekim ve bütün çiftler arasında itme, azalan adımla 420 tur. Rastgele sayı kullanılmaz. Sonuç 0-1 aralığına ölçeklenir, tek nokta 0,5'e konur.
Expected: hepsi PASS

- [ ] **Step 4: `YakinlikController`'ı yaz**

- `[AllowAnonymous]`, `ViewData["PublicCatalog"] = true`, `ContentWidth = "wide"`, `ActivePage = "Yakinlik"`, başlık "Koku yakınlığı"
- `id` yoksa `MostRatedId`. Olmayan `id`: üç adreste de 404. Katalog boşsa `_EmptyState` ile "Katalogda parfüm yok".
- Akorsuz parfüm: sayfa 200 ile "Bu parfümün akor bilgisi yok, bu yüzden yakınları gösterilemiyor." yazar ve arama kutusunu gösterir. `Data` boş `neighbors` döndürür.
- `Shared`: komşunun sırasıyla bütün ortak akorlar.

- [ ] **Step 5: Sayfayı ve bağlantıları yaz**

- Üstte `.perfume-autocomplete` arama ve gizli görünüm düğmeleri (Çark, Şişe, Harita, İmza). Solda çizim alanı, sağda sunucuda basılmış `<ol>` listesi: ad `/Yakinlik?id=` bağlantısı, marka, "Ortak: …" (yoksa "Ortak akor yok") ve "Parfüm sayfası" bağlantısı (girişliyse `Perfumes/Details`, değilse `Katalog/Details`). JS yokken 12 parfüm okunur.
- Veri `<script type="application/json" data-scent-proximity>` içindedir. Harita gömülmez, ilk açılışında `/Yakinlik/Map`'ten alınır.
- Bağlantılar: `_ScentProfile` içinde akor varsa "Yakın parfümleri gör", üye menüsünde Keşfet'in altında "Koku yakınlığı" (`bi-bullseye`), `Katalog/Index` başlığında aynı ad.

- [ ] **Step 6: Doğrula**

`docker compose up -d --build` sonrası girişsiz: `/Yakinlik` 200, `/Yakinlik?id=999999999` 404, `/Yakinlik/Data?id={id}` 12 komşu, `/Yakinlik/Map` 400 nokta. Aynı parfümün "Benzer parfümler" altılısı ile yakınlık listesinin ilk altısı aynı sırada. JavaScript kapalıyken liste okunuyor.

- [ ] **Step 7: Commit**

`git commit -m "Add a scent proximity page with ranked neighbours."`

---

### Task 5: Yakınlık çizimleri

**Files:**
- Create: `web_parfum_dotnet/wwwroot/js/scent-proximity.js`
- Modify: `wwwroot/js/scent-geometry.js`, `wwwroot/js/scent-visuals.js`, `wwwroot/css/scent-visuals.css`, `Views/Yakinlik/Index.cshtml` (hepsi `web_parfum_dotnet/` altında)
- Test: `web_parfum_dotnet.Tests/js/proximity.test.mjs`

**Interfaces:**
- Consumes: Task 2'deki çizimler, Task 4'teki adresler ve modeller
- Produces:
  - `ScentGeometry.placeNeighbors(items, {inner, outer, dot})`: `items` = `[{similarity, dominant, families}]`, sonuç `{outer, points}`; `points` aynı sırada `{x, y}` (merkez 0,0) ya da ailesiz için `null`, `outer` kullanılan dış yarıçap
  - `ScentGeometry.latestOnly(fn)`: async sarmalayıcı, yalnızca son çağrı sonucunu, eskiler `undefined` döndürür
  - `ScentVisuals.neighborWheel(data)`, `.map(points, data)`; `scent-pick` olayı `detail.id` ile yayılır

- [ ] **Step 1: Başarısız testleri yaz** (`inner: 80, outer: 230, dot: 15`)

- `dot stays inside its family sector`: 12 komşu, çeşitli aileler; her noktanın açısı `sectorAngle(dominant)` ± `π/11` içinde
- `closer perfume is nearer the centre`: farklı dilimlerde benzerlik 0,9 / 0,6 / 0,3 için yarıçap artar
- `equal similarity gives finite distinct positions`: 12 komşu, hepsi 0,8 ve aynı aile; bütün değerler sonlu, her çift arası en az 26
- `unknown family returns null`
- `latestOnly drops stale results`: önce çağrılan ama sonra biten iş `undefined`, son çağrı değerini verir

- [ ] **Step 2: Düştüklerini gör, sonra geometriyi yaz**

Run: `node --test web_parfum_dotnet.Tests/js/`

Yarıçap benzerliğe göre `inner`-`outer` arasında doğrusal, bütün benzerlikler eşitse `inner`. Çakışan noktalar önce dilim içinde açıyla ayrılır, yetmezse benzerliği düşük olan dışa kayar. `outer` aşılırsa sığana kadar `outer` büyür ve çizim ölçeği buna uyar.
Expected: hepsi PASS

- [ ] **Step 3: Dört görünümü çiz**

- **Çark:** ortada seçilen parfüm, 1-12 numaralı noktalar, altında gerekirse "Ailesi belirsiz". Açıklama: "Ortaya yakın olan daha çok benzer. Dilim, parfümün baskın koku ailesidir."
- **Şişe:** seçilen ve 8 yakını, `accordBottle`. Açıklama: "Şişelerdeki renkler akorların koku aileleridir."
- **Harita:** 400 nokta, öne çıkan seçilen ve numaralı 8 yakını, aralarında çizgi. Açıklama: "Harita yaklaşıktır, kesin sıra listededir."
- **İmza:** seçilen ve 8 yakını, `signature`. Açıklama: "Şekli benzeyen parfümlerin kokusu yakındır."

Liste Çark'ta 12, diğerlerinde 8 satır gösterir. Noktalar ve kartlar odaklanabilir, Enter ve boşlukla çalışır, `aria-label` ad ve markadır. Haritanın küçük arka plan noktaları klavye sırasına girmez. 375 px'te numaralı noktaların görünmez tıklama alanı 40 px'tir. Çakışan alanlarda en yakın nokta seçilir.

- [ ] **Step 4: `scent-proximity.js` davranışını yaz**

- Seçim: `/Yakinlik/Data` alınır (`latestOnly`), çizim ve liste yenilenir, `history.pushState` ile `?id=` değişir. `popstate` aynı yolu `pushState` yapmadan izler. Başlığa yeni ad yazılır ve `aria-live="polite"` alanında duyurulur.
- Arama kutusu: `perfume-autocomplete.js` seçim yapınca gizli girdiyi değiştirir ama olay yaymaz. `onPick` içine kapsayıcıdan yayılan `perfume-picked` olayı (`detail.id`) eklenir, var olan davranış aynı kalır. Bu dosyayı da commit'e ekle.
- Hata: var olan çizim kalır, "Yakın parfümler yüklenemedi. Yeniden dene." yazısı çıkar.
- Görünüm `localStorage['koku.yakinlikGorunumu']` içinde, varsayılan `cark`, bozuk değer varsayılana döner.

- [ ] **Step 5: Tarayıcıda doğrula**

1200 ve 375 px, dört görünüm: konsolda hata yok, yatay kaydırma yok, numaralar listeyle aynı. Parfüme bas, sonra geri tuşu: önceki parfüm. Görünüm yenileyince duruyor. İlk 400 dışından bir parfüm haritada görünüyor. Klavyeyle parfüm seçiliyor. Bağlantı kesikken hata yazısı çıkıyor.

- [ ] **Step 6: Bütün testler ve commit**

Run: `dotnet test web_parfum_dotnet.Tests` ve `node --test web_parfum_dotnet.Tests/js/`
Expected: hepsi PASS

`git commit -m "Draw scent proximity as wheel, bottles, map and signatures."`
