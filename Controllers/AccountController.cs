using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;
using System.Security.Cryptography;
using System.Text;

namespace MotoMobiNardo.Controllers;

[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController(SignInManager<Utilisateur> signInManager, UserManager<Utilisateur> userManager,
    MotoMobiDbContext database, IConfiguration configuration, IWebHostEnvironment environment) : Controller
{
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return Dashboard(User.IsInRole(AccountRoles.Admin));
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.FindByNameAsync(model.Email.Trim());
        if (user is not { IsActive: true })
        {
            ModelState.AddModelError("", "E-mail ou mot de passe incorrect.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
            return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : Dashboard(user is Administrateur);
        ModelState.AddModelError("", result.IsLockedOut
            ? "Trop de tentatives. Réessayez dans quelques minutes."
            : "E-mail ou mot de passe incorrect.");
        return View(model);
    }

    [HttpGet]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true
        ? Dashboard(User.IsInRole(AccountRoles.Admin)) : View(new RegistrationInput());

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("account-registration")]
    public async Task<IActionResult> Register(RegistrationInput model)
    {
        if (User.Identity?.IsAuthenticated == true) return Dashboard(User.IsInRole(AccountRoles.Admin));
        if (!ModelState.IsValid) return View(model);

        var email = model.Email.Trim();
        var account = new CompteClient
        {
            UserName = email, Email = email,
            Client = new Client { FullName = model.FullName.Trim(), Phone = model.Phone.Trim(), Email = email }
        };

        var result = await userManager.CreateAsync(account, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(model);
        }
        await signInManager.SignInAsync(account, isPersistent: false);
        TempData["Success"] = "Votre compte a été créé.";
        return Dashboard(false);
    }

    [HttpGet]
    public IActionResult Setup(string? key)
    {
        if (userManager.Users.OfType<Administrateur>().Any()) return RedirectToAction(nameof(Login));
        if (!IsBootstrapKeyValid(key)) return NotFound();
        return View(new SetupViewModel { BootstrapKey = key });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Setup(SetupViewModel model)
    {
        if (!IsBootstrapKeyValid(model.BootstrapKey)) return NotFound();
        if (!ModelState.IsValid) return View(model);

        await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await userManager.Users.OfType<Administrateur>().AnyAsync()) return RedirectToAction(nameof(Login));
        var email = model.Email.Trim();
        var user = new Administrateur { UserName = email, Email = email, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(model);
        }
        await transaction.CommitAsync();
        await signInManager.SignInAsync(user, isPersistent: false);
        TempData["Success"] = "Le compte administrateur a été créé.";
        return Dashboard(true);
    }

    [HttpGet]
    public IActionResult Denied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    private IActionResult Dashboard(bool admin) => RedirectToAction("Index", admin ? "Home" : "ClientPortal");

    private bool IsBootstrapKeyValid(string? provided)
    {
        var expected = configuration["MOBI_NARDO_BOOTSTRAP_KEY"];
        if (environment.IsDevelopment() && string.IsNullOrEmpty(expected)) return true;
        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(provided)) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided));
    }
}
