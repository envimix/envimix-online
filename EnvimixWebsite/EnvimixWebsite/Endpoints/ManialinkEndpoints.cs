using EnvimixWebsite.Services;
using System.Text;
using System.Xml;

namespace EnvimixWebsite.Endpoints;

/// <summary>
/// Serves the <c>:envimix</c> manialink to the ManiaPlanet game client on the index page.
/// Without query parameters it returns a basic manialink page, with <c>?view={replayId}</c> it returns a maniacode that views the replay.
/// </summary>
internal static class ManialinkEndpoints
{
    private const string ContentType = "application/xml; charset=utf-8";

    private static readonly XmlWriterSettings writerSettings = new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        Indent = true,
        OmitXmlDeclaration = false
    };

    public static void Map(WebApplication app)
    {
        app.MapWhen(IsManialinkRequest, static branch => branch.Run(HandleAsync));
    }

    private static bool IsManialinkRequest(HttpContext context)
    {
        return (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
            && context.Request.Path.Value is null or "" or "/"
            && ManiaPlanetUserAgent.TryParse(context.Request, out _);
    }

    private static async Task HandleAsync(HttpContext context)
    {
        var request = context.Request;
        var websiteRoot = $"{request.Scheme}://{request.Host}{request.PathBase}";

        byte[] content;

        if (request.Query.TryGetValue("view", out var view))
        {
            content = await CreateViewReplayResponseAsync(context, view.ToString(), websiteRoot);
        }
        else
        {
            content = CreateManialinkPage(websiteRoot, request.Host.Value ?? "");
        }

        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = ContentType;
        context.Response.ContentLength = content.Length;
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers.Vary = "User-Agent";

        if (!HttpMethods.IsHead(request.Method))
        {
            await context.Response.Body.WriteAsync(content, context.RequestAborted);
        }
    }

    private static async Task<byte[]> CreateViewReplayResponseAsync(HttpContext context, string view, string websiteRoot)
    {
        if (!Guid.TryParse(view, out var replayId))
        {
            return CreateMessageManiaCode("Invalid replay identifier.");
        }

        var envimixService = context.RequestServices.GetRequiredService<IEnvimixService>();
        var fileName = await envimixService.GetReplayFileNameAsync(replayId, context.RequestAborted);

        if (fileName is null)
        {
            return CreateMessageManiaCode("Replay not found.");
        }

        return CreateViewReplayManiaCode(GetReplayName(fileName), $"{websiteRoot}/replays/{replayId}/download");
    }

    /// <summary>
    /// Strips the extension from the download file name, as the game appends <c>.Replay.Gbx</c> to the name itself.
    /// </summary>
    private static string GetReplayName(string fileName)
    {
        const string extension = ".Replay.Gbx";

        return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? fileName[..^extension.Length]
            : Path.GetFileNameWithoutExtension(fileName);
    }

    private static byte[] CreateManialinkPage(string websiteRoot, string host)
    {
        return Write(writer =>
        {
            writer.WriteStartElement("manialink");
            writer.WriteAttributeString("version", "3");
            writer.WriteAttributeString("name", "Envimix");

            writer.WriteStartElement("frame");
            writer.WriteAttributeString("pos", "0 0");

            WriteLabel(writer, pos: "0 20", textSize: "10", text: "$fffENVIMIX");
            WriteLabel(writer, pos: "0 5", textSize: "3", text: "Same maps, different cars.");

            writer.WriteStartElement("label");
            writer.WriteAttributeString("pos", "0 -10");
            writer.WriteAttributeString("halign", "center");
            writer.WriteAttributeString("valign", "center");
            writer.WriteAttributeString("textsize", "2");
            writer.WriteAttributeString("text", $"$09f$u{host}");
            writer.WriteAttributeString("url", websiteRoot);
            writer.WriteEndElement();

            writer.WriteEndElement(); // frame
            writer.WriteEndElement(); // manialink
        });
    }

    private static void WriteLabel(XmlWriter writer, string pos, string textSize, string text)
    {
        writer.WriteStartElement("label");
        writer.WriteAttributeString("pos", pos);
        writer.WriteAttributeString("halign", "center");
        writer.WriteAttributeString("valign", "center");
        writer.WriteAttributeString("textsize", textSize);
        writer.WriteAttributeString("text", text);
        writer.WriteEndElement();
    }

    private static byte[] CreateViewReplayManiaCode(string name, string replayUrl)
    {
        return Write(writer =>
        {
            writer.WriteStartElement("maniacode");
            writer.WriteAttributeString("noconfirmation", "1");

            writer.WriteStartElement("view_replay");
            // Name is shown to the player and is also the file name (.Replay.Gbx is appended)
            writer.WriteElementString("name", name);
            writer.WriteElementString("url", replayUrl);
            writer.WriteEndElement(); // view_replay

            writer.WriteEndElement(); // maniacode
        });
    }

    private static byte[] CreateMessageManiaCode(string message)
    {
        return Write(writer =>
        {
            writer.WriteStartElement("maniacode");

            writer.WriteStartElement("show_message");
            writer.WriteElementString("message", message);
            writer.WriteEndElement(); // show_message

            writer.WriteEndElement(); // maniacode
        });
    }

    private static byte[] Write(Action<XmlWriter> write)
    {
        using var stream = new MemoryStream();

        using (var writer = XmlWriter.Create(stream, writerSettings))
        {
            writer.WriteStartDocument();
            write(writer);
            writer.WriteEndDocument();
        }

        return stream.ToArray();
    }
}
