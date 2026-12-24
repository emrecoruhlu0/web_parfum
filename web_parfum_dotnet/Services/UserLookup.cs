using Microsoft.EntityFrameworkCore;
using WebParfum.Models;

namespace WebParfum.Services;

public static class UserLookup
{
    // Büyük/küçük harf duyarsız tam eşleşme. "_" ve "%" ILIKE joker karakterleridir;
    // kaçırılmazsa "a_b" araması "axb" kullanıcısını da bulabilir.
    public static Task<User?> FindByUsernameAsync(this IQueryable<User> users, string username)
    {
        var pattern = username.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        return users.FirstOrDefaultAsync(u => EF.Functions.ILike(u.Username, pattern, "\\"));
    }
}
