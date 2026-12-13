using EnvimixWebAPI.Models;
using EnvimixWebAPI.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EnvimixWebAPI.Endpoints;

public static class CarEndpoints
{
    public static void Map(RouteGroupBuilder group)
    {
        group.WithTags("Car");
        group.MapGet("{carId}", GetCar);
    }

    private static async Task<Results<Ok<CarInfo>, NotFound>> GetCar(
        string carId,
        AppDbContext db,
        IEnvimaniaService envimaniaService,
        ClaimsPrincipal principal,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        var carExists = await db.Cars.AnyAsync(x => x.Id == carId, cancellationToken);
        if (!carExists)
        {
            return TypedResults.NotFound();
        }

        // only admins see removed records
        var isAdmin = await envimaniaService.HasAdminAccessAsync(principal, EnvimaniaEndpoints.GetBearerToken(request), cancellationToken);

        var recordsQuery = db.Records.Where(x => x.CarId == carId && (isAdmin || !x.Removed));
        var recordCount = await recordsQuery.CountAsync(cancellationToken);
        var playerCount = await recordsQuery.Select(x => x.UserId).Distinct().CountAsync(cancellationToken);
        var records = await RecordEndpoints.GetRecent(recordsQuery, cancellationToken);

        return TypedResults.Ok(new CarInfo(carId, recordCount, playerCount, records));
    }
}
