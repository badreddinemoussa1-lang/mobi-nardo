using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Controllers;

public sealed class SettingsController(MotoMobiDbContext database, IConfiguration configuration) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewBag.CurrencyLocked = await CurrencyLocked(cancellationToken);
        var profile = await database.BusinessProfiles.SingleOrDefaultAsync(cancellationToken)
            ?? configuration.GetSection("BusinessProfile").Get<BusinessProfile>()
            ?? new BusinessProfile();
        return View(profile);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(BusinessProfile input, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        ViewBag.CurrencyLocked = await CurrencyLocked(cancellationToken);
        if (!ModelState.IsValid) return View(input);

        ValidateHttpsUrls(input);
        if (!ModelState.IsValid) return View(input);

        var profile = await database.BusinessProfiles.SingleOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            profile = configuration.GetSection("BusinessProfile").Get<BusinessProfile>() ?? new BusinessProfile();
            profile.Id = 1;
            database.BusinessProfiles.Add(profile);
        }

        if (ViewBag.CurrencyLocked && profile.Currency != input.Currency.Trim())
        {
            ModelState.AddModelError(nameof(input.Currency), "La devise est verrouillée dès la création d’une fiche de stock ou d’une vente.");
            ModelState.SetModelValue(nameof(input.Currency), profile.Currency, profile.Currency);
            return View(input);
        }

        profile.Name = input.Name.Trim();
        profile.City = input.City.Trim();
        profile.Address = Clean(input.Address);
        profile.Phone = Clean(input.Phone);
        profile.WhatsApp = Clean(input.WhatsApp);
        profile.Email = Clean(input.Email);
        profile.LogoUrl = Clean(input.LogoUrl);
        profile.PrimaryColor = input.PrimaryColor;
        profile.SecondaryColor = input.SecondaryColor;
        profile.GoogleMapsUrl = Clean(input.GoogleMapsUrl);
        profile.OpeningHours = Clean(input.OpeningHours);
        profile.InstagramUrl = Clean(input.InstagramUrl);
        profile.TikTokUrl = Clean(input.TikTokUrl);
        profile.FacebookUrl = Clean(input.FacebookUrl);
        profile.Currency = input.Currency.Trim();
        profile.FiscalIdentifier = Clean(input.FiscalIdentifier) ?? "";
        profile.ProfessionalTaxNumber = Clean(input.ProfessionalTaxNumber) ?? "";
        profile.Ice = Clean(input.Ice) ?? "";
        profile.CommercialRegister = Clean(input.CommercialRegister) ?? "";
        profile.TaxRegime = Clean(input.TaxRegime) ?? "";
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        TempData["Success"] = "Les coordonnées de la concession ont été mises à jour.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> CurrencyLocked(CancellationToken cancellationToken) =>
        await database.Motorcycles.AnyAsync(cancellationToken) || await database.Sales.AnyAsync(cancellationToken);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void ValidateHttpsUrls(BusinessProfile input)
    {
        var fields = new (string Name, string? Value)[]
        {
            (nameof(input.LogoUrl), input.LogoUrl),
            (nameof(input.GoogleMapsUrl), input.GoogleMapsUrl),
            (nameof(input.InstagramUrl), input.InstagramUrl),
            (nameof(input.TikTokUrl), input.TikTokUrl),
            (nameof(input.FacebookUrl), input.FacebookUrl),
        };

        foreach (var field in fields)
        {
            if (!string.IsNullOrWhiteSpace(field.Value) &&
                (!Uri.TryCreate(field.Value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
                ModelState.AddModelError(field.Name, "Utilisez une URL complète commençant par https://.");
        }
    }
}
