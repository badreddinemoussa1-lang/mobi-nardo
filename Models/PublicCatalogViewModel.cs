namespace MotoMobiNardo.Models;

public class CatalogFilters
{
    public string? Search { get; set; }
    public string? Brand { get; set; }
    public int? ModelId { get; set; }
    public int? Year { get; set; }
    public int? MinCc { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
}

public sealed class PublicCatalogViewModel
{
    public required BusinessProfile Business { get; init; }
    public required CatalogFilters Filters { get; init; }
    public bool IsDemo { get; init; }
    public bool IsCustomer { get; init; }
    public CustomerInquiryInput Inquiry { get; init; } = new();
    public bool InquirySent { get; init; }
    public required IReadOnlyList<Moto> Motorcycles { get; init; }
    public required IReadOnlyList<Moto> InquiryOptions { get; init; }
    public required IReadOnlyList<string> Brands { get; init; }
    public required IReadOnlyList<ModeleMoto> Models { get; init; }
    public required IReadOnlyList<int> Years { get; init; }
    public IReadOnlySet<int> Favorites { get; init; } = new HashSet<int>();
}
