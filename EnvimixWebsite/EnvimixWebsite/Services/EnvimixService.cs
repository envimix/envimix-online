using Microsoft.AspNetCore.Authentication;

namespace EnvimixWebsite.Services;

public interface IEnvimixService
{
    Task RegisterServerAsync(string serverLogin, CancellationToken cancellationToken = default);
    Task RegisterTitleAsync(string titleId, CancellationToken cancellationToken = default);
    Task DeleteServerAsync(string serverLogin, CancellationToken cancellationToken = default);
    Task WipeServerAsync(string serverLogin, CancellationToken cancellationToken = default);
    Task DeleteServerRecordsAsync(string serverLogin, CancellationToken cancellationToken = default);
    Task DeleteServerRatingsAsync(string serverLogin, CancellationToken cancellationToken = default);
    Task<string> GenerateControllerCodeAsync(string serverLogin, CancellationToken cancellationToken = default);
    Task BanServerAsync(string serverLogin, string reason, CancellationToken cancellationToken = default);
    Task UnbanServerAsync(string serverLogin, CancellationToken cancellationToken = default);
    Task RemoveRecordAsync(string mapUid, string login, string carId, int gravity, int laps, int time, CancellationToken cancellationToken = default);
    Task RevertRecordAsync(string mapUid, string login, string carId, int gravity, int laps, int time, CancellationToken cancellationToken = default);
    Task SetRecordDrivenAtAsync(string mapUid, string login, string carId, int gravity, int laps, int time, DateTimeOffset drivenAt, CancellationToken cancellationToken = default);
    Task RemoveUserRecordsAsync(string login, CancellationToken cancellationToken = default);
    Task SetUnreleasedAccessAsync(string login, bool enabled, CancellationToken cancellationToken = default);
    Task<HashSet<string>> GetRegisteredServersAsync(IEnumerable<string> serverLogins, CancellationToken cancellationToken = default);
    Task<EnvimaniaServerSummary[]> GetServersAsync(CancellationToken cancellationToken = default);
    Task<EnvimaniaServerInfo?> GetServerAsync(string serverLogin, int page = 1, int pageSize = 10, bool withPlayersOnly = false, CancellationToken cancellationToken = default);
    Task<EnvimaniaSessionInfo?> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task RestoreSessionRecordAsync(Guid sessionId, Stream replay, string fileName, DateTimeOffset lastModified, DateTimeOffset? drivenAtOverride, int gravity, CancellationToken cancellationToken = default);
    Task ImportHistoricRecordReplayAsync(string mapUid, Stream replay, string fileName, DateTimeOffset drivenAt, int gravity, CancellationToken cancellationToken = default);
    Task AddHistoricRecordAsync(string mapUid, string login, string carId, int gravity, int? laps, int time, DateTimeOffset drivenAt, CancellationToken cancellationToken = default);
    Task<PlayerInfo?> GetUserAsync(string userLogin, CancellationToken cancellationToken = default);
    Task<RecordInfo?> GetRecordAsync(string mapUid, string car, string userLogin, int time, CancellationToken cancellationToken = default);
    Task<CarInfo?> GetCarAsync(string carId, CancellationToken cancellationToken = default);
    Task<TitleSummaryInfo[]> GetTitlesAsync(CancellationToken cancellationToken = default);
    Task<TitleDetailsInfo?> GetTitleAsync(string titleId, CancellationToken cancellationToken = default);
    Task<TitleCampaignInfo?> GetCampaignAsync(string titleId, string? campaignName, CancellationToken cancellationToken = default);
    Task SetCampaignDisplayNameAsync(string titleId, string? campaignName, string? displayName, CancellationToken cancellationToken = default);
    Task<FileDownload?> GetTitleValidationsCsvAsync(string titleId, CancellationToken cancellationToken = default);
    Task<FileDownload?> GetCampaignValidationsCsvAsync(string titleId, string? campaignName, CancellationToken cancellationToken = default);
    Task<MapDetailsInfo?> GetMapAsync(string mapUid, CancellationToken cancellationToken = default);
    Task<MapRecordsPage?> GetMapRecordsAsync(string mapUid, string? car = null, int page = 1, int pageSize = 20, bool showAll = false, bool worldRecordHistory = false, CancellationToken cancellationToken = default);
    Task<FileDownload?> GetGhostAsync(Guid ghostId, CancellationToken cancellationToken = default);
    string GetGhostDownloadUrl(Guid ghostId);
    Task<FileDownload?> GetReplayAsync(Guid replayId, CancellationToken cancellationToken = default);
    Task<string?> GetReplayFileNameAsync(Guid replayId, CancellationToken cancellationToken = default);
    string GetReplayDownloadUrl(Guid replayId);
    string GetReplayViewUrl(Guid replayId);
}

