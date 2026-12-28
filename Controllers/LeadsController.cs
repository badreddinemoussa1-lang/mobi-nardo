using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LeadsController(MotoMobiDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? status, CancellationToken cancellationToken)
    {
        var query = database.CustomerInquiries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(i => i.Name.ToUpper().Contains(term) || i.Phone.Contains(term) ||
                (i.Email != null && i.Email.ToUpper().Contains(term)) || (i.Message != null && i.Message.ToUpper().Contains(term)));
        }
        if (status is not null && CustomerInquiryStatuses.Options.Contains(status))
            query = query.Where(i => i.Status == status);

        var inquiries = await query.OrderBy(i => i.Status == CustomerInquiryStatuses.Converted || i.Status == CustomerInquiryStatuses.Closed)
            .ThenByDescending(i => i.CreatedAtUtc).ToListAsync(cancellationToken);
        var motorcycles = inquiries.Where(i => i.MotorcycleId.HasValue).Select(i => i.MotorcycleId!.Value).Distinct().ToArray();
        var clients = inquiries.Where(i => i.ClientId.HasValue).Select(i => i.ClientId!.Value).Distinct().ToArray();
        return View(new CustomerInquiriesViewModel
        {
            Inquiries = inquiries, Search = search, Status = status,
            MotorcycleNames = await database.Catalog.AsNoTracking().Where(m => motorcycles.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id, m => m.FullName, cancellationToken),
            ClientNames = await database.Customers.AsNoTracking().Where(c => clients.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.FullName, cancellationToken)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int id, string status, string? internalNote, Guid revision, CancellationToken cancellationToken)
    {
        var inquiry = await database.CustomerInquiries.FindAsync(new object[] { id }, cancellationToken);
        if (inquiry is null) return NotFound();
        if (inquiry.Revision != revision || !CustomerInquiryStatuses.Next(inquiry.Status).Contains(status) || internalNote?.Length > 2000)
        {
            TempData["Error"] = "La demande a changé ou la mise à jour est invalide. Vérifiez son étape et la longueur de la note.";
            return RedirectToAction(nameof(Index));
        }
        inquiry.Status = status;
        inquiry.InternalNote = string.IsNullOrWhiteSpace(internalNote) ? null : internalNote.Trim();
        inquiry.UpdatedAtUtc = DateTime.UtcNow;
        inquiry.Revision = Guid.NewGuid();
        await Save("Le suivi de la demande a été mis à jour.", cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Attach(int id, int? clientId)
    {
        var inquiry = await database.CustomerInquiries.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id && i.ClientId == null);
        if (inquiry is null) return NotFound();

        ViewBag.Customers = new SelectList(await OfflineCustomers().OrderBy(c => c.FullName)
            .Select(c => new { c.Id, Label = c.FullName + " · " + c.Phone }).ToListAsync(), "Id", "Label", clientId);
        return View(inquiry);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Attach(int id, int clientId, bool identityVerified, CancellationToken cancellationToken)
    {
        if (!identityVerified)
        {
            TempData["Error"] = "Vérifiez que la demande appartient à ce client avant de la rattacher.";
            return RedirectToAction(nameof(Attach), new { id });
        }

        var inquiry = await database.CustomerInquiries.SingleOrDefaultAsync(i => i.Id == id && i.ClientId == null, cancellationToken);
        if (inquiry is null) return NotFound();
        var client = await OfflineCustomers().SingleOrDefaultAsync(c => c.Id == clientId, cancellationToken);
        if (client is null)
        {
            TempData["Error"] = "Sélectionnez une fiche client sans compte.";
            return RedirectToAction(nameof(Attach), new { id });
        }
        inquiry.ClientId = client.Id;
        inquiry.UpdatedAtUtc = DateTime.UtcNow;
        inquiry.Revision = Guid.NewGuid();
        client.Revision = Guid.NewGuid();
        await Save("La demande a été rattachée à la fiche client.", cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    private IQueryable<Client> OfflineCustomers() => database.Customers.Where(c => c.Account == null && c.MergedIntoClientId == null);

    private async Task Save(string message, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            TempData["Success"] = message;
        }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "La fiche a changé. Réessayez."; }
    }
}
