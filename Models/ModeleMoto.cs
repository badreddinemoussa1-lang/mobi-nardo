using System.ComponentModel.DataAnnotations;

namespace MotoMobiNardo.Models;

public sealed class Marque
{
    public int Id { get; set; }

    [Required, StringLength(60)]
    public string Name { get; set; } = "";
}

public sealed class ModeleMoto
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    [Range(1, 2500, ErrorMessage = "La cylindrée doit être comprise entre 1 et 2 500 cc.")]
    [Display(Name = "Cylindrée (cc)")]
    public int EngineCc { get; set; } = 125;

    [Range(1, int.MaxValue, ErrorMessage = "Sélectionnez une marque.")]
    public int MarqueId { get; set; }
    public Marque? Marque { get; set; }
}
