using EnvimixWebAPI.Entities;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using System.Data;

namespace EnvimixWebAPI.Services;

public interface ISessionRecordRestorationService
{
    Task<string?> RestoreAsync(Guid sessionId, Stream replayStream, DateTimeOffset fileLastModified, DateTimeOffset? drivenAtOverride, int gravity, CancellationToken cancellationToken);
}

public sealed class SessionRecordRestorationService(
    AppDbContext db,
    IModService modService,
    IMapService mapService,
    IOutputCacheStore outputCache,
    HybridCache hybridCache,
    ILogger<SessionRecordRestorationService> logger) : ISessionRecordRestorationService
{
    public async Task<string?> RestoreAsync(Guid sessionId, Stream replayStream, DateTimeOffset fileLastModified, DateTimeOffset? drivenAtOverride, int gravity, CancellationToken cancellationToken)
    {
        var session = await db.EnvimaniaSessions
            .Include(x => x.Map)
            .FirstOrDefaultAsync(x => x.Id == sessionId, cancellationToken);
        if (session is null)
        {
            return "Session not found.";
        }

        var (replayRecord, error) = await ReplayRecordReader.ReadAsync(replayStream, modService, logger, cancellationToken);
        if (replayRecord is null)
        {
            return error;
        }

        if (replayRecord.MapUid != session.Map.Id)
        {
            return "Replay map does not match this session.";
        }

        var ghost = replayRecord.Ghost;
        var playerLogin = replayRecord.PlayerLogin;
        var carId = replayRecord.CarId;
        var laps = replayRecord.Laps;
        var time = replayRecord.Time;
        var cleanedReplay = replayRecord.CleanedReplay;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var replayRespawns = ghost.Respawns;
        var candidates = await db.Records
            .Include(x => x.Replay)
            .Where(x => x.SessionId == sessionId && x.UserId == playerLogin
                && x.MapId == session.Map.Id && x.CarId == carId
                && x.Laps == laps && x.Time == time)
            .ToArrayAsync(cancellationToken);
        var matches = replayRespawns is int respawns
            ? candidates.Where(x => x.NbRespawns == respawns).ToArray()
            : candidates;
        if (candidates.Length > 0 && matches.Length == 0)
        {
            return "An existing session record matches this replay except for respawns; no record was changed.";
        }
        if (matches.Length > 1)
        {
            return "Multiple session records match this replay; no record was changed.";
        }

        var patchExisting = matches.Length == 1;
        RecordEntity record;
        if (patchExisting)
        {
            record = matches[0];
            await db.Checkpoints.Where(x => x.Record.Id == record.Id).ExecuteDeleteAsync(cancellationToken);
            if (record.Replay is null)
            {
                record.Replay = new ReplayEntity { Data = cleanedReplay, IpsRemoved = true };
            }
            else
            {
                record.Replay.Data = cleanedReplay;
                record.Replay.IpsRemoved = true;
                record.Replay.LastModifiedAt = DateTimeOffset.UtcNow;
            }
        }
        else
        {
            if (!modService.IsValidGravity(gravity))
            {
                return "Invalid gravity for a new record.";
            }

            var drivenAt = drivenAtOverride ?? ghost.WalltimeEndTimestamp ?? fileLastModified;
            var latest = session.EndedAt ?? DateTimeOffset.UtcNow;
            if (drivenAt < session.StartedAt.AddMinutes(-10) || drivenAt > latest.AddMinutes(10))
            {
                return "Replay date is outside this session.";
            }

            var user = await db.Users.FirstOrDefaultAsync(x => x.Id == playerLogin, cancellationToken);
            if (user is null)
            {
                return "Replay player is not registered in Envimix.";
            }

            if (!await mapService.IsUnlockedAsync(session.Map, user.Id, cancellationToken))
            {
                return "Replay player has not unlocked this map yet.";
            }

            record = new RecordEntity
            {
                User = user,
                Map = session.Map,
                Car = await modService.GetOrAddCarAsync(carId, cancellationToken),
                Gravity = gravity,
                DrivenAt = drivenAt,
                Session = session,
                TitleId = session.TitleId,
                Laps = laps,
                Time = time,
                Score = ghost.StuntScore ?? 0,
                NbRespawns = ghost.Respawns ?? -1,
                Replay = new ReplayEntity { Data = cleanedReplay, IpsRemoved = true },
                Restored = true
            };
            await db.Records.AddAsync(record, cancellationToken);
        }

        replayRecord.AddCheckpointsTo(record);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        try
        {
            await outputCache.EvictByTagAsync("title-stats", cancellationToken);
            await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(session.Map.Id, carId, record.Gravity, laps, "World"), cancellationToken);
            if (session.Map.TitlePackId is string titleId)
            {
                await hybridCache.RemoveByTagAsync($"PlayerRecordsByTitleId_{titleId}", cancellationToken);
                await hybridCache.RemoveByTagAsync(CacheHelper.GetValidationsTag(titleId), cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not clear record caches after restoring record {RecordId}.", record.Id);
        }
        logger.LogInformation("{Action} record {RecordId} for player {PlayerLogin} in session {SessionId} from replay.", patchExisting ? "Patched" : "Restored", record.Id, record.UserId, sessionId);
        return null;
    }
}
