namespace FillmichAPI.Models;

// Type of countable units of drug, e.g. "tablets", "capsules", "milliliters"
public class UnitOfMeasure
{
    public int Id { get; set; }

    public string Name { get; set; } = String.Empty;

    public string Abbreviation { get; set; } = String.Empty;
}