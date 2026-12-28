using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;
using MotoMobiNardo.Services;

namespace MotoMobiNardo.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CustomersController(MotoMobiDbContext database, UserManager<Utilisateur> users) : Controller
{
    private const string ContactFields = "Id,FullName,Phone,Email,Address,Revision";

    public IActionResult Index(string? search, string? account)
    {
        ViewBag.Search = search;
        ViewBag.Account = account;
        var query = database.Customers.Include(c => c.Account).AsNoTracking().Where(c => c.MergedIntoClientId == null);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(c => c.FullName.ToUpper().Contains(term) || c.Phone.Contains(term) ||
                (c.Email != null && c.Email.ToUpper().Contains(term)));
        }
        query = account switch
        {
            "active" => query.Where(c => c.Account != null && c.Account.IsActive),
            "inactive" => query.Where(c => c.Account != null && !c.Account.IsActive),
            "none" => query.Where(c => c.Account == null),
            _ => query
        };
        return View(query.OrderBy(c => c.FullName).ToList());
    }

    [HttpGet]
    public IActionResult Create(int? inquiryId)
    {
        var inquiry = inquiryId.HasValue
            ? database.CustomerInquiries.AsNoTracking().FirstOrDefault(i => i.Id == inquiryId && i.ClientId == null)
            : null;
        if (inquiryId.HasValue && inquiry is null) return NotFound();
        ViewBag.InquiryId = inquiryId;
        return View(inquiry is null ? new Client() : new Client { FullName = inquiry.Name, Phone = inquiry.Phone, Email = inquiry.Email });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create([Bind(ContactFields)] Client input, int? inquiryId)
    {
        ViewBag.InquiryId = inquiryId;
        if (inquiryId.HasValue && !database.CustomerInquiries.Any(i => i.Id == inquiryId && i.ClientId == null))
            return NotFound();
        if (!ModelState.IsValid) return View(input);
        var customer = new Client();
        customer.UpdateContact(input);
        database.Customers.Add(customer);
        database.SaveChanges();
        TempData["Success"] = "Le client a été ajouté.";
        if (inquiryId.HasValue)
            return RedirectToAction("Attach", "Leads", new { id = inquiryId, clientId = customer.Id });
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var customer = await FindCustomer(id);
        return customer is null ? NotFound() : View(customer);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind(ContactFields)] Client input)
    {
        if (id != input.Id) return BadRequest();
        var customer = await FindCustomer(id);
        if (customer is null) return NotFound();
        if (customer.Revision != input.Revision)
            ModelState.AddModelError("", "La fiche a changé. Rechargez la page avant de réessayer.");
        input.Account = customer.Account;
        if (!ModelState.IsValid) return View(input);

        customer.UpdateContact(input);
        try { await database.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", "La fiche a changé. Rechargez la page avant de réessayer.");
            return View(input);
        }
        TempData["Success"] = "Les coordonnées du client ont été mises à jour.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAccountActive(int id, bool active)
    {
        var customer = await FindCustomer(id);
        if (customer?.Account is not { } account) return NotFound();

        account.IsActive = active;
        var result = await users.UpdateSecurityStampAsync(account);
        if (!result.Succeeded) TempData["Error"] = "Le compte a changé. Réessayez.";
        else TempData["Success"] = active ? "Compte réactivé." : "Compte suspendu et sessions révoquées.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> IssueHistoryCode(int id, bool identityVerified)
    {
        var customer = await FindCustomer(id);
        if (customer is null || customer.Account is not null) return NotFound();
        if (!identityVerified)
        {
            TempData["Error"] = "Vérifiez l’identité du client et les justificatifs avant de générer le code.";
            return RedirectToAction(nameof(Edit), new { id });
        }
        var code = HistoryCode.Create();
        customer.HistoryCodeHash = HistoryCode.Hash(code);
        customer.HistoryCodeExpiresAtUtc = DateTime.UtcNow.AddHours(24);
        customer.Revision = Guid.NewGuid();
        try { await database.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "La fiche a changé. Réessayez.";
            return RedirectToAction(nameof(Edit), new { id });
        }
        ViewBag.HistoryCode = code;
        return View(nameof(Edit), customer);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var customer = await FindCustomer(id);
        if (customer is null) return NotFound();
        if (customer.Account is not null || await database.Sales.AnyAsync(s => s.CustomerId == id)
            || await database.CustomerInquiries.AnyAsync(i => i.ClientId == id)
            || await database.Customers.AnyAsync(c => c.MergedIntoClientId == id))
            TempData["Error"] = "Cette fiche est liée à un compte ou à un historique et doit être conservée.";
        else
        {
            database.Customers.Remove(customer);
            try
            {
                await database.SaveChangesAsync();
                TempData["Success"] = "Le client a été supprimé.";
            }
            catch (DbUpdateException) { TempData["Error"] = "La fiche a changé ou fait désormais partie d’un historique."; }
        }
        return RedirectToAction(nameof(Index));
    }

    private Task<Client?> FindCustomer(int id) => database.Customers.Include(c => c.Account)
        .SingleOrDefaultAsync(c => c.Id == id && c.MergedIntoClientId == null);
}
