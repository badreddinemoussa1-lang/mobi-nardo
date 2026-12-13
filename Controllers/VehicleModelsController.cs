using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Controllers;

public sealed class VehicleModelsController(MotoMobiDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewBag.Brands = await database.Marques.AsNoTracking().OrderBy(b => b.Name).ToListAsync();
        return View(await database.ModelesMoto.Include(m => m.Marque).AsNoTracking()
            .OrderBy(m => m.Marque!.Name).ThenBy(m => m.Name).ThenBy(m => m.EngineCc).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBrand(int id, string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 60 || await database.Marques.AnyAsync(b => b.Id != id && b.Name.ToUpper() == name.ToUpperInvariant()))
        {
            TempData["Error"] = "Indiquez un nom de marque unique de 60 caractères maximum.";
            return RedirectToAction(nameof(Index));
        }
        var brand = id == 0 ? new Marque() : await database.Marques.FindAsync(id);
        if (brand is null) return NotFound();
        brand.Name = name;
        if (id == 0) database.Marques.Add(brand);
        return await Save("Marque enregistrée.", "La marque existe déjà ou a été modifiée.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBrand(int id)
    {
        var brand = await database.Marques.FindAsync(id);
        if (brand is null) return NotFound();
        if (await database.ModelesMoto.AnyAsync(m => m.MarqueId == id))
        {
            TempData["Error"] = "Cette marque est utilisée par un modèle.";
            return RedirectToAction(nameof(Index));
        }
        database.Marques.Remove(brand);
        return await Save("Marque supprimée.", "Cette marque est utilisée ou a été modifiée.");
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0)
    {
        var model = id == 0 ? new ModeleMoto() : await database.ModelesMoto.FindAsync(id);
        if (model is null) return NotFound();
        await PopulateBrands();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Name,MarqueId,EngineCc")] ModeleMoto input)
    {
        input.Id = id;
        var name = input.Name?.Trim();
        if (!await database.Marques.AnyAsync(b => b.Id == input.MarqueId))
            ModelState.AddModelError(nameof(input.MarqueId), "Sélectionnez une marque.");
        if (!string.IsNullOrEmpty(name) && await database.ModelesMoto.AnyAsync(m =>
               m.Id != id && m.MarqueId == input.MarqueId && m.EngineCc == input.EngineCc && m.Name.ToUpper() == name.ToUpperInvariant()))
            ModelState.AddModelError(nameof(input.Name), "Ce modèle et cette cylindrée existent déjà pour la marque.");
        if (!ModelState.IsValid)
        {
            await PopulateBrands();
            return View(input);
        }
        var model = id == 0 ? new ModeleMoto() : await database.ModelesMoto.FindAsync(id);
        if (model is null) return NotFound();
        model.Name = name!;
        model.MarqueId = input.MarqueId;
        model.EngineCc = input.EngineCc;
        if (id == 0) database.ModelesMoto.Add(model);
        return await Save("Modèle enregistré.", "Le modèle existe déjà ou la marque a changé.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var model = await database.ModelesMoto.FindAsync(id);
        if (model is null) return NotFound();
        if (await database.Motorcycles.AnyAsync(m => m.ModeleMotoId == id))
        {
            TempData["Error"] = "Ce modèle est lié à une moto et doit être conservé.";
            return RedirectToAction(nameof(Index));
        }
        database.ModelesMoto.Remove(model);
        return await Save("Modèle supprimé.", "Ce modèle est utilisé ou a été modifié.");
    }

    private async Task PopulateBrands() => ViewBag.Brands = new SelectList(
        await database.Marques.AsNoTracking().OrderBy(b => b.Name).ToListAsync(), "Id", "Name");

    private async Task<IActionResult> Save(string success, string failure)
    {
        try
        {
            await database.SaveChangesAsync();
            TempData["Success"] = success;
        }
        catch (DbUpdateException) { TempData["Error"] = failure; }
        return RedirectToAction(nameof(Index));
    }
}
