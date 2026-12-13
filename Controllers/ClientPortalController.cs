using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;
using MotoMobiNardo.Services;

namespace MotoMobiNardo.Controllers;

[Authorize(Roles = AccountRoles.Customer)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ClientPortalController(MotoMobiDbContext database, UserManager<Utilisateur> users,
    SignInManager<Utilisateur> signInManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var account = await AccountAsync();
        return View(new TableauDeBordClient(
            account.Client.FullName,
            await database.Favorites.CountAsync(f => f.AccountId == account.Id),
            await database.CustomerInquiries.CountAsync(i => i.ClientId == account.ClientId),
            await database.Sales.CountAsync(s => s.CustomerId == account.ClientId && !s.IsCancelled)));
    }

    [HttpGet]
    public async Task<IActionResult> Favorites()
    {
        var accountId = users.GetUserId(User);
        var motorcycles = await database.Catalog.AsNoTracking()
            .Where(m => database.Favorites.Any(f => f.AccountId == accountId && f.MotorcycleId == m.Id))
            .OrderBy(m => m.Modele!.Marque!.Name).ThenBy(m => m.Modele!.Name).ToListAsync();
        return View(motorcycles);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetFavorite(int id, bool saved, string? returnUrl)
    {
        var accountId = users.GetUserId(User)!;
        var selection = database.Favorites.Where(f => f.AccountId == accountId && f.MotorcycleId == id);
        if (!saved)
            await selection.ExecuteDeleteAsync();
        else if (!await selection.AnyAsync())
        {
            if (!await database.Motorcycles.AnyAsync(m => m.Id == id && !m.IsArchived && m.Stock > 0)) return NotFound();
            database.Favorites.Add(new Favorite { AccountId = accountId, MotorcycleId = id });
            try { await database.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                if (!await selection.AnyAsync()) throw;
            }
        }
        TempData["Success"] = saved ? "Moto ajoutée à vos favoris." : "Moto retirée de vos favoris.";
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Favorites));
    }

    [HttpGet]
    public async Task<IActionResult> Requests()
    {
        var account = await AccountAsync();
        var rows = await (from inquiry in database.CustomerInquiries.AsNoTracking()
                          where inquiry.ClientId == account.ClientId
                          join motorcycle in database.Motorcycles on inquiry.MotorcycleId equals motorcycle.Id into vehicles
                          from vehicle in vehicles.DefaultIfEmpty()
                          orderby inquiry.CreatedAtUtc descending
                          select new ClientInquiryRow(inquiry.Type,
                              vehicle == null ? null : vehicle.Modele!.Marque!.Name + " " + vehicle.Modele.Name,
                              inquiry.Message, inquiry.Status, inquiry.CreatedAtUtc)).ToListAsync();
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Purchases()
    {
        var account = await AccountAsync();
        var sales = await database.Sales.AsNoTracking().Where(s => s.CustomerId == account.ClientId)
            .OrderByDescending(s => s.SoldAt).ThenByDescending(s => s.Id).ToListAsync();
        return View(sales.Select(s =>
        {
            var invoice = InvoiceSnapshot.Read(s);
            return new ClientPurchaseRow(s.Id, s.InvoiceNumber, invoice.Motorcycle, s.SoldAt, s.Quantity,
                s.Total, invoice.Issuer.Currency, s.IsCancelled);
        }).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var account = await AccountAsync();
        ViewBag.LoginEmail = account.Email;
        return View(account.Client);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile([Bind("FullName,Phone,Email,Address,Revision")] Client input)
    {
        var account = await AccountAsync();
        ViewBag.LoginEmail = account.Email;
        if (input.Revision != account.Client.Revision)
            ModelState.AddModelError("", "La fiche a changé. Rechargez la page avant de réessayer.");
        if (!ModelState.IsValid) return View(input);

        account.Client.UpdateContact(input);
        try { await database.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", "La fiche a changé. Rechargez la page avant de réessayer.");
            return View(input);
        }
        TempData["Success"] = "Vos coordonnées ont été mises à jour.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public IActionResult Password() => View(new PasswordInput());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Password(PasswordInput input)
    {
        if (!ModelState.IsValid) return View(input);
        var account = await AccountAsync();
        var result = await users.ChangePasswordAsync(account, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(input);
        }

        await signInManager.RefreshSignInAsync(account);
        TempData["Success"] = "Votre mot de passe a été modifié.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ClaimHistory(string? code)
    {
        if (code?.Trim().Length != 32)
        {
            TempData["Error"] = "Indiquez le code de 32 caractères remis par la concession.";
            return RedirectToAction(nameof(Profile));
        }

        var account = await AccountAsync();
        var hash = HistoryCode.Hash(code);
        var source = await database.Customers.SingleOrDefaultAsync(c => c.HistoryCodeHash == hash &&
            c.HistoryCodeExpiresAtUtc > DateTime.UtcNow && c.Account == null && c.MergedIntoClientId == null);
        if (source is null)
        {
            TempData["Error"] = "Ce code est invalide, expiré ou déjà utilisé.";
            return RedirectToAction(nameof(Profile));
        }

        foreach (var sale in await database.Sales.Where(s => s.CustomerId == source.Id).ToListAsync())
            sale.CustomerId = account.ClientId;
        foreach (var inquiry in await database.CustomerInquiries.Where(i => i.ClientId == source.Id).ToListAsync())
        {
            inquiry.ClientId = account.ClientId;
            inquiry.Revision = Guid.NewGuid();
        }

        source.MergedIntoClientId = account.ClientId;
        source.HistoryCodeHash = null;
        source.HistoryCodeExpiresAtUtc = null;
        source.Revision = Guid.NewGuid();
        try { await database.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "La fiche a changé pendant le rattachement. Réessayez.";
            return RedirectToAction(nameof(Profile));
        }
        TempData["Success"] = "Votre historique a été rattaché à votre compte.";
        return RedirectToAction(nameof(Profile));
    }

    private Task<CompteClient> AccountAsync()
    {
        var accountId = users.GetUserId(User);
        return database.Users.OfType<CompteClient>().Include(c => c.Client).SingleAsync(c => c.Id == accountId);
    }
}