public sealed class EnvimixService(
    HttpClient httpClient,
    IConfiguration config,
    IHttpContextAccessor httpContextAccessor,
    ILogger<EnvimixService> logger) : IEnvimixService
{
    public async Task RegisterServerAsync(string serverLogin, CancellationToken cancellationToken = default)
    {
        var httpContext = httpContextAccessor.HttpContext;
        var accessToken = httpContext is null ? null : await httpContext.GetTokenAsync("access_token");
        if (string.IsNullOrEmpty(accessToken))
        {
            logger.LogWarning("No access token available while registering server {ServerLogin}", serverLogin);
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{config["EnvimixApi"]}/envimania/register")
        {
            Content = JsonContent.Create(new { ServerLogin = serverLogin })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.UnprocessableEntity)
        {
            logger.LogWarning("Failed to register server {ServerLogin}. Status: {StatusCode}", serverLogin, response.StatusCode);
        }
    }

    public async Task RegisterTitleAsync(string titleId, CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{config["EnvimixApi"]}/titles/register")
        {
            Content = JsonContent.Create(new { TitleId = titleId })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteServerAsync(string serverLogin, CancellationToken cancellationToken = default)
        => await SendServerCommandAsync(HttpMethod.Delete, serverLogin, null, cancellationToken);

    public async Task WipeServerAsync(string serverLogin, CancellationToken cancellationToken = default)
        => await SendServerCommandAsync(HttpMethod.Delete, serverLogin, "wipe", cancellationToken);

    public async Task DeleteServerRecordsAsync(string serverLogin, CancellationToken cancellationToken = default)
        => await SendServerCommandAsync(HttpMethod.Delete, serverLogin, "records", cancellationToken);

    public async Task DeleteServerRatingsAsync(string serverLogin, CancellationToken cancellationToken = default)
        => await SendServerCommandAsync(HttpMethod.Delete, serverLogin, "ratings", cancellationToken);

    public async Task<string> GenerateControllerCodeAsync(string serverLogin, CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config["EnvimixApi"]}/envimania/servers/{Uri.EscapeDataString(serverLogin)}/controller-code");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var controllerCode = await response.Content.ReadFromJsonAsync<EnvimaniaControllerCodeResponse>(cancellationToken);
        return controllerCode?.ControllerCode ?? throw new InvalidOperationException("Controller-code response was empty.");
    }

    public async Task BanServerAsync(
        string serverLogin,
        string reason,
        CancellationToken cancellationToken = default)
        => await SendServerCommandAsync(HttpMethod.Post, serverLogin, "ban", cancellationToken, new { Reason = reason });

    public async Task UnbanServerAsync(string serverLogin, CancellationToken cancellationToken = default)
        => await SendServerCommandAsync(HttpMethod.Post, serverLogin, "unban", cancellationToken);

    public async Task RemoveRecordAsync(
        string mapUid,
        string login,
        string carId,
        int gravity,
        int laps,
        int time,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config["EnvimixApi"]}/envimania/record/remove")
        {
            Content = JsonContent.Create(new { MapUid = mapUid, Login = login, CarId = carId, Gravity = gravity, Laps = laps, Time = time })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task RevertRecordAsync(
        string mapUid,
        string login,
        string carId,
        int gravity,
        int laps,
        int time,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config["EnvimixApi"]}/envimania/record/revert")
        {
            Content = JsonContent.Create(new { MapUid = mapUid, Login = login, CarId = carId, Gravity = gravity, Laps = laps, Time = time })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task SetRecordDrivenAtAsync(
        string mapUid,
        string login,
        string carId,
        int gravity,
        int laps,
        int time,
        DateTimeOffset drivenAt,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config["EnvimixApi"]}/envimania/record/driven-at")
        {
            Content = JsonContent.Create(new { MapUid = mapUid, Login = login, CarId = carId, Gravity = gravity, Laps = laps, Time = time, DrivenAt = drivenAt })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task SetUnreleasedAccessAsync(string login, bool enabled, CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config["EnvimixApi"]}/players/{Uri.EscapeDataString(login)}/unreleased-access")
        {
            Content = JsonContent.Create(new { Enabled = enabled })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task SetCampaignDisplayNameAsync(string titleId, string? campaignName, string? displayName, CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config["EnvimixApi"]}/titles/{Uri.EscapeDataString(titleId)}/campaigns/display-name")
        {
            Content = JsonContent.Create(new { Name = campaignName ?? "", DisplayName = displayName })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task RemoveUserRecordsAsync(string login, CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{config["EnvimixApi"]}/envimania/records/remove-user")
        {
            Content = JsonContent.Create(new { Login = login })
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task SendServerCommandAsync(
        HttpMethod method,
        string serverLogin,
        string? action,
        CancellationToken cancellationToken,
        object? content = null)
    {
        var accessToken = await GetAccessTokenAsync();
        var actionPath = string.IsNullOrEmpty(action) ? "" : $"/{action}";

        using var request = new HttpRequestMessage(method,
            $"{config["EnvimixApi"]}/envimania/servers/{Uri.EscapeDataString(serverLogin)}{actionPath}");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        if (content is not null)
        {
            request.Content = JsonContent.Create(content);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }
    }

    public async Task<HashSet<string>> GetRegisteredServersAsync(
        IEnumerable<string> serverLogins,
        CancellationToken cancellationToken = default)
    {
        var query = string.Join("&", serverLogins.Select(x => $"serverLogin={Uri.EscapeDataString(x)}"));
        if (string.IsNullOrEmpty(query))
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }

        var registered = await httpClient.GetFromJsonAsync<string[]>(
            $"{config["EnvimixApi"]}/envimania/registered?{query}",
            cancellationToken) ?? [];

        return new HashSet<string>(registered, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<EnvimaniaServerSummary[]> GetServersAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{config["EnvimixApi"]}/envimania/servers");
        var accessToken = await GetAccessTokenAsync(required: false);
        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EnvimaniaServerSummary[]>(cancellationToken) ?? [];
    }

    public async Task<EnvimaniaServerInfo?> GetServerAsync(
        string serverLogin,
        int page = 1,
        int pageSize = 10,
        bool withPlayersOnly = false,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{config["EnvimixApi"]}/envimania/servers/{Uri.EscapeDataString(serverLogin)}?page={page}&pageSize={pageSize}&withPlayersOnly={withPlayersOnly}");
        var accessToken = await GetAccessTokenAsync(required: false);
        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EnvimaniaServerInfo>(cancellationToken);
    }

    public async Task<EnvimaniaSessionInfo?> GetSessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{config["EnvimixApi"]}/envimania/sessions/{sessionId}");
        var accessToken = await GetAccessTokenAsync(required: false);
        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EnvimaniaSessionInfo>(cancellationToken);
    }

    public async Task RestoreSessionRecordAsync(
        Guid sessionId,
        Stream replay,
        string fileName,
        DateTimeOffset lastModified,
        DateTimeOffset? drivenAtOverride,
        int gravity,
        CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(replay), "replay", fileName);
        content.Add(new StringContent(gravity.ToString(System.Globalization.CultureInfo.InvariantCulture)), "gravity");
        content.Add(new StringContent(lastModified.ToString("O")), "lastModified");
        if (drivenAtOverride is DateTimeOffset drivenAt)
        {
            content.Add(new StringContent(drivenAt.ToString("O")), "drivenAt");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{config["EnvimixApi"]}/envimania/sessions/{sessionId}/restore-record")
        {
            Content = content
        };
        await SendAdminRequestAsync(request, "Upload", cancellationToken);
    }

    public async Task ImportHistoricRecordReplayAsync(
        string mapUid,
        Stream replay,
        string fileName,
        DateTimeOffset drivenAt,
        int gravity,
        CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(replay), "replay", fileName);
        content.Add(new StringContent(gravity.ToString(System.Globalization.CultureInfo.InvariantCulture)), "gravity");
        content.Add(new StringContent(drivenAt.ToString("O")), "drivenAt");

        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{config["EnvimixApi"]}/maps/{Uri.EscapeDataString(mapUid)}/historic-records/replay")
        {
            Content = content
        };
        await SendAdminRequestAsync(request, "Upload", cancellationToken);
    }

    public async Task AddHistoricRecordAsync(
        string mapUid,
        string login,
        string carId,
        int gravity,
        int? laps,
        int time,
        DateTimeOffset drivenAt,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{config["EnvimixApi"]}/maps/{Uri.EscapeDataString(mapUid)}/historic-records")
        {
            Content = JsonContent.Create(new { Login = login, CarId = carId, Gravity = gravity, Laps = laps, Time = time, DrivenAt = drivenAt })
        };
        await SendAdminRequestAsync(request, "Adding the record", cancellationToken);
    }

    /// <summary>
    /// Sends an admin request, throwing with the API's message when it rejects the request as invalid.
    /// </summary>
    private async Task SendAdminRequestAsync(HttpRequestMessage request, string action, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync());

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(response.StatusCode == System.Net.HttpStatusCode.BadRequest
                ? await ReadErrorMessageAsync(response, cancellationToken)
                : $"{action} failed ({(int)response.StatusCode}).");
        }
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var message = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            // the API sends messages as JSON strings
            return System.Text.Json.JsonSerializer.Deserialize<string>(message) ?? message;
        }
        catch (System.Text.Json.JsonException)
        {
            return message;
        }
    }

    public Task<PlayerInfo?> GetUserAsync(
        string userLogin,
        CancellationToken cancellationToken = default)
        => GetDetailAsync<PlayerInfo>($"players/{Uri.EscapeDataString(userLogin)}", cancellationToken, includeAccessToken: true);

    public Task<RecordInfo?> GetRecordAsync(
        string mapUid,
        string car,
        string userLogin,
        int time,
        CancellationToken cancellationToken = default)
        => GetDetailAsync<RecordInfo>(
            $"records/{Uri.EscapeDataString(mapUid)}/{Uri.EscapeDataString(car)}/{Uri.EscapeDataString(userLogin)}/{time}",
            cancellationToken,
            includeAccessToken: true);

    public Task<CarInfo?> GetCarAsync(
        string carId,
        CancellationToken cancellationToken = default)
        => GetDetailAsync<CarInfo>($"cars/{Uri.EscapeDataString(carId)}", cancellationToken, includeAccessToken: true);

    public async Task<TitleSummaryInfo[]> GetTitlesAsync(CancellationToken cancellationToken = default)
        => await httpClient.GetFromJsonAsync<TitleSummaryInfo[]>(
            $"{config["EnvimixApi"]}/titles",
            cancellationToken) ?? [];

    public Task<TitleDetailsInfo?> GetTitleAsync(
        string titleId,
        CancellationToken cancellationToken = default)
        => GetDetailAsync<TitleDetailsInfo>($"titles/{Uri.EscapeDataString(titleId)}", cancellationToken, includeAccessToken: true);

    public Task<TitleCampaignInfo?> GetCampaignAsync(
        string titleId,
        string? campaignName,
        CancellationToken cancellationToken = default)
        => GetDetailAsync<TitleCampaignInfo>(
            string.IsNullOrEmpty(campaignName)
                ? $"titles/{Uri.EscapeDataString(titleId)}/campaign"
                : $"titles/{Uri.EscapeDataString(titleId)}/campaigns/{Uri.EscapeDataString(campaignName)}",
            cancellationToken,
            includeAccessToken: true);

    public async Task<MapDetailsInfo?> GetMapAsync(
        string mapUid,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{config["EnvimixApi"]}/maps/{Uri.EscapeDataString(mapUid)}");
        var accessToken = await GetAccessTokenAsync(required: false);
        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MapDetailsInfo>(cancellationToken);
    }

    public Task<MapRecordsPage?> GetMapRecordsAsync(
        string mapUid,
        string? car = null,
        int page = 1,
        int pageSize = 20,
        bool showAll = false,
        bool worldRecordHistory = false,
        CancellationToken cancellationToken = default)
    {
        var carQuery = string.IsNullOrWhiteSpace(car)
            ? ""
            : $"&car={Uri.EscapeDataString(car)}";
        var historyQuery = worldRecordHistory ? "&worldRecordHistory=true" : "";

        return GetDetailAsync<MapRecordsPage>(
            $"maps/{Uri.EscapeDataString(mapUid)}/records?page={page}&pageSize={pageSize}&showAll={showAll}{historyQuery}{carQuery}",
            cancellationToken,
            includeAccessToken: true);
    }

    public Task<FileDownload?> GetGhostAsync(Guid ghostId, CancellationToken cancellationToken = default)
        => GetFileAsync($"ghosts/{ghostId}/download", $"{ghostId}.Ghost.Gbx", cancellationToken);

    public string GetGhostDownloadUrl(Guid ghostId)
        => $"/ghosts/{ghostId}/download";

    public Task<FileDownload?> GetReplayAsync(Guid replayId, CancellationToken cancellationToken = default)
        => GetFileAsync($"replays/{replayId}/download", $"{replayId}.Replay.Gbx", cancellationToken);

    public Task<string?> GetReplayFileNameAsync(Guid replayId, CancellationToken cancellationToken = default)
        => GetFileNameAsync($"replays/{replayId}/download", $"{replayId}.Replay.Gbx", cancellationToken);

    public string GetReplayDownloadUrl(Guid replayId)
        => $"/replays/{replayId}/download";

    public string GetReplayViewUrl(Guid replayId)
        => $"/replays/{replayId}/view";

    public Task<FileDownload?> GetTitleValidationsCsvAsync(string titleId, CancellationToken cancellationToken = default)
        => GetFileAsync(
            $"titles/{Uri.EscapeDataString(titleId)}/validations/csv",
            "validations.csv",
            cancellationToken,
            includeAccessToken: true);

    public Task<FileDownload?> GetCampaignValidationsCsvAsync(string titleId, string? campaignName, CancellationToken cancellationToken = default)
        => GetFileAsync(
            string.IsNullOrEmpty(campaignName)
                ? $"titles/{Uri.EscapeDataString(titleId)}/campaign/validations/csv"
                : $"titles/{Uri.EscapeDataString(titleId)}/campaigns/{Uri.EscapeDataString(campaignName)}/validations/csv",
            "validations.csv",
            cancellationToken,
            includeAccessToken: true);

    private async Task<FileDownload?> GetFileAsync(
        string path,
        string defaultFileName,
        CancellationToken cancellationToken,
        bool includeAccessToken = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{config["EnvimixApi"]}/{path}");
        if (includeAccessToken)
        {
            var accessToken = await GetAccessTokenAsync(required: false);
            if (!string.IsNullOrEmpty(accessToken))
            {
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            }
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var fileName = GetFileName(response, defaultFileName);
        var data = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return new FileDownload(data, fileName);
    }

    /// <summary>
    /// Resolves the file name the same way as <see cref="GetFileAsync"/>, reading only the response headers without downloading the content.
    /// </summary>
    private async Task<string?> GetFileNameAsync(
        string path,
        string defaultFileName,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{config["EnvimixApi"]}/{path}");
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return GetFileName(response, defaultFileName);
    }

    private static string GetFileName(HttpResponseMessage response, string defaultFileName)
    {
        var contentDisposition = response.Content.Headers.ContentDisposition;
        return contentDisposition?.FileNameStar ?? contentDisposition?.FileName?.Trim('"') ?? defaultFileName;
    }

    private async Task<T?> GetDetailAsync<T>(
        string path,
        CancellationToken cancellationToken,
        bool includeAccessToken = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{config["EnvimixApi"]}/{path}");
        if (includeAccessToken)
        {
            var accessToken = await GetAccessTokenAsync(required: false);
            if (!string.IsNullOrEmpty(accessToken))
            {
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            }
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return default;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    private async Task<string?> GetAccessTokenAsync(bool required = true)
    {
        var httpContext = httpContextAccessor.HttpContext;
        var accessToken = httpContext is null ? null : await httpContext.GetTokenAsync("access_token");
        if (required && string.IsNullOrEmpty(accessToken))
        {
            throw new InvalidOperationException("No access token available for server management.");
        }

        return accessToken;
    }
}

public sealed record EnvimaniaServerSummary(
    string ServerLogin,
    string? ServerName,
    int SessionCount,
    string? RegisteredByLogin,
    string? RegisteredByNickname,
    DateTimeOffset? LastSeenAt,
    bool IsHidden,
    bool IsBanned);

public sealed record FileDownload(byte[] Data, string FileName);

public sealed record EnvimaniaServerInfo(
    string ServerLogin,
    string? ServerName,
    int SessionCount,
    int MatchingSessionCount,
    int Page,
    int PageSize,
    DateTimeOffset RegisteredAt,
    string? RegisteredByLogin,
    string? RegisteredByNickname,
    DateTimeOffset? LastSeenAt,
    EnvimaniaServerSession[] RecentSessions,
    bool IsHidden,
    bool IsBanned,
    bool CanDelete,
    bool CanAdminister,
    bool HasControllerCode);

public sealed record EnvimaniaControllerCodeResponse(string ControllerCode);

public sealed record EnvimaniaServerSession(
    Guid Id,
    string MapUid,
    string MapName,
    string? ServerModeName,
    string? TitleId,
    string? TitleDisplayName,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    bool FinishedGracefully,
    int PlayerCount);

public sealed record EnvimaniaSessionInfo(
    Guid Id,
    string ServerLogin,
    string? ServerName,
    string? ServerModeName,
    string? TitleId,
    string? TitleDisplayName,
    string MapUid,
    string MapName,
    int MapLaps,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    bool FinishedGracefully,
    bool CanAdminister,
    Guid? ReplayId,
    EnvimaniaSessionRecord[] Records);

public sealed record EnvimaniaSessionRecord(
    string UserLogin,
    string? Nickname,
    string Car,
    int Gravity,
    int Laps,
    int Time,
    int Score,
    int NbRespawns,
    DateTimeOffset DrivenAt,
    bool Removed,
    Guid? GhostId,
    Guid? ReplayId,
    Guid? ValidationReplayId);

public sealed record PlayerInfo(
    string Login,
    string? Nickname,
    string? Zone,
    int RecordCount,
    RecordInfo[] RecentRecords,
    bool? CanAccessUnreleased = null,
    CampaignMedalPoints? OpreaxMedalPoints = null);

public sealed record CampaignMedalPoints(int Points, int MaxPoints);

public sealed record CarInfo(
    string Id,
    int RecordCount,
    int PlayerCount,
    RecordInfo[] RecentRecords);

public sealed record TitleSummaryInfo(string Id, string? DisplayName);

public sealed record TitleDetailsInfo(
    string Id,
    string? DisplayName,
    string? Version,
    DateTimeOffset? ReleasedAt,
    bool Downloadable,
    int MapCount,
    int RecordCount,
    int PlayerCount,
    int SessionCount,
    TitleCampaignSummaryInfo[] Campaigns);

/// <summary>
/// A campaign of a title. <paramref name="Name"/> is empty for the title's main (unnamed) campaign.
/// </summary>
public sealed record TitleCampaignSummaryInfo(
    string Name,
    string? DisplayName,
    int? Order,
    int MapCount,
    DateTimeOffset? ReleasedAt,
    bool IsUnreleased);

/// <summary>
/// A campaign of a title with its maps. <paramref name="Name"/> is empty for the title's main (unnamed) campaign.
/// </summary>
public sealed record TitleCampaignInfo(
    string TitleId,
    string? TitleDisplayName,
    string Name,
    string? DisplayName,
    DateTimeOffset? ReleasedAt,
    bool IsUnreleased,
    TitleMapInfo[] Maps);

public sealed record TitleMapInfo(
    string Uid,
    string Name,
    string Collection,
    int? Order,
    string? DefaultCar,
    int? UnlockMedalPoints,
    bool HasSecret = false,
    bool SecretReward = false);

public sealed record RecordInfo(
    string UserLogin,
    string? Nickname,
    string MapUid,
    string MapName,
    int MapLaps,
    string Car,
    int Gravity,
    int Laps,
    int Time,
    int Score,
    int NbRespawns,
    DateTimeOffset DrivenAt,
    Guid? SessionId,
    string? ServerLogin,
    string? ServerName,
    string? TitleId,
    string? TitleDisplayName,
    Guid? GhostId,
    Guid? ValidationGhostId,
    Guid? ReplayId,
    Guid? ValidationReplayId,
    int? Rank,
    bool Removed)
{
    public RecordCheckpointInfo[]? Checkpoints { get; init; }
}

public sealed record RecordCheckpointInfo(
    int Time,
    int Score,
    int NbRespawns,
    float Distance,
    float Speed);

public sealed record MapDetailsInfo(
    string Name,
    string Uid,
    string Collection,
    string? AuthorLogin,
    string? AuthorNickname,
    int Laps,
    int AuthorTime,
    int GoldTime,
    int SilverTime,
    int BronzeTime,
    string? DefaultCar,
    int? DuckTime,
    int? STMTime,
    MapTitleInfo? TitlePack,
    int? UnlockMedalPoints = null,
    bool HasSecret = false,
    bool SecretReward = false,
    MapCampaignInfo? Campaign = null);

public sealed record MapTitleInfo(
    string Id,
    string? DisplayName);

/// <summary>
/// Campaign of a map. <paramref name="Name"/> is empty for the title's main (unnamed) campaign.
/// </summary>
public sealed record MapCampaignInfo(string Name, string? DisplayName = null);

public sealed record MapRecordsPage(
    MapRecordCarInfo[] Cars,
    string? Car,
    int Page,
    int PageSize,
    int TotalCount,
    bool ShowAll,
    bool WorldRecordHistory,
    RecordInfo[] Records);

public sealed record MapRecordCarInfo(
    string Id,
    int RecordCount,
    string? ValidatorLogin,
    string? ValidatorNickname);
