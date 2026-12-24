# Koku ailesi görselleri ve koku yakınlığı

Tarih: 24 Aralık 2026
Durum: Onaylandı (24 Aralık 2026)
Kapsam: `web_parfum_dotnet`

"Senin kararın" işareti konuşmada söylediklerini, "Öneri" işareti benim doldurduğum ve değiştirebileceğin yerleri gösterir.

## 1. Amaç

Parfümler bugün yazı ve renkli etiketlerle anlatılıyor. İki soruya görsel cevap verilecek:

1. **Bu parfüm nasıl kokuyor?** Parfüm sayfasında, tek parfüm için.
2. **Buna benzeyen neler var?** Ayrı bir sayfada, parfümlerin koku ailelerine göre yakınlığı.

Senin kararın:

- Parfümlerin benzerliği ve ailelere göre yakınlığı görülebilmeli.
- Görünümler seçilebilmeli, isteyen istediğini kullanmalı.
- İlk çizimlerin yeri parfüm sayfası.

### Kapsam dışı

- Kişisel öneriler (`RecommendAsync`) ve profil sayfası
- Katalog filtresinin çarka dönüşmesi, kartlara küçük imza eklenmesi
- Akorların veritabanında düzeltilmesi ve akorların Türkçeye çevrilmesi
- Makine öğrenmesi

### Olursa başarısız sayılır

- Aynı parfümün "Benzer parfümler" listesi ile yakınlık sayfası farklı sıra gösterirse
- Bir parfüm, rengi ya da adı başka olan bir ailenin diliminde durursa
- Elimizde olmayan bir kesinlik gösterilirse (yüzde gibi)

## 2. Bugünkü durum

- `Perfume` kaydında en çok beş akor ve üç nota alanı var. Akorların yüzdesi yok, yalnızca sırası var. Aile alanı yok.
- `fra_unified_cleaned.csv` dosyasında 90.524 satır var. 62.534'ünde en az bir akor, 48.805'inde üç nota katmanının hepsi dolu. 11.067'sinde nota var ama akor yok.
- Yaklaşık 395 farklı akor adı var, bazıları "floral amber fresher fruity" gibi birleşik.
- `FindSimilarAsync` her parfüm sayfası açılışında bütün parfümleri veritabanından okuyor. Akor sırasına bakmıyor, yalnızca üst notaları sayıyor, aynı markaya 0,05 ekliyor.
- İki parfüm sayfası var: üyeler için `Perfumes/Details`, herkese açık `Katalog/Details`. Nota ve akor bölümleri ikisinde ayrı ayrı yazılmış.

## 3. Yaklaşımlar

| Yaklaşım | Artısı | Eksisi |
|---|---|---|
| **Parfüm sayfasında profil, ayrı yakınlık sayfası (seçilen)** | Her sayfa tek soruya cevap verir, haritaya yer kalır | İki ekran yapılır |
| Her şey parfüm sayfasında | Daha az iş | Harita sıkışır, iki soru birbirine karışır |
| Her şey yakınlık sayfasında | Tek ekran | Parfüm sayfası bugünkü gibi yazılı kalır |

Bu seçimi parfüm sayfası düzeltmen ve ardından "Tasarımı yaz" demen üzerine yaptım.

## 4. Koku aileleri

Yeni `Helpers/ScentFamily.cs`, bir akor adını 11 aileden birine bağlar. Ailelerin sırası çarktaki sıradır ve her yerde sabittir.

| Aile | Renk | Örnek akorlar |
|---|---|---|
| Narenciye | `#f5b441` | citrus |
| Meyvemsi | `#e25c4a` | fruity, tropical, cherry |
| Çiçeksi | `#e688b5` | floral, rose, violet, tuberose |
| Pudralı, misk | `#dbb5ad` | powdery, musky, iris |
| Tatlı | `#e0c084` | sweet, vanilla, gourmand, honey |
| Amber | `#c97f2e` | amber, oriental, resinous, balsamic |
| Baharatlı | `#c84630` | warm spicy, fresh spicy, cinnamon |
| Odunsu | `#8b5e3c` | woody, oud, earthy, patchouli |
| Deri, duman | `#6f6a75` | leather, smoky, tobacco, animalic |
| Yeşil | `#7bb661` | green, aromatic, herbal, mossy, chypre |
| Ferah | `#4aa3df` | fresh, aquatic, marine, ozonic |

Kurallar:

- Önce tam ad aranır. Bulunmazsa birleşik adın tanınan ilk kelimesi kullanılır.
- "spicy" içeren adlar Baharatlı olur, yani "fresh spicy" Ferah sayılmaz.
- Tanınmayan akor ailesizdir: gri çizilir, aile hesabına girmez. Hedef, ana akorların en az %98'inin bir aileye bağlanması. Taslak kurallarda açıkta kalan yaklaşık %1'di.
- Akor ağırlıkları sırayla 1,00 / 0,84 / 0,68 / 0,52 / 0,36. Ailenin ağırlığı akorlarının toplamıdır. **Baskın aile** en yüksek toplamdır, eşitlikte sırası önde olan akorun ailesi seçilir.

