using EnvimixWebAPI.Entities;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using System.Data;
using TmEssentials;

namespace EnvimixWebAPI.Services;

/// <summary>
/// Admin back-filling of a player's older, slower records on a combination they already have records on.
/// A historic record has to be slower than the player's personal best and driven before it, either before all of
/// the player's records or between them. It never replaces the personal best.
/// </summary>
public interface IHistoricRecordService
{
    /// <returns>An error message, or null when the record was added.</returns>
    Task<string?> ImportReplayAsync(string mapUid, Stream replayStream, DateTimeOffset drivenAt, int gravity, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a record without a replay. It gets only a finish checkpoint, no intermediate ones.
    /// </summary>
    /// <param name="laps">Lap count of the record, the map's when null.</param>
    /// <returns>An error message, or null when the record was added.</returns>
    Task<string?> AddAsync(string mapUid, string login, string carId, int gravity, int? laps, int time, DateTimeOffset drivenAt, CancellationToken cancellationToken);
}

public sealed class HistoricRecordService(
    AppDbContext db,
    IModService modService,
    IOutputCacheStore outputCache,
    HybridCache hybridCache,
    ILogger<HistoricRecordService> logger) : IHistoricRecordService
{
    public async Task<string?> ImportReplayAsync(string mapUid, Stream replayStream, DateTimeOffset drivenAt, int gravity, CancellationToken cancellationToken)
    {
        var (replayRecord, error) = await ReplayRecordReader.ReadAsync(replayStream, modService, logger, cancellationToken);
        if (replayRecord is null)
        {
            return error;
        }

        if (replayRecord.MapUid != mapUid)
        {
            return "Replay map does not match this map.";
        }

        return await AddHistoricRecordAsync(
            mapUid,
            replayRecord.PlayerLogin,
            replayRecord.CarId,
            gravity,
            replayRecord.Laps,
            replayRecord.Time,
            drivenAt,
            replayRecord,
            cancellationToken);
    }

    public async Task<string?> AddAsync(string mapUid, string login, string carId, int gravity, int? laps, int time, DateTimeOffset drivenAt, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            return "Player login is required.";
        }

        if (!modService.IsValidCar(carId))
        {
            return "Invalid car.";
        }

        if (time <= 0 || laps < 0)
        {
            return "Time must be positive and laps cannot be negative.";
        }

        return await AddHistoricRecordAsync(mapUid, login.Trim(), carId, gravity, laps, time, drivenAt, replayRecord: null, cancellationToken);
    }

    private async Task<string?> AddHistoricRecordAsync(
        string mapUid,
        string login,
        string carId,
        int gravity,
        int? laps,
        int time,
        DateTimeOffset drivenAt,
        ReplayRecord? replayRecord,
        CancellationToken cancellationToken)
    {
        if (!modService.IsValidGravity(gravity))
        {
            return "Invalid gravity.";
        }

        if (drivenAt > DateTimeOffset.UtcNow)
        {
            return "Driven at cannot be in the future.";
        }

        var map = await db.Maps.FirstOrDefaultAsync(x => x.Id == mapUid, cancellationToken);
        if (map is null)
        {
            return "Map not found.";
        }

        var recordLaps = laps ?? map.Laps;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var playerRecords = await db.Records
            .Where(x => x.UserId == login
                && x.MapId == mapUid
                && x.CarId == carId
                && x.Gravity == gravity
                && x.Laps == recordLaps
                && !x.Removed)
            .Select(x => new { x.Time, x.DrivenAt })
            .ToArrayAsync(cancellationToken);

        if (playerRecords.Length == 0)
        {
            return $"{login} has no record with {carId} on this map (gravity {gravity}, {recordLaps} laps) yet.";
        }

        var personalBest = playerRecords
            .OrderBy(x => x.Time)
            .ThenBy(x => x.DrivenAt)
            .First();
        if (time <= personalBest.Time)
        {
            return $"A historic record has to be slower than the player's personal best on this combination, {new TimeInt32(personalBest.Time)}.";
        }

        if (drivenAt >= personalBest.DrivenAt)
        {
            return $"A historic record has to be driven before the player's personal best on this combination, driven at {personalBest.DrivenAt.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC.";
        }

        if (playerRecords.Any(x => x.Time == time && x.DrivenAt == drivenAt))
        {
            return "The player already has this record.";
        }

        var user = await db.Users.FirstAsync(x => x.Id == login, cancellationToken);

        var record = new RecordEntity
        {
            User = user,
            Map = map,
            Car = await modService.GetOrAddCarAsync(carId, cancellationToken),
            Gravity = gravity,
            DrivenAt = drivenAt,
            TitleId = map.TitlePackId,
            Laps = recordLaps,
            Time = time,
            Score = replayRecord?.Ghost.StuntScore ?? 0,
            NbRespawns = replayRecord?.Ghost.Respawns ?? -1,
            Replay = replayRecord is null ? null : new ReplayEntity { Data = replayRecord.CleanedReplay, IpsRemoved = true },
            Restored = true
        };

        if (replayRecord is null)
        {
            ReplayRecord.AddFinishCheckpointTo(record);
        }
        else
        {
            replayRecord.AddCheckpointsTo(record);
        }

        await db.Records.AddAsync(record, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        try
        {
            await outputCache.EvictByTagAsync("title-stats", cancellationToken);
            await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(mapUid, carId, gravity, recordLaps, "World"), cancellationToken);
            if (map.TitlePackId is string titleId)
            {
                await hybridCache.RemoveAsync($"PlayerRecordsByTitleId_{titleId}", cancellationToken);
                // an old enough record becomes the combination's validation
                await hybridCache.RemoveByTagAsync(CacheHelper.GetValidationsTag(titleId), cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not clear record caches after adding historic record {RecordId}.", record.Id);
        }

        logger.LogInformation("Added historic record {RecordId} ({Source}) for player {PlayerLogin} on map {MapUid} with car {CarId}: {Time}ms driven at {DrivenAt}.",
            record.Id, replayRecord is null ? "manual" : "replay", login, mapUid, carId, time, drivenAt);
        return null;
    }
}
