using System.ComponentModel.DataAnnotations;

namespace MotoMobiNardo.Models;

public class CatalogFilters : IValidatableObject
{
    public string? Search { get; set; }
    public string? Brand { get; set; }
    public int? ModelId { get; set; }
    public int? Year { get; set; }
    public int? MinCc { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (MinPrice < 0 || MaxPrice < 0 || MinPrice > MaxPrice)
            yield return new("Vérifiez les prix minimum et maximum.", [nameof(MinPrice), nameof(MaxPrice)]);
    }

    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrWhiteSpace(Brand)
        || ModelId.HasValue || Year.HasValue || MinCc.HasValue || MinPrice.HasValue || MaxPrice.HasValue;
}

public record PublicPageViewModel(BusinessProfile Business, bool IsDemo)
{
    public string WhatsAppDigits
    {
        get
        {
            var digits = new string((Business.WhatsApp ?? "").Where(char.IsDigit).ToArray());
            if (digits.StartsWith("00")) return digits[2..];
            return digits.StartsWith("0") ? "212" + digits[1..] : digits;
        }
    }
}

public sealed record PublicHomeViewModel(BusinessProfile Business, bool IsDemo, Moto? Featured)
    : PublicPageViewModel(Business, IsDemo);

public sealed record PublicCatalogViewModel(BusinessProfile Business, bool IsDemo, CatalogFilters Filters)
    : PublicPageViewModel(Business, IsDemo)
{
    public required IReadOnlyList<Moto> Motorcycles { get; init; }
    public required IReadOnlyList<string> Brands { get; init; }
    public required IReadOnlyList<ModeleMoto> Models { get; init; }
    public required IReadOnlyList<int> Years { get; init; }
    public IReadOnlySet<int> Favorites { get; init; } = new HashSet<int>();
}

public sealed record PublicContactViewModel(BusinessProfile Business, bool IsDemo, CustomerInquiryInput Inquiry,
    bool InquirySent, bool IsCustomer, IReadOnlyList<Moto> InquiryOptions) : PublicPageViewModel(Business, IsDemo);