## 5. Parfüm sayfası: koku profili

Bugünkü "Koku piramidi" kartının başlığı "Koku profili" olur ve üstüne görünüm seçimi gelir. Kart ortak bir parçaya (`Views/Shared/_ScentProfile.cshtml`) taşınır, iki parfüm sayfası da onu kullanır.

```
Koku profili            [Şişe] [Çark] [İmza]
    ┌──┐
  ┌─┴──┴─┐   Üst notalar    bergamot, biber
  │██████│
  │▓▓▓▓▓▓│   Kalp notaları  lavanta, paçuli
  │▒▒▒▒▒▒│   Baz notalar    ambroxan, sedir
  └──────┘
Ana akorlar: ● fresh spicy ● amber ● citrus
                      [Yakın parfümleri gör →]
```

| Görünüm | Gösterdiği |
|---|---|
| **Şişe** | Üst, kalp ve baz notalar üç eşit katman. Katman, notalarının `NoteVisual` renklerinden eşit dikey şeritlere bölünür (en çok beş). Nota adları yanda etiket olarak durur. |
| **Çark** | 11 dilim. Parfümde bulunan aileler ağırlığı kadar dolar. |
| **İmza** | Her ailenin yönü sabit olan yapraklar. Yaprağın boyu ailenin ağırlığıdır. |

- **Öneri:** Varsayılan Şişe olsun, çünkü bugünkü nota piramidinin yerini o alıyor.
- Harita bu sayfada yok, tek parfümü anlatmıyor.
- Notalar ve ana akorlar her görünümde yazıyla da okunur. Üye sayfasında akorlar bugünkü gibi arama bağlantısıdır.
- Çizimin altında "Büyüklükler akor sırasından gelir, oran değildir" notu Çark ve İmza'da görünür.

Eksik veri:

| Durum | Davranış |
|---|---|
| Nota katmanlarından biri boş | Yalnızca dolu katmanlar çizilir |
| Hiç nota yok, akor var | Şişe akor katmanlarını çizer, başlığı "Akorlar" olur |
| Nota var, akor yok | Yalnızca Şişe sunulur, seçim ve yakınlık düğmesi gizlenir |
| İkisi de yok | "Bu parfüm için koku bilgisi yok." yazısı |

## 6. Koku yakınlığı sayfası

Adres: `/Yakinlik?id=123`. Katalog gibi girişsiz açılır. Parfüm sayfasındaki düğmeden ve üye menüsündeki "Koku yakınlığı" bağlantısından gelinir, girişsiz sayfada bağlantı Katalog'un başlığında durur. `id` yoksa en çok oy alan parfüm seçilidir.

Üstte parfüm arama (var olan `/Perfumes/Search` ile) ve görünüm seçimi, solda çizim, sağda sıralı liste bulunur.

| Görünüm | Gösterdiği |
|---|---|
| **Çark** (varsayılan) | Seçilen parfüm ortada, en yakın 12 parfüm numaralı. Merkeze uzaklık benzerliği, dilim baskın aileyi gösterir. |
| **Şişe** | Seçilen parfüm ve en yakın 8'i, akor katmanlarıyla yan yana |
| **Harita** | En çok oy alan 400 parfüm baskın aile renginde. Seçilen ve en yakın 8'i öne çıkar. |
| **İmza** | Seçilen parfüm ve en yakın 8'i, yaprak şekilleriyle yan yana |

- Şişe burada akorları gösterir, çünkü karşılaştırma ortak aile renkleriyle yapılıyor. Başlığı bunu yazar.
- Listede sıra, ad, marka ve ortak akorlar vardır. Yüzde yazılmaz. Numaralar çizimle aynıdır.
- Çizimdeki ya da listedeki parfüme basınca o seçilir ve adres değişir, geri tuşu öncekine döner. Listede ayrıca parfüm sayfasına giden bağlantı bulunur.
- Çarkta çakışan noktalar yalnızca kendi dilimleri içinde kaydırılır.
- Harita yaklaşıktır, sayfa bunu söyler. Seçilen parfüm ya da yakını ilk 400'de yoksa haritadaki en benzer üç parfümün arasına yerleşir, diğer noktalar oynamaz.
- Akoru olmayan parfüm seçilirse liste ve çizim yerine kısa bir açıklama ve arama kutusu görünür. Olmayan `id` 404 verir.

## 7. Benzerlik hesabı

Tek hesap, tek yer: yeni `Services/ScentSimilarityService.cs`. "Benzer parfümler" listesi ve yakınlık sayfası bunu kullanır.

