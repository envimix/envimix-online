using Discord;
using Discord.Webhook;
using EnvimixWebAPI.Entities;
using EnvimixWebAPI.Extensions;
using EnvimixWebAPI.Models;
using EnvimixWebAPI.Models.Envimania;
using EnvimixWebAPI.Options;
using EnvimixWebAPI.Security;
using GBX.NET;
using GBX.NET.Engines.Game;
using ManiaAPI.ManiaPlanetAPI;
using ManiaAPI.Xml.MP4;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using OneOf;
using System.Data;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
using System.Security.Claims;
using System.Threading.Channels;
using System.Xml.Linq;
using TmEssentials;

namespace EnvimixWebAPI.Services;

public interface IEnvimaniaService
{
    Task<OneOf<EnvimaniaServer, ValidationFailureResponse, ActionUnprocessableResponse, ActionForbiddenResponse>>
        RegisterAsync(EnvimaniaRegistrationRequest registerRequest, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<bool, ActionForbiddenResponse>>
        SoftDeleteServerAsync(string serverLogin, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaServerOperationResponse, ActionForbiddenResponse>>
        WipeServerAsync(string serverLogin, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaServerOperationResponse, ActionForbiddenResponse>>
        DeleteServerRecordsAsync(string serverLogin, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaServerOperationResponse, ActionForbiddenResponse>>
        DeleteServerRatingsAsync(string serverLogin, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<bool, ActionForbiddenResponse>>
        BanServerAsync(string serverLogin, string reason, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<bool, ActionForbiddenResponse>>
        UnbanServerAsync(string serverLogin, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaControllerCodeResponse, bool, ActionForbiddenResponse>>
        GenerateControllerCodeAsync(string serverLogin, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<EnvimaniaServerAccess> GetServerAccessAsync(
        string serverLogin, ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<bool> HasAdminAccessAsync(
        ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<bool> HasUnreleasedAccessAsync(
        ClaimsPrincipal principal, string? identityAccessToken, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaBanResponse, ValidationFailureResponse, ActionUnprocessableResponse>>
        BanAsync(EnvimaniaBanRequest request, ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaUnbanResponse, ValidationFailureResponse, ActionUnprocessableResponse>>
        UnbanAsync(EnvimaniaUnbanRequest unbanRequest, ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaSessionResponse, ValidationFailureResponse, ActionForbiddenResponse>>
        CreateSessionAsync(EnvimaniaSessionRequest request, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaSessionStatusResponse, ActionForbiddenResponse>>
        CheckSessionStatusAsync(ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaSessionTokenResponse, ActionForbiddenResponse>>
        ExtendSessionAsync(ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaSessionRecordResponse, ValidationFailureResponse, ActionForbiddenResponse>>
        SetSessionRecordAsync(EnvimaniaSessionRecordRequest request, ClaimsPrincipal principal, HttpRequest httpRequest, CancellationToken cancellationToken);

    Task<OneOf<bool, ValidationFailureResponse, ActionForbiddenResponse>>
        SetRecordAsync(HttpRequest request, ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaSessionRecordResponse, ValidationFailureResponse, ActionForbiddenResponse>>
        SetSessionRecordsAsync(EnvimaniaSessionRecordBulkRequest request, ClaimsPrincipal principal, HttpRequest httpRequest, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaRecordsResponse, ActionForbiddenResponse>>
        GetSessionRecordsAsync(EnvimaniaRecordFilter filter, ClaimsPrincipal principal, HttpRequest httpRequest, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaSessionClosedResponse, ActionForbiddenResponse>>
        CloseSessionAsync(ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaRecordsResponse, ValidationFailureResponse>>
        GetRecordsAsync(string mapUid, EnvimaniaRecordFilter filter, string zone, HttpRequest httpRequest, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaSessionUser, ActionForbiddenResponse>>
        GetSessionUserAdditionalInfoAsync(UserInfo user, ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<List<EnvimaniaSessionUser>, ValidationFailureResponse, ActionForbiddenResponse>>
        GetSessionUsersAdditionalInfoAsync(IDictionary<string, UserInfo> userInfos, ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<OneOf<bool, ValidationFailureResponse, ActionForbiddenResponse>>
        RemoveRecordAsync(EnvimaniaRemoveRecordRequest removeRecordRequest, CancellationToken cancellationToken);

    Task<OneOf<bool, ValidationFailureResponse, ActionForbiddenResponse>>
        RevertRecordAsync(EnvimaniaRemoveRecordRequest revertRecordRequest, CancellationToken cancellationToken);

    Task<OneOf<EnvimaniaServerOperationResponse, ValidationFailureResponse>>
        RemoveUserRecordsAsync(EnvimaniaRemoveUserRecordsRequest request, CancellationToken cancellationToken);

    Task<List<RecordEntity>> GetValidationsByMapUidAsync(string mapUid, CancellationToken cancellationToken);
    Task<List<RecordEntity>> GetValidationsByTitleIdAsync(string titleId, CancellationToken cancellationToken);

    Task<Dictionary<string, int[]>> GetSkillpointsByMapUidAsync(string mapUid, CancellationToken cancellationToken);
    [Obsolete] Task<Dictionary<string, Dictionary<string, int[]>>> GetSkillpointsByTitleId(string titleId, CancellationToken cancellationToken);
    Task<RecordEntity?> GetValidationAsync(string mapUid, EnvimaniaRecordFilter filter, CancellationToken cancellationToken);

    Task RestoreValidationsAsync(CancellationToken cancellationToken);
    Task RestoreRecordsAsync(CancellationToken cancellationToken);

    Task<TotalCombinations> GetTotalCombinationsAsync(string titleId, CancellationToken cancellationToken);
    [Obsolete] Task<int> GetPossibleEnvimixCombinationsAsync(string titleId, CancellationToken cancellationToken);
    Task<Dictionary<string, Dictionary<string, (int Time, string Login)[]>>> GetGlobalTimeLoginPairsByTitleId(string titleId, CancellationToken cancellationToken);
    Task<Dictionary<string, Dictionary<string, (int Time, string Login)[]>>> GetEnvimixTimeLoginPairsByTitleId(string titleId, CancellationToken cancellationToken);

    Task<ILookup<string, PlayerRecord>> GetPlayerRecordsByTitleIdAsync(string titleId, CancellationToken cancellationToken);
}

public sealed class EnvimaniaService(
    AppDbContext db,
    HybridCache hybridCache,
    MasterServerMP4 masterServer,
    ManiaPlanetIngameAPI mpIngameApi,
    IMapService mapService,
    IUserService userService,
    IZoneService zoneService,
    IModService modService,
    IRatingService ratingService,
    ITokenService tokenService,
    IOutputCacheStore outputCache,
    Channel<ValidationWebhookDispatch> validationWebhookChannel,
    Channel<WorldRecordWebhookDispatch> worldRecordWebhookChannel,
    IOptionsSnapshot<EnvimaniaOptions> envimaniaOptions,
    IConfiguration config,
    HttpClient http,
    ILogger<EnvimaniaService> logger) : IEnvimaniaService
{
    private static readonly ActivitySource ActivitySource = new("EnvimixWebAPI.Services.EnvimaniaService");
    private static readonly Meter Meter = new("EnvimixWebAPI.Services.EnvimaniaService");
    private static readonly Counter<int> NewRecordsCounter = Meter.CreateCounter<int>("envimania_new_records_total", description: "Total number of new records submitted");

    public async Task<OneOf<EnvimaniaServer, ValidationFailureResponse, ActionUnprocessableResponse, ActionForbiddenResponse>> RegisterAsync(
        EnvimaniaRegistrationRequest request,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        // VALIDATION START

        logger.LogInformation("Attempt to register dedicated server {serverLogin}...", request.ServerLogin);

        if (!Validator.ValidateLogin(request.ServerLogin))
        {
            return new ValidationFailureResponse("Invalid server login");
        }

        cancellationToken.ThrowIfCancellationRequested();

        // validate with ManiaPlanet web services here, so that only owner can register the server login

        var server = await db.Servers.FirstOrDefaultAsync(x => x.Id == request.ServerLogin, cancellationToken);

        if (server is not null && server.DeletedAt is null)
        {
            return new ActionUnprocessableResponse("Server login already registered");
        }

        string? registeredById = null;

        if (principal.Identity?.IsAuthenticated == true)
        {
            var registeredBy = await db.Users.FindAsync([principal.GetName()], cancellationToken);
            registeredById = registeredBy?.Id;

            var isAdminRegistration = principal.IsInRole(Roles.Admin) || principal.IsInRole(Roles.SuperAdmin);
            if (!isAdminRegistration)
            {
                if (string.IsNullOrWhiteSpace(request.ServerToken))
                {
                    return new ActionForbiddenResponse("Server token is required");
                }

                var ingameAuthResult = await mpIngameApi.AuthenticateAsync(request.ServerLogin, request.ServerToken, cancellationToken);

                if (ingameAuthResult.Login != request.ServerLogin)
                {
                    return new ActionForbiddenResponse("Invalid server token");
                }

                logger.LogDebug("Server ownership of {serverLogin} verified.", request.ServerLogin);
            }
        }
        else
        {
            var identityUser = await GetIdentityUserAsync(identityAccessToken, cancellationToken);
            if (identityUser is null)
            {
                return new ActionForbiddenResponse("Unable to verify identity");
            }

            var isAdminRegistration = await IsEnvimixAdminAsync(identityUser, cancellationToken);
            if (identityUser.Providers.TryGetValue("ManiaPlanet", out var maniaPlanetUser))
            {
                registeredById = await db.Users.FindAsync([maniaPlanetUser.Id], cancellationToken) is null
                    ? null
                    : maniaPlanetUser.Id;
            }

            if (!isAdminRegistration && !IdentityUserOwnsServer(identityUser, request.ServerLogin))
            {
                return new ActionForbiddenResponse("Server login not owned by user");
            }
        }

        // VALIDATION END

        if (server is not null)
        {
            server.DeletedAt = null;
            server.RegisteredById = registeredById;
        }
        else
        {
            server = new ServerEntity
            {
                Id = request.ServerLogin,
                RegisteredAt = DateTimeOffset.UtcNow,
                RegisteredById = registeredById
            };
            await db.Servers.AddAsync(server, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dedicated server {serverLogin} has been registered.", server.Id);

        return new EnvimaniaServer
        {
            ServerLogin = server.Id
        };
    }

    public async Task<OneOf<bool, ActionForbiddenResponse>> SoftDeleteServerAsync(
        string serverLogin,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        var server = await db.Servers.FirstOrDefaultAsync(
            x => x.Id == serverLogin && x.DeletedAt == null,
            cancellationToken);
        if (server is null)
        {
            return false;
        }

        var access = await GetServerAccessAsync(serverLogin, principal, identityAccessToken, cancellationToken);
        if (!access.CanDelete)
        {
            return new ActionForbiddenResponse("Server login not owned by user");
        }

        server.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dedicated server {ServerLogin} has been soft deleted.", serverLogin);
        return true;
    }

    public async Task<OneOf<EnvimaniaServerOperationResponse, ActionForbiddenResponse>> WipeServerAsync(
        string serverLogin,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        var access = await GetServerAccessAsync(serverLogin, principal, identityAccessToken, cancellationToken);
        if (!access.CanAdminister)
        {
            return new ActionForbiddenResponse("Envimix admin access required");
        }

        if (!await db.Servers.AnyAsync(x => x.Id == serverLogin, cancellationToken))
        {
            return new EnvimaniaServerOperationResponse(0);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var sessionIds = db.EnvimaniaSessions
            .Where(x => x.Server.Id == serverLogin)
            .Select(x => x.Id);

        var recordsDeleted = await db.Records
            .Where(x => x.SessionId != null && sessionIds.Contains(x.SessionId.Value))
            .ExecuteDeleteAsync(cancellationToken);

        var ratingsDeleted = await db.Ratings
            .Where(x => x.ServerId == serverLogin)
            .ExecuteDeleteAsync(cancellationToken);

        await db.Maps
            .Where(x => x.FirstAppearedOnServerId == serverLogin)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.FirstAppearedOnServerId, (string?)null), cancellationToken);

        await db.EnvimaniaSessions
            .Where(x => x.Server.Id == serverLogin)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Dedicated server data of {ServerLogin} have been fully wiped.", serverLogin);
        return new EnvimaniaServerOperationResponse(recordsDeleted + ratingsDeleted);
    }

    public async Task<OneOf<EnvimaniaServerOperationResponse, ActionForbiddenResponse>> DeleteServerRecordsAsync(
        string serverLogin,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        var access = await GetServerAccessAsync(serverLogin, principal, identityAccessToken, cancellationToken);
        if (!access.CanAdminister)
        {
            return new ActionForbiddenResponse("Envimix admin access required");
        }

        var sessionIds = db.EnvimaniaSessions
            .Where(x => x.Server.Id == serverLogin)
            .Select(x => x.Id);
        var deleted = await db.Records
            .Where(x => x.SessionId != null && sessionIds.Contains(x.SessionId.Value))
            .ExecuteDeleteAsync(cancellationToken);

        logger.LogInformation("Deleted {Count} records driven on server {ServerLogin}.", deleted, serverLogin);
        return new EnvimaniaServerOperationResponse(deleted);
    }

    public async Task<OneOf<EnvimaniaServerOperationResponse, ActionForbiddenResponse>> DeleteServerRatingsAsync(
        string serverLogin,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        var access = await GetServerAccessAsync(serverLogin, principal, identityAccessToken, cancellationToken);
        if (!access.CanAdminister)
        {
            return new ActionForbiddenResponse("Envimix admin access required");
        }

        var deleted = await db.Ratings
            .Where(x => x.ServerId == serverLogin)
            .ExecuteDeleteAsync(cancellationToken);

        logger.LogInformation("Deleted {Count} ratings submitted by server {ServerLogin}.", deleted, serverLogin);
        return new EnvimaniaServerOperationResponse(deleted);
    }

    public async Task<OneOf<bool, ActionForbiddenResponse>> BanServerAsync(
        string serverLogin,
        string reason,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        var access = await GetServerAccessAsync(serverLogin, principal, identityAccessToken, cancellationToken);
        if (!access.CanAdminister)
        {
            return new ActionForbiddenResponse("Envimix admin access required");
        }

        var server = await db.Servers.FirstOrDefaultAsync(
            x => x.Id == serverLogin && x.DeletedAt == null,
            cancellationToken);
        if (server is null)
        {
            return false;
        }

        server.BanReason = reason;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dedicated server {ServerLogin} has been banned.", serverLogin);
        return true;
    }

    public async Task<OneOf<bool, ActionForbiddenResponse>> UnbanServerAsync(
        string serverLogin,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        var access = await GetServerAccessAsync(serverLogin, principal, identityAccessToken, cancellationToken);
        if (!access.CanAdminister)
        {
            return new ActionForbiddenResponse("Envimix admin access required");
        }

        var server = await db.Servers.FirstOrDefaultAsync(
            x => x.Id == serverLogin && x.DeletedAt == null,
            cancellationToken);
        if (server is null)
        {
            return false;
        }

        server.BanReason = null;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dedicated server {ServerLogin} has been unbanned.", serverLogin);
        return true;
    }

    public async Task<OneOf<EnvimaniaControllerCodeResponse, bool, ActionForbiddenResponse>> GenerateControllerCodeAsync(
        string serverLogin,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        var access = await GetServerAccessAsync(serverLogin, principal, identityAccessToken, cancellationToken);
        if (!access.CanDelete)
        {
            return new ActionForbiddenResponse("Server login not owned by user");
        }

        var server = await db.Servers.FirstOrDefaultAsync(
            x => x.Id == serverLogin && x.DeletedAt == null,
            cancellationToken);
        if (server is null)
        {
            return false;
        }

        var controllerCode = ControllerCodeHasher.GenerateCode();
        (server.ControllerCodeHash, server.ControllerCodeSalt) = ControllerCodeHasher.Hash(controllerCode);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Controller code generated for dedicated server {ServerLogin}.", serverLogin);
        return new EnvimaniaControllerCodeResponse(controllerCode);
    }

    public async Task<EnvimaniaServerAccess> GetServerAccessAsync(
        string serverLogin,
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        if (principal.IsInRole(Roles.Admin) || principal.IsInRole(Roles.SuperAdmin))
        {
            return new EnvimaniaServerAccess(true, true);
        }

        var identityUser = await GetIdentityUserAsync(identityAccessToken, cancellationToken);
        if (identityUser is null)
        {
            return new EnvimaniaServerAccess(false, false);
        }

        var ownsServer = IdentityUserOwnsServer(identityUser, serverLogin);
        var isAdmin = await IsEnvimixAdminAsync(identityUser, cancellationToken);

        return new EnvimaniaServerAccess(ownsServer || isAdmin, isAdmin);
    }

    public async Task<bool> HasAdminAccessAsync(
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        if (principal.IsInRole(Roles.Admin) || principal.IsInRole(Roles.SuperAdmin))
        {
            return true;
        }

        var identityUser = await GetIdentityUserAsync(identityAccessToken, cancellationToken);
        return identityUser is not null && await IsEnvimixAdminAsync(identityUser, cancellationToken);
    }

    public async Task<bool> HasUnreleasedAccessAsync(
        ClaimsPrincipal principal,
        string? identityAccessToken,
        CancellationToken cancellationToken)
    {
        if (principal.IsInRole(Roles.Admin) || principal.IsInRole(Roles.SuperAdmin))
        {
            return true;
        }

        if (principal.HasClaim(JwtRegisteredClaimNames.Aud, Consts.ManiaPlanetUser)
            && principal.Identity?.Name is string login
            && await db.Users.AnyAsync(x => x.Id == login && (x.IsAdmin || x.CanAccessUnreleased), cancellationToken))
        {
            return true;
        }

        var identityUser = await GetIdentityUserAsync(identityAccessToken, cancellationToken);
        return identityUser is not null
            && identityUser.Providers.TryGetValue("ManiaPlanet", out var maniaPlanetUser)
            && await db.Users.AnyAsync(
                x => x.Id == maniaPlanetUser.Id && (x.IsAdmin || x.CanAccessUnreleased),
                cancellationToken);
    }

    private async Task<bool> IsEnvimixAdminAsync(IdentityUser identityUser, CancellationToken cancellationToken)
    {
        return identityUser.Providers.TryGetValue("ManiaPlanet", out var maniaPlanetUser)
            && await db.Users.AnyAsync(
                x => x.Id == maniaPlanetUser.Id && x.IsAdmin,
                cancellationToken);
    }

    private async Task<IdentityUser?> GetIdentityUserAsync(string? identityAccessToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(identityAccessToken))
        {
            return null;
        }

        using var identityRequest = new HttpRequestMessage(HttpMethod.Get, $"{config["IdentityManager"]}/api/me");
        identityRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", identityAccessToken);
        using var identityResponse = await http.SendAsync(identityRequest, cancellationToken);

        if (!identityResponse.IsSuccessStatusCode)
        {
            logger.LogWarning("Identity rejected server ownership verification with status {StatusCode}", identityResponse.StatusCode);
            return null;
        }

        return await identityResponse.Content.ReadFromJsonAsync<IdentityUser>(cancellationToken);
    }

    private static bool IdentityUserOwnsServer(IdentityUser identityUser, string serverLogin)
    {
        var ownsServer = identityUser.Data?.ManiaPlanet?.DedicatedAccounts
            .Any(x => string.Equals(x.Login, serverLogin, StringComparison.OrdinalIgnoreCase)) == true;
        var ownsLogin = identityUser.Providers.TryGetValue("ManiaPlanet", out var maniaPlanetUser)
            && string.Equals(maniaPlanetUser.Id, serverLogin, StringComparison.OrdinalIgnoreCase);

        return ownsServer || ownsLogin;
    }

    /*private async Task<bool> UserOwnsServerLoginAsync(string serverLogin, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var accessToken = principal.FindFirstValue("WebServicesToken") ?? throw new Exception("AccessToken is null");

        var http = httpFactory.CreateClient(Consts.ManiaPlanetWebServices);

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://maniaplanet.com/webservices/me/dedicated");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await http.SendAsync(request, cancellationToken);

        var serverIsOwned = false;

        await foreach (var server in response.Content.ReadFromJsonAsAsyncEnumerable(AppJsonSerializerContext.Default.ManiaPlanetDedicatedServer, cancellationToken))
        {
            if (server?.Login == serverLogin)
            {
                serverIsOwned = true;
                logger.LogDebug("{user} owns dedicated server '{serverLogin}'", principal.GetName(), serverLogin);
                break;
            }
        }

        return serverIsOwned;
    }*/

    private sealed record IdentityUser(
        IReadOnlyDictionary<string, IdentityProvider> Providers,
        IdentityUserData? Data,
        bool IsAdmin);
    private sealed record IdentityProvider(string Id);
    private sealed record IdentityUserData(IdentityManiaPlanetData? ManiaPlanet);
    private sealed record IdentityManiaPlanetData(IReadOnlyList<IdentityDedicatedAccount> DedicatedAccounts);
    private sealed record IdentityDedicatedAccount(string Login);

    public async Task<OneOf<EnvimaniaBanResponse, ValidationFailureResponse, ActionUnprocessableResponse>> BanAsync(
        EnvimaniaBanRequest request, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        // VALIDATION START

        logger.LogInformation("Attempt to ban dedicated server {serverLogin} by {user}...",
            request.ServerLogin, principal.GetName());

        if (!Validator.ValidateLogin(request.ServerLogin))
        {
            return new ValidationFailureResponse("Invalid server login");
        }

        var server = await db.Servers.FirstOrDefaultAsync(
            x => x.Id == request.ServerLogin && x.DeletedAt == null,
            cancellationToken);

        if (server is null)
        {
            return new ValidationFailureResponse("Server login not registered");
        }

        if (server.BanReason is not null)
        {
            return new ActionUnprocessableResponse("Server login already banned");
        }

        // VALIDATION END

        // Empty string = unspecified reason
        server.BanReason = request.Reason ?? string.Empty;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dedicated server {serverLogin} has been banned.", server.Id);

        return new EnvimaniaBanResponse
        {
            ServerLogin = server.Id,
            Banned = server.BanReason is not null,
            Reason = server.BanReason ?? ""
        };
    }

    public async Task<OneOf<EnvimaniaUnbanResponse, ValidationFailureResponse, ActionUnprocessableResponse>> UnbanAsync(
        EnvimaniaUnbanRequest request, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        logger.LogInformation("Attempt to unban dedicated server {serverLogin} by {user}...",
            request.ServerLogin, principal.GetName());

        // VALIDATION START

        if (!Validator.ValidateLogin(request.ServerLogin))
        {
            return new ValidationFailureResponse("Invalid server login");
        }

        var server = await db.Servers.FirstOrDefaultAsync(
            x => x.Id == request.ServerLogin && x.DeletedAt == null,
            cancellationToken);

        if (server is null)
        {
            return new ValidationFailureResponse("Server login not registered");
        }

        if (server.BanReason is null)
        {
            return new ActionUnprocessableResponse("Server login not banned");
        }

        // VALIDATION END

        server.BanReason = null;

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Dedicated server {serverLogin} has been unbanned.", server.Id);

        return new EnvimaniaUnbanResponse
        {
            ServerLogin = server.Id
        };
    }

    public async Task<OneOf<EnvimaniaSessionResponse, ValidationFailureResponse, ActionForbiddenResponse>> CreateSessionAsync(
        EnvimaniaSessionRequest request, CancellationToken cancellationToken)
    {
        logger.LogInformation("Attempt to create a new session via {user} dedicated server...", request.ServerLogin);

        // VALIDATION START

        foreach (var car in request.Cars)
        {
            if (!modService.IsValidCar(car))
            {
                logger.LogWarning("Session creation rejected for {serverLogin}: invalid car {car}. Requested cars: [{requestedCars}]. Allowed cars: [{allowedCars}]",
                    request.ServerLogin, car, string.Join(", ", request.Cars), string.Join(", ", envimaniaOptions.Value.Car));
                return new ValidationFailureResponse($"Invalid car ({car})");
            }
        }

        var server = await db.Servers
            .Include(x => x.RegisteredBy)
            .FirstOrDefaultAsync(x => x.Id == request.ServerLogin, cancellationToken);

        if (server is null)
        {
            logger.LogWarning("Session creation rejected for {serverLogin}: server login not registered", request.ServerLogin);
            return new ValidationFailureResponse("Server login not registered");
        }

        if (server.BanReason is not null)
        {
            logger.LogWarning("Session creation forbidden for {serverLogin}: server is banned ({banReason})", request.ServerLogin, server.BanReason);
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        // VALIDATION END

        // can throw 403
        var ingameAuthResult = await mpIngameApi.AuthenticateAsync(request.ServerLogin, request.ServerToken, cancellationToken);

        if (ingameAuthResult.Login != request.ServerLogin)
        {
            logger.LogWarning("Session creation rejected for {serverLogin}: server token authenticated as {authLogin}", request.ServerLogin, ingameAuthResult.Login);
            return new ValidationFailureResponse("Invalid server token");
        }

        var title = await GetOrCreateTitleAsync(request.TitleId, cancellationToken);

        logger.LogDebug("Generating new session token...");

        var sessionGuid = Guid.CreateVersion7();

        var token = tokenService.GenerateEnvimaniaSessionToken(sessionGuid, request.Map.Uid, title.Id, server.Id, out var startedAt, out var expiresAt);

        logger.LogInformation("Adding/updating map {mapName}...", TextFormatter.Deformat(request.Map.Name));

        var map = await mapService.GetAddOrUpdateAsync(request.Map, server, cancellationToken: cancellationToken);

        server.Name = request.ServerName;

        var unclosedSessions = await db.EnvimaniaSessions
            .Where(x => x.Server.Id == server.Id && x.EndedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var unclosedSession in unclosedSessions)
        {
            unclosedSession.EndedAt = startedAt;
            unclosedSession.FinishedGracefully = false;
        }

        var session = new EnvimaniaSessionEntity
        {
            Id = sessionGuid,
            Map = map,
            Server = server,
            ServerModeName = request.ServerModeName,
            Title = title,
            StartedAt = startedAt,
            ExpiresAt = expiresAt
        };

        logger.LogDebug("Storing the Envimania session and token...");

        await db.EnvimaniaSessions.AddAsync(session, cancellationToken);

        /*await db.EnvimaniaSessionTokens.AddAsync(new EnvimaniaSessionTokenEntity
        {
            Id = token,
            Session = session,
            ExpiresAt = expiresAt
        }, cancellationToken);*/

        logger.LogInformation("Updating user information of {playerCount} players...", request.Players.Length);

        await userService.GetAddOrUpdateMultipleAsync(request.Players, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Session on {serverLogin} created. Expires at {expiresAt}.", request.ServerLogin, expiresAt);

        logger.LogDebug("Retrieving general ratings of the modifications...");

        var ratings = new List<FilteredRating>();

        foreach (var car in request.Cars)
        {
            var filter = new RatingFilter()
            {
                Car = car
            };

            var rating = await ratingService.GetAverageAsync(map.Id, filter, cancellationToken);

            ratings.Add(new()
            {
                Filter = filter,
                Rating = rating with
                {
                    Difficulty = rating.Difficulty is null ? -1 : rating.Difficulty,
                    Quality = rating.Quality is null ? -1 : rating.Quality
                }
            });
        }

        logger.LogDebug("General ratings retrieved. Retrieving ratings of {playerCount} players...", request.Players.Length);

        var logins = request.Players
            .Select(x => x.Login)
            .ToHashSet();

        var userRatings = await ratingService.GetByUserLoginsAsync(map.Id, logins, cancellationToken);

        foreach (var (login, filteredRatings) in userRatings)
        {
            foreach (var rating in filteredRatings)
            {
                rating.Rating = rating.Rating with
                {
                    Difficulty = rating.Rating.Difficulty is null ? -1 : rating.Rating.Difficulty,
                    Quality = rating.Rating.Quality is null ? -1 : rating.Rating.Quality
                };
            }
        }

        logger.LogDebug("Ratings of players on the current server retrieved.");

        var validations = await GetValidationsByMapUidAsync(map.Id, cancellationToken);

        return new EnvimaniaSessionResponse
        {
            ServerLogin = request.ServerLogin,
            SessionId = sessionGuid,
            SessionToken = token,
            ExpiresAt = expiresAt.ToUnixTimeSeconds(),
            Ratings = ratings,
            UserRatings = userRatings,
            Validations = validations.ToDictionary(x => $"{x.Car.Id}_{x.Gravity}_{x.Laps}", rec => new EnvimaniaRecordInfo
            {
                User = new UserInfo
                {
                    Login = rec.User.Id,
                    Nickname = rec.User.Nickname ?? "",
                    Zone = rec.User.Zone?.Name ?? "",
                    AvatarUrl = rec.User.AvatarUrl ?? "",
                    Language = rec.User.Language ?? "",
                    Description = rec.User.Language ?? "",
                    Color = rec.User.Color ?? [-1, -1, -1],
                    SteamUserId = rec.User.SteamUserId ?? "",
                    FameStars = rec.User.FameStars ?? 0,
                    LadderPoints = rec.User.LadderPoints ?? 0,
                },
                Time = rec.Checkpoints.Last().Time,
                Score = rec.Checkpoints.Last().Score,
                NbRespawns = rec.Checkpoints.Last().NbRespawns,
                Distance = rec.Checkpoints.Last().Distance,
                Speed = rec.Checkpoints.Last().Speed,
                Verified = true,
                Projected = false,
                GhostUrl = "", // TODO: read from DB
                DrivenAt = rec.DrivenAt.ToUnixTimeSeconds().ToString(),
                Removed = rec.Removed
            })
        };
    }

    public async Task<OneOf<EnvimaniaSessionClosedResponse, ActionForbiddenResponse>> CloseSessionAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        logger.LogInformation("Attempt to close a session via {user} dedicated server...", principal.GetName());

        // VALIDATION START

        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        // VALIDATION END
        var sessionGuid = Guid.Parse(principal.FindFirstValue(EnvimaniaClaimTypes.SessionGuid) ?? throw new Exception("Session GUID is null"));

        var session = await db.EnvimaniaSessions
            .FirstOrDefaultAsync(x => x.Id == sessionGuid, cancellationToken)
            ?? throw new Exception("Session not found in database but should have been found");

        var sessionEnd = DateTimeOffset.UtcNow;

        session.FinishedGracefully = true;
        session.EndedAt = sessionEnd;

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Session closed gracefully at {sessionEnd}.", sessionEnd);

        return new EnvimaniaSessionClosedResponse();
    }

    private async Task<TitleEntity> GetOrCreateTitleAsync(string titleId, CancellationToken cancellationToken)
    {
        var title = await db.Titles.FindAsync([titleId], cancellationToken);
        if (title is not null)
        {
            return title;
        }

        title = new TitleEntity
        {
            Id = titleId,
            ReleasedAt = null
        };
        await db.Titles.AddAsync(title, cancellationToken);

        return title;
    }

    public async Task<OneOf<EnvimaniaSessionStatusResponse, ActionForbiddenResponse>> CheckSessionStatusAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        // VALIDATION START

        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        // VALIDATION END

        logger.LogInformation("Session status checked");

        return new EnvimaniaSessionStatusResponse();
    }

    public async Task<OneOf<EnvimaniaSessionTokenResponse, ActionForbiddenResponse>> ExtendSessionAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        var sessionGuid = Guid.Parse(principal.FindFirstValue(EnvimaniaClaimTypes.SessionGuid) ?? throw new Exception("Session GUID is null"));

        var session = await db.EnvimaniaSessions
            .Include(x => x.Map)
            .Include(x => x.Server)
            .FirstOrDefaultAsync(x => x.Id == sessionGuid, cancellationToken)
            ?? throw new Exception("Session not found in database but should have been found");

        if (session.EndedAt is not null)
        {
            return new ActionForbiddenResponse("Session is closed");
        }

        if (session.TitleId is null)
        {
            return new ActionForbiddenResponse("Session has no title");
        }

        var token = tokenService.GenerateEnvimaniaSessionToken(session.Id, session.Map.Id, session.TitleId, session.Server.Id, out _, out var expiresAt);

        var updatedCount = await db.EnvimaniaSessions
            .Where(x => x.Id == sessionGuid && x.EndedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.ExpiresAt, expiresAt), cancellationToken);
        if (updatedCount == 0)
        {
            return new ActionForbiddenResponse("Session is closed");
        }

        logger.LogInformation("Session token extended until {expiresAt}.", expiresAt);

        return new EnvimaniaSessionTokenResponse
        {
            SessionToken = token,
            ExpiresAt = expiresAt.ToUnixTimeSeconds()
        };
    }

    public async Task<OneOf<EnvimaniaSessionRecordResponse, ValidationFailureResponse, ActionForbiddenResponse>> SetSessionRecordAsync(EnvimaniaSessionRecordRequest request, ClaimsPrincipal principal, HttpRequest httpRequest, CancellationToken cancellationToken)
    {
        logger.LogInformation("Attempt to set a record in a session via {user} dedicated server...", principal.GetName());

        // VALIDATION START

        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            logger.LogWarning("Session record forbidden for {serverLogin}: server is banned ({banReason})", principal.GetName(), banReason);
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        if (await ValidateRecordRequestAsync(request, cancellationToken) is string msg)
        {
            logger.LogWarning("Session record rejected (session {sessionGuid}, map {mapUid}): {reason}",
                principal.FindFirstValue(EnvimaniaClaimTypes.SessionGuid), principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid), msg);
            return new ValidationFailureResponse(msg);
        }

        // VALIDATION END

        var addition = await AddRecordAsync(request, principal, cancellationToken);

        if (addition.Error is string msgAfter)
        {
            logger.LogWarning("Session record rejected (session {sessionGuid}, map {mapUid}): {reason}",
                principal.FindFirstValue(EnvimaniaClaimTypes.SessionGuid), principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid), msgAfter);
            return new ValidationFailureResponse(msgAfter);
        }

        await db.SaveChangesAsync(cancellationToken);

        await ReportSessionRecordsAsync([addition.Record!], cancellationToken);

        logger.LogInformation("Record set successfully.");

        // Get updated record list
        var mapUid = principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid) ?? throw new Exception("Session MapUid is null");

        var filter = new EnvimaniaRecordFilter()
        {
            Car = request.Car,
            Gravity = request.Gravity,
            Laps = request.Laps
        };

        logger.LogDebug("Retrieving updated records...");
        var recs = await GetRecordsWithoutValidationAsync(mapUid, filter, "World", httpRequest, cancellationToken);

        logger.LogDebug("Updated records retrieved.");

        return new EnvimaniaSessionRecordResponse
        {
            UpdatedRecords = [recs]
        };
    }

    public async Task<OneOf<bool, ValidationFailureResponse, ActionForbiddenResponse>> SetRecordAsync(HttpRequest request, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity("SetRecord");
        activity?.SetTag("user.login", principal.GetName());

        logger.LogInformation("Attempt to set a record via {user} user...", principal.GetName());

        // VALIDATION START

        var userModel = await userService.GetAsync(principal.GetName(), cancellationToken);

        if (userModel is null)
        {
            return new ValidationFailureResponse("User not found");
        }

        if (userModel.BanReason is not null)
        {
            return ActionForbiddenResponse.UserLoginBanned;
        }

        var serverTimestamp = DateTimeOffset.UtcNow;
        var timestamp = serverTimestamp;

        using var ms = new MemoryStream();
        await request.Body.CopyToAsync(ms, cancellationToken);

        var timestampSuggestedByUser = default(DateTimeOffset?);
        if (request.Headers.TryGetValue("X-Envimix-Timestamp", out var tsValues) && long.TryParse(tsValues.FirstOrDefault(), out var tsLong))
        {
            timestampSuggestedByUser = DateTimeOffset.FromUnixTimeSeconds(tsLong);

            if ((serverTimestamp - timestampSuggestedByUser.Value).Duration() < TimeSpan.FromSeconds(2))
            {
                timestamp = timestampSuggestedByUser.Value;
            }
        }

        ms.Position = 0;

        var ghost = await Gbx.ParseNodeAsync<CGameCtnGhost>(ms, cancellationToken: cancellationToken);

        if (!ValidateGhost(ghost, out var carName, out var laps, out var validationFailure))
        {
            activity?.SetTag("validation_failure", validationFailure.Message);
            return validationFailure;
        }

        ms.Position = 0;
        var ghostRawData = await GbxIpRemover.RemoveSingleIpAsync(ms, cancellationToken);

        if (ghostRawData is null)
        {
            activity?.SetTag("validation_failure", "Ghost must contain exactly one IP");
            return new ValidationFailureResponse("Invalid ghost");
        }

        var map = await mapService.GetAddOrUpdateAsync(ghost.Validate_ChallengeUid!, ghost.Validate_TitleId!, cancellationToken);
        var title = await GetOrCreateTitleAsync(ghost.Validate_TitleId!, cancellationToken);

        activity?.SetTag("map.uid", map.Id);
        activity?.SetTag("car.name", carName);
        activity?.SetTag("title_pack.id", map.TitlePackId);

        if (map.Campaign?.ReleasedAt is not null && map.Campaign.ReleasedAt > timestamp && !principal.IsInRole(Roles.Admin) && !userModel.CanAccessUnreleased)
        {
            userModel.BanReason = "AUTOMATED: Attempted to access an unreleased campaign map";
            await db.SaveChangesAsync(CancellationToken.None);

            return new ActionForbiddenResponse("Campaign map not released yet");
        }

        if (map.TitlePack?.ReleasedAt is not null && map.TitlePack.ReleasedAt > timestamp && !principal.IsInRole(Roles.Admin))
        {
            userModel.BanReason = "AUTOMATED: Attempted record submission on unreleased title pack";
            await db.SaveChangesAsync(CancellationToken.None);

            return new ActionForbiddenResponse("Title pack not released yet");
        }

        if (!principal.IsInRole(Roles.Admin)
            && !await mapService.IsUnlockedAsync(map, userModel.Id, cancellationToken))
        {
            activity?.SetTag("validation_failure", "Map not unlocked by campaign progression");
            return new ActionForbiddenResponse("Map not unlocked yet");
        }

        // VALIDATION END

        var car = await modService.GetOrAddCarAsync(carName, cancellationToken);

        var gravity = 0; // TODO should be configurable

        var bestLastCheckpointsQueryable = db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Where(x => x.User == userModel
                && x.Map == map
                && x.Car == car
                && x.Gravity == gravity
                && x.Laps == laps)
            .Select(x => x.Checkpoints.OrderBy(x => x.Time).Last());

        var newRecord = new EnvimaniaRecord
        {
            Time = ghost.RaceTime!.Value.TotalMilliseconds,
            Score = ghost.StuntScore ?? 0,
            NbRespawns = ghost.Respawns ?? -1,
            Speed = -1,
            Distance = -1
        };

        var isPb = await IsRecordPersonalBestAsync(bestLastCheckpointsQueryable, newRecord, cancellationToken);

        if (!isPb)
        {
            return new ValidationFailureResponse("Invalid record");
        }

        var currentWorldRecord = await db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Where(x => x.Map == map && x.Car == car && x.Gravity == gravity && x.Laps == laps && !x.Removed)
            .OrderBy(x => x.Time)
            .FirstOrDefaultAsync(cancellationToken);
        var hasDefaultLapCount = map.Laps > 0;
        var hasDifferentLapCount = hasDefaultLapCount && laps != map.Laps;
        var isValidation = currentWorldRecord is null && hasDefaultLapCount && !hasDifferentLapCount;

        var record = new RecordEntity
        {
            User = userModel,
            Map = map,
            Car = car,
            Gravity = gravity,
            DrivenAt = timestamp, // + request.PreferenceNumber
            ServersideDrivenAt = serverTimestamp,
            SessionId = null,
            Title = title,
            Laps = laps,
            Ghost = new GhostEntity { Data = ghostRawData, IpsRemoved = true },
            Time = newRecord.Time,
            Score = newRecord.Score,
            NbRespawns = newRecord.NbRespawns,
            IsWorldRecord = false
        };

        foreach (var cp in ghost.Checkpoints ?? [])
        {
            record.Checkpoints.Add(new CheckpointEntity
            {
                Record = record,
                Time = cp.Time.GetValueOrDefault().TotalMilliseconds,
                Score = cp.StuntsScore ?? 0,
                NbRespawns = ghost.Respawns ?? -1, // weird stuff
                Distance = -1,
                Speed = -1
            });
        }

        await db.Records.AddAsync(record, cancellationToken);

        var hasChanges = await db.SaveChangesAsync(cancellationToken) > 0;

        if (hasChanges)
        {
            logger.LogInformation("New record by {user} on map {mapName} with car {carName}: {time}ms (validation: {isValidation})", principal.GetName(), TextFormatter.Deformat(map.Name), carName, newRecord.Time, isValidation);

            // Track new record metric
            NewRecordsCounter.Add(1, new KeyValuePair<string, object?>("car", carName),
                                     new KeyValuePair<string, object?>("title_pack", map.TitlePackId ?? "unknown"),
                                     new KeyValuePair<string, object?>("is_validation", isValidation));

            activity?.SetTag("record_saved", true);
            activity?.SetTag("is_validation", isValidation);

            await outputCache.EvictByTagAsync("title-stats", cancellationToken);

            // TODO: also loop around the user's zone later
            await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(map.Id, carName, gravity, laps, "World"), cancellationToken);
            await hybridCache.RemoveAsync($"PlayerRecordsByTitleId_{record.Map.TitlePackId}", CancellationToken.None);

            // if is validation, enqueue validation notification
            if (isValidation)
            {
                logger.LogInformation("New validation by {user} on map {mapName} with car {carName}: {time}ms", principal.GetName(), TextFormatter.Deformat(map.Name), carName, newRecord.Time);

                await validationWebhookChannel.Writer.WriteAsync(new ValidationWebhookDispatch(map, carName, gravity, laps), cancellationToken);

                await hybridCache.RemoveAsync($"ValidationsByTitleId_{map.TitlePackId}", CancellationToken.None);
            }
            else if (hasDefaultLapCount
                && (!hasDifferentLapCount || laps == 1)
                && (currentWorldRecord is null || record.Time < currentWorldRecord.Time)
                && map.Campaign is not null
                && map.Campaign.IsReleased(DateTimeOffset.UtcNow))
            {
                logger.LogInformation("New world record by {user} on map {mapName} with car {carName}: {time}ms (previous WR: {prevTime}ms)", principal.GetName(), TextFormatter.Deformat(map.Name), carName, newRecord.Time, currentWorldRecord?.Time);

                await worldRecordWebhookChannel.Writer.WriteAsync(new WorldRecordWebhookDispatch(record, PrevRecord: currentWorldRecord), cancellationToken);
            }

        }
        else
        {
            logger.LogWarning("Failed to save new record by {user} on map {mapName} with car {carName}: {time}ms", principal.GetName(), TextFormatter.Deformat(map.Name), carName, newRecord.Time);
            activity?.SetTag("record_saved", false);
        }

        return hasChanges;
    }

    private bool ValidateGhost(CGameCtnGhost ghost, [NotNullWhen(true)] out string? carName, out int laps, [NotNullWhen(false)] out ValidationFailureResponse? validationFailure)
    {
        carName = modService.GetCarIdFromPlayerModel(ghost.PlayerModel?.Id);

        laps = 0;

        if (carName is null)
        {
            validationFailure = new ValidationFailureResponse("Invalid vehicle");
            return false;
        }

        if (string.IsNullOrWhiteSpace(ghost.Validate_ChallengeUid))
        {
            validationFailure = new ValidationFailureResponse("Invalid map UID in ghost");
            return false;
        }

        if (string.IsNullOrWhiteSpace(ghost.Validate_TitleId))
        {
            validationFailure = new ValidationFailureResponse("Invalid title ID in ghost");
            return false;
        }

        if (ghost.RaceTime is null)
        {
            validationFailure = new ValidationFailureResponse("Invalid race time in ghost");
            return false;
        }

        if (string.IsNullOrWhiteSpace(ghost.Validate_RaceSettings))
        {
            validationFailure = new ValidationFailureResponse("Invalid race settings in ghost");
            return false;
        }

        var raceXml = XDocument.Parse($"<root>{ghost.Validate_RaceSettings}</root>");
        laps = (int?)raceXml.Descendants("laps").FirstOrDefault() ?? 0;

        validationFailure = null;
        return true;
    }

    public async Task<OneOf<EnvimaniaSessionRecordResponse, ValidationFailureResponse, ActionForbiddenResponse>> SetSessionRecordsAsync(EnvimaniaSessionRecordBulkRequest request, ClaimsPrincipal principal, HttpRequest httpRequest, CancellationToken cancellationToken)
    {
        logger.LogInformation("Attempt to set records in a session via {user} dedicated server...", principal.GetName());

        // VALIDATION START

        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        if (request.Requests.Length > 20)
        {
            return new ValidationFailureResponse("Maximum record count exceeded");
        }

        var allowedRequests = new List<EnvimaniaSessionRecordRequest>();

        foreach (var r in request.Requests)
        {
            if (await ValidateRecordRequestAsync(r, cancellationToken) is null)
            {
                allowedRequests.Add(r);
            }
        }

        // VALIDATION END

        var filters = new List<EnvimaniaRecordFilter>();
        var additions = new List<SessionRecordAddition>();
        var acceptedRecordCount = 0;

        foreach (var r in allowedRequests.OrderBy(x => x.Record.Time))
        {
            var addition = await AddRecordAsync(r, principal, cancellationToken);

            if (addition.Error is not null)
            {
                continue;
            }

            additions.Add(addition.Record!);
            filters.Add(new() { Car = r.Car, Gravity = r.Gravity });
            acceptedRecordCount++;
        }

        await db.SaveChangesAsync(cancellationToken);

        await ReportSessionRecordsAsync(additions, cancellationToken);

        logger.LogInformation("{recCount} records set successfully.", acceptedRecordCount);

        // Get updated record list
        var mapUid = principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid) ?? throw new Exception("Session MapUid is null");

        var updatedRecs = new List<EnvimaniaRecordsResponse>();

        logger.LogDebug("Retrieving updated records...");

        foreach (var f in filters)
        {
            updatedRecs.Add(await GetRecordsWithoutValidationAsync(mapUid, f, "World", httpRequest, cancellationToken));
        }

        logger.LogDebug("Updated records retrieved.");

        return new EnvimaniaSessionRecordResponse
        {
            UpdatedRecords = updatedRecs
        };
    }

    private async Task<string?> ValidateRecordRequestAsync(EnvimaniaSessionRecordRequest request, CancellationToken cancellationToken)
    {
        if (request.Record.Checkpoints.Length == 0)
        {
            logger.LogWarning("Record of {login} has no checkpoints (Time={time})", request.User.Login, request.Record.Time);
            return "Invalid record";
        }

        var finishCp = request.Record.Checkpoints[^1];

        if (request.Record.Time <= 0
            || request.Record.Time != finishCp.Time
            || request.Record.Score != finishCp.Score
            || request.Record.NbRespawns != finishCp.NbRespawns
            || request.Record.Distance != finishCp.Distance
            || request.Record.Speed != finishCp.Speed)
        {
            logger.LogWarning("Record of {login} does not match its finish checkpoint or has non-positive time. " +
                "Record: Time={time} Score={score} NbRespawns={nbRespawns} Distance={distance} Speed={speed}. " +
                "Finish CP: Time={cpTime} Score={cpScore} NbRespawns={cpNbRespawns} Distance={cpDistance} Speed={cpSpeed}",
                request.User.Login,
                request.Record.Time, request.Record.Score, request.Record.NbRespawns, request.Record.Distance, request.Record.Speed,
                finishCp.Time, finishCp.Score, finishCp.NbRespawns, finishCp.Distance, finishCp.Speed);
            return "Invalid record";
        }

        if (!Validator.ValidateLogin(request.User.Login))
        {
            logger.LogWarning("Record has invalid login {login}", request.User.Login);
            return "Invalid login";
        }

        if (!Validator.ValidateNickname(request.User.Nickname))
        {
            logger.LogWarning("Record of {login} has invalid nickname {nickname}", request.User.Login, request.User.Nickname);
            return "Invalid Nickname";
        }

        // empty zone is allowed - the user's existing zone is kept in that case
        if (!string.IsNullOrEmpty(request.User.Zone) && !await zoneService.IsValidAsync(request.User.Zone, cancellationToken))
        {
            logger.LogWarning("Record of {login} has invalid zone {zone}", request.User.Login, request.User.Zone);
            return "Invalid Zone";
        }

        if (!modService.IsValidCar(request.Car))
        {
            logger.LogWarning("Record of {login} has invalid car {car}. Allowed cars: [{allowedCars}]",
                request.User.Login, request.Car, string.Join(", ", envimaniaOptions.Value.Car));
            return "Invalid Car";
        }

        if (!modService.IsValidGravity(request.Gravity))
        {
            logger.LogWarning("Record of {login} has invalid gravity {gravity}. Allowed gravity: [{allowedGravity}]",
                request.User.Login, request.Gravity, string.Join(", ", envimaniaOptions.Value.Gravity));
            return "Invalid Gravity";
        }

        return null;
    }

    private async Task<(string? Error, SessionRecordAddition? Record)> AddRecordAsync(EnvimaniaSessionRecordRequest request, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var userModel = await userService.GetAddOrUpdateAsync(request.User, cancellationToken);

        var sessionGuid = Guid.Parse(principal.FindFirstValue(EnvimaniaClaimTypes.SessionGuid) ?? throw new Exception("Session GUID is null"));
        var mapUid = principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid) ?? throw new Exception("Session MapUid is null");
        var titleId = principal.FindFirstValue(EnvimaniaClaimTypes.SessionTitleId)
            ?? await db.EnvimaniaSessions
                .Where(x => x.Id == sessionGuid)
                .Select(x => x.TitleId)
                .FirstOrDefaultAsync(cancellationToken);

        var map = await mapService.GetAsync(mapUid, cancellationToken)
            ?? throw new Exception("Map not found but should have been found");

        if (titleId is null)
        {
            logger.LogWarning("Session {sessionGuid} has no title (record of {login})", sessionGuid, request.User.Login);
            return ("Session has no title", null);
        }

        // multiplayer must follow the same campaign progression as solo (medal points, secrets)
        if (!userModel.IsAdmin && !await mapService.IsUnlockedAsync(map, userModel.Id, cancellationToken))
        {
            logger.LogWarning("Record of {login} on {mapUid} ({car}) rejected: map not unlocked by campaign progression",
                request.User.Login, mapUid, request.Car);
            return ("Map not unlocked yet", null);
        }

        var car = await modService.GetOrAddCarAsync(request.Car, cancellationToken);

        var gravity = request.Gravity;
        var laps = request.Laps;

        var playerRecordsQueryable = db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Where(x => x.User == userModel
                && x.Map == map
                && x.Car == car
                && x.Gravity == gravity
                && x.Laps == laps
                && !x.Removed);

        var persistedBestTime = await playerRecordsQueryable
            .MinAsync(x => (int?)x.Time, cancellationToken);

        var pendingBestTime = db.Records.Local
            .Where(x => x.User == userModel
                && x.Map == map
                && x.Car == car
                && x.Gravity == gravity
                && x.Laps == laps
                && !x.Removed)
            .Select(x => (int?)x.Time)
            .Min();

        var bestTime = new[] { persistedBestTime, pendingBestTime }
            .Where(x => x.HasValue)
            .Min();

        if (bestTime.HasValue && request.Record.Time > bestTime.Value)
        {
            logger.LogWarning("Record of {login} on {mapUid} ({car}, gravity {gravity}, laps {laps}) is slower than their best: {time} > {bestTime} (persisted {persistedBestTime}, pending {pendingBestTime})",
                request.User.Login, mapUid, request.Car, gravity, laps, request.Record.Time, bestTime.Value, persistedBestTime, pendingBestTime);
            return ("Invalid record", null);
        }

        var bestLastCheckpointsQueryable = playerRecordsQueryable
            .Select(x => x.Checkpoints.OrderBy(x => x.Time).Last());

        var isPb = await IsRecordPersonalBestAsync(bestLastCheckpointsQueryable, request.Record, cancellationToken);

        if (!isPb)
        {
            logger.LogWarning("Record of {login} on {mapUid} ({car}, gravity {gravity}, laps {laps}) is not a personal best (likely a duplicate/resubmission of an existing PB). " +
                "Submitted: Time={time} Score={score} NbRespawns={nbRespawns} Distance={distance} Speed={speed}, best time {bestTime}",
                request.User.Login, mapUid, request.Car, gravity, laps,
                request.Record.Time, request.Record.Score, request.Record.NbRespawns, request.Record.Distance, request.Record.Speed, bestTime);
            return ("Invalid record", null);
        }

        var persistedWorldRecord = await db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Where(x => x.Map == map && x.Car == car && x.Gravity == gravity && x.Laps == laps && !x.Removed)
            .OrderBy(x => x.Time)
            .FirstOrDefaultAsync(cancellationToken);

        var pendingWorldRecord = db.Records.Local
            .Where(x => x.Map == map && x.Car == car && x.Gravity == gravity && x.Laps == laps && !x.Removed)
            .OrderBy(x => x.Time)
            .FirstOrDefault();

        var currentWorldRecord = new[] { persistedWorldRecord, pendingWorldRecord }
            .Where(x => x is not null)
            .OrderBy(x => x!.Time)
            .FirstOrDefault();

        var record = new RecordEntity
        {
            User = userModel,
            Map = map,
            Car = car,
            Gravity = gravity,
            DrivenAt = DateTimeOffset.UtcNow, // + request.PreferenceNumber
            SessionId = sessionGuid,
            TitleId = titleId,
            Laps = request.Laps,
            Time = request.Record.Time,
            Score = request.Record.Score,
            NbRespawns = request.Record.NbRespawns
        };

        foreach (var cp in request.Record.Checkpoints)
        {
            record.Checkpoints.Add(new CheckpointEntity
            {
                Record = record,
                Time = cp.Time,
                Score = cp.Score,
                NbRespawns = cp.NbRespawns,
                Distance = cp.Distance,
                Speed = cp.Speed
            });
        }

        await db.Records.AddAsync(record, cancellationToken);

        return (null, new SessionRecordAddition(record, currentWorldRecord, currentWorldRecord is null));
    }

    private async Task ReportSessionRecordsAsync(IEnumerable<SessionRecordAddition> additions, CancellationToken cancellationToken)
    {
        foreach (var addition in additions)
        {
            var record = addition.Record;

            if (!record.Map.IsCampaignMap)
            {
                continue;
            }

            if (record.Map.Laps <= 0)
            {
                continue;
            }

            var hasDifferentLapCount = record.Laps != record.Map.Laps;

            if (hasDifferentLapCount && record.Laps != 1)
            {
                logger.LogInformation("Skipping record report for map {mapName} with {laps} laps because only the default {defaultLaps}-lap category and single-lap category are reported", TextFormatter.Deformat(record.Map.Name), record.Laps, record.Map.Laps);
                continue;
            }

            if (addition.IsValidation && !hasDifferentLapCount)
            {
                logger.LogInformation("New validation by {user} on map {mapName} with car {carName}: {time}ms", record.User.Id, TextFormatter.Deformat(record.Map.Name), record.Car.Id, record.Time);

                await hybridCache.RemoveAsync($"ValidationsByTitleId_{record.Map.TitlePackId}", CancellationToken.None);
                await validationWebhookChannel.Writer.WriteAsync(new ValidationWebhookDispatch(record.Map, record.Car.Id, record.Gravity, record.Laps), cancellationToken);
            }
            else if ((addition.PreviousWorldRecord is null || record.Time < addition.PreviousWorldRecord.Time)
                && record.Map.Campaign is not null
                && record.Map.Campaign.IsReleased(DateTimeOffset.UtcNow))
            {
                logger.LogInformation("New world record by {user} on map {mapName} with car {carName}: {time}ms (previous WR: {prevTime}ms)", record.User.Id, TextFormatter.Deformat(record.Map.Name), record.Car.Id, record.Time, addition.PreviousWorldRecord?.Time);

                await worldRecordWebhookChannel.Writer.WriteAsync(new WorldRecordWebhookDispatch(record, addition.PreviousWorldRecord), cancellationToken);
            }
        }
    }

    private sealed record SessionRecordAddition(RecordEntity Record, RecordEntity? PreviousWorldRecord, bool IsValidation);

    private static async Task<bool> IsRecordPersonalBestAsync(IQueryable<CheckpointEntity> bestLastCheckpointsQueryable, EnvimaniaRecord requestRecord, CancellationToken cancellationToken)
    {
        var bestTimeLastCheckpoint = await bestLastCheckpointsQueryable
            .OrderBy(x => x.Time)
            .FirstOrDefaultAsync(cancellationToken);

        if (bestTimeLastCheckpoint is null || requestRecord.Time < bestTimeLastCheckpoint.Time)
        {
            return true;
        }

        var bestDistanceRecord = await bestLastCheckpointsQueryable
            .OrderBy(x => x.Distance)
            .FirstOrDefaultAsync(cancellationToken) ?? throw new Exception("Best record should not be null here");

        if (requestRecord.Distance < bestDistanceRecord.Distance)
        {
            return true;
        }

        var bestScoreRecord = await bestLastCheckpointsQueryable
            .OrderByDescending(x => x.Score)
            .FirstOrDefaultAsync(cancellationToken) ?? throw new Exception("Best record should not be null here");

        if (requestRecord.Score > bestScoreRecord.Score)
        {
            return true;
        }

        var bestSpeedRecord = await bestLastCheckpointsQueryable
            .OrderByDescending(x => x.Speed)
            .FirstOrDefaultAsync(cancellationToken) ?? throw new Exception("Best record should not be null here");

        if (requestRecord.Speed > bestSpeedRecord.Speed)
        {
            return true;
        }

        var bestNbRespawnsRecord = await bestLastCheckpointsQueryable
            .OrderBy(x => x.NbRespawns)
            .FirstOrDefaultAsync(cancellationToken) ?? throw new Exception("Best record should not be null here");

        if (requestRecord.NbRespawns < bestNbRespawnsRecord.NbRespawns)
        {
            return true;
        }

        return false;
    }

    public async Task<OneOf<EnvimaniaRecordsResponse, ActionForbiddenResponse>> GetSessionRecordsAsync(EnvimaniaRecordFilter filter, ClaimsPrincipal principal, HttpRequest httpRequest, CancellationToken cancellationToken)
    {
        // VALIDATION START

        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        // VALIDATION END

        var mapUid = principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid) ?? throw new Exception("Session MapUid is null");

        return await GetRecordsWithoutValidationAsync(mapUid, filter, "World", httpRequest, cancellationToken);
    }

    public async Task<OneOf<EnvimaniaRecordsResponse, ValidationFailureResponse>> GetRecordsAsync(string mapUid, EnvimaniaRecordFilter filter, string zone, HttpRequest httpRequest, CancellationToken cancellationToken)
    {
        // VALIDATION START

        ArgumentNullException.ThrowIfNull(mapUid);

        if (!Validator.ValidateMapUid(mapUid))
        {
            return new ValidationFailureResponse("Invalid MapUid");
        }

        // VALIDATION END

        return await hybridCache.GetOrCreateAsync(CacheHelper.GetMapRecordsKey(mapUid, filter.Car, filter.Gravity, filter.Laps, zone), async token =>
        {
            return await GetRecordsWithoutValidationAsync(mapUid, filter, zone, httpRequest, token);
        }, new() { Expiration = TimeSpan.FromMinutes(30) }, cancellationToken: cancellationToken);
    }

    private async Task<EnvimaniaRecordsResponse> GetRecordsWithoutValidationAsync(string mapUid, EnvimaniaRecordFilter filter, string zone, HttpRequest httpRequest, CancellationToken cancellationToken)
    {
        var ghostBaseUrl = httpRequest.Headers.TryGetValue("X-Forwarded-Proto", out var proto) && proto == "https"
            ? $"https://{httpRequest.Host.Value}"
            : $"{httpRequest.Scheme}://{httpRequest.Host.Value}";

        var envimaniaRecords = new List<EnvimaniaRecordInfo>();

        var isAdmin = httpRequest.HttpContext.User.IsInRole(Roles.Admin);

        // get records from category combinations

        var allRecords = await db.Records
            .Include(x => x.Map)
                .ThenInclude(x => x.TitlePack)
            .Include(x => x.Map)
                .ThenInclude(x => x.Campaign)
            .Include(x => x.User)
                .ThenInclude(x => x.Zone)
            .Include(x => x.Checkpoints.OrderByDescending(x => x.Time).Take(1))
            .Where(x => x.MapId == mapUid
                && x.CarId == filter.Car
                && x.Gravity == filter.Gravity
                && x.Laps == filter.Laps
                && x.User.Zone!.Name.StartsWith(zone)
                && x.Checkpoints.Any()
                && (!x.Removed || isAdmin))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var filteredRecords = allRecords
            .GroupBy(x => x.User.Id)
            .Select(g => g
                .OrderBy(x => x.Time)
                .ThenBy(x => x.DrivenAt)
                .First())
            .OrderBy(x => x.Time)
            .ThenBy(x => x.DrivenAt)
            //.Take(20) // why not load all records afterall lol
            .ToList();

        foreach (var rec in filteredRecords)
        {
            envimaniaRecords.Add(new EnvimaniaRecordInfo
            {
                User = new UserInfo
                {
                    Login = rec.User.Id,
                    Nickname = rec.User.Nickname ?? "",
                    Zone = rec.User.Zone?.Name ?? "",
                    AvatarUrl = rec.User.AvatarUrl ?? "",
                    Language = rec.User.Language ?? "",
                    Description = rec.User.Description ?? "",
                    Color = rec.User.Color ?? [-1, -1, -1],
                    SteamUserId = rec.User.SteamUserId ?? "",
                    FameStars = rec.User.FameStars ?? 0,
                    LadderPoints = rec.User.LadderPoints ?? 0,
                },
                Time = rec.Time,
                Score = rec.Score,
                NbRespawns = rec.NbRespawns,
                Distance = rec.Checkpoints.Last().Distance,
                Speed = rec.Checkpoints.Last().Speed,
                Verified = true,
                Projected = false,
                GhostUrl = string.IsNullOrWhiteSpace(ghostBaseUrl) || rec.GhostId is null ? "" : $"{ghostBaseUrl}/ghosts/{rec.GhostId}/download",
                DrivenAt = rec.DrivenAt.ToUnixTimeSeconds().ToString(),
                Removed = rec.Removed
            });
        }

        var validation = await GetValidationAsync(mapUid, filter, cancellationToken);
        EnvimaniaRecordInfo[] mappedValidation = validation is null ? [] : [new EnvimaniaRecordInfo
        {
            User = new UserInfo
            {
                Login = validation.User.Id,
                Nickname = validation.User.Nickname ?? "",
                Zone = validation.User.Zone?.Name ?? "",
                AvatarUrl = validation.User.AvatarUrl ?? "",
                Language = validation.User.Language ?? "",
                Description = validation.User.Language ?? "",
                Color = validation.User.Color ?? [-1, -1, -1],
                SteamUserId = validation.User.SteamUserId ?? "",
                FameStars = validation.User.FameStars ?? 0,
                LadderPoints = validation.User.LadderPoints ?? 0,
            },
            Time = validation.Time,
            Score = validation.Score,
            NbRespawns = validation.NbRespawns,
            Distance = validation.Checkpoints.Last().Distance,
            Speed = validation.Checkpoints.Last().Speed,
            Verified = true,
            Projected = false,
            GhostUrl = "", // TODO: read from DB
            DrivenAt = validation.DrivenAt.ToUnixTimeSeconds().ToString(),
            Removed = validation.Removed
        }];

        var skillpoints = allRecords
            .GroupBy(x => x.User.Id)
            .Select(g => g
                .OrderBy(x => x.Time)
                .ThenBy(x => x.DrivenAt)
                .First())
            .OrderBy(x => x.Time)
            .ThenBy(x => x.DrivenAt)
            .GroupBy(x => x.Time)
            .SelectMany(g => new[] { g.Key, g.Count() })
            .ToArray();

        var map = filteredRecords.FirstOrDefault()?.Map;
        var titlePack = map?.TitlePack;
        var campaignRelease = map?.Campaign?.ReleasedAt ?? titlePack?.ReleasedAt;
        var campaignReleaseTimestamp = campaignRelease?.ToUnixTimeSeconds().ToString() ?? "";

        if (filteredRecords.Count == 0 || titlePack?.Id != "Nadeo_Envimix@bigbang1112")
        {
            return new EnvimaniaRecordsResponse
            {
                Filter = filter,
                Zone = zone,
                Records = envimaniaRecords,
                Validation = mappedValidation,
                Skillpoints = skillpoints,
                TitlePackReleaseTimestamp = campaignReleaseTimestamp
            };
        }

        var mpRecords = await hybridCache.GetOrCreateAsync(CacheHelper.GetOfficialRecordsKey(mapUid, filter.Car, zone), async token =>
        {
            return await masterServer.GetMapLeaderBoardAsync("Nadeo_Envimix@bigbang1112", mapUid, count: 20, offset: 0, zone, $"{filter.Car}2", token);
        }, new() { Expiration = TimeSpan.FromMinutes(10) }, cancellationToken: cancellationToken);

        if (mpRecords.Count > 0)
        {
            var alreadyKnownUserDict = envimaniaRecords.ToDictionary(x => x.User.Login, x => x.User);

            foreach (var rec in mpRecords)
            {
                var userInfo = alreadyKnownUserDict.GetValueOrDefault(rec.Login);
                
                if (userInfo is null)
                {
                    userInfo = new UserInfo
                    {
                        Login = rec.Login,
                        Nickname = rec.Nickname,
                        Zone = "",
                        AvatarUrl = "",
                        Language = "",
                        Description = "",
                        Color = [-1, -1, -1],
                        SteamUserId = "",
                        FameStars = -1,
                        LadderPoints = -1,
                    };
                }

                envimaniaRecords.Add(new EnvimaniaRecordInfo()
                {
                    User = userInfo,
                    Time = rec.Score.TotalMilliseconds,
                    Score = -1,
                    NbRespawns = -1,
                    Distance = -1,
                    Speed = -1,
                    Verified = true,
                    Projected = true,
                    GhostUrl = rec.DownloadUrl,
                    DrivenAt = string.Empty,
                    Removed = false
                });
            }

            envimaniaRecords = envimaniaRecords
                .OrderBy(y => y.Time)
                    .ThenBy(y => y.Distance)
                .DistinctBy(x => x.User.Login)
                .Take(20)
                .ToList();
        }

        return new EnvimaniaRecordsResponse
        {
            Filter = filter,
            Zone = zone,
            Records = envimaniaRecords,
            Validation = mappedValidation,
            Skillpoints = skillpoints,
            TitlePackReleaseTimestamp = campaignReleaseTimestamp
        };
    }

    public async Task<OneOf<EnvimaniaSessionUser, ActionForbiddenResponse>> GetSessionUserAdditionalInfoAsync(UserInfo userInfo, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        // VALIDATION START

        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        // VALIDATION END

        await userService.GetAddOrUpdateAsync(userInfo, cancellationToken);

        var mapUid = principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid) ?? throw new Exception("Session MapUid is null");

        return new EnvimaniaSessionUser
        {
            Login = userInfo.Login,
            Ratings = await ratingService.GetByUserLoginAsync(mapUid, userInfo.Login, cancellationToken)
        };
    }

    public async Task<OneOf<List<EnvimaniaSessionUser>, ValidationFailureResponse, ActionForbiddenResponse>> GetSessionUsersAdditionalInfoAsync(IDictionary<string, UserInfo> userInfos, ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        logger.LogInformation("Attempt to get additional user information via {user} dedicated server...", principal.GetName());

        // VALIDATION START

        var banReason = principal.FindFirstValue("BanReason");

        if (banReason is not null)
        {
            return ActionForbiddenResponse.ServerLoginBanned;
        }

        foreach (var (login, userInfo) in userInfos)
        {
            if (login != userInfo.Login)
            {
                return new ValidationFailureResponse("Login does not match");
            }
        }

        // VALIDATION END

        await userService.GetAddOrUpdateMultipleAsync(userInfos.Values, cancellationToken);

        logger.LogInformation("{userCount} users have been updated.", userInfos.Values.Count);

        var mapUid = principal.FindFirstValue(EnvimaniaClaimTypes.SessionMapUid) ?? throw new Exception("Session MapUid is null");

        var ratings = await ratingService.GetByUserLoginsAsync(mapUid, userInfos.Keys, cancellationToken);

        // Mapping rating nulls to -1s for ManiaScript
        foreach (var (_, filteredRatings) in ratings)
        {
            foreach (var fRating in filteredRatings)
            {
                fRating.Rating = fRating.Rating with
                {
                    Difficulty = fRating.Rating.Difficulty is null ? -1 : fRating.Rating.Difficulty,
                    Quality = fRating.Rating.Quality is null ? -1 : fRating.Rating.Quality
                };
            }
        }

        var users = new List<EnvimaniaSessionUser>();

        foreach (var userInfo in userInfos.Values)
        {
            var user = new EnvimaniaSessionUser
            {
                Login = userInfo.Login,
                Ratings = ratings.GetValueOrDefault(userInfo.Login) ?? []
            };

            users.Add(user);
        }

        return users;
    }

    public async Task<OneOf<bool, ValidationFailureResponse, ActionForbiddenResponse>> RemoveRecordAsync(EnvimaniaRemoveRecordRequest removeRecordRequest, CancellationToken cancellationToken)
    {
        var userModel = await userService.GetAsync(removeRecordRequest.Login, cancellationToken);

        if (userModel is null)
        {
            return new ValidationFailureResponse("User not found");
        }

        var record = await db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Where(x => x.User.Id == removeRecordRequest.Login
                && x.Map.Id == removeRecordRequest.MapUid
                && x.Car.Id == removeRecordRequest.CarId
                && x.Gravity == removeRecordRequest.Gravity
                && x.Laps == removeRecordRequest.Laps
                && x.Time == removeRecordRequest.Time
                && !x.Removed)
            .FirstOrDefaultAsync(cancellationToken);

        if (record is null)
        {
            return new ValidationFailureResponse("Record not found");
        }

        record.Removed = true;

        if (config.GetRecordWebhookUrl(record.Map.TitlePackId) is string recordWebhookUrl)
        {
            using var client = new DiscordWebhookClient(recordWebhookUrl);

            var envEmote = ValidationWebhookProcessor.GetEnvEmote(record.Map);
            var carEmote = ValidationWebhookProcessor.GetCarEmote(record.Car.Id);
            var mapCarLink = ValidationWebhookProcessor.GetMapCarLink(record.Map, record.Car.Id);
            var recordTimeLink = ValidationWebhookProcessor.GetRecordTimeLink(record);
            var userLink = ValidationWebhookProcessor.GetUserLink(record.User);

            record.RemovedMessageDiscordSnowflake = await client.SendMessageAsync($"{envEmote} {mapCarLink} {carEmote} record of {recordTimeLink} by {userLink} was **removed**");
        }

        var hasChanges = await db.SaveChangesAsync(cancellationToken) > 0;

        if (hasChanges)
        {
            await outputCache.EvictByTagAsync("title-stats", cancellationToken);
            await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(removeRecordRequest.MapUid, removeRecordRequest.CarId, removeRecordRequest.Gravity, removeRecordRequest.Laps, "World"), cancellationToken);
            await hybridCache.RemoveAsync($"ValidationsByTitleId_{record.Map.TitlePackId}", CancellationToken.None);
            await hybridCache.RemoveAsync($"PlayerRecordsByTitleId_{record.Map.TitlePackId}", CancellationToken.None);
        }

        return hasChanges;
    }

    public async Task<OneOf<bool, ValidationFailureResponse, ActionForbiddenResponse>> RevertRecordAsync(EnvimaniaRemoveRecordRequest revertRecordRequest, CancellationToken cancellationToken)
    {
        var userModel = await userService.GetAsync(revertRecordRequest.Login, cancellationToken);

        if (userModel is null)
        {
            return new ValidationFailureResponse("User not found");
        }

        var record = await db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Where(x => x.User.Id == revertRecordRequest.Login
                && x.Map.Id == revertRecordRequest.MapUid
                && x.Car.Id == revertRecordRequest.CarId
                && x.Gravity == revertRecordRequest.Gravity
                && x.Laps == revertRecordRequest.Laps
                && x.Time == revertRecordRequest.Time
                && x.Removed)
            .FirstOrDefaultAsync(cancellationToken);

        if (record is null)
        {
            return new ValidationFailureResponse("Record not found");
        }

        record.Removed = false;

        if (record.RemovedMessageDiscordSnowflake.HasValue)
        {
            try
            {
                var recordWebhookUrl = config.GetRecordWebhookUrl(record.Map.TitlePackId)
                    ?? throw new InvalidOperationException($"No Discord record webhook configured for title {record.Map.TitlePackId}");

                using var client = new DiscordWebhookClient(recordWebhookUrl);
                await client.DeleteMessageAsync(record.RemovedMessageDiscordSnowflake.Value);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to delete Discord message for record removal with snowflake {snowflake}", record.RemovedMessageDiscordSnowflake.Value);
            }

            record.RemovedMessageDiscordSnowflake = null;
        }

        var hasChanges = await db.SaveChangesAsync(cancellationToken) > 0;

        if (hasChanges)
        {
            await outputCache.EvictByTagAsync("title-stats", cancellationToken);
            await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(revertRecordRequest.MapUid, revertRecordRequest.CarId, revertRecordRequest.Gravity, revertRecordRequest.Laps, "World"), cancellationToken);
            await hybridCache.RemoveAsync($"ValidationsByTitleId_{record.Map.TitlePackId}", CancellationToken.None);
            await hybridCache.RemoveAsync($"PlayerRecordsByTitleId_{record.Map.TitlePackId}", CancellationToken.None);
        }

        return hasChanges;
    }

    public async Task<OneOf<EnvimaniaServerOperationResponse, ValidationFailureResponse>> RemoveUserRecordsAsync(EnvimaniaRemoveUserRecordsRequest request, CancellationToken cancellationToken)
    {
        var userModel = await userService.GetAsync(request.Login, cancellationToken);

        if (userModel is null)
        {
            return new ValidationFailureResponse("User not found");
        }

        var records = db.Records.Where(x => x.User.Id == request.Login && !x.Removed);

        var affected = await records
            .Select(x => new { MapUid = x.Map.Id, x.Map.TitlePackId, CarId = x.Car.Id, x.Gravity, x.Laps })
            .Distinct()
            .ToListAsync(cancellationToken);

        var recordCountsByTitle = await records
            .GroupBy(x => x.Map.TitlePackId)
            .Select(g => new { TitleId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var removed = await records
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Removed, true), cancellationToken);

        foreach (var titleRecords in recordCountsByTitle)
        {
            if (titleRecords.Count == 0 || config.GetRecordWebhookUrl(titleRecords.TitleId) is not string recordWebhookUrl)
            {
                continue;
            }

            try
            {
                using var client = new DiscordWebhookClient(recordWebhookUrl);
                var userLink = ValidationWebhookProcessor.GetUserLink(userModel);
                await client.SendMessageAsync($"All **{titleRecords.Count}** record{(titleRecords.Count == 1 ? "" : "s")} by {userLink} were **removed**");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to announce removal of all records by {Login} in title {TitleId} on Discord", request.Login, titleRecords.TitleId);
            }
        }

        if (removed > 0)
        {
            await outputCache.EvictByTagAsync("title-stats", cancellationToken);

            foreach (var combo in affected)
            {
                await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(combo.MapUid, combo.CarId, combo.Gravity, combo.Laps, "World"), CancellationToken.None);
            }

            foreach (var titlePackId in affected.Select(x => x.TitlePackId).Distinct())
            {
                await hybridCache.RemoveAsync($"ValidationsByTitleId_{titlePackId}", CancellationToken.None);
                await hybridCache.RemoveAsync($"PlayerRecordsByTitleId_{titlePackId}", CancellationToken.None);
            }
        }

        logger.LogInformation("Removed {Count} records driven by {Login}.", removed, request.Login);
        return new EnvimaniaServerOperationResponse(removed);
    }

    public async Task<List<RecordEntity>> GetValidationsByMapUidAsync(string mapUid, CancellationToken cancellationToken)
    {
        return await db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Include(x => x.Checkpoints)
            .Where(x => x.Map.Id == mapUid && x.Map.Laps > 0 && x.Laps == x.Map.Laps && !x.Removed)
            .GroupBy(x => new { x.Car.Id, x.Gravity, x.Laps })
            .Select(g => g.OrderBy(x => x.DrivenAt).First())
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<RecordEntity>> GetValidationsByTitleIdAsync(string titleId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity(nameof(GetValidationsByTitleIdAsync));
        activity?.SetTag("titleId", titleId);

        return await hybridCache.GetOrCreateAsync($"ValidationsByTitleId_{titleId}", async token =>
        {
            return await db.Records
                .Include(x => x.Map)
                    .ThenInclude(x => x.Campaign)
                .Where(x => x.Map.TitlePackId == titleId && x.Map.IsCampaignMap && x.Map.Laps > 0 && x.Laps == x.Map.Laps && !x.Removed)
                .GroupBy(x => new { x.MapId, x.Car.Id, x.Gravity, x.Laps })
                .Select(g => g.OrderBy(x => x.DrivenAt).First())
                .AsNoTracking()
                .ToListAsync(token);
        }, new() { Expiration = TimeSpan.FromDays(1) }, cancellationToken: cancellationToken);
    }

    public async Task<RecordEntity?> GetValidationAsync(string mapUid, EnvimaniaRecordFilter filter, CancellationToken cancellationToken)
    {
        return await db.Records
            .Include(x => x.User)
            .Include(x => x.Car)
            .Include(x => x.Map)
            .Include(x => x.Checkpoints)
            .Where(x => x.Map.Id == mapUid && x.Map.Laps > 0 && x.Laps == x.Map.Laps && x.Car.Id == filter.Car && x.Gravity == filter.Gravity && x.Laps == filter.Laps && !x.Removed)
            .OrderBy(x => x.DrivenAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Dictionary<string, int[]>> GetSkillpointsByMapUidAsync(string mapUid, CancellationToken cancellationToken)
    {
        var records = await db.Records
            .Where(x => x.Map.Id == mapUid && !x.Removed)
            .GroupBy(x => new { x.UserId, x.CarId, x.Gravity, x.Laps })
            .Select(g => g
                .OrderBy(x => x.Time)
                .ThenBy(x => x.DrivenAt)
                .Select(x => new { x.CarId, x.Gravity, x.Laps, x.Time })
                .First())
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return records.GroupBy(x => (x.CarId, x.Gravity, x.Laps))
            .ToDictionary(
                g => $"{g.Key.CarId}_{g.Key.Gravity}_{g.Key.Laps}",
                g => g
                    .OrderBy(x => x.Time)
                    .GroupBy(x => x.Time)
                    .SelectMany(grp => new[] { grp.Key, grp.Count() }).ToArray());
    }

    [Obsolete]
    public async Task<Dictionary<string, Dictionary<string, int[]>>> GetSkillpointsByTitleId(string titleId, CancellationToken cancellationToken)
    {
        var records = await db.Records
            .Include(x => x.Map)
            .Where(x => x.Map.TitlePackId == titleId && x.Map.IsCampaignMap && !x.Removed)
            .GroupBy(x => new { x.UserId, x.MapId, x.CarId, x.Gravity, x.Laps })
            .Select(g => g
                .OrderBy(x => x.Time)
                .ThenBy(x => x.DrivenAt)
                .Select(x => new { x.MapId, x.CarId, x.Gravity, x.Laps, x.Time })
                .First())
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return records.GroupBy(x => x.MapId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(r => (r.CarId, r.Gravity, r.Laps))
                    .ToDictionary(
                        sg => $"{sg.Key.CarId}_{sg.Key.Gravity}_{sg.Key.Laps}",
                        sg => sg
                            .OrderBy(x => x.Time)
                            .GroupBy(x => x.Time)
                            .SelectMany(grp => new[] { grp.Key, grp.Count() }).ToArray()));
    }

    public async Task<ILookup<string, PlayerRecord>> GetPlayerRecordsByTitleIdAsync(string titleId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity(nameof(GetPlayerRecordsByTitleIdAsync));
        activity?.SetTag("titleId", titleId);

        var bestRecords = await hybridCache.GetOrCreateAsync($"PlayerRecordsByTitleId_{titleId}", async entry =>
        {
            var bestRecords = new Dictionary<string, (string UserId, string MapId, string CarId, int Gravity, int Laps, int Time, DateTimeOffset DrivenAt)>();

            using var foreachActivity = ActivitySource.StartActivity("ProcessRecords");
            var recordCount = 0;

            await foreach (var record in db.Records
                .AsNoTracking()
                .Where(x => x.Map.TitlePackId == titleId && x.Map.IsCampaignMap && !x.Removed)
                .Select(x => new { x.MapId, x.CarId, x.Gravity, x.Laps, x.Time, x.UserId, x.DrivenAt })
                .AsAsyncEnumerable())
            {
                recordCount++;
                var key = $"{record.UserId}_{record.MapId}_{record.CarId}_{record.Gravity}_{record.Laps}";

                if (!bestRecords.TryGetValue(key, out var existing) ||
                    record.Time < existing.Time ||
                    (record.Time == existing.Time && record.DrivenAt < existing.DrivenAt))
                {
                    bestRecords[key] = (record.UserId, record.MapId, record.CarId, record.Gravity, record.Laps, record.Time, record.DrivenAt);
                }
            }

            foreachActivity?.SetTag("processedRecords", recordCount);
            foreachActivity?.SetTag("bestRecordsCount", bestRecords.Count);

            activity?.SetTag("recordCount", bestRecords.Count);

            return bestRecords;
        }, new() { Expiration = TimeSpan.FromMinutes(10) }, cancellationToken: cancellationToken);

        using var toLookupActivity = ActivitySource.StartActivity("BuildLookup");

        return bestRecords
            .ToLookup(
                x => $"{x.Value.MapId}_{x.Value.CarId}_{x.Value.Gravity}_{x.Value.Laps}",
                x => new PlayerRecord(x.Value.Time, x.Value.UserId));
    }

    public async Task RestoreValidationsAsync(CancellationToken cancellationToken)
    {
        var campaignMaps = await db.Maps
            .Where(x => x.IsCampaignMap && x.Order != null)
            .OrderBy(x => x.Order)
            .ToListAsync(cancellationToken);

        foreach (var map in campaignMaps)
        {
            var mapUid = map.Id;
            var gravity = 0; // TODO should be configurable

            if (map.Laps <= 0)
            {
                logger.LogInformation("Skipping validation restoration for map {mapUid} because its default lap count is unknown", mapUid);
                continue;
            }

            logger.LogInformation("Restoring validations for map {mapUid}...", mapUid);

            foreach (var car in envimaniaOptions.Value.Car)
            {
                logger.LogInformation("Restoring validation for car {car}...", car);

                try
                {
                    var existingValidation = await db.Records
                        .Include(x => x.Map)
                        .Where(x => x.Map.Id == mapUid && x.CarId == car && x.Gravity == 0 && x.Laps == x.Map.Laps)
                        .GroupBy(x => new { x.CarId, x.Gravity, x.Laps })
                        .Select(g => g.OrderBy(x => x.DrivenAt).First())
                        .AsNoTracking()
                        .FirstOrDefaultAsync(cancellationToken);

                    var officialLb = await masterServer.GetMapLeaderBoardAsync("Envimix_Turbo@bigbang1112", mapUid, count: 1000, offset: 0, "World", car, cancellationToken);

                    var oldestLeaderboardRecord = default(LeaderboardItem<TimeInt32>);
                    var oldestLeaderboardRecordTimestamp = default(DateTimeOffset?);

                    foreach (var lbEntry in officialLb)
                    {
                        if (string.IsNullOrEmpty(lbEntry.DownloadUrl))
                        {
                            logger.LogWarning("Skipping leaderboard entry for {login} due to missing download URL", lbEntry.Login);
                            continue;
                        }

                        if (!await mapService.IsUnlockedAsync(map, lbEntry.Login, cancellationToken))
                        {
                            logger.LogInformation("Skipping leaderboard entry for {login} on map {mapUid} because the map is not unlocked for them", lbEntry.Login, mapUid);
                            continue;
                        }

                        using var headResponse = await http.HeadAsync(lbEntry.DownloadUrl, cancellationToken);

                        if (!headResponse.IsSuccessStatusCode)
                        {
                            logger.LogWarning("Skipping leaderboard entry for {login} due to HEAD request failure with status code {statusCode}", lbEntry.Login, headResponse.StatusCode);
                            continue;
                        }

                        var lastModified = headResponse.Content.Headers.LastModified;

                        if (lastModified is null)
                        {
                            logger.LogWarning("Skipping leaderboard entry for {login} due to missing Last-Modified header", lbEntry.Login);
                            continue;
                        }

                        if (oldestLeaderboardRecordTimestamp is null || lastModified < oldestLeaderboardRecordTimestamp)
                        {
                            oldestLeaderboardRecord = lbEntry;
                            oldestLeaderboardRecordTimestamp = lastModified;
                        }
                    }

                    if (oldestLeaderboardRecord is null || oldestLeaderboardRecordTimestamp is null)
                    {
                        logger.LogWarning("No valid leaderboard record found for car {car} on map {mapUid}", car, mapUid);
                        continue;
                    }

                    if (existingValidation is not null && oldestLeaderboardRecordTimestamp >= existingValidation.DrivenAt)
                    {
                        logger.LogInformation("Existing validation for car {car} on map {mapUid} is older than or equal to the oldest leaderboard record. Skipping.", car, mapUid);
                        continue;
                    }

                    var userModel = await userService.GetAsync(oldestLeaderboardRecord.Login, cancellationToken);

                    if (userModel is null)
                    {
                        logger.LogWarning("User {login} not found in database. Skipping leaderboard entry.", oldestLeaderboardRecord.Login);
                        continue;
                    }

                    await using var stream = await http.GetStreamAsync(oldestLeaderboardRecord.DownloadUrl, cancellationToken);
                    await using var ms = new MemoryStream();
                    await stream.CopyToAsync(ms, cancellationToken);
                    ms.Position = 0;

                    var ghost = await Gbx.ParseNodeAsync<CGameCtnGhost>(ms, cancellationToken: CancellationToken.None);

                    if (!ValidateGhost(ghost, out var carName, out var laps, out var validationFailure))
                    {
                        logger.LogWarning("Invalid ghost for leaderboard entry {login} on map {mapUid}: {reason}", oldestLeaderboardRecord.Login, mapUid, validationFailure);
                        continue;
                    }

                    ms.Position = 0;
                    var cleanedGhost = await GbxIpRemover.RemoveSingleIpAsync(ms, CancellationToken.None);
                    if (cleanedGhost is null)
                    {
                        logger.LogWarning("Ghost for leaderboard entry {login} on map {mapUid} does not contain exactly one IP", oldestLeaderboardRecord.Login, mapUid);
                        continue;
                    }

                    if (laps != map.Laps)
                    {
                        logger.LogInformation("Skipping validation restoration for map {mapUid} with {laps} laps because its default is {defaultLaps}", mapUid, laps, map.Laps);
                        continue;
                    }

                    if (car != carName)
                    {
                        logger.LogWarning("Car mismatch for leaderboard entry {login} on map {mapUid}: expected {expectedCar}, got {actualCar}", oldestLeaderboardRecord.Login, mapUid, car, carName);
                        continue;
                    }

                    // TODO: one more check is not considered: if the user on the official lb is the same as this new record with the same time, should be added

                    var record = new RecordEntity
                    {
                        User = userModel,
                        Map = map,
                        Car = await modService.GetOrAddCarAsync(car, cancellationToken),
                        Gravity = gravity,
                        DrivenAt = oldestLeaderboardRecordTimestamp.Value, // + request.PreferenceNumber
                        ServersideDrivenAt = oldestLeaderboardRecordTimestamp.Value,
                        Title = map.TitlePack,
                        Laps = laps,
                        Time = oldestLeaderboardRecord.Score.TotalMilliseconds,
                        Score = ghost.StuntScore ?? -1,
                        NbRespawns = ghost.Respawns ?? -1,
                        Ghost = new GhostEntity { Data = cleanedGhost, IpsRemoved = true },
                        Restored = true
                    };

                    await db.Records.AddAsync(record, cancellationToken);

                    foreach (var cp in ghost.Checkpoints ?? [])
                    {
                        record.Checkpoints.Add(new CheckpointEntity
                        {
                            Record = record,
                            Time = cp.Time.GetValueOrDefault().TotalMilliseconds,
                            Score = cp.StuntsScore ?? 0,
                            NbRespawns = ghost.Respawns ?? -1, // weird stuff
                            Distance = -1,
                            Speed = -1
                        });
                    }

                    var hasChanges = await db.SaveChangesAsync(cancellationToken) > 0;

                    if (hasChanges)
                    {
                        await outputCache.EvictByTagAsync("title-stats", cancellationToken);

                        // TODO: also loop around the user's zone later
                        await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(map.Id, carName, gravity, laps, "World"), cancellationToken);
                    }

                    if (config.GetValidationWebhookUrl(map.TitlePackId) is string validationWebhookUrl)
                    {
                        using var client = new DiscordWebhookClient(validationWebhookUrl);

                        var envEmote = ValidationWebhookProcessor.GetEnvEmote(map);
                        var carEmote = ValidationWebhookProcessor.GetCarEmote(carName);
                        var mapCarLink = ValidationWebhookProcessor.GetMapCarLink(map, car);
                        var userLink = ValidationWebhookProcessor.GetUserLink(userModel);

                        var dateTag = DateTimeOffset.UtcNow - record.DrivenAt < TimeSpan.FromDays(1)
                            ? TimestampTag.FromDateTimeOffset(record.DrivenAt, TimestampTagStyles.ShortTime)
                            : TimestampTag.FromDateTimeOffset(record.DrivenAt, TimestampTagStyles.ShortDateTime);

                        var messageId = await client.SendMessageAsync($"{envEmote} {mapCarLink} {carEmote} validation by {userLink} has been restored ({dateTag})");

                        await db.ValidationDiscordMessages.AddAsync(new ValidationDiscordMessageEntity
                        {
                            Id = messageId,
                            Record = record,
                        }, cancellationToken);

                        await db.SaveChangesAsync(cancellationToken);

                        logger.LogInformation("Sent validation webhook for map {MapId}, message ID {MessageId}", mapUid, messageId);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error while restoring validation for car {car} on map {mapUid}", car, mapUid);
                }
            }
        }
    }

    public async Task RestoreRecordsAsync(CancellationToken cancellationToken)
    {
        var campaignMaps = await db.Maps
            .Where(x => x.IsCampaignMap && x.Order != null)
            .OrderBy(x => x.Order)
            .ToListAsync(cancellationToken);

        foreach (var map in campaignMaps)
        {
            var mapUid = map.Id;
            var gravity = 0; // TODO should be configurable

            logger.LogInformation("Restoring records for map {mapUid}...", mapUid);

            foreach (var car in envimaniaOptions.Value.Car)
            {
                logger.LogInformation("Restoring records for car {car}...", car);

                try
                {
                    var allRecords = await db.Records
                        .Include(x => x.Map)
                            .ThenInclude(x => x.TitlePack)
                        .Include(x => x.User)
                            .ThenInclude(x => x.Zone)
                        .Include(x => x.Checkpoints.OrderByDescending(x => x.Time).Take(1))
                        .Where(x => x.MapId == mapUid
                            && x.CarId == car
                            && x.Gravity == gravity
                            //&& x.Laps == laps  // there should be a check for Laps == map.Laps but I didn't implment that into MapEntity fuck
                            && x.Checkpoints.Any())
                        .AsNoTracking()
                        .ToListAsync(cancellationToken);

                    var filteredRecords = allRecords
                        .GroupBy(x => x.User.Id)
                        .Select(g => g
                            .OrderBy(x => x.Time)
                            .ThenBy(x => x.DrivenAt)
                            .First())
                        .OrderBy(x => x.Time)
                        .ThenBy(x => x.DrivenAt)
                        .ToList();

                    var oldestRecordDrivenAt = allRecords
                        .OrderBy(x => x.DrivenAt)
                        .FirstOrDefault()?.DrivenAt;
                    var validation = default(RecordEntity);

                    var scoreContext = car;

                    // default car uses a different score context
                    var isDefaultCar = map.IsDefaultCar(car);
                    if (isDefaultCar)
                    {
                        scoreContext = "";
                    }

                    var officialLb = await masterServer.GetMapLeaderBoardAsync("Envimix_Turbo@bigbang1112", mapUid, count: 1000, offset: 0, "World", scoreContext, cancellationToken);

                    var laps = -1;

                    foreach (var lbEntry in officialLb)
                    {
                        // case insensitive check because Nadeo
                        var existingRecord = filteredRecords.FirstOrDefault(x => string.Equals(x.User.Id, lbEntry.Login, StringComparison.OrdinalIgnoreCase));

                        // check if user already has a better or equal record as lbEntry
                        if (existingRecord is not null && existingRecord.Time <= lbEntry.Score.TotalMilliseconds)
                        {
                            continue;
                        }

                        if (string.IsNullOrEmpty(lbEntry.DownloadUrl))
                        {
                            logger.LogWarning("Skipping leaderboard entry for {login} due to missing download URL", lbEntry.Login);
                            continue;
                        }

                        if (!await mapService.IsUnlockedAsync(map, lbEntry.Login, cancellationToken))
                        {
                            logger.LogInformation("Skipping leaderboard entry for {login} on map {mapUid} because the map is not unlocked for them", lbEntry.Login, mapUid);
                            continue;
                        }

                        using var response = await http.GetAsync(lbEntry.DownloadUrl, cancellationToken);

                        if (!response.IsSuccessStatusCode)
                        {
                            logger.LogWarning("Skipping leaderboard entry for {login} due to GET request failure with status code {statusCode}", lbEntry.Login, response.StatusCode);
                            continue;
                        }

                        var lastModified = response.Content.Headers.LastModified;

                        if (lastModified is null)
                        {
                            logger.LogWarning("Skipping leaderboard entry for {login} due to missing Last-Modified header", lbEntry.Login);
                            continue;
                        }

                        var userModel = await userService.GetOrCreateFromLeaderboardEntryAsync(lbEntry, cancellationToken);

                        await using var ms = new MemoryStream(await response.Content.ReadAsByteArrayAsync(cancellationToken));
                        var ghost = await Gbx.ParseNodeAsync<CGameCtnGhost>(ms, cancellationToken: cancellationToken);

                        if (!ValidateGhost(ghost, out var carName, out laps, out var validationFailure))
                        {
                            logger.LogWarning("Invalid ghost for leaderboard entry {login} on map {mapUid}: {reason}", lbEntry.Login, mapUid, validationFailure);
                            continue;
                        }

                        ms.Position = 0;
                        var cleanedGhost = await GbxIpRemover.RemoveSingleIpAsync(ms, cancellationToken);
                        if (cleanedGhost is null)
                        {
                            logger.LogWarning("Ghost for leaderboard entry {login} on map {mapUid} does not contain exactly one IP", lbEntry.Login, mapUid);
                            continue;
                        }

                        if (car != carName)
                        {
                            logger.LogWarning("Car mismatch for leaderboard entry {login} on map {mapUid}: expected {expectedCar}, got {actualCar}", lbEntry.Login, mapUid, car, carName);
                            continue;
                        }

                        // TODO: one more check is not considered: if the user on the official lb is the same as this new record with the same time, should be added

                        var record = new RecordEntity
                        {
                            User = userModel,
                            Map = map,
                            Car = await modService.GetOrAddCarAsync(car, cancellationToken),
                            Gravity = gravity,
                            DrivenAt = lastModified.Value, // + request.PreferenceNumber
                            ServersideDrivenAt = lastModified.Value,
                            Title = map.TitlePack,
                            Laps = laps,
                            Time = lbEntry.Score.TotalMilliseconds,
                            Score = ghost.StuntScore ?? -1,
                            NbRespawns = ghost.Respawns ?? -1,
                            Ghost = new GhostEntity { Data = cleanedGhost, IpsRemoved = true },
                            Restored = true
                        };

                        await db.Records.AddAsync(record, cancellationToken);

                        foreach (var cp in ghost.Checkpoints ?? [])
                        {
                            record.Checkpoints.Add(new CheckpointEntity
                            {
                                Record = record,
                                Time = cp.Time.GetValueOrDefault().TotalMilliseconds,
                                Score = cp.StuntsScore ?? 0,
                                NbRespawns = ghost.Respawns ?? -1, // weird stuff
                                Distance = -1,
                                Speed = -1
                            });
                        }

                        if (!isDefaultCar && map.Laps > 0 && laps == map.Laps && (oldestRecordDrivenAt is null || lastModified < oldestRecordDrivenAt))
                        {
                            oldestRecordDrivenAt = lastModified;
                            validation = record;
                        }

                        if (config.GetRecordWebhookUrl(map.TitlePackId) is string recordWebhookUrl)
                        {
                            using var client = new DiscordWebhookClient(recordWebhookUrl);

                            var envEmote = ValidationWebhookProcessor.GetEnvEmote(map);
                            var carEmote = ValidationWebhookProcessor.GetCarEmote(car);
                            var mapCarLink = ValidationWebhookProcessor.GetMapCarLink(map, car);
                            var recordTimeLink = ValidationWebhookProcessor.GetRecordTimeLink(record);
                            var userLink = ValidationWebhookProcessor.GetUserLink(record.User);

                            var dateTag = DateTimeOffset.UtcNow - record.DrivenAt < TimeSpan.FromDays(1)
                                ? TimestampTag.FromDateTimeOffset(record.DrivenAt, TimestampTagStyles.ShortTime)
                                : TimestampTag.FromDateTimeOffset(record.DrivenAt, TimestampTagStyles.ShortDateTime);

                            await client.SendMessageAsync($"{envEmote} {mapCarLink} {carEmote} record of {recordTimeLink} by {userLink} has been restored ({dateTag})");
                        }
                    }

                    if (laps == -1)
                    {
                        logger.LogInformation("No valid leaderboard records found for car {car} on map {mapUid}", car, mapUid);
                        continue;
                    }

                    if (validation is not null && config.GetValidationWebhookUrl(map.TitlePackId) is string validationWebhookUrl)
                    {
                        using var client = new DiscordWebhookClient(validationWebhookUrl);

                        var envEmote = ValidationWebhookProcessor.GetEnvEmote(map);
                        var carEmote = ValidationWebhookProcessor.GetCarEmote(car);
                        var mapCarLink = ValidationWebhookProcessor.GetMapCarLink(map, car);
                        var userLink = ValidationWebhookProcessor.GetUserLink(validation.User);

                        var dateTag = DateTimeOffset.UtcNow - validation.DrivenAt < TimeSpan.FromDays(1)
                            ? TimestampTag.FromDateTimeOffset(validation.DrivenAt, TimestampTagStyles.Relative)
                            : TimestampTag.FromDateTimeOffset(validation.DrivenAt, TimestampTagStyles.ShortDateTime);

                        var messageId = await client.SendMessageAsync($"{envEmote} {mapCarLink} {carEmote} validation by {userLink} has been restored ({dateTag})");

                        await db.ValidationDiscordMessages.AddAsync(new ValidationDiscordMessageEntity
                        {
                            Id = messageId,
                            Record = validation,
                        }, cancellationToken);
                    }

                    var hasChanges = await db.SaveChangesAsync(cancellationToken) > 0;

                    if (hasChanges)
                    {
                        await outputCache.EvictByTagAsync("title-stats", cancellationToken);
                        await hybridCache.RemoveAsync(CacheHelper.GetMapRecordsKey(map.Id, car, gravity, laps, "World"), cancellationToken);
                    }

                    logger.LogInformation("Restored records for car {car} on map {mapUid}", car, mapUid);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error while restoring records for car {car} on map {mapUid}", car, mapUid);
                }
            }
        }
    }

    public async Task<TotalCombinations> GetTotalCombinationsAsync(string titleId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity(nameof(GetTotalCombinationsAsync));
        activity?.SetTag("titleId", titleId);

        return await hybridCache.GetOrCreateAsync($"TotalCombinations_{titleId}", async token =>
        {
            var mapCount = await db.Maps
                .Where(x => x.TitlePackId == titleId && x.IsCampaignMap && x.Campaign!.Name == "")
                .CountAsync(cancellationToken);

            var environmentEnvimixMapCount = await db.Maps
                .Where(x => x.TitlePackId == titleId && x.IsCampaignMap && x.Campaign!.Name == "")
                .GroupBy(x => x.Collection)
                .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

            var envimixCarCount = envimaniaOptions.Value.Car.Count - 1;

            return new TotalCombinations(EnvimixCount: mapCount * envimixCarCount, DefaultCarCount: mapCount, environmentEnvimixMapCount);
        }, new() { Expiration = TimeSpan.FromDays(1) }, cancellationToken: cancellationToken);
    }

    public async Task<int> GetPossibleEnvimixCombinationsAsync(string titleId, CancellationToken cancellationToken)
    {
        return await hybridCache.GetOrCreateAsync($"PossibleEnvimixCombinations_{titleId}", async token =>
        {
            var mapCount = await db.Maps
                .Where(x => x.TitlePackId == titleId && x.IsCampaignMap)
                .CountAsync(cancellationToken);

            var carCount = envimaniaOptions.Value.Car.Count - 1;

            return mapCount * carCount;
        }, new() { Expiration = TimeSpan.FromHours(1) }, cancellationToken: cancellationToken);
    }

    public async Task<Dictionary<string, Dictionary<string, (int Time, string Login)[]>>> GetGlobalTimeLoginPairsByTitleId(string titleId, CancellationToken cancellationToken)
    {
        var records = await db.Records
            .Include(x => x.Map)
            .Where(x => x.Map.TitlePackId == titleId && x.Map.IsCampaignMap && !x.Removed)
            .GroupBy(x => new { x.UserId, x.MapId, x.CarId, x.Gravity, x.Laps })
            .Select(g => g
                .OrderBy(x => x.Time)
                .ThenBy(x => x.DrivenAt)
                .Select(x => new { x.MapId, x.CarId, x.Gravity, x.Laps, x.Time, x.UserId })
                .First())
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return records.GroupBy(x => x.MapId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(r => (r.CarId, r.Gravity, r.Laps))
                    .ToDictionary(
                        sg => $"{sg.Key.CarId}_{sg.Key.Gravity}_{sg.Key.Laps}",
                        sg => sg
                            .OrderBy(x => x.Time)
                            .SelectMany(x => new (int Time, string Login)[] { (x.Time, x.UserId) })
                            .ToArray()));
    }

    public async Task<Dictionary<string, Dictionary<string, (int Time, string Login)[]>>> GetEnvimixTimeLoginPairsByTitleId(string titleId, CancellationToken cancellationToken)
    {
        var records = await db.Records
            .Include(x => x.Map)
            .Where(x => x.Map.TitlePackId == titleId && x.Map.IsCampaignMap && !x.Removed
                && ((!string.IsNullOrWhiteSpace(x.Map.DefaultCarId) && x.CarId != x.Map.DefaultCarId) ||
                    (string.IsNullOrWhiteSpace(x.Map.DefaultCarId) &&
                        ((x.Map.Collection == "Canyon" && x.CarId != "CanyonCar") ||
                         (x.Map.Collection == "Stadium" && x.CarId != "StadiumCar") ||
                         (x.Map.Collection == "Valley" && x.CarId != "ValleyCar") ||
                         (x.Map.Collection == "Lagoon" && x.CarId != "LagoonCar") ||
                         (x.Map.Collection != "Canyon" &&
                          x.Map.Collection != "Stadium" &&
                          x.Map.Collection != "Valley" &&
                          x.Map.Collection != "Lagoon")))))
            .GroupBy(x => new { x.UserId, x.MapId, x.CarId, x.Gravity, x.Laps })
            .Select(g => g
                .OrderBy(x => x.Time)
                .ThenBy(x => x.DrivenAt)
                .Select(x => new { x.MapId, x.CarId, x.Gravity, x.Laps, x.Time, x.UserId })
                .First())
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return records.GroupBy(x => x.MapId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(r => (r.CarId, r.Gravity, r.Laps))
                    .ToDictionary(
                        sg => $"{sg.Key.CarId}_{sg.Key.Gravity}_{sg.Key.Laps}",
                        sg => sg
                            .OrderBy(x => x.Time)
                            .SelectMany(x => new (int Time, string Login)[] { (x.Time, x.UserId) })
                            .ToArray()));
    }
}
