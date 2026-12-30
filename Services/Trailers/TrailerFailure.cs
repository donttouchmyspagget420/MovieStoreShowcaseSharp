namespace MovieStoreShowcaseSharp.Services.Trailers;

public static class TrailerErrorCodes
{
    public const string ImageAuth = "TRAILER_IMAGE_AUTH";
    public const string ImageQuota = "TRAILER_IMAGE_QUOTA";
    public const string ImageTimeout = "TRAILER_IMAGE_TIMEOUT";
    public const string ImageNetwork = "TRAILER_IMAGE_NETWORK";
    public const string ImageProvider = "TRAILER_IMAGE_PROVIDER";
    public const string ImageResponse = "TRAILER_IMAGE_RESPONSE";
    public const string RenderFailed = "TRAILER_RENDER_FAILED";
    public const string EncodeFailed = "TRAILER_ENCODE_FAILED";
    public const string CacheError = "TRAILER_CACHE_ERROR";
    public const string ExportFailed = "EXPORT_FAILED";
    public const string LocaleNotFound = "LOCALE_NOT_FOUND";
    public const string UnknownError = "UNKNOWN_ERROR";
}

public sealed class TrailerFailureException : Exception
{
    private TrailerFailureException(
        string code,
        string message,
        string action,
        int httpStatus,
        int? upstreamStatus,
        string? providerCode,
        string? providerMessage,
        Exception? innerException)
        : base(message, innerException)
    {
        Code = code;
        Action = action;
        HttpStatus = httpStatus;
        UpstreamStatus = upstreamStatus;
        ProviderCode = providerCode;
        ProviderMessage = providerMessage;
    }

    public string Code { get; }
    public string Action { get; }
    public int HttpStatus { get; }
    public int? UpstreamStatus { get; }
    public string? ProviderCode { get; }
    public string? ProviderMessage { get; }

    public static TrailerFailureException Create(
        string code,
        Exception? innerException = null,
        int? upstreamStatus = null,
        string? providerCode = null,
        string? providerMessage = null)
    {
        var (httpStatus, message, action) = Describe(code);
        return new TrailerFailureException(code, message, action, httpStatus, upstreamStatus, providerCode, providerMessage, innerException);
    }

    public static (int HttpStatus, string Message, string Action) Describe(string code) => code switch
    {
        TrailerErrorCodes.ImageAuth => (502,
            "Cloudflare Workers AI rejected the configured account ID or API token.",
            "Check CLOUDFLARE_ACCOUNT_ID and CLOUDFLARE_API_TOKEN (or TrailerImage:CloudflareAccountId and TrailerImage:CloudflareApiToken), then restart the app."),
        TrailerErrorCodes.ImageQuota => (502,
            "Cloudflare Workers AI rejected the request because a rate limit or quota was reached.",
            "Wait for the quota to reset or check the Workers AI usage limits and billing for the account, then try again."),
        TrailerErrorCodes.ImageTimeout => (504,
            "The request to Cloudflare Workers AI timed out.",
            "Try again in a moment. If it keeps failing, check Cloudflare service status and the server's network connection."),
        TrailerErrorCodes.ImageNetwork => (502,
            "The server could not reach Cloudflare Workers AI.",
            "Check the server's outbound internet access, DNS, proxy, or firewall settings, then try again."),
        TrailerErrorCodes.ImageProvider => (502,
            "Cloudflare Workers AI could not generate a trailer image.",
            "Check the provider details, verify the configured Workers AI model and account permissions, then try again."),
        TrailerErrorCodes.ImageResponse => (502,
            "Cloudflare Workers AI returned an image response that could not be used.",
            "Try again. If it keeps failing, check the configured Workers AI model and Cloudflare service status."),
        TrailerErrorCodes.RenderFailed => (500,
            "The trailer could not be rendered on the server.",
            "Try again. If it keeps failing, check the server logs and make sure the trailer fonts and assets are present."),
        TrailerErrorCodes.EncodeFailed => (500,
            "The trailer video could not be encoded.",
            "Try again. If it keeps failing, verify that ffmpeg is installed or bundled and that the server has enough CPU, memory, and disk space."),
        TrailerErrorCodes.CacheError => (500,
            "The trailer cache could not be read or written.",
            "Check that the trailer cache directory is writable and has free disk space, or clear the cache and try again."),
        TrailerErrorCodes.ExportFailed => (500,
            "The ZIP export could not be created.",
            "Try again. If it keeps failing, check the server logs and make sure the server has enough memory and disk space."),
        TrailerErrorCodes.LocaleNotFound => (404,
            "The requested language is not available.",
            "Choose a supported language or refresh the page, then try again."),
        _ => (500,
            "The request could not be completed.",
            "Try again. If it keeps failing, check the server logs.")
    };
}
