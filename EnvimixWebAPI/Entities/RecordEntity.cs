using Microsoft.EntityFrameworkCore;

namespace EnvimixWebAPI.Entities;

[Index(nameof(UserId), nameof(MapId), nameof(CarId), nameof(Gravity), nameof(Laps), nameof(Time), nameof(DrivenAt))]
[Index(nameof(MapId), nameof(CarId), nameof(Gravity), nameof(Laps), nameof(Removed), nameof(DrivenAt), nameof(Time))]
[Index(nameof(TitleId), nameof(UserId), nameof(Removed))] // covers record and player counts per title
[Index(nameof(Gravity))]
[Index(nameof(Laps))]
[Index(nameof(MapId))]
[Index(nameof(UserId))]
public sealed class RecordEntity
{
    public int Id { get; set; }

    public required UserEntity User { get; set; }
    public string UserId { get; set; } = null!;

    public required MapEntity Map { get; set; }
    public string MapId { get; set; } = null!;

    public required CarEntity Car { get; set; }
    public string CarId { get; set; } = null!;

    public required int Gravity { get; set; }

    public required DateTimeOffset DrivenAt { get; set; }

    public EnvimaniaSessionEntity? Session { get; set; } = null!;
    public Guid? SessionId { get; set; }

    public TitleEntity? Title { get; set; }
    public string? TitleId { get; set; }

    public required int Laps { get; set; }

    public GhostEntity? Ghost { get; set; }
    public Guid? GhostId { get; set; }

    public GhostEntity? ValidationGhost { get; set; }
    public Guid? ValidationGhostId { get; set; }

    public ReplayEntity? Replay { get; set; }
    public Guid? ReplayId { get; set; }

    public ReplayEntity? ValidationReplay { get; set; }
    public Guid? ValidationReplayId { get; set; }

    public DateTimeOffset? ServersideDrivenAt { get; set; }

    // final time, score, and nb respawns to allow easier grouping
    public required int Time { get; set; }
    public required int Score { get; set; }
    public required int NbRespawns { get; set; }

    public bool Restored { get; set; }

    public bool Removed { get; set; }
    public ulong? RemovedMessageDiscordSnowflake { get; set; }

    public bool? IsWorldRecord { get; set; }
    public ulong? WorldRecordMessageDiscordSnowflake { get; set; }

    public ICollection<CheckpointEntity> Checkpoints { get; } = [];

    public bool IsDefaultCar()
    {
        return Map.IsDefaultCar(CarId);
    }
}
