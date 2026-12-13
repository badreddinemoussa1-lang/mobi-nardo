using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Services;

public sealed class AccountPrincipalFactory(UserManager<Utilisateur> users, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<Utilisateur>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Utilisateur user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(identity.RoleClaimType, user is Administrateur ? AccountRoles.Admin : AccountRoles.Customer));
        return identity;
    }
}
