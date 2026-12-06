using EnvimixWebAPI.Dtos;
using EnvimixWebAPI.Entities;
using EnvimixWebAPI.Models;
using ManiaAPI.ManiaPlanetAPI;
using ManiaAPI.Xml.MP4;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using OneOf;
using System.Data;
using TmEssentials;

namespace EnvimixWebAPI.Services;

public interface IUserService
{
    Task<OneOf<AuthenticateUserResponse, ValidationFailureResponse>> AuthenticateAsync(AuthenticateUserRequest userRequest, CancellationToken cancellationToken);
    Task<UserEntity> GetAddOrUpdateAsync(UserInfo user, CancellationToken cancellationToken);
    Task GetAddOrUpdateMultipleAsync(IEnumerable<UserInfo> users, CancellationToken cancellationToken);
    Task<UserEntity?> GetAsync(string login, CancellationToken cancellationToken);
    Task<UserDto?> GetUserDtoByLoginAsync(string login, CancellationToken cancellationToken);
    Task ResetTokenAsync(string login, CancellationToken cancellationToken);
    Task<Dictionary<string, string>> GetNicknamesAsync(IEnumerable<string> logins, CancellationToken cancellationToken);
    Task<Dictionary<string, TitleUserInfo>> GetTitleUserInfosAsync(CancellationToken cancellationToken);
    Task<Dictionary<string, TitleUserInfo>> GetTitleUserInfosAsync(IEnumerable<string> logins, CancellationToken cancellationToken);
    Task<UserEntity> GetOrCreateFromLeaderboardEntryAsync(LeaderboardItem<TimeInt32> entry, CancellationToken cancellationToken);
}

