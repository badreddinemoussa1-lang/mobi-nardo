using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Controllers;

[AllowAnonymous]
public class ShowroomController(MotoMobiDbContext database, IConfiguration configuration) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] CatalogFilters filters, int? motorcycleId)
    {
        if (motorcycleId.HasValue)
            return RedirectToAction(nameof(Contact), null, new { motorcycleId }, "contact-form");
        if (filters.HasFilters || !ModelState.IsValid)
            return LocalRedirect(Url.Action(nameof(Motos)) + Request.QueryString);

        var featured = await Filter(new CatalogFilters()).FirstOrDefaultAsync();
        return View(new PublicHomeViewModel(await BusinessAsync(), IsDemo, featured));
    }

    [HttpGet("/motos")]
    public async Task<IActionResult> Motos([FromQuery] CatalogFilters filters)
    {
        var available = Available();
        var models = await database.ModelesMoto.Include(m => m.Marque).AsNoTracking()
            .Where(m => available.Any(b => b.ModeleMotoId == m.Id))
            .OrderBy(m => m.Marque!.Name).ThenBy(m => m.Name).ThenBy(m => m.EngineCc).ToListAsync();

        var accountId = User.IsInRole(AccountRoles.Customer) ? User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
        if (accountId is not null) Response.Headers.CacheControl = "no-store";

        return View(new PublicCatalogViewModel(await BusinessAsync(), IsDemo, filters)
        {
            Motorcycles = await Filter(filters).ToListAsync(),
            Models = models,
            Brands = models.Select(m => m.Marque!.Name).Distinct().ToList(),
            Years = await available.Select(m => m.Year).Distinct().OrderByDescending(x => x).ToListAsync(),
            Favorites = accountId is null ? new HashSet<int>() :
                (await database.Favorites.Where(f => f.AccountId == accountId).Select(f => f.MotorcycleId).ToListAsync()).ToHashSet()
        });
    }

    [HttpGet("/le-showroom")]
    public async Task<IActionResult> About() => View(new PublicPageViewModel(await BusinessAsync(), IsDemo));

    [HttpGet("/services")]
    public async Task<IActionResult> Services() => View(new PublicPageViewModel(await BusinessAsync(), IsDemo));

    [HttpGet("/contact")]
    public async Task<IActionResult> Contact(int? motorcycleId)
    {
        var account = await CustomerAsync();
        var inquiry = new CustomerInquiryInput { MotorcycleId = motorcycleId };
        if (account is not null) PopulateContact(inquiry, account.Client);
        return await BuildContact(inquiry, account);
    }

    [HttpGet("/api/motos")]
    public async Task<IActionResult> Catalog([FromQuery] CatalogFilters filters)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Les filtres du catalogue sont invalides." });
        var vehicles = await Filter(filters).ToListAsync();
        return Json(vehicles.Select(PublicMotorcycle));
    }

    [HttpGet("/api/motos/{id:int}")]
    public async Task<IActionResult> Motorcycle(int id)
    {
        var motorcycle = await Available().SingleOrDefaultAsync(m => m.Id == id);
        return motorcycle is null ? NotFound() : Json(PublicMotorcycle(motorcycle));
    }

    [HttpPost("/contact", Name = "SubmitPublicInquiry")]
    [HttpPost("/Showroom/SubmitInquiry")]
    [ValidateAntiForgeryToken, EnableRateLimiting("customer-inquiries")]
    public async Task<IActionResult> SubmitInquiry([FromForm(Name = "Inquiry")] CustomerInquiryInput input, CancellationToken cancellationToken)
    {
        const string prefix = "Inquiry.";
        var account = await CustomerAsync();
        if (!string.IsNullOrWhiteSpace(input.Website))
        {
            TempData["InquirySent"] = true;
            return RedirectToAction(nameof(Contact), null, null, "contact-form");
        }

        if (account is not null)
        {
            PopulateContact(input, account.Client);
            ModelState.Remove(prefix + nameof(input.Name));
            ModelState.Remove(prefix + nameof(input.Phone));
            ModelState.Remove(prefix + nameof(input.Email));
        }
        if (!CustomerInquiryTypes.Options.Contains(input.Type, StringComparer.Ordinal))
            ModelState.AddModelError(prefix + nameof(input.Type), "Choisissez un type de demande valide.");
        if (input.MotorcycleId.HasValue && !await Available().AnyAsync(m => m.Id == input.MotorcycleId, cancellationToken))
            ModelState.AddModelError(prefix + nameof(input.MotorcycleId), "Cette moto n’est plus disponible. Choisissez-en une autre.");
        if (!input.ConsentToContact)
            ModelState.AddModelError(prefix + nameof(input.ConsentToContact), "Votre accord est requis pour traiter la demande.");

        if (!ModelState.IsValid) return await BuildContact(input, account);

        database.CustomerInquiries.Add(new DemandeClient
        {
            Name = input.Name.Trim(),
            Phone = input.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim(),
            ClientId = account?.ClientId,
            MotorcycleId = input.MotorcycleId,
            Type = input.Type,
            Message = string.IsNullOrWhiteSpace(input.Message) ? null : input.Message.Trim(),
            ConsentToContact = true
        });
        await database.SaveChangesAsync(cancellationToken);
        if (account is not null)
        {
            TempData["Success"] = "Votre demande a été enregistrée.";
            return RedirectToAction("Requests", "ClientPortal");
        }
        TempData["InquirySent"] = true;
        return RedirectToAction(nameof(Contact), null, null, "contact-form");
    }

    private IQueryable<Moto> Available() => database.Catalog.AsNoTracking().Where(m => !m.IsArchived && m.Stock > 0);

    private IQueryable<Moto> Filter(CatalogFilters filters)
    {
        var motorcycles = Available();
        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var term = filters.Search.Trim().ToUpperInvariant();
            motorcycles = motorcycles.Where(m => m.Modele!.Marque!.Name.ToUpper().Contains(term) || m.Modele.Name.ToUpper().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(filters.Brand))
        {
            var brand = filters.Brand.Trim();
            motorcycles = motorcycles.Where(m => m.Modele!.Marque!.Name == brand);
        }
        if (filters.ModelId.HasValue) motorcycles = motorcycles.Where(m => m.ModeleMotoId == filters.ModelId);
        if (filters.Year.HasValue) motorcycles = motorcycles.Where(m => m.Year == filters.Year);
        if (filters.MinCc.HasValue) motorcycles = motorcycles.Where(m => m.Modele!.EngineCc >= filters.MinCc);
        if (filters.MinPrice.HasValue) motorcycles = motorcycles.Where(m => m.Price >= filters.MinPrice);
        if (filters.MaxPrice.HasValue) motorcycles = motorcycles.Where(m => m.Price <= filters.MaxPrice);
        return motorcycles.OrderBy(m => m.Modele!.Marque!.Name).ThenBy(m => m.Modele!.Name).ThenBy(m => m.Id);
    }

    private async Task<IActionResult> BuildContact(CustomerInquiryInput inquiry, CompteClient? account)
    {
        if (account is not null)
            Response.Headers.CacheControl = "no-store";

        var motorcycles = await Filter(new CatalogFilters()).ToListAsync();
        if (inquiry.MotorcycleId is int id && !motorcycles.Any(m => m.Id == id) && ModelState.IsValid)
            ModelState.AddModelError("Inquiry.MotorcycleId", "Cette moto n’est plus disponible. Choisissez-en une autre.");

        return View(nameof(Contact), new PublicContactViewModel(await BusinessAsync(), IsDemo, inquiry,
            TempData["InquirySent"] is true, account is not null, motorcycles));
    }

    private bool IsDemo => string.Equals(configuration["MOBI_NARDO_DEMO_MODE"], "true", StringComparison.OrdinalIgnoreCase);

    private async Task<BusinessProfile> BusinessAsync() => await database.BusinessProfiles.AsNoTracking().SingleOrDefaultAsync()
        ?? configuration.GetSection("BusinessProfile").Get<BusinessProfile>() ?? new BusinessProfile();

    private Task<CompteClient?> CustomerAsync() => User.IsInRole(AccountRoles.Customer)
        ? database.Users.OfType<CompteClient>().Include(c => c.Client).AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == User.FindFirstValue(ClaimTypes.NameIdentifier) && c.IsActive)
        : Task.FromResult<CompteClient?>(null);

    private static void PopulateContact(CustomerInquiryInput input, Client client)
    {
        input.Name = client.FullName;
        input.Phone = client.Phone;
        input.Email = client.Email;
    }

    private object PublicMotorcycle(Moto m) => new
    {
        m.Id, marque = m.Brand, modele = m.Model, annee = m.Year, cylindreeCc = m.EngineCc, kilometrage = m.MileageKm,
        prix = m.Price, etat = m.Condition, categorie = m.Category, quantiteDisponible = m.Stock, description = m.Description,
        photo = m.PhotoFileName is null ? null : Url.Action("Photo", "Media", new { id = m.Id })
    };
}
