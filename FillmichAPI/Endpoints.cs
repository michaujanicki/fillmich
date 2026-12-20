using FillmichAPI.Contracts;
using FillmichAPI.Data;
using FillmichAPI.Models;
using FillmichAPI.Services;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FillmichAPI;

public static class Endpoints
{
    public static void MapEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Notatka: użycie "this" oznacza, że jest to tzw. metoda rozszerzająca (extension method) dla interfejsu IEndpointRouteBuilder.
        // Dzięki temu można wywołać tę metodę na obiekcie implementującym ten interfejs, co używane jest w Program.cs.
        endpoints.MapPost("/product", async (
            ProductRequest product,
            AppDbContext db,
            CancellationToken cancellationToken
            ) =>
        {
            if (string.IsNullOrWhiteSpace(product.RetailName))
            {
                return Results.BadRequest("Retail name can't be empty");
            }

            var existingProduct = await db.Products.SingleOrDefaultAsync(
                p => p.RetailName == product.RetailName
                && p.ActiveIngredient == (product.ActiveIngredient ?? string.Empty)
                && p.EAN == (product.EAN ?? string.Empty)
                ,cancellationToken
            );

            if (existingProduct is null)
            {
                var newProductModel = new Product
                {
                    RetailName = product.RetailName,
                    ActiveIngredient = product.ActiveIngredient ?? string.Empty,
                    EAN = product.EAN ?? string.Empty
                };
                
                db.Products.Add(newProductModel);
                await db.SaveChangesAsync(cancellationToken);

                return Results.Ok(new ProductResponse(
                    newProductModel.Id,
                    newProductModel.RetailName,
                    newProductModel.ActiveIngredient,
                    newProductModel.EAN
                ));

                // Po przejściu na PGSQL rozważyć łapanie konkretnego wyjątku naruszenia unikatowości indeksu
                // żeby w sytuacji jednoczesnej próby zapisu nowego Produktu, drugie z żądań nie wyrzucało wyjątku
                // scenariusz: dwa żądania, oba chcą dodać taki sam Product, którego nie ma w bazie
                // serwer sprawdza, że taki Produkt jeszcze nie istnieje, więc oba żądania tworzą nowy
                // pierwsze żądanie zwróci nowy model, drugie wysypie się przy próbie zapisu
                // 
                // można to obsłużyć tak:
                //
                // try
                // {
                //     await db.SaveChangesAsync(cancellationToken);

                //     return Results.Ok(new ProductResponse(
                //         newProductModel.Id,
                //         newProductModel.RetailName,
                //         newProductModel.ActiveIngredient));
                // }
                // catch (DbUpdateException ex) when (
                //     ex.InnerException is PostgresException pg
                //     && pg.SqlState == PostgresErrorCodes.UniqueViolation
                //     && pg.ConstraintName == "UX_Products_RetailName_ActiveIngredient")
                // {
                //     // Odłącz nieudaną encję, ponownie pobierz produkt i zwróć go.
                // }
            }

            return Results.Ok(new ProductResponse(
                existingProduct.Id,
                existingProduct.RetailName,
                existingProduct.ActiveIngredient,
                existingProduct.EAN
            ));

        })
        .RequireAuthorization();

        endpoints.MapGet("/product/{productId}", async (
            int productId,
            AppDbContext db,
            CancellationToken cancellationToken
        ) =>
            {
                Product? product = await db.Products.SingleOrDefaultAsync(
                    p => p.Id == productId,
                    cancellationToken
                );

                if (product is null)
                {
                    return Results.NotFound();
                }

                return Results.Ok(new ProductResponse(
                    product.Id,
                    product.RetailName,
                    product.ActiveIngredient,
                    product.EAN
                ));
            }
        ).RequireAuthorization();

        endpoints.MapGet("/unit-of-measure", async (
            ClaimsPrincipal tokenClaims,
            AppDbContext db,
            CancellationToken cancellationToken
        ) =>
        {
            AppUser user = null!;
            try {user = await AuthHelpers.GetUser(tokenClaims, db);}
            catch (InvalidOperationException e) {return Results.Unauthorized();}

            List<UnitOfMeasureResponse> unitsOfMeasure = await db.UnitsOfMeasure
                .Where(u => u.BuiltIn || u.OwnerId == user.Id)
                .Select(u => new UnitOfMeasureResponse(
                    u.Id,
                    u.Name,
                    u.Abbreviation,
                    u.BuiltIn
                ))
                .ToListAsync(cancellationToken);
            
            return Results.Ok(unitsOfMeasure);
        }).RequireAuthorization();
    }
}