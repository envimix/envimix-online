using EnvimixWebAPI.Entities;
using EnvimixWebAPI.Extensions;
using EnvimixWebAPI.Models;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using System.Data;
using System.Threading.Channels;
using TmEssentials;

namespace EnvimixWebAPI.Services;

/// <summary>
/// Admin adding of a player's records that were never submitted, on one combination (car, gravity, laps).
/// A record slower than the player's personal best has to be driven before it, a faster one after it.
/// A faster one (or the player's first) becomes the personal best and is announced like a live submission
/// when it validates the combination or beats its world record.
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
    Channel<ValidationWebhookDispatch> validationWebhookChannel,
    Channel<WorldRecordWebhookDispatch> worldRecordWebhookChannel,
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

        var map = await db.Maps
            .Include(x => x.Campaign)
            .FirstOrDefaultAsync(x => x.Id == mapUid, cancellationToken);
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

        // without a record of the player yet, the record is their first one, so a newer one
        var isNewer = true;
        if (playerRecords.Length > 0)
        {
            var personalBest = playerRecords
                .OrderBy(x => x.Time)
                .ThenBy(x => x.DrivenAt)
                .First();

            if (time == personalBest.Time)
            {
                return $"The record has to be slower or faster than the player's personal best on this combination, {new TimeInt32(personalBest.Time)}.";
            }

            isNewer = time < personalBest.Time;

            if (isNewer && drivenAt <= personalBest.DrivenAt)
            {
                return $"A record faster than the player's personal best on this combination has to be driven after it, driven at {personalBest.DrivenAt.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC.";
            }

            if (!isNewer && drivenAt >= personalBest.DrivenAt)
            {
                return $"A record slower than the player's personal best on this combination has to be driven before it, driven at {personalBest.DrivenAt.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC.";
            }
        }

        if (playerRecords.Any(x => x.Time == time && x.DrivenAt == drivenAt))
        {
            return "The player already has this record.";
        }

        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == login, cancellationToken);
        if (user is null)
        {
            return $"{login} is not registered in Envimix.";
        }

        // read before the record is added, as the live submissions do
        var currentWorldRecord = isNewer
            ? await db.Records
                .Include(x => x.User)
                .Include(x => x.Car)
                .Include(x => x.Map)
                .Where(x => x.MapId == mapUid
                    && x.CarId == carId
                    && x.Gravity == gravity
                    && x.Laps == recordLaps
                    && !x.Removed)
                .OrderBy(x => x.Time)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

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
                await hybridCache.RemoveByTagAsync($"PlayerRecordsByTitleId_{titleId}", cancellationToken);
                // an old enough record becomes the combination's validation
                await hybridCache.RemoveByTagAsync(CacheHelper.GetValidationsTag(titleId), cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not clear record caches after adding record {RecordId}.", record.Id);
        }

        logger.LogInformation("Added record {RecordId} ({Source}) for player {PlayerLogin} on map {MapUid} with car {CarId}: {Time}ms driven at {DrivenAt}.",
            record.Id, replayRecord is null ? "manual" : "replay", login, mapUid, carId, time, drivenAt);

        if (isNewer)
        {
            await DispatchWebhookAsync(record, currentWorldRecord);
        }

        return null;
    }

    /// <summary>
    /// Announces a newer record that validates the combination or beats its world record, under the same rules as live submissions.
    /// </summary>
    private async Task DispatchWebhookAsync(RecordEntity record, RecordEntity? currentWorldRecord)
    {
        var map = record.Map;
        var hasDefaultLapCount = map.Laps > 0;
        var hasDifferentLapCount = hasDefaultLapCount && record.Laps != map.Laps;
        var isValidation = currentWorldRecord is null && hasDefaultLapCount && !hasDifferentLapCount;

        try
        {
            if (isValidation)
            {
                logger.LogInformation("Added record {RecordId} validates map {MapUid} with car {CarId}.", record.Id, map.Id, record.CarId);
                await validationWebhookChannel.Writer.WriteAsync(new ValidationWebhookDispatch(map, record.CarId, record.Gravity, record.Laps), CancellationToken.None);
            }
            else if (hasDefaultLapCount
                && (!hasDifferentLapCount || record.Laps == 1)
                && (currentWorldRecord is null || record.Time < currentWorldRecord.Time)
                && map.Campaign is not null
                && map.Campaign.IsReleased(DateTimeOffset.UtcNow))
            {
                logger.LogInformation("Added record {RecordId} is a new world record on map {MapUid} with car {CarId}: {Time}ms (previous WR: {PrevTime}ms).",
                    record.Id, map.Id, record.CarId, record.Time, currentWorldRecord?.Time);
                await worldRecordWebhookChannel.Writer.WriteAsync(new WorldRecordWebhookDispatch(record, PrevRecord: currentWorldRecord), CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not dispatch the webhook of added record {RecordId}.", record.Id);
        }
    }
}
