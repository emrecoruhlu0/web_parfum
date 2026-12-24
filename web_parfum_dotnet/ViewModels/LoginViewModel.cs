using System.ComponentModel.DataAnnotations;

namespace WebParfum.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "E-posta veya kullanıcı adı zorunludur")]
    [Display(Name = "E-posta veya kullanıcı adı")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}
