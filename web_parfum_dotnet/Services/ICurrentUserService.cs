using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using WebParfum.Data;

namespace WebParfum.Services;

public interface ICurrentUserService
{
    int? UserId { get; }
    string? Username { get; }
    bool IsAuthenticated { get; }
    bool CanEditCatalog { get; }
}

public class CurrentUserService(IHttpContextAccessor httpContextAccessor, AppDbContext db) : ICurrentUserService
{
    public int? UserId
    {
        get
        {
            var idStr = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idStr, out var id) ? id : null;
        }
    }

    public string? Username =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Name);

    public bool IsAuthenticated =>
        httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    // Cookie'ye değil DB'ye bakılır: yetki geri alınınca hemen geçerli olur.
    public bool CanEditCatalog =>
        UserId is int id && db.Users.Any(u => u.Id == id && u.IsEditor);
}
