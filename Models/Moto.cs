using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MotoMobiNardo.Models;

public class Moto
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Sélectionnez un modèle.")]
    [Display(Name = "Marque et modèle")]
    public int ModeleMotoId { get; set; }

    public ModeleMoto? Modele { get; set; }
    public string Brand => Modele?.Marque?.Name ?? "";
    public string Model => Modele?.Name ?? "";
    public bool IsArchived { get; set; }
    public bool IsLegacyUsedLot { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();

    [Range(1950, 2100)]
    [Display(Name = "Année")]
    public int Year { get; set; } = DateTime.Today.Year;

    public int EngineCc => Modele?.EngineCc ?? 0;

    [Range(0, 999999)]
    [Display(Name = "Kilométrage (km)")]
    public int? MileageKm { get; set; }

    [Range(0.01d, 100000000d)]
    [ModelBinder(BinderType = typeof(MoneyBinder))]
    [Display(Name = "Prix")]
    public decimal Price { get; set; }

    public const int MaxStock = 10000;

    [Range(0, MaxStock)]
    [Display(Name = "Stock")]
    public int Stock { get; set; }

    [StringLength(500)]
    [Display(Name = "Description")]
    public string Description { get; set; } = "";

    [StringLength(100)]
    [Display(Name = "Photo enregistrée")]
    public string? PhotoFileName { get; set; }

    public MotorcyclePhoto? Photo { get; set; }

    [Required, StringLength(24)]
    [Display(Name = "Catégorie")]
    public string Category { get; set; } = MotorcycleCategories.Motorcycle;

    [Required, StringLength(24)]
    [Display(Name = "État")]
    public string Condition { get; set; } = MotorcycleConditions.Used;

    public string FullName => $"{Brand} {Model}";
    public bool IsAvailable => !IsArchived && Stock > 0;

    public bool TrySell(int quantity)
    {
        if (!IsAvailable || quantity <= 0 || quantity > Stock) return false;
        Stock -= quantity;
        Revision = Guid.NewGuid();
        return true;
    }
}

public sealed class MotorcyclePhoto
{
    public int MotorcycleId { get; set; }

    [Required, StringLength(64)]
    public string ContentType { get; set; } = "image/jpeg";

    [Required]
    public byte[] Data { get; set; } = [];
}

public static class MotorcycleCategories
{
    public const string Motorcycle = "Moto";
    public const string Scooter = "Scooter";
    public static IReadOnlyList<string> Options { get; } = [Motorcycle, Scooter];
}

public static class MotorcycleConditions
{
    public const string New = "Neuve";
    public const string Used = "Occasion";
    public static IReadOnlyList<string> Options { get; } = [New, Used];
}
