namespace MotoMobiNardo.Models;

public sealed class Favorite
{
    public string AccountId { get; set; } = "";
    public int MotorcycleId { get; set; }
    public Moto Motorcycle { get; set; } = null!;
}
