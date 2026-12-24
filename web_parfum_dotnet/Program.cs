using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using WebParfum.Data;
using WebParfum.Filters;
using WebParfum.Helpers;
using WebParfum.Hubs;
using WebParfum.Services;

var builder = WebApplication.CreateBuilder(args);

// Windows Event Log ve kullanıcı profili yazma izni gerektirmeden çalışabilsin.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(
        Path.Combine(builder.Environment.ContentRootPath, ".data-protection-keys")));

// Reverse proxy (Cloudflare, Nginx, vb.) arkasında doğru scheme/IP almak için
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Cloudflare IP range'leri dahil tüm proxy'lere güven (sunucu sadece proxy arkasındaysa güvenli)
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<UnreadCountFilter>();
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(PerfumeSearchQuery.WithSearchThreshold(
        builder.Configuration.GetConnectionString("DefaultConnection"))));

builder.Services.AddSignalR();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<UserTasteProfileService>();
builder.Services.AddSingleton<ScentSimilarityService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<CatalogQueryService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.LogoutPath = "/Auth/Logout";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
    });

var app = builder.Build();

// ForwardedHeaders Authentication'dan ÖNCE olmalı
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// HttpsRedirection sadece sunucu kendi başına SSL yapıyorsa (reverse proxy yoksa) lazım.
// Cloudflare/Nginx arkasında bu satır redirect loop yaratabilir.
if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

// Parfüm görselleri image'a girmez, volume ile bağlanır; build manifest'inde
// olmadıkları için MapStaticAssets yerine UseStaticFiles sunar.
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Feed}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<ChatHub>("/hubs/chat");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    DbInitializer.Initialize(db);

    // SEED_MOCK env: "true" → ek mock veri ekle (idempotent),
    //                "clean" → mock veriyi ve bağlı her şeyi geri al.
    var seedMode = builder.Configuration["SEED_MOCK"];
    if (string.Equals(seedMode, "true", StringComparison.OrdinalIgnoreCase))
        DbInitializer.SeedAdditionalMockData(db);
    else if (string.Equals(seedMode, "clean", StringComparison.OrdinalIgnoreCase))
        DbInitializer.CleanMockData(db);
}

// Koku dizini, uygulama istek almaya başladıktan sonra arka planda kurulur.
app.Lifetime.ApplicationStarted.Register(() =>
    _ = Task.Run(app.Services.GetRequiredService<ScentSimilarityService>().WarmUpAsync));

app.Run();
