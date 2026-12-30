using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

public sealed class TrailerImageSet : IDisposable
{
    public static TrailerImageSet Empty => new(Array.Empty<SKImage?>());

    public TrailerImageSet(IReadOnlyList<SKImage?> images)
    {
        Images = images;
    }

    public IReadOnlyList<SKImage?> Images { get; }

    public void Dispose()
    {
        foreach (var image in Images) image?.Dispose();
    }
}

public sealed class TrailerImageService : IDisposable
{
    private const string DefaultModel = "@cf/black-forest-labs/flux-2-klein-4b";
    private const string DefaultBaseUrl = "https://api.cloudflare.com/client/v4";
    private const int DefaultWidth = 1280;
    private const int DefaultHeight = 720;
    private const int MaxAttempts = 3;

    private readonly HttpClient _http;
    private readonly ILogger<TrailerImageService> _logger;
    private readonly string _imagesDirectory;
    private readonly string? _accountId;
    private readonly string? _apiToken;
    private readonly string _model;
    private readonly string _baseUrl;
    private readonly int _width;
    private readonly int _height;
    private readonly object _gatesSync = new();
    private readonly Dictionary<string, GateEntry> _gates = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _requestSlots = new(3, 3);

    public TrailerImageService(IConfiguration configuration, IHostEnvironment environment, ILogger<TrailerImageService> logger)
    {
        _logger = logger;
        _accountId = FirstNonEmpty(
            configuration["TrailerImage:CloudflareAccountId"],
            configuration["Cloudflare:AccountId"],
            Environment.GetEnvironmentVariable("CLOUDFLARE_ACCOUNT_ID"));
        _apiToken = FirstNonEmpty(
            configuration["TrailerImage:CloudflareApiToken"],
            configuration["Cloudflare:ApiToken"],
            Environment.GetEnvironmentVariable("CLOUDFLARE_API_TOKEN"));
        _model = FirstNonEmpty(configuration["TrailerImage:Model"]) ?? DefaultModel;
        _baseUrl = (FirstNonEmpty(configuration["TrailerImage:CloudflareBaseUrl"]) ?? DefaultBaseUrl).TrimEnd('/');
        _width = ReadInt(configuration, "TrailerImage:Width", DefaultWidth, 256, 1920);
        _height = ReadInt(configuration, "TrailerImage:Height", DefaultHeight, 256, 1920);

        var cacheConfigured = configuration["TrailerCachePath"];
        var cacheDirectory = string.IsNullOrWhiteSpace(cacheConfigured)
            ? Path.Combine(Path.GetTempPath(), "moviestore-showcase-trailers")
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, cacheConfigured));
        _imagesDirectory = Path.Combine(cacheDirectory, "images");

        IsEnabled = _accountId is not null && _apiToken is not null;
        if (IsEnabled)
        {
            var identity = $"{_baseUrl}|{_model}|{_width}x{_height}";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..10].ToLowerInvariant();
            BackendKey = $"ai-{hash}";
            _logger.LogInformation("Trailer image generation enabled with Cloudflare Workers AI model {Model} ({Width}x{Height})", _model, _width, _height);
        }
        else
        {
            BackendKey = "local";
            _logger.LogWarning("Trailer image generation is not configured. Set TrailerImage:CloudflareAccountId and TrailerImage:CloudflareApiToken (user-secrets or environment variables) to enable Cloudflare Workers AI. Using deterministic procedural scenes.");
        }

        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };
        _http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(120)
        };
    }

    public bool IsEnabled { get; }

    public string BackendKey { get; }

    public async Task<TrailerImageSet> GetImagesAsync(TrailerPlan plan, bool includeUnused = true, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled || plan.Images.Count == 0)
            return TrailerImageSet.Empty;

        var needed = new bool[plan.Images.Count];
        if (includeUnused)
        {
            Array.Fill(needed, true);
        }
        else
        {
            foreach (var scene in plan.Scenes)
            {
                if (scene.ImageIndex >= 0 && scene.ImageIndex < needed.Length)
                    needed[scene.ImageIndex] = true;
            }
        }

        var paths = plan.Images.Select(ImageCachePath).ToArray();
        try
        {
            await Task.WhenAll(plan.Images.Select((spec, i) =>
                needed[i] ? EnsureImageAsync(spec, paths[i], cancellationToken) : Task.CompletedTask));

            var images = new SKImage?[paths.Length];
            try
            {
                for (var i = 0; i < paths.Length; i++)
                {
                    if (!needed[i]) continue;
                    var bytes = await File.ReadAllBytesAsync(paths[i], cancellationToken);
                    var image = SKImage.FromEncodedData(bytes)
                        ?? throw new InvalidOperationException("Generated trailer image could not be decoded.");
                    if (image.Width <= 0 || image.Height <= 0)
                    {
                        image.Dispose();
                        throw new InvalidOperationException("Generated trailer image has invalid dimensions.");
                    }
                    images[i] = image;
                }
            }
            catch
            {
                foreach (var image in images) image?.Dispose();
                throw;
            }

            return new TrailerImageSet(images);
        }
        catch (TrailerFailureException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to access the trailer image cache for seed {Seed}", plan.TrailerSeed);
            throw TrailerFailureException.Create(TrailerErrorCodes.CacheError, ex, providerMessage: Trim(ex.Message, 300));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to prepare generated trailer images for seed {Seed}", plan.TrailerSeed);
            throw TrailerFailureException.Create(TrailerErrorCodes.ImageResponse, ex, providerMessage: Trim(ex.Message, 300));
        }
    }

    private async Task EnsureImageAsync(TrailerImageSpec spec, string path, CancellationToken cancellationToken)
    {
        if (File.Exists(path)) return;

        var gate = AcquireGate(path);
        var acquired = false;
        try
        {
            await gate.WaitAsync(cancellationToken);
            acquired = true;
            if (File.Exists(path)) return;

            Directory.CreateDirectory(_imagesDirectory);
            var bytes = await GenerateImageAsync(spec, cancellationToken);
            using (var decoded = SKImage.FromEncodedData(bytes))
            {
                if (decoded is null || decoded.Width <= 0 || decoded.Height <= 0)
                    throw TrailerFailureException.Create(TrailerErrorCodes.ImageResponse, providerMessage: "Cloudflare Workers AI returned an image that could not be decoded.");
            }

            var temp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                await File.WriteAllBytesAsync(temp, bytes, cancellationToken);
                File.Move(temp, path, true);
            }
            finally
            {
                TryDelete(temp);
            }

            _logger.LogInformation("Generated trailer image seed {Seed} ({Scene}) {Bytes} bytes", spec.Seed, spec.SceneKey, bytes.Length);
        }
        finally
        {
            if (acquired) gate.Release();
            ReleaseGate(path, gate);
        }
    }

    private SemaphoreSlim AcquireGate(string path)
    {
        lock (_gatesSync)
        {
            if (!_gates.TryGetValue(path, out var entry))
            {
                entry = new GateEntry();
                _gates[path] = entry;
            }
            entry.References++;
            return entry.Gate;
        }
    }

    private void ReleaseGate(string path, SemaphoreSlim gate)
    {
        lock (_gatesSync)
        {
            if (!_gates.TryGetValue(path, out var entry) || !ReferenceEquals(entry.Gate, gate)) return;
            entry.References--;
            if (entry.References > 0) return;
            _gates.Remove(path);
            gate.Dispose();
        }
    }

    private async Task<byte[]> GenerateImageAsync(TrailerImageSpec spec, CancellationToken cancellationToken)
    {
        TrailerFailureException? failure = null;
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            TimeSpan? retryDelay = null;

            await _requestSlots.WaitAsync(cancellationToken);
            try
            {
                using var request = BuildRequest(spec);
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    var payload = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                    return ExtractImage(payload);
                }

                var status = response.StatusCode;
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                failure = CreateProviderFailure(status, body);
                if (IsRetryable(status) && attempt < MaxAttempts)
                    retryDelay = RetryDelay(response, attempt);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                failure = TrailerFailureException.Create(TrailerErrorCodes.ImageTimeout, ex, providerMessage: Trim(ex.Message, 300));
            }
            catch (HttpRequestException ex)
            {
                failure = TrailerFailureException.Create(TrailerErrorCodes.ImageNetwork, ex, providerMessage: Trim(ex.Message, 300));
                if (attempt < MaxAttempts)
                    retryDelay = TimeSpan.FromMilliseconds(700 * attempt);
            }
            finally
            {
                _requestSlots.Release();
            }

            if (retryDelay is null || attempt == MaxAttempts)
                throw failure;

            _logger.LogWarning("Cloudflare Workers AI request failed with {Code} (provider {ProviderCode}: {ProviderMessage}); retrying in {Delay:0.0}s (attempt {Attempt}/{Max})",
                failure.Code, failure.ProviderCode ?? "none", failure.ProviderMessage ?? failure.Message, retryDelay.Value.TotalSeconds, attempt, MaxAttempts);
            await Task.Delay(retryDelay.Value, cancellationToken);
        }

        throw failure ?? TrailerFailureException.Create(TrailerErrorCodes.ImageProvider);
    }

    private static TrailerFailureException CreateProviderFailure(HttpStatusCode? status, string body)
    {
        var (providerCode, providerMessage) = ParseProviderErrors(body);
        var messageText = providerMessage ?? body;
        var lowered = messageText.ToLowerInvariant();
        string code;

        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ||
            providerCode == "10000" ||
            lowered.Contains("authentication") ||
            lowered.Contains("unauthorized") ||
            lowered.Contains("invalid api token") ||
            lowered.Contains("account not found"))
        {
            code = TrailerErrorCodes.ImageAuth;
        }
        else if (status is HttpStatusCode.TooManyRequests or HttpStatusCode.PaymentRequired ||
                 lowered.Contains("rate limit") ||
                 lowered.Contains("too many requests") ||
                 lowered.Contains("quota") ||
                 lowered.Contains("neuron") ||
                 lowered.Contains("allocation"))
        {
            code = TrailerErrorCodes.ImageQuota;
        }
        else if (status is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
        {
            code = TrailerErrorCodes.ImageTimeout;
        }
        else
        {
            code = TrailerErrorCodes.ImageProvider;
        }

        var detail = providerMessage ?? Trim(body, 600);
        return TrailerFailureException.Create(
            code,
            upstreamStatus: status.HasValue ? (int)status.Value : null,
            providerCode: providerCode,
            providerMessage: string.IsNullOrWhiteSpace(detail) ? null : Trim(detail, 600));
    }

    private static (string? Code, string? Message) ParseProviderErrors(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return (null, null);
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("errors", out var errors))
            {
                var codes = new List<string>();
                var messages = new List<string>();
                if (errors.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in errors.EnumerateArray())
                        ReadProviderError(item, codes, messages);
                }
                else
                {
                    ReadProviderError(errors, codes, messages);
                }

                if (codes.Count > 0 || messages.Count > 0)
                {
                    return (
                        codes.Count > 0 ? Trim(string.Join(", ", codes), 200) : null,
                        messages.Count > 0 ? Trim(string.Join("; ", messages), 600) : null);
                }
            }
        }
        catch (JsonException)
        {
        }
        return (null, null);
    }

    private static void ReadProviderError(JsonElement item, List<string> codes, List<string> messages)
    {
        if (item.ValueKind == JsonValueKind.Object)
        {
            if (item.TryGetProperty("code", out var code) && code.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
            {
                var text = code.ValueKind == JsonValueKind.String ? code.GetString() : code.GetRawText();
                if (!string.IsNullOrWhiteSpace(text)) codes.Add(text);
            }
            if (item.TryGetProperty("message", out var message) && message.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
            {
                var text = message.ValueKind == JsonValueKind.String ? message.GetString() : message.GetRawText();
                if (!string.IsNullOrWhiteSpace(text)) messages.Add(text);
            }
        }
        else if (item.ValueKind == JsonValueKind.String)
        {
            var text = item.GetString();
            if (!string.IsNullOrWhiteSpace(text)) messages.Add(text);
        }
    }

    private HttpRequestMessage BuildRequest(TrailerImageSpec spec)
    {
        var endpoint = $"{_baseUrl}/accounts/{Uri.EscapeDataString(_accountId!)}/ai/run/{_model.TrimStart('/')}";
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiToken);

        var form = new MultipartFormDataContent();
        form.Add(new StringContent(spec.Prompt), "prompt");
        form.Add(new StringContent(_width.ToString(CultureInfo.InvariantCulture)), "width");
        form.Add(new StringContent(_height.ToString(CultureInfo.InvariantCulture)), "height");
        form.Add(new StringContent(spec.Seed.ToString(CultureInfo.InvariantCulture)), "seed");
        request.Content = form;
        return request;
    }

    private static byte[] ExtractImage(byte[] payload)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(payload);
        }
        catch (JsonException ex)
        {
            throw TrailerFailureException.Create(TrailerErrorCodes.ImageResponse, ex, providerMessage: "Cloudflare Workers AI returned invalid JSON.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False)
                throw CreateProviderFailure(null, Encoding.UTF8.GetString(payload));

            string? base64 = null;
            if (root.TryGetProperty("result", out var result) &&
                result.ValueKind == JsonValueKind.Object &&
                result.TryGetProperty("image", out var resultImage) &&
                resultImage.ValueKind == JsonValueKind.String)
            {
                base64 = resultImage.GetString();
            }
            else if (root.TryGetProperty("image", out var image) && image.ValueKind == JsonValueKind.String)
            {
                base64 = image.GetString();
            }

            if (string.IsNullOrWhiteSpace(base64))
                throw TrailerFailureException.Create(TrailerErrorCodes.ImageResponse, providerMessage: "Cloudflare Workers AI response did not contain an image.");

            base64 = base64.Trim();
            if (base64.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var comma = base64.IndexOf(',');
                if (comma >= 0) base64 = base64[(comma + 1)..];
            }

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(base64);
            }
            catch (FormatException ex)
            {
                throw TrailerFailureException.Create(TrailerErrorCodes.ImageResponse, ex, providerMessage: "Cloudflare Workers AI returned invalid base64 image data.");
            }

            if (bytes.Length == 0)
                throw TrailerFailureException.Create(TrailerErrorCodes.ImageResponse, providerMessage: "Cloudflare Workers AI returned an empty image.");
            return bytes;
        }
    }

    private string ImageCachePath(TrailerImageSpec spec)
    {
        var identity = string.Join('\n', _baseUrl, _model, _width.ToString(CultureInfo.InvariantCulture), _height.ToString(CultureInfo.InvariantCulture), spec.Seed.ToString(CultureInfo.InvariantCulture), spec.Prompt);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant();
        return Path.Combine(_imagesDirectory, $"img-{hash[..32]}.bin");
    }

    private static bool IsRetryable(HttpStatusCode status) =>
        status == HttpStatusCode.TooManyRequests ||
        status == HttpStatusCode.RequestTimeout ||
        (int)status >= 500;

    private static TimeSpan RetryDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta)
            return ClampDelay(delta);
        if (retryAfter?.Date is { } date)
            return ClampDelay(date - DateTimeOffset.UtcNow);
        return TimeSpan.FromMilliseconds(500 * attempt);
    }

    private static TimeSpan ClampDelay(TimeSpan delay)
    {
        if (delay < TimeSpan.FromMilliseconds(200)) return TimeSpan.FromMilliseconds(200);
        if (delay > TimeSpan.FromSeconds(10)) return TimeSpan.FromSeconds(10);
        return delay;
    }

    private static string Trim(string value, int maxLength)
    {
        value = value.Trim();
        return value.Length <= maxLength ? value : value[..maxLength] + "...";
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    private static int ReadInt(IConfiguration configuration, string key, int fallback, int min, int max)
    {
        return int.TryParse(configuration[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Math.Clamp(value, min, max)
            : fallback;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        _http.Dispose();
        _requestSlots.Dispose();
    }

    private sealed class GateEntry
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public int References;
    }
}
