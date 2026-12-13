using Microsoft.AspNetCore.Identity;

namespace MotoMobiNardo.Models;

public abstract class Utilisateur : IdentityUser
{
    public bool IsActive { get; set; } = true;
}

public sealed class Administrateur : Utilisateur;

public sealed class CompteClient : Utilisateur
{
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public DateTime RegisteredAtUtc { get; set; } = DateTime.UtcNow;
}

public static class AccountRoles
{
    public const string Admin = nameof(Administrateur);
    public const string Customer = nameof(CompteClient);
}