- Her parfüm bir vektördür: akorlar 4. bölümdeki ağırlıkla, aileler toplam ağırlıklarının 0,6 katıyla, üç katmandaki farklı notalar 0,25 ile girer. Akor, aile ve nota adları ayrı tutulur ("vanilla" akoru ile "vanilla" notası karışmaz).
- Benzerlik iki vektörün kosinüsüdür. Eşitlikte oy sayısı, sonra `Id` belirler.
- Adaylar en az bir akoru olan parfümlerdir. Seçilenin kendisi çıkarılır.
- **Öneri:** Aynı markaya verilen 0,05 kaldırılsın. Marka koku yakınlığı değildir.
- Akoru olmayan ama notası olan parfümün "Benzer parfümler" listesi notalarla çalışmaya devam eder.

Bu değişiklik, bugün "Benzer parfümler"de çıkan önerileri değiştirir.

### Hız ve bellek

- Vektörler bir kez kurulur ve bellekte tutulur, sayfa açılışında bütün tablo okunmaz. Adlar sayılara çevrilir, `Perfume` nesneleri saklanmaz.
- Parfüm eklenince ya da düzenlenince, `InvalidateFacets` çağrılan yerlerde bu da yenilenir. Ayrıca 6 saatte bir yenilenir.
- Aynı anda gelen istekler tek kurulum bekler.
- Hedef: hazır vektörlerle en yakın 12 parfüm 100 ms altında, ek bellek 100 MB altında. Uygulamada ölçülür, tutmazsa sonuç saklama eklenir.
- Harita yerleşimi sunucuda, sabit başlangıçla bir kez hesaplanır ve vektörlerle birlikte saklanır.

## 8. Teknik yerleşim

| Parça | Görev |
|---|---|
| `Helpers/ScentFamily.cs` | Akor → aile, ağırlıklar, baskın aile |
| `Services/ScentSimilarityService.cs` | Vektörler, en yakınlar, harita yerleşimi |
| `Controllers/YakinlikController.cs` | Sayfa ve seçim değişince JSON |
| `Views/Shared/_ScentProfile.cshtml` | Parfüm sayfasındaki kart |
| `Views/Yakinlik/Index.cshtml` | Yakınlık sayfası |
| `wwwroot/js/scent-visuals.js` | Çark, şişe, harita ve imza SVG çizimleri |
| `wwwroot/css/scent-visuals.css` | Bu ekranların stili |

- Yeni kütüphane ve veritabanı değişikliği yoktur.
- Görünüm seçimi tarayıcıda saklanır. İki sayfanın seçimi ayrıdır, çünkü seçenekleri farklı.
- Parfüm adları ve notalar sayfaya her zaman kaçışlanarak yazılır.
- JavaScript kapalıyken parfüm sayfasında notalar ve akorlar, yakınlık sayfasında sıralı liste okunur.

## 9. Erişilebilirlik ve telefon

- Görünüm düğmeleri ve parfüm noktaları klavyeyle kullanılır, seçili düğme `aria-pressed` ile bildirilir.
- Bilgi yalnızca renkle verilmez: aile adı ya da numara da yazar.
- 375 px genişlikte yatay kaydırma olmaz, çizimdeki yazılar en az 11 px, dokunma alanları en az 40 px görünür. Sığmayan aile adları çizimin altındaki renk listesine iner.

## 10. Doğrulama

Projede bugün test projesi yok. **Öneri:** aile eşlemesi ve benzerlik için küçük bir xUnit projesi eklensin.

- Aile: tam ad, birleşik ad, "fresh spicy", tanınmayan ad, boş değer, eşitlik
- Benzerlik: kendisi çıkmaz, akor sırası sonucu etkiler, akor ile nota karışmaz, sıra her seferinde aynıdır
- Kapsama: CSV'deki ana akorların en az %98'i bir aileye bağlanır
- Elle: üç nota katmanlı, notasız, akorsuz ve boş birer parfüm, iki parfüm sayfasında ve 375 px ile 1200 px genişlikte
- Aynı parfüm için "Benzer parfümler"in ilk altısı yakınlık listesinin ilk altısıyla aynıdır

## 11. Yapım sırası

1. Aile eşlemesi ve testleri
2. Parfüm sayfasındaki koku profili
3. Yeni benzerlik hesabı ve "Benzer parfümler"in buna geçmesi
4. Yakınlık sayfası

2. adım tek başına yayınlanabilir. `production` dalına gönderim siteyi otomatik güncellediği için iş ayrı bir dalda yapılır.

## 12. Uygulayana bırakılanlar

Çizimlerin ölçüleri ve geçişleri, JSON'un biçimi, çakışma çözümünün ayrıntısı ve harita yerleşim yöntemi.
