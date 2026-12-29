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

        endpoints.MapGet("/unit-of-measure/{uomId}", async (
            int uomId,
            ClaimsPrincipal tokenClaims,
            AppDbContext db,
            CancellationToken cancellationToken
        ) =>
        {
            AppUser user = null!;
            try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
            catch (InvalidOperationException) {return Results.Unauthorized();}

            UnitOfMeasure? uom = await db.UnitsOfMeasure.SingleOrDefaultAsync(
                u => u.Id == uomId,
                cancellationToken
            );

            if (!uom.BuiltIn && uom.OwnerId != user.Id)
                return Results.Unauthorized();

            if (uom is null)
                return Results.NotFound();
            
            return Results.Ok(new UnitOfMeasureResponse(
                uom.Id,
                uom.Name,
                uom.Abbreviation,
                uom.BuiltIn
            ));
        }).RequireAuthorization();


        endpoints.MapGet("/unit-of-measure", async (
            ClaimsPrincipal tokenClaims,
            AppDbContext db,
            CancellationToken cancellationToken
        ) =>
        {
            AppUser user = null!;
            try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
            catch (InvalidOperationException) {return Results.Unauthorized();}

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



        endpoints.MapPost("/unit-of-measure", async (
            UnitOfMeasureRequest requestedUom,
            ClaimsPrincipal tokenClaims,
            AppDbContext db,
            CancellationToken cancellationToken
        ) =>
        {
            AppUser user = null!;
            try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
            catch (InvalidOperationException) {return Results.Unauthorized();}

            if (string.IsNullOrWhiteSpace(requestedUom.Name) || string.IsNullOrWhiteSpace(requestedUom.Abbreviation))
                return Results.BadRequest("Name and Abbreviation cannot be empty.");
            
            UnitOfMeasure potentialDuplicate = await db.UnitsOfMeasure.SingleOrDefaultAsync(
                u => u.Abbreviation == requestedUom.Abbreviation
                    && u.Name == requestedUom.Name
                    && u.OwnerId == user.Id,
                cancellationToken
            );
            
            if (potentialDuplicate is not null)
                return Results.Conflict("A unit of measure with the same name and abbreviation already exists.");

            UnitOfMeasure newUom = new()
            {
                Name = requestedUom.Name,
                Abbreviation = requestedUom.Abbreviation,
                BuiltIn = false,
                OwnerId = user.Id
            };

            db.UnitsOfMeasure.Add(newUom);
            await db.SaveChangesAsync(cancellationToken);
            
            return Results.Ok(new UnitOfMeasureResponse(
                newUom.Id,
                newUom.Name,
                newUom.Abbreviation,
                newUom.BuiltIn
            ));
        }).RequireAuthorization();

        endpoints.MapPut("/unit-of-measure/{unitId}", async (
            int unitId,
            UnitOfMeasureRequest updatedUom,
            ClaimsPrincipal tokenClaims,
            AppDbContext db,
            CancellationToken cancellationToken
        ) =>
        {
            AppUser user = null!;
            try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
            catch (InvalidOperationException) {return Results.Unauthorized();}

            if (string.IsNullOrWhiteSpace(updatedUom.Name) || string.IsNullOrWhiteSpace(updatedUom.Abbreviation))
                return Results.BadRequest("Name and Abbreviation cannot be empty.");

            UnitOfMeasure? existingUom = await db.UnitsOfMeasure.SingleOrDefaultAsync(
                u => u.Id == unitId && u.OwnerId == user.Id,
                cancellationToken
            );

            if (existingUom is null)
                return Results.NotFound();
            
            UnitOfMeasure? potentialDuplicate = await db.UnitsOfMeasure.SingleOrDefaultAsync(
                u => u.Abbreviation == updatedUom.Abbreviation
                    && u.Name == updatedUom.Name
                    && u.OwnerId == user.Id,
                cancellationToken
            );

            if (potentialDuplicate is not null && potentialDuplicate.Id != existingUom.Id)
                return Results.Conflict("A unit of measure with the same name and abbreviation already exists.");

            existingUom.Name = updatedUom.Name;
            existingUom.Abbreviation = updatedUom.Abbreviation;

            await db.SaveChangesAsync(cancellationToken);

            return Results.Ok(new UnitOfMeasureResponse(
                existingUom.Id,
                existingUom.Name,
                existingUom.Abbreviation,
                existingUom.BuiltIn
            ));
        }).RequireAuthorization();

        endpoints.MapDelete("/unit-of-measure/{unitId}", async (
            int unitId,
            ClaimsPrincipal tokenClaims,
            AppDbContext db,
            CancellationToken cancellationToken
        ) =>
        {
            UnitOfMeasure? unitToDelete = await db.UnitsOfMeasure.SingleOrDefaultAsync(
                u => u.Id == unitId, cancellationToken);
            
            if (unitToDelete == null)
                return Results.NotFound();
            
            if (unitToDelete.BuiltIn)
                return Results.BadRequest("Can't remove built in unit.");
            
            AppUser requestingUser = null!;
            try {requestingUser = await AuthHelpers.GetUserAsync(tokenClaims, db);}
                catch(InvalidOperationException) {return Results.Unauthorized();}
            
            if (unitToDelete.OwnerId != requestingUser.Id)
                return Results.Unauthorized();
            
            db.UnitsOfMeasure.Remove(unitToDelete);
            await db.SaveChangesAsync(cancellationToken);

            return Results.Ok($"Unit of measure with id={unitId} deleted successfully.");
        }
        ).RequireAuthorization();

        endpoints.MapPost("/package", async (
                PackageRequest packageRequest,
                ClaimsPrincipal tokenClaims,
                AppDbContext db,
                CancellationToken cancellationToken
            ) =>
            {
                AppUser owner = null!;
                 await AuthHelpers.GetUserAsync(tokenClaims, db);
                try {owner = await AuthHelpers.GetUserAsync(tokenClaims, db);}
                catch(InvalidOperationException) {return Results.Unauthorized();}

                bool productExists = await db.Products.AnyAsync(p => p.Id == packageRequest.ProductId, cancellationToken);
                if (!productExists) return Results.NotFound("No product found with the specified ProductId.");

                bool uomExists = await db.UnitsOfMeasure.AnyAsync(u => u.Id == packageRequest.UnitOfMeasureId, cancellationToken);
                if (!uomExists) return Results.NotFound("No unit of measure found with the specified UnitOfMeasureId.");

                if (packageRequest.FullCount <= 0)
                    return Results.BadRequest("FullCount must be a positive integer.");

                bool isDuplicate = await db.Packages.AnyAsync(p =>
                    p.ProductId == packageRequest.ProductId &&
                    p.SerialNumber == packageRequest.SerialNumber &&
                    p.LotNumber == packageRequest.LotNumber &&
                    p.OwnerId == owner.Id,
                    cancellationToken
                );
                
                if (isDuplicate)
                    return Results.BadRequest("A package with the same product, serial number, lot number, and owner already exists.");

                Package newPackage = new()
                {
                    ProductId= packageRequest.ProductId,
                    UnitOfMeasureId= packageRequest.UnitOfMeasureId,
                    ExpirationDate= packageRequest.ExpirationDate,
                    SerialNumber= packageRequest.SerialNumber,
                    LotNumber= packageRequest.LotNumber,
                    OwnerId= owner.Id
                };

                if (packageRequest.CountLeft.HasValue)
                {
                    try
                    {
                        newPackage.SetCounts(packageRequest.FullCount, packageRequest.CountLeft.Value);
                    }
                    catch (ArgumentOutOfRangeException ex)
                    {
                        return Results.BadRequest(ex.Message);
                    }
                }
                else
                {
                    newPackage.SetCounts(packageRequest.FullCount, packageRequest.FullCount);
                }

                db.Packages.Add(newPackage);
                await db.SaveChangesAsync(cancellationToken);

                return Results.Ok(new PackageResponse(
                    Id: newPackage.Id,
                    ProductId: newPackage.ProductId,
                    UnitOfMeasureId: newPackage.UnitOfMeasureId,
                    FullCount: newPackage.FullCount,
                    CountLeft: newPackage.CountLeft,
                    ExpirationDate: newPackage.ExpirationDate,
                    SerialNumber: newPackage.SerialNumber,
                    LotNumber: newPackage.LotNumber
                ));
            }
        ).RequireAuthorization();


        endpoints.MapGet("/package/{packageId}", async (
                int packageId,
                ClaimsPrincipal tokenClaims,
                AppDbContext db,
                CancellationToken cancellationToken
            ) =>
            {
                AppUser user = null!;
                try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
                catch(InvalidOperationException) {return Results.Unauthorized();}

                Package? requestedPackage = await db.Packages.SingleOrDefaultAsync(
                    p => p.Id == packageId && p.OwnerId == user.Id,
                    cancellationToken
                );

                if (requestedPackage is null)
                    return Results.NotFound();

                return Results.Ok(new PackageResponse(
                    Id: requestedPackage.Id,
                    ProductId: requestedPackage.ProductId,
                    UnitOfMeasureId: requestedPackage.UnitOfMeasureId,
                    FullCount: requestedPackage.FullCount,
                    CountLeft: requestedPackage.CountLeft,
                    ExpirationDate: requestedPackage.ExpirationDate,
                    SerialNumber: requestedPackage.SerialNumber,
                    LotNumber: requestedPackage.LotNumber
                ));
            }
        ).RequireAuthorization();


        endpoints.MapGet("/package", async (
                ClaimsPrincipal tokenClaims,
                AppDbContext db,
                CancellationToken cancellationToken
            ) =>
            {
                AppUser user = null!;
                try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
                catch(InvalidOperationException) {return Results.Unauthorized();}

                List<Package> requestedPackages = await db.Packages.Where(
                    p => p.OwnerId == user.Id
                ).ToListAsync(cancellationToken);

                if (requestedPackages is null)
                    return Results.Ok(new List<PackageResponse>());

                List<PackageResponse> responseList = new(requestedPackages.Count);

                responseList.AddRange(requestedPackages.Select(p => new PackageResponse(
                    Id: p.Id,
                    ProductId: p.ProductId,
                    UnitOfMeasureId: p.UnitOfMeasureId,
                    FullCount: p.FullCount,
                    CountLeft: p.CountLeft,
                    ExpirationDate: p.ExpirationDate,
                    SerialNumber: p.SerialNumber,
                    LotNumber: p.LotNumber
                )));

                return Results.Ok(responseList);
            }
        ).RequireAuthorization();

        endpoints.MapDelete("/package/{packageId}", async (
                int packageId,
                ClaimsPrincipal tokenClaims,
                AppDbContext db,
                CancellationToken cancellationToken
            ) =>
            {
                AppUser user = null!;
                try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
                catch(InvalidOperationException) {return Results.Unauthorized();}

                Package? packageToDelete = await db.Packages.SingleOrDefaultAsync(
                    p => p.Id == packageId && p.OwnerId == user.Id,
                    cancellationToken
                );

                if (packageToDelete is null)
                    return Results.NotFound();

                db.Packages.Remove(packageToDelete);
                await db.SaveChangesAsync(cancellationToken);

                return Results.Ok($"Package with id={packageId} deleted successfully.");
            }
        ).RequireAuthorization();


        endpoints.MapPut("/package/{packageId}", async (
                int packageId,
                PackageRequest updatedPackageRequest,
                ClaimsPrincipal tokenClaims,
                AppDbContext db,
                CancellationToken cancellationToken
            ) =>
            {
                AppUser user = null!;
                try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
                catch(InvalidOperationException) {return Results.Unauthorized();}

                Package? packageToUpdate = await db.Packages.SingleOrDefaultAsync(
                    p => p.Id == packageId && p.OwnerId == user.Id,
                    cancellationToken
                );

                if (packageToUpdate is null)
                    return Results.NotFound();
                
                packageToUpdate.ProductId = updatedPackageRequest.ProductId;
                packageToUpdate.UnitOfMeasureId = updatedPackageRequest.UnitOfMeasureId;
                packageToUpdate.ExpirationDate = updatedPackageRequest.ExpirationDate;
                packageToUpdate.SerialNumber = updatedPackageRequest.SerialNumber;
                packageToUpdate.LotNumber = updatedPackageRequest.LotNumber;

                try 
                {
                    int countLeft = updatedPackageRequest.CountLeft ?? updatedPackageRequest.FullCount;
                    packageToUpdate.SetCounts(updatedPackageRequest.FullCount, countLeft);
                }
                catch (ArgumentOutOfRangeException ex)
                {
                    return Results.BadRequest("Entered counts are invalid: " + ex.Message);
                }

                db.Packages.Update(packageToUpdate);
                await db.SaveChangesAsync(cancellationToken);

                PackageResponse response = new(
                    Id: packageToUpdate.Id,
                    ProductId: packageToUpdate.ProductId,
                    UnitOfMeasureId: packageToUpdate.UnitOfMeasureId,
                    FullCount: packageToUpdate.FullCount,
                    CountLeft: packageToUpdate.CountLeft,
                    ExpirationDate: packageToUpdate.ExpirationDate,
                    SerialNumber: packageToUpdate.SerialNumber,
                    LotNumber: packageToUpdate.LotNumber
                );
                return Results.Ok(response);
            }
        ).RequireAuthorization();


        endpoints.MapPost("/package/{packageId}/consume", async (
                int packageId,
                ConsumeRequest consumeRequest,
                ClaimsPrincipal tokenClaims,
                AppDbContext db,
                CancellationToken cancellationToken
            ) =>
            {
                if (consumeRequest.Amount <= 0)
                    return Results.BadRequest("Amount to consume must be a positive integer.");

                AppUser user = null!;
                try {user = await AuthHelpers.GetUserAsync(tokenClaims, db);}
                catch(InvalidOperationException) {return Results.Unauthorized();}

                // ATOMICALLY apply the decrement only if this user owns the package and enough units remain.
                int updatedRows = await db.Packages
                    .Where(p => p.Id == packageId
                        && p.OwnerId == user.Id
                        && p.CountLeft >= consumeRequest.Amount)
                    .ExecuteUpdateAsync(
                        updates => updates.SetProperty(
                            p => p.CountLeft,
                            p => p.CountLeft - consumeRequest.Amount),
                        cancellationToken);

                // A failed conditional update means either the package is missing or the amount is too large.
                if (updatedRows == 0)
                {
                    bool ownedPackageExists = await db.Packages.AnyAsync(
                        p => p.Id == packageId && p.OwnerId == user.Id,
                        cancellationToken);

                    return ownedPackageExists
                        ? Results.BadRequest("Amount exceeds the package's remaining count.")
                        : Results.NotFound();
                }

                // ExecuteUpdateAsync bypasses EF tracking, so reload the package for the response.
                Package? updatedPackage = await db.Packages.SingleOrDefaultAsync(
                    p => p.Id == packageId && p.OwnerId == user.Id,
                    cancellationToken);

                if (updatedPackage is null)
                    return Results.NotFound();

                return Results.Ok(new PackageResponse(
                    Id: updatedPackage.Id,
                    ProductId: updatedPackage.ProductId,
                    UnitOfMeasureId: updatedPackage.UnitOfMeasureId,
                    FullCount: updatedPackage.FullCount,
                    CountLeft: updatedPackage.CountLeft,
                    ExpirationDate: updatedPackage.ExpirationDate,
                    SerialNumber: updatedPackage.SerialNumber,
                    LotNumber: updatedPackage.LotNumber
                ));
            }
        
        ).RequireAuthorization();

    }
}