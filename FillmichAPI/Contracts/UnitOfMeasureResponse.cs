namespace FillmichAPI.Contracts;
    
    /// <summary>
    /// Data transfer object representing unit of measure returned from API.
    /// </summary>
    /// <param name="Id">The unique identifier of the unit of measure.</param>
    /// <param name="Name">The name of the unit of measure.</param>
    /// <param name="Abbreviation">The abbreviated name of the unit of measure.</param>
    /// <param name="BuiltIn">Whether the unit of measure is built into the system.</param>
    public record UnitOfMeasureResponse(
        int Id,
        string Name,
        string Abbreviation,
        bool BuiltIn
    );
