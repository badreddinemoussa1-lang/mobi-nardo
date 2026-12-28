using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;
using MotoMobiNardo.Services;

namespace MotoMobiNardo.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SalesController(MotoMobiDbContext database, IConfiguration configuration) : Controller
{
    public IActionResult Index()
    {
        var sales = database.Sales.AsNoTracking().OrderByDescending(s => s.SoldAt).ThenByDescending(s => s.Id).ToList();
        return View(sales.Select(s =>
        {
            var invoice = InvoiceSnapshot.Read(s);
            return (Sale: s, Motorcycle: invoice.Motorcycle, Customer: invoice.Customer.FullName);
        }).ToList());
    }

    [HttpGet]
    public IActionResult Create()
    {
        PopulateOptions();
        return View(new Vente { SoldAt = DateTime.Today, SubmissionId = Guid.NewGuid() });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create([Bind("MotorcycleId,CustomerId,Channel,Quantity,SoldAt,Discount,SubmissionId")] Vente sale, string? quotedPrice)
    {
        if (sale.SubmissionId is null || sale.SubmissionId == Guid.Empty)
        {
            ModelState.AddModelError("", "Rechargez le formulaire avant de confirmer la vente.");
            ModelState.Remove(nameof(sale.SubmissionId));
            sale.SubmissionId = Guid.NewGuid();
        }
        else if (ExistingSale(sale.SubmissionId) is { } previous)
            return AlreadyRecorded(previous);

        if (!SalesChannels.Options.Contains(sale.Channel))
            ModelState.AddModelError(nameof(sale.Channel), "Choisissez un canal de vente valide.");

        var motorcycle = database.Catalog.SingleOrDefault(m => m.Id == sale.MotorcycleId);
        var customer = database.Customers.SingleOrDefault(c => c.Id == sale.CustomerId && c.MergedIntoClientId == null);
        if (motorcycle is not { IsAvailable: true } || customer is null)
            ModelState.AddModelError("", "Choisissez une moto disponible et un client valides.");
        else
        {
            if (quotedPrice != motorcycle.Price.ToString("F2", System.Globalization.CultureInfo.InvariantCulture))
                ModelState.AddModelError("", "Vérifiez le prix actuel de la moto et confirmez à nouveau la vente.");
            if (sale.Quantity > motorcycle.Stock)
                ModelState.AddModelError(nameof(sale.Quantity), $"Stock disponible : {motorcycle.Stock} unité(s).");
            if (sale.Discount > motorcycle.Price * sale.Quantity)
                ModelState.AddModelError(nameof(sale.Discount), "La remise dépasse le montant de la vente.");
        }

        if (!ModelState.IsValid || motorcycle is null || customer is null || !motorcycle.TrySell(sale.Quantity))
        {
            PopulateOptions(sale.CustomerId, sale.Channel);
            return View(sale);
        }

        sale.UnitPrice = motorcycle.Price;
        var business = database.BusinessProfiles.AsNoTracking().SingleOrDefault()
            ?? configuration.GetSection("BusinessProfile").Get<BusinessProfile>() ?? new BusinessProfile();
        sale.InvoiceSnapshotJson = JsonSerializer.Serialize(InvoiceSnapshot.Capture(motorcycle, customer, business));
        customer.Revision = Guid.NewGuid();
        database.Sales.Add(sale);
        try { database.SaveChanges(); }
        catch (DbUpdateException error)
        {
            if (ExistingSale(sale.SubmissionId) is { } recorded) return AlreadyRecorded(recorded);
            if (error is not DbUpdateConcurrencyException) throw;
            ModelState.AddModelError("", "Le stock ou la fiche client a changé. Vérifiez la sélection et réessayez.");
            PopulateOptions(sale.CustomerId, sale.Channel);
            return View(sale);
        }
        TempData["Success"] = $"La vente {sale.Reference} a été enregistrée.";
        return RedirectToAction(nameof(Index));
    }

    private Vente? ExistingSale(Guid? submissionId) =>
        database.Sales.AsNoTracking().SingleOrDefault(s => s.SubmissionId == submissionId);

    private IActionResult AlreadyRecorded(Vente sale)
    {
        TempData["Success"] = $"La vente {sale.Reference} est déjà enregistrée.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Roles = AccountRoles.Admin + "," + AccountRoles.Customer)]
    public async Task<IActionResult> Invoice(int id)
    {
        var invoice = await FindInvoice(id);
        return invoice is null ? NotFound() : View(invoice);
    }

    [HttpGet, Authorize(Roles = AccountRoles.Admin + "," + AccountRoles.Customer)]
    public async Task<IActionResult> DownloadInvoice(int id)
    {
        var invoice = await FindInvoice(id);
        return invoice is null ? NotFound() : File(InvoicePdf.Render(invoice), "application/pdf", $"{invoice.Sale.InvoiceNumber}.pdf");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(int id)
    {
        var sale = database.Sales.Find(id);
        if (sale is null || sale.IsCancelled)
        {
            TempData["Error"] = sale is null ? "Vente introuvable." : "Cette vente est déjà annulée.";
            return RedirectToAction(nameof(Index));
        }
        var motorcycle = database.Motorcycles.Find(sale.MotorcycleId)!;
        if (motorcycle.Stock + sale.Quantity > Moto.MaxStock)
        {
            TempData["Error"] = $"Le stock dépasserait {Moto.MaxStock} unités. Vérifiez le stock avant d’annuler la vente.";
            return RedirectToAction(nameof(Index));
        }
        sale.IsCancelled = true;
        sale.CancelledAt = DateTime.UtcNow;
        motorcycle.Stock += sale.Quantity;
        motorcycle.Revision = Guid.NewGuid();
        try
        {
            database.SaveChanges();
            TempData["Success"] = $"La vente {sale.Reference} a été annulée. Le stock a été restitué.";
        }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "La vente ou le stock a changé. Actualisez l’historique."; }
        return RedirectToAction(nameof(Index));
    }

    private async Task<SaleInvoiceViewModel?> FindInvoice(int saleId)
    {
        var isCustomer = User.IsInRole(AccountRoles.Customer);
        var sales = database.Sales.AsNoTracking().Where(s => s.Id == saleId);
        if (isCustomer)
        {
            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            sales = sales.Where(s => database.Users.OfType<CompteClient>()
                .Any(a => a.Id == accountId && a.IsActive && a.ClientId == s.CustomerId));
        }
        var sale = await sales.SingleOrDefaultAsync();
        return sale is null ? null : new SaleInvoiceViewModel(sale, InvoiceSnapshot.Read(sale), isCustomer);
    }

    private void PopulateOptions(int? customerId = null, string? channel = null)
    {
        var motorcycles = database.Catalog.AsNoTracking().Where(m => !m.IsArchived && m.Stock > 0)
            .OrderBy(m => m.Modele!.Marque!.Name).ThenBy(m => m.Modele!.Name).ToList();
        var customers = database.Customers.AsNoTracking().Where(c => c.MergedIntoClientId == null).OrderBy(c => c.FullName).ToList();
        ViewBag.Motorcycles = motorcycles;
        ViewBag.Customers = new SelectList(customers.Select(c => new { c.Id, Label = $"{c.FullName} · {c.Phone}" }), "Id", "Label", customerId);
        ViewBag.Channels = new SelectList(SalesChannels.Options, channel ?? SalesChannels.Showroom);
        ViewBag.HasMotorcycles = motorcycles.Count > 0;
        ViewBag.HasCustomers = customers.Count > 0;
    }
}
