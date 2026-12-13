using System.Text.Json;

namespace MotoMobiNardo.Models;

public sealed record InvoiceCustomer(string FullName, string Phone, string? Email, string? Address);

public sealed record InvoiceIssuer(string Name, string City, string? Address, string? Phone, string? Email,
    string Currency, string? FiscalIdentifier, string? ProfessionalTaxNumber, string? Ice, string? CommercialRegister, string? TaxRegime)
{
    public bool HasInvoiceInformation =>
        !string.IsNullOrWhiteSpace(FiscalIdentifier) && !string.IsNullOrWhiteSpace(ProfessionalTaxNumber)
        && !string.IsNullOrWhiteSpace(Ice) && !string.IsNullOrWhiteSpace(TaxRegime);
}

public sealed record InvoiceSnapshot(string Motorcycle, string Brand, int Year, int EngineCc, InvoiceCustomer Customer, InvoiceIssuer Issuer)
{
    public static InvoiceSnapshot Capture(Moto motorcycle, Client customer, BusinessProfile business) => new(
        motorcycle.FullName, motorcycle.Brand, motorcycle.Year, motorcycle.EngineCc,
        new(customer.FullName, customer.Phone, customer.Email, customer.Address),
        new(business.Name, business.City, business.Address, business.Phone, business.Email, business.Currency,
            business.FiscalIdentifier, business.ProfessionalTaxNumber, business.Ice, business.CommercialRegister, business.TaxRegime));

    public static InvoiceSnapshot Read(Vente sale) =>
        JsonSerializer.Deserialize<InvoiceSnapshot>(sale.InvoiceSnapshotJson!)!;
}

public sealed record SaleInvoiceViewModel(Vente Sale, InvoiceSnapshot Snapshot, bool IsCustomer)
{
    public InvoiceCustomer Customer => Snapshot.Customer;
    public InvoiceIssuer Business => Snapshot.Issuer;
}
