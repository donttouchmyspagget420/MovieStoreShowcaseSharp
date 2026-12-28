using Microsoft.AspNetCore.Mvc;
using MovieStoreShowcaseSharp.Services;

namespace MovieStoreShowcaseSharp.Controllers;

[ApiController]
[Route("api")]
public sealed class ShowcaseApiController : ControllerBase
{
    private readonly LocaleStore _locales;
    private readonly MovieGenerator _movies;

    public ShowcaseApiController(LocaleStore locales, MovieGenerator movies)
    {
        _locales = locales;
        _movies = movies;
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
            return NotFound();

        return Ok(_movies.GetPage(localeData, seed, page, ClampAverage(likes), ClampAverage(reviews)));
    }

    private static double ClampAverage(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 10);
}
