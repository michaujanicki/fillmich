namespace FillmichAPI.Models;

public class Product
{
    public int Id {get; set;}

    public string RetailName { get; set; } = String.Empty;

    public string? ActiveIngredient { get; set; } = String.Empty;

    public string? EAN { get; set; } = String.Empty;

}

// przykład: Apap, paracetamol, ale BEZ informacji o jednostce (tabl.)
// liczbie sztuk (20 tabl.) i dawce/jednostkę (500 mg/tabl.),
// te informacje będą już właściwościami konkretnego opakowania (Package)
// właściwość ActiveIngredient jest opcjonalna, ale umożliwia grupowanie
// zamienników leków o różnych nazwach handlowych