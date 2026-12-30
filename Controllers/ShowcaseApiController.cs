using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using MovieStoreShowcaseSharp.Models;
using MovieStoreShowcaseSharp.Services;
using MovieStoreShowcaseSharp.Services.Trailers;

namespace MovieStoreShowcaseSharp.Controllers;

[ApiController]
[Route("api")]
public sealed class ShowcaseApiController : ControllerBase
{
    private readonly LocaleStore _locales;
    private readonly MovieGenerator _movies;
    private readonly TrailerService _trailers;
    private readonly ILogger<ShowcaseApiController> _logger;

    public ShowcaseApiController(LocaleStore locales, MovieGenerator movies, TrailerService trailers, ILogger<ShowcaseApiController> logger)
    {
        _locales = locales;
        _movies = movies;
        _trailers = trailers;
        _logger = logger;
    }

    [HttpGet("locales")]
    public IActionResult GetLocales()
    {
        var result = _locales.All.Select(locale => new
        {
            locale.Code,
            locale.DisplayName,
            locale.HtmlLang,
            locale.IsDefault,
            locale.Ui
        });
        return Ok(result);
    }

    [HttpGet("movies")]
    public IActionResult GetMovies(
        [FromQuery] string? locale,
        [FromQuery] ulong seed = 0,
        [FromQuery] int page = 1,
        [FromQuery] double likes = 5,
        [FromQuery] double reviews = 3)
    {
        if (!_locales.TryGet(locale, out var localeData))
            return LocaleNotFound();

        return Ok(_movies.GetPage(localeData, seed, page, ClampAverage(likes), ClampAverage(reviews)));
    }

    [HttpGet("frame")]
    public async Task<IActionResult> GetFrame(
        [FromQuery] string? locale,
        [FromQuery] ulong seed = 0,
        [FromQuery] int index = 1,
        [FromQuery] double? t = null)
    {
        if (!_locales.TryGet(locale, out var localeData))
            return LocaleNotFound();

        try
        {
            var bytes = await _trailers.GetFrameJpegAsync(localeData, seed, Math.Max(1, index), t);
            Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return File(bytes, "image/jpeg");
        }
        catch (Exception ex)
        {
            return Failure(ex, "frame");
        }
    }

    [HttpGet("trailer")]
    public async Task<IActionResult> GetTrailer(
        [FromQuery] string? locale,
        [FromQuery] ulong seed = 0,
        [FromQuery] int index = 1)
    {
        if (!_locales.TryGet(locale, out var localeData))
            return LocaleNotFound();

        try
        {
            var path = await _trailers.GetTrailerPathAsync(localeData, seed, Math.Max(1, index));
            Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return PhysicalFile(path, "video/mp4", enableRangeProcessing: true);
        }
        catch (Exception ex)
        {
            return Failure(ex, "trailer");
        }
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string? locale,
        [FromQuery] ulong seed = 0,
        [FromQuery] int page = 1,
        [FromQuery] double likes = 5,
        [FromQuery] double reviews = 3)
    {
        if (!_locales.TryGet(locale, out var localeData))
            return LocaleNotFound();

        try
        {
            var moviePage = _movies.GetPage(localeData, seed, page, ClampAverage(likes), ClampAverage(reviews));
            var paths = await Task.WhenAll(moviePage.Items.Select(item => _trailers.GetTrailerPathAsync(localeData, seed, item.Index)));

            using var memory = new MemoryStream();
            using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < moviePage.Items.Count; i++)
                {
                    var baseName = SanitizeFileName(moviePage.Items[i].Title, localeData);
                    var entryName = baseName + ".mp4";
                    if (used.TryGetValue(baseName, out var count))
                    {
                        count++;
                        used[baseName] = count;
                        entryName = $"{baseName} ({count}).mp4";
                    }
                    else
                    {
                        used[baseName] = 1;
                    }

                    var entry = archive.CreateEntry(entryName, CompressionLevel.Fastest);
                    await using var entryStream = entry.Open();
                    await using var file = System.IO.File.OpenRead(paths[i]);
                    await file.CopyToAsync(entryStream);
                }
            }

            var exportTemplate = localeData.Ui.GetValueOrDefault("exportFileName");
            var exportName = string.IsNullOrWhiteSpace(exportTemplate)
                ? $"{localeData.Code}-{moviePage.Page}.zip"
                : string.Format(CultureInfo.InvariantCulture, exportTemplate, moviePage.Page);
            return File(memory.ToArray(), "application/zip", exportName);
        }
        catch (Exception ex)
        {
            return Failure(ex, "export");
        }
    }

    private IActionResult LocaleNotFound() =>
        Failure(TrailerFailureException.Create(TrailerErrorCodes.LocaleNotFound), "locale");

    private IActionResult Failure(Exception exception, string operation)
    {
        if (exception is OperationCanceledException && HttpContext.RequestAborted.IsCancellationRequested)
            return new EmptyResult();

        if (exception is not TrailerFailureException failure)
        {
            _logger.LogError(exception, "API {Operation} request failed unexpectedly", operation);
            failure = TrailerFailureException.Create(
                operation == "export" ? TrailerErrorCodes.ExportFailed : TrailerErrorCodes.RenderFailed,
                exception,
                providerMessage: string.IsNullOrWhiteSpace(exception.Message) ? null : exception.Message);
        }
        else
        {
            _logger.LogWarning("API {Operation} request failed with {Code}: {Message} {Provider}",
                operation, failure.Code, failure.Message, failure.ProviderMessage);
        }

        return new JsonResult(new
        {
            error = new
            {
                code = failure.Code,
                message = failure.Message,
                action = failure.Action,
                httpStatus = failure.HttpStatus,
                upstreamStatus = failure.UpstreamStatus,
                providerCode = failure.ProviderCode,
                providerMessage = failure.ProviderMessage
            }
        })
        {
            StatusCode = failure.HttpStatus
        };
    }

    private static string SanitizeFileName(string title, LocaleData locale)
    {
        var cleaned = Regex.Replace(title, @"[<>:""/\\|?*\x00-\x1F]", " ");
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim().TrimEnd('.');
        if (cleaned.Length > 80) cleaned = cleaned[..80].Trim();
        if (!string.IsNullOrWhiteSpace(cleaned)) return cleaned;
        return locale.Ui.TryGetValue("movie", out var fallback) && !string.IsNullOrWhiteSpace(fallback)
            ? fallback
            : locale.Code;
    }

    private static double ClampAverage(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 10);
}
