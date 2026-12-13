using System.ComponentModel.DataAnnotations;

namespace MotoMobiNardo.Models;

public class Client
{
    public int Id { get; set; }
    public CompteClient? Account { get; set; }
    public int? MergedIntoClientId { get; set; }
    public string? HistoryCodeHash { get; set; }
    public DateTime? HistoryCodeExpiresAtUtc { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();

    [Required, StringLength(100)]
    [Display(Name = "Nom complet")]
    public string FullName { get; set; } = "";

    [Required, Phone, StringLength(24)]
    [Display(Name = "Téléphone")]
    public string Phone { get; set; } = "";

    [EmailAddress, StringLength(254)]
    [Display(Name = "E-mail")]
    public string? Email { get; set; }

    [StringLength(160)]
    [Display(Name = "Adresse")]
    public string? Address { get; set; }
    public void UpdateContact(Client input)
    {
        FullName = input.FullName.Trim();
        Phone = input.Phone.Trim();
        Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        Address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim();
        Revision = Guid.NewGuid();
    }
}

