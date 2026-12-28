using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Controllers;

public class MotorcyclesController(MotoMobiDbContext database) : Controller
{
    private const string ListingFields = "Id,ModeleMotoId,Year,MileageKm,Price,Stock,Description,Category,Condition,Revision";

    public IActionResult Index(string? search, bool archived = false)
    {
        ViewBag.Search = search;
        ViewBag.Archived = archived;
        ViewBag.LinkedIds = database.Sales.Select(s => s.MotorcycleId)
            .Union(database.CustomerInquiries.Where(i => i.MotorcycleId.HasValue).Select(i => i.MotorcycleId!.Value))
            .ToHashSet();
        var query = database.Catalog.AsNoTracking().Where(m => m.IsArchived == archived);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(m => m.Modele!.Marque!.Name.ToUpper().Contains(term) || m.Modele.Name.ToUpper().Contains(term));
        }
        return View(query.OrderBy(m => m.Modele!.Marque!.Name).ThenBy(m => m.Modele!.Name).ToList());
    }

    public IActionResult Create()
    {
        PopulateModels();
        return View(new Moto());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(ListingFields)] Moto input, IFormFile? photo, CancellationToken cancellationToken)
    {
        ValidateListing(input);
        if (ModelState.IsValid) await AssignPhoto(input, photo, cancellationToken);
        if (!ModelState.IsValid)
        {
            PopulateModels();
            return View(input);
        }

        input.Id = 0;
        input.Revision = Guid.NewGuid();
        database.Motorcycles.Add(input);
        await database.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "La moto a été ajoutée au catalogue.";
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Edit(int id)
    {
        var motorcycle = database.Catalog.SingleOrDefault(m => m.Id == id);
        if (motorcycle is null) return NotFound();
        PopulateModels();
        return View(motorcycle);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind(ListingFields)] Moto input, IFormFile? photo, bool removePhoto, CancellationToken cancellationToken)
    {
        if (id != input.Id) return BadRequest();
        var current = await database.Catalog.Include(m => m.Photo).SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (current is null) return NotFound();
        input.Modele = current.Modele;
        input.PhotoFileName = current.PhotoFileName;
        ViewData["RemovePhoto"] = removePhoto;

        if (input.Revision != current.Revision)
            ModelState.AddModelError("", "La fiche a changé. Rechargez la page avant de réessayer.");
        if (removePhoto && photo is not null)
            ModelState.AddModelError(nameof(Moto.PhotoFileName), "Choisissez de remplacer ou de retirer la photo.");
        ValidateListing(input, current);
        if (ModelState.IsValid) await AssignPhoto(input, photo, cancellationToken);
        if (!ModelState.IsValid)
        {
            PopulateModels();
            return View(input);
        }

        current.ModeleMotoId = input.ModeleMotoId;
        current.Year = input.Year;
        current.MileageKm = input.MileageKm;
        current.Price = input.Price;
        current.Stock = input.Stock;
        current.Description = input.Description;
        current.Category = input.Category;
        current.Condition = input.Condition;
        current.Revision = Guid.NewGuid();
        if (removePhoto)
        {
            current.PhotoFileName = null;
            if (current.Photo is not null) database.MotorcyclePhotos.Remove(current.Photo);
        }
        else if (input.Photo is not null)
        {
            current.PhotoFileName = input.PhotoFileName;
            if (current.Photo is null) current.Photo = input.Photo;
            else
            {
                current.Photo.Data = input.Photo.Data;
                current.Photo.ContentType = input.Photo.ContentType;
            }
        }
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", "La fiche a changé. Rechargez la page avant de réessayer.");
            PopulateModels();
            return View(input);
        }
        TempData["Success"] = "Les informations de la moto ont été mises à jour.";
        return RedirectToAction(nameof(Index), new { archived = current.IsArchived });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetArchived(int id, bool archived)
    {
        var motorcycle = await database.Motorcycles.FindAsync(id);
        if (motorcycle is null) return NotFound();
        motorcycle.IsArchived = archived;
        motorcycle.Revision = Guid.NewGuid();
        try
        {
            await database.SaveChangesAsync();
            TempData["Success"] = archived ? "Moto retirée du catalogue public." : "Moto réintégrée au catalogue.";
        }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "La fiche a changé. Réessayez."; }
        return RedirectToAction(nameof(Index), new { archived = !archived });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, Guid revision, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        var motorcycle = await database.Motorcycles.FindAsync([id], cancellationToken);
        if (motorcycle is null) return NotFound();
        var archived = motorcycle.IsArchived;
        if (revision == Guid.Empty || motorcycle.Revision != revision)
            TempData["Error"] = "La fiche a changé. Vérifiez-la avant de réessayer.";
        else if (await database.Sales.AnyAsync(s => s.MotorcycleId == id, cancellationToken)
            || await database.CustomerInquiries.AnyAsync(i => i.MotorcycleId == id, cancellationToken))
            TempData["Error"] = "Cette moto est liée à une vente ou à une demande. Conservez la fiche dans les archives.";
        else
        {
            database.Motorcycles.Remove(motorcycle);
            try
            {
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["Success"] = "La moto a été supprimée définitivement.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "La fiche ou ses liens ont changé. Vérifiez le stock avant de réessayer.";
            }
        }
        return RedirectToAction(nameof(Index), new { archived });
    }

    private void PopulateModels()
    {
        var models = database.ModelesMoto.AsNoTracking().OrderBy(m => m.Marque!.Name).ThenBy(m => m.Name)
            .Select(m => new { m.Id, Label = m.Marque!.Name + " " + m.Name + " · " + m.EngineCc + " cc" }).ToList();
        ViewBag.Models = new SelectList(models, "Id", "Label");
    }

    private void ValidateListing(Moto input, Moto? current = null)
    {
        if (!database.ModelesMoto.Any(m => m.Id == input.ModeleMotoId))
            ModelState.AddModelError(nameof(input.ModeleMotoId), "Sélectionnez un modèle existant.");
        if (!MotorcycleCategories.Options.Contains(input.Category))
            ModelState.AddModelError(nameof(input.Category), "Choisissez une catégorie valide.");
        if (!MotorcycleConditions.Options.Contains(input.Condition))
            ModelState.AddModelError(nameof(input.Condition), "Choisissez un état valide.");
        if (input.Condition == MotorcycleConditions.Used && current?.IsLegacyUsedLot != true && input.Stock > 1)
            ModelState.AddModelError(nameof(input.Stock), "Créez une fiche distincte par moto d’occasion.");
        if (current is not null &&
            (input.Condition == MotorcycleConditions.Used || current.Condition == MotorcycleConditions.Used) &&
            (input.Stock > current.Stock || input.Condition != current.Condition) &&
            database.Sales.Any(s => s.MotorcycleId == current.Id && !s.IsCancelled))
            ModelState.AddModelError(nameof(input.Stock), "Une moto d’occasion déjà vendue ne peut pas être remise en stock. Créez une nouvelle fiche pour un autre véhicule.");
    }

    private async Task AssignPhoto(Moto motorcycle, IFormFile? photo, CancellationToken cancellationToken)
    {
        if (photo is null) return;
        const long maxBytes = 4 * 1024 * 1024;
        var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
        var mime = extension switch { ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => "" };
        if (photo.Length is < 12 or > maxBytes || mime.Length == 0 || photo.ContentType != mime)
        {
            ModelState.AddModelError(nameof(Moto.PhotoFileName), "Choisissez une photo JPG, PNG ou WebP de 4 Mo maximum.");
            return;
        }

        await using var image = new MemoryStream();
        await photo.CopyToAsync(image, cancellationToken);
        var data = image.ToArray();
        var valid = mime switch
        {
            "image/jpeg" => data.AsSpan().StartsWith(new byte[] { 0xff, 0xd8, 0xff }),
            "image/png" => data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            _ => data.AsSpan().StartsWith("RIFF"u8) && data.AsSpan(8).StartsWith("WEBP"u8)
        };
        if (!valid)
        {
            ModelState.AddModelError(nameof(Moto.PhotoFileName), "Le fichier ne semble pas être une image valide.");
            return;
        }

        motorcycle.PhotoFileName = $"{Guid.NewGuid():N}{extension}";
        motorcycle.Photo = new MotorcyclePhoto { ContentType = mime, Data = data };
    }
}
