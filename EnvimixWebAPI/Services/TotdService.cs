using EnvimixWebAPI.Extensions;
using EnvimixWebAPI.Models;
using Microsoft.EntityFrameworkCore;
using System.IO.Hashing;
using System.Text;

namespace EnvimixWebAPI.Services;

public interface ITotdService
{
    Task<MapInfo?> GetMapAsync(string titleId, CancellationToken cancellationToken);
}

public sealed class TotdService(AppDbContext db) : ITotdService
{
    public async Task<MapInfo?> GetMapAsync(string titleId, CancellationToken cancellationToken)
    {
        var mainCampaignIds = await db.Campaigns.GetMainCampaignIdsAsync(titleId, cancellationToken);

        var mainCampaignMaps = db.Maps
            .WhereCampaignMapOfTitle(titleId)
            .WhereCampaignReleased(DateTimeOffset.UtcNow)
            .Where(m => m.CampaignId != null && mainCampaignIds.Contains(m.CampaignId.Value));

        var mapCount = await mainCampaignMaps.CountAsync(cancellationToken);

        if (mapCount == 0)
        {
            return null;
        }

        var random = CreateRandom(titleId);
        var randomMapPosition = random.Next(0, mapCount);

        var map = await mainCampaignMaps
            .OrderBy(m => m.Campaign!.Name)
            .ThenBy(m => m.Order)
            .ThenBy(m => m.Id)
            .Skip(randomMapPosition)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (map is null)
        {
            return null;
        }

        return new MapInfo
        {
            Name = map.Name,
            Collection = map.Collection,
            Uid = map.Id,
            Order = map.Order,
            DefaultCar = map.DefaultCarId
        };
    }

    private static Random CreateRandom(string titleId)
    {
        var data = Encoding.UTF8.GetBytes(titleId)
            .Concat(BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400 * 1112))
            .ToArray();
        return new Random((int)Crc32.HashToUInt32(data));
    }
}
