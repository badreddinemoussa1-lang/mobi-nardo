namespace MotoMobiNardo.Models;

public sealed record TableauDeBordClient(string Name, int Favorites, int Inquiries, int Purchases);
public sealed record ClientInquiryRow(string Type, string? Motorcycle, string? Message, string Status, DateTime CreatedAtUtc);
public sealed record ClientPurchaseRow(int Id, string InvoiceNumber, string Motorcycle, DateTime Date, int Quantity, decimal Total, string Currency, bool IsCancelled);
