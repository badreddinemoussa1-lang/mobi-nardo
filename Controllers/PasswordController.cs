using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Controllers;

[Authorize(Roles = AccountRoles.Admin + "," + AccountRoles.Customer)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Account/Password")]
[Route("ClientPortal/Password")]
public sealed class PasswordController(UserManager<Utilisateur> users, SignInManager<Utilisateur> signInManager) : Controller
{
    [HttpGet]
    public IActionResult Password() => View(new PasswordInput());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Password(PasswordInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var account = await users.GetUserAsync(User);
        if (account is not { IsActive: true }) return Forbid();
        var result = await users.ChangePasswordAsync(account, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(input);
        }

        await signInManager.RefreshSignInAsync(account);
        TempData["Success"] = "Votre mot de passe a été modifié.";
        return User.IsInRole(AccountRoles.Admin) ? RedirectToAction("Index", "Home") : RedirectToAction("Profile", "ClientPortal");
    }
}
