using Microsoft.AspNetCore.Identity;

namespace MotoMobiNardo.Services;

public sealed class FrenchIdentityErrors : IdentityErrorDescriber
{
    private static IdentityError Error(string code, string message) => new() { Code = code, Description = message };
    public override IdentityError DefaultError() => Error(nameof(DefaultError), "L’opération a échoué. Réessayez.");
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), "Le compte a été modifié. Rechargez la page.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Le mot de passe actuel est incorrect.");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Un compte utilise déjà cette adresse e-mail.");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Un compte utilise déjà cette adresse e-mail.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "Cette adresse e-mail ne peut pas servir d’identifiant.");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "Indiquez une adresse e-mail valide.");
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Utilisez au moins {length} caractères.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "Ajoutez un symbole au mot de passe.");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Ajoutez un chiffre au mot de passe.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Ajoutez une minuscule au mot de passe.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Ajoutez une majuscule au mot de passe.");
}
