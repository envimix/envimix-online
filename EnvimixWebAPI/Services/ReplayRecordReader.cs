using EnvimixWebAPI.Entities;
using EnvimixWebAPI.Security;
using GBX.NET;
using GBX.NET.Engines.Game;
using System.Xml.Linq;

namespace EnvimixWebAPI.Services;

/// <summary>
/// The record of a replay's player, read from an uploaded replay. <see cref="CleanedReplay"/> is the replay with its IP removed.
/// </summary>
public sealed record ReplayRecord(
    string PlayerLogin,
    string? MapUid,
    CGameCtnGhost Ghost,
    string CarId,
    int Laps,
    int Time,
    byte[] CleanedReplay)
{
    /// <summary>
    /// Adds the ghost's checkpoints before the record's finish, then the finish itself.
    /// </summary>
    public void AddCheckpointsTo(RecordEntity record)
    {
        foreach (var checkpoint in Ghost.Checkpoints ?? [])
        {
            var checkpointTime = checkpoint.Time.GetValueOrDefault().TotalMilliseconds;
            if (checkpointTime < 0 || checkpointTime >= record.Time)
            {
                continue;
            }

            record.Checkpoints.Add(new CheckpointEntity
            {
                Record = record,
                Time = checkpointTime,
                Score = checkpoint.StuntsScore ?? 0,
                NbRespawns = Ghost.Respawns ?? -1,
                Distance = -1,
                Speed = -1
            });
        }

        AddFinishCheckpointTo(record);
    }

    /// <summary>
    /// Every record ends with a checkpoint of its final time: personal best checks and validations read it.
    /// </summary>
    public static void AddFinishCheckpointTo(RecordEntity record)
    {
        record.Checkpoints.Add(new CheckpointEntity
        {
            Record = record,
            Time = record.Time,
            Score = record.Score,
            NbRespawns = record.NbRespawns,
            Distance = -1,
            Speed = -1
        });
    }
}

public static class ReplayRecordReader
{
    /// <summary>
    /// Reads the record of the replay's player. Returns an error message for the uploader instead when the replay can't be used.
    /// </summary>
    public static async Task<(ReplayRecord? Record, string? Error)> ReadAsync(
        Stream replayStream,
        IModService modService,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        try
        {
            await replayStream.CopyToAsync(memory, cancellationToken);
            if (memory.Length is 0 or > ReplaySubmissionService.MaxReplaySize)
            {
                return (null, "Replay must be between 1 byte and 64 MB.");
            }

            memory.Position = 0;
            var replay = await Gbx.ParseNodeAsync<CGameCtnReplayRecord>(memory, cancellationToken: cancellationToken);
            if (string.IsNullOrWhiteSpace(replay.PlayerLogin))
            {
                return (null, "Replay has no player.");
            }

            var matchingGhosts = replay.Ghosts?.Where(x => x.GhostLogin == replay.PlayerLogin).ToArray() ?? [];
            if (matchingGhosts.Length != 1)
            {
                return (null, "Replay must contain exactly one ghost for its player.");
            }

            var ghost = matchingGhosts[0];
            var carId = modService.GetCarIdFromPlayerModel(ghost.PlayerModel?.Id);
            if (carId is null || !modService.IsValidCar(carId) || string.IsNullOrWhiteSpace(ghost.Validate_RaceSettings))
            {
                return (null, "Replay car or race settings are invalid.");
            }

            var settings = XDocument.Parse($"<root>{ghost.Validate_RaceSettings}</root>");
            var laps = (int?)settings.Descendants("laps").FirstOrDefault() ?? 0;
            var time = ghost.EventsDuration.TotalMilliseconds;
            if (time <= 0 || laps < 0)
            {
                return (null, "Replay time or lap count is invalid.");
            }

            memory.Position = 0;
            var cleanedReplay = await GbxIpRemover.RemoveSingleIpAsync(memory, cancellationToken);
            if (cleanedReplay is null)
            {
                return (null, "Replay must contain exactly one IP to remove.");
            }

            return (new ReplayRecord(replay.PlayerLogin, replay.MapInfo?.Id, ghost, carId, laps, time, cleanedReplay), null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not parse an uploaded replay.");
            return (null, "The uploaded file is not a valid replay.");
        }
    }
}
