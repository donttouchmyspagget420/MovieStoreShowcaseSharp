using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MovieStoreShowcaseSharp.Models;

namespace MovieStoreShowcaseSharp.Services;

public sealed class LocaleStore
{
    private readonly List<LocaleData> _locales;
    private readonly Dictionary<string, LocaleData> _byCode;

    public LocaleStore(IHostEnvironment environment, IConfiguration configuration)
    {
        var relativePath = configuration["LocalesPath"] ?? "Data/locales";
        var directory = Path.Combine(environment.ContentRootPath, relativePath);
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        _locales = Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "*.json")
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => JsonSerializer.Deserialize<LocaleData>(File.ReadAllText(path), options)!)
                .Where(locale => !string.IsNullOrWhiteSpace(locale.Code))
                .ToList()
            : new List<LocaleData>();

        if (_locales.Count == 0)
            throw new InvalidOperationException($"No locale files found in '{directory}'.");

        _byCode = _locales.ToDictionary(locale => locale.Code, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<LocaleData> All => _locales;

    public LocaleData Default => _locales.FirstOrDefault(locale => locale.IsDefault) ?? _locales[0];

    public bool TryGet(string? code, out LocaleData locale)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            locale = Default;
            return true;
        }

        return _byCode.TryGetValue(code, out locale!);
    }
}
