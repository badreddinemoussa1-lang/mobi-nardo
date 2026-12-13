using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using MotoMobiNardo.Models;
using PdfSharp.Fonts;

namespace MotoMobiNardo.Services;

internal static class InvoicePdf
{
    public static byte[] Render(SaleInvoiceViewModel invoice)
    {
        var sale = invoice.Sale;
        var issuer = invoice.Business;
        var buyer = invoice.Customer;
        string Money(decimal amount) => $"{amount:N2} {issuer.Currency}";

        var document = new Document();
        document.Info.Title = sale.InvoiceNumber;
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "DejaVu Sans";
        normal.Font.Size = 10;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(6);
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;

        var title = section.AddParagraph($"Facture {sale.InvoiceNumber}");
        title.Format.Font.Size = 22;
        title.Format.Font.Color = Color.FromRgb(139, 56, 12);
        section.AddParagraph($"Date : {sale.SoldAt:dd MMMM yyyy}  |  Vente : {sale.Reference}");
        if (sale.IsCancelled) section.AddParagraph($"FACTURE ANNULÉE · {sale.CancelledAt:dd/MM/yyyy}");
        if (!issuer.HasInvoiceInformation) section.AddParagraph("APERÇU À COMPLÉTER · Informations fiscales à renseigner avant émission officielle.");

        var sellerHeading = section.AddParagraph("ÉMETTEUR");
        sellerHeading.Format.SpaceBefore = Unit.FromPoint(12);
        foreach (var line in new[] { issuer.Name + " · " + issuer.City, issuer.Address, issuer.Phone, issuer.Email,
                     $"IF : {issuer.FiscalIdentifier}", $"Taxe professionnelle : {issuer.ProfessionalTaxNumber}",
                     $"ICE : {issuer.Ice}", string.IsNullOrWhiteSpace(issuer.CommercialRegister) ? null : $"RC : {issuer.CommercialRegister}" })
            if (!string.IsNullOrWhiteSpace(line)) section.AddParagraph(line);

        var buyerHeading = section.AddParagraph("FACTURÉ À");
        buyerHeading.Format.SpaceBefore = Unit.FromPoint(12);
        foreach (var line in new[] { buyer.FullName, buyer.Phone, buyer.Email, buyer.Address })
            if (!string.IsNullOrWhiteSpace(line)) section.AddParagraph(line);

        var designation = section.AddParagraph($"{invoice.Snapshot.Motorcycle} · {invoice.Snapshot.Year} · {invoice.Snapshot.EngineCc} cc");
        designation.Format.SpaceBefore = Unit.FromPoint(12);
        section.AddParagraph($"Quantité : {sale.Quantity}  |  Prix unitaire : {Money(sale.UnitPrice)}");
        section.AddParagraph($"Sous-total : {Money(sale.UnitPrice * sale.Quantity)}");
        if (sale.Discount > 0) section.AddParagraph($"Remise : {Money(sale.Discount)}");
        section.AddParagraph($"TVA / régime fiscal : {(string.IsNullOrWhiteSpace(issuer.TaxRegime) ? "À renseigner" : issuer.TaxRegime)}");
        var total = section.AddParagraph($"Total de la vente : {Money(sale.Total)}");
        total.Format.Font.Size = 14;

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var result = new MemoryStream();
        renderer.PdfDocument.Save(result, false);
        return result.ToArray();
    }

    internal sealed class FontResolver : IFontResolver
    {
        private readonly Lazy<byte[]> font = new(() =>
        {
            using var resource = typeof(FontResolver).Assembly.GetManifestResourceStream("InvoiceFont")!;
            using var stream = new MemoryStream();
            resource.CopyTo(stream);
            return stream.ToArray();
        });

        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) => new("InvoiceFont", bold, italic);
        public byte[] GetFont(string faceName) => font.Value;
    }
}
