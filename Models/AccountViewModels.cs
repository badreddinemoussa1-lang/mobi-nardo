using System.ComponentModel.DataAnnotations;

namespace MotoMobiNardo.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Indiquez votre adresse e-mail."), EmailAddress(ErrorMessage = "Indiquez une adresse e-mail valide."), StringLength(254)]
    [Display(Name = "Adresse e-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Indiquez votre mot de passe."), DataType(DataType.Password), StringLength(128)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = "";

    [Display(Name = "Garder ma session ouverte")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class SetupViewModel : LoginViewModel
{
    public string? BootstrapKey { get; set; }

    [Required(ErrorMessage = "Confirmez le mot de passe."), DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Les mots de passe ne correspondent pas."), StringLength(128)]
    [Display(Name = "Confirmer le mot de passe")]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class RegistrationInput : SetupViewModel
{
    [Required(ErrorMessage = "Indiquez votre nom."), StringLength(100)]
    [Display(Name = "Nom complet")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Indiquez votre numéro de téléphone."), Phone(ErrorMessage = "Indiquez un numéro valide."), StringLength(24)]
    [Display(Name = "Téléphone")]
    public string Phone { get; set; } = "";
}

public sealed class PasswordInput
{
    [Required(ErrorMessage = "Indiquez votre mot de passe actuel."), StringLength(128), DataType(DataType.Password)]
    [Display(Name = "Mot de passe actuel")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Indiquez le nouveau mot de passe."), StringLength(128), DataType(DataType.Password)]
    [Display(Name = "Nouveau mot de passe")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Confirmez le nouveau mot de passe."), Compare(nameof(NewPassword), ErrorMessage = "Les mots de passe ne correspondent pas."), DataType(DataType.Password)]
    [Display(Name = "Confirmer le mot de passe")]
    public string ConfirmPassword { get; set; } = "";
}