public sealed class UserService(
    AppDbContext db, 
    IZoneService zoneService, 
    ManiaPlanetIngameAPI mpIngameApi, 
    ITokenService tokenService,
    HybridCache cache,
    ILogger<UserService> logger) : IUserService
{
    public async Task<OneOf<AuthenticateUserResponse, ValidationFailureResponse>> AuthenticateAsync(AuthenticateUserRequest userRequest, CancellationToken cancellationToken)
    {
        var ingameAuthResult = await mpIngameApi.AuthenticateAsync(userRequest.User.Login, userRequest.Token, cancellationToken);

        // this looks to be a ManiaPlanet server bug, where uppercase letters aren't properly lowercased, but only in some places
        if (!string.Equals(ingameAuthResult.Login, userRequest.User.Login, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("Invalid token provided for user: {UserLogin} != {AuthLogin}", userRequest.User.Login, ingameAuthResult.Login);
            return new ValidationFailureResponse("Invalid user token");
        }

        if (ingameAuthResult.Login != userRequest.User.Login)
        {
            logger.LogWarning("Case insensitive login match, weird but should be fine (client: {UserLogin} != server: {AuthLogin})", userRequest.User.Login, ingameAuthResult.Login);
            userRequest.User.Login = ingameAuthResult.Login.ToLower();
        }

        logger.LogInformation("Creating or updating user '{UserLogin}'...", userRequest.User.Login);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var isFirstRegisteredUser = !await db.Users.AnyAsync(x => x.Interested, cancellationToken);
        var user = await GetAddOrUpdateModelAsync(userRequest.User, tokenId: null, interested: true, cancellationToken);
        if (isFirstRegisteredUser)
        {
            user.IsAdmin = true;
            logger.LogInformation("Promoted first registered user {UserLogin} to admin.", user.Id);
        }

        logger.LogDebug("Generating new user token...");

        var token = tokenService.GenerateManiaPlanetUserAccessToken(userRequest.User.Login, user.IsAdmin, out var tokenId);
        user.TokenId = tokenId;

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await cache.RemoveByTagAsync("user", CancellationToken.None);

        return new AuthenticateUserResponse
        {
            Login = userRequest.User.Login,
            Token = token,
            IsAdmin = user.IsAdmin,
            CanAccessUnreleased = user.CanAccessUnreleased,
            BanReason = string.IsNullOrEmpty(user.BanReason) ? (user.BanReason is null ? "" : "Banned for unknown reason") : user.BanReason,
        };
    }

    private async Task<UserEntity> GetAddOrUpdateModelAsync(UserInfo user, Guid? tokenId, bool interested, CancellationToken cancellationToken)
    {
        var userModel = await db.Users
            .FirstOrDefaultAsync(x => x.Id == user.Login, cancellationToken);

        if (userModel is null)
        {
            userModel = new UserEntity
            {
                Id = user.Login,
                CreatedAt = DateTimeOffset.UtcNow,
            };

            await db.Users.AddAsync(userModel, cancellationToken);
            await cache.RemoveByTagAsync("user", CancellationToken.None); // in case of error during save, the cache is still cleared, but 99.9999% it should be fine
        }

        var zoneId = await zoneService.GetZoneIdAsync(user.Zone, cancellationToken);

        // sometimes, the user doesnt send appropriate zone. make sure that its not reset
        if (zoneId.HasValue)
        {
            userModel.ZoneId = zoneId;
        }

        if (userModel.Nickname != user.Nickname)
        {
            await cache.RemoveAsync("TitleUserInfos", CancellationToken.None);
        }

        userModel.Nickname = user.Nickname;
        userModel.AvatarUrl = user.AvatarUrl;
        userModel.Language = user.Language;
        userModel.Description = user.Description;
        userModel.Color = user.Color;
        userModel.SteamUserId = user.SteamUserId;
        userModel.FameStars = user.FameStars;
        userModel.LadderPoints = user.LadderPoints;
        userModel.UpdatedAt = DateTimeOffset.UtcNow;

        if (tokenId.HasValue)
        {
            userModel.TokenId = tokenId.Value;
        }

        if (interested)
        {
            userModel.Interested = true;
        }

        // TODO: add last seen on server, using ClaimsPrincipal

        return userModel;
    }

    public async Task<UserEntity> GetAddOrUpdateAsync(UserInfo user, CancellationToken cancellationToken)
    {
        var userModel = await GetAddOrUpdateModelAsync(user, tokenId: null, interested: false, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return userModel;
    }

    public async Task GetAddOrUpdateMultipleAsync(IEnumerable<UserInfo> users, CancellationToken cancellationToken)
    {
        foreach (var user in users)
        {
            _ = await GetAddOrUpdateModelAsync(user, tokenId: null, interested: false, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<UserEntity?> GetAsync(string login, CancellationToken cancellationToken)
    {
        return await db.Users.FindAsync([login], cancellationToken);
    }

    public async Task<UserDto?> GetUserDtoByLoginAsync(string login, CancellationToken cancellationToken)
    {
        return await db.Users
            .Where(x => x.Id == login)
            .Select(userModel => new UserDto
            {
                Login = userModel.Id,
                Nickname = userModel.Nickname,
                Zone = userModel.Zone!.Name,
                Discord = userModel.DiscordUser == null ? null : new DiscordUserDto
                {
                    Snowflake = userModel.DiscordUser.Id,
                    Username = userModel.DiscordUser.Username,
                    Nickname = userModel.DiscordUser.Nickname,
                    AvatarHash = userModel.DiscordUser.AvatarHash
                }
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task ResetTokenAsync(string login, CancellationToken cancellationToken)
    {
        var userModel = await db.Users
            .FirstOrDefaultAsync(x => x.Id == login, cancellationToken);

        if (userModel is null)
        {
            return;
        }

        userModel.TokenId = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Dictionary<string, string>> GetNicknamesAsync(IEnumerable<string> logins, CancellationToken cancellationToken)
    {
        return await db.Users
            .Where(x => logins.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Nickname ?? x.Id, cancellationToken);
    }

    public async Task<Dictionary<string, TitleUserInfo>> GetTitleUserInfosAsync(CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync("TitleUserInfos", async token =>
        {
            return await db.Users
                .Include(x => x.Zone)
                .ToDictionaryAsync(x => x.Id, x => new TitleUserInfo { Nickname = x.Nickname ?? "", Zone = x.Zone?.Name ?? "" }, token);
        }, new() { Expiration = TimeSpan.FromHours(1) }, cancellationToken: cancellationToken);
    }

    public async Task<Dictionary<string, TitleUserInfo>> GetTitleUserInfosAsync(IEnumerable<string> logins, CancellationToken cancellationToken)
    {
        return await db.Users
            .Include(x => x.Zone)
            .Where(x => logins.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new TitleUserInfo { Nickname = x.Nickname ?? "", Zone = x.Zone?.Name ?? "" }, cancellationToken);
    }

    public async Task<UserEntity> GetOrCreateFromLeaderboardEntryAsync(LeaderboardItem<TimeInt32> entry, CancellationToken cancellationToken)
    {
        // FindAsync also checks entities tracked by the context (including ones added but not saved yet),
        // which avoids tracking a second instance of the same user within one long-lived context
        var userModel = await db.Users.FindAsync([entry.Login], cancellationToken);

        if (userModel is not null)
        {
            return userModel;
        }

        userModel = new UserEntity
        {
            Id = entry.Login,
            Nickname = entry.Nickname,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            ZoneId = await zoneService.GetZoneIdAsync("World", cancellationToken)
        };

        await db.Users.AddAsync(userModel, cancellationToken);
        await cache.RemoveByTagAsync("user", CancellationToken.None); // in case of error during save, the cache is still cleared, but 99.9999% it should be fine

        return userModel;
    }
}
