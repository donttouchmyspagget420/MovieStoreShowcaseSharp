using System.Globalization;
using Bogus;
using MovieStoreShowcaseSharp.Models;

namespace MovieStoreShowcaseSharp.Services;

public sealed class MovieCore
{
    public required LocaleData Locale { get; init; }
    public required ulong Seed { get; init; }
    public required int Index { get; init; }
    public required ulong RecordSeed { get; init; }
    public required string Title { get; init; }
    public required List<string> Actors { get; init; }
    public required int Year { get; init; }
    public required string Genre { get; init; }
    public required string Kind { get; init; }
    public List<SeasonDto>? Seasons { get; init; }
}

public sealed class MovieGenerator
{
    public const int PageSize = 10;

    private const ulong CoreStream = 0xC0;
    private const ulong TitleStream = 0x01;
    private const ulong ActorsStream = 0x02;
    private const ulong YearStream = 0x03;
    private const ulong GenreStream = 0x04;
    private const ulong LikesStream = 0x05;
    private const ulong ReviewsCountStream = 0x06;
    private const ulong ReviewContentStream = 0x07;
    private const ulong TrailerStream = 0x08;
    private const ulong KindStream = 0x09;
    private const ulong SeasonsStream = 0x0A;

    public MoviePageDto GetPage(LocaleData locale, ulong seed, int page, double likesAverage, double reviewsAverage)
    {
        page = Math.Clamp(page, 1, int.MaxValue / PageSize);
        var items = new List<MovieDto>(PageSize);
        var firstIndex = (page - 1) * PageSize + 1;

        for (var i = 0; i < PageSize; i++)
        {
            var index = firstIndex + i;
            var core = GetCore(locale, seed, index);
            items.Add(ToDto(core, likesAverage, reviewsAverage));
        }

        return new MoviePageDto { Page = page, PageSize = PageSize, Items = items };
    }

    public MovieCore GetCore(LocaleData locale, ulong seed, int index)
    {
        index = Math.Max(1, index);
        var page = (index - 1) / PageSize + 1;
        var offset = (index - 1) % PageSize;
        var pageSeed = SeedMix.Mix(SeedMix.Mix(seed, SeedMix.Hash(locale.Code)), (ulong)page);
        var recordSeed = SeedMix.Mix(pageSeed, (ulong)(offset + 1), CoreStream);

        var titleRng = new DeterministicRandom(SeedMix.Mix(recordSeed, TitleStream));
        var actorsRng = new DeterministicRandom(SeedMix.Mix(recordSeed, ActorsStream));
        var yearRng = new DeterministicRandom(SeedMix.Mix(recordSeed, YearStream));
        var genreRng = new DeterministicRandom(SeedMix.Mix(recordSeed, GenreStream));

        var titleTemplate = titleRng.Pick(locale.TitleTemplates);
        var title = FillTemplate(titleTemplate, locale.TitleSlots, titleRng);

        var actorCount = 2 + actorsRng.NextInt(2);
        var actors = new List<string>(actorCount);
        for (var i = 0; i < actorCount; i++)
            actors.Add(FakePersonName(locale.BogusLocale, actorsRng.NextUInt64()));

        var year = 1975 + yearRng.NextInt(51);
        var genre = genreRng.Pick(locale.Genres);

        var kindRng = new DeterministicRandom(SeedMix.Mix(recordSeed, KindStream));
        var isSeries = kindRng.Chance(0.25);
        var kind = isSeries ? "series" : "movie";
        List<SeasonDto>? seasons = null;
        if (isSeries)
        {
            var seasonsRng = new DeterministicRandom(SeedMix.Mix(recordSeed, SeasonsStream));
            var seasonCount = 1 + seasonsRng.NextInt(4);
            var firstYear = Math.Min(year, 2025 - (seasonCount - 1));
            seasons = new List<SeasonDto>(seasonCount);
            for (var seasonNumber = 1; seasonNumber <= seasonCount; seasonNumber++)
                seasons.Add(new SeasonDto(seasonNumber, firstYear + seasonNumber - 1, 4 + seasonsRng.NextInt(9)));
        }

        return new MovieCore
        {
            Locale = locale,
            Seed = seed,
            Index = index,
            RecordSeed = recordSeed,
            Title = title,
            Actors = actors,
            Year = year,
            Genre = genre,
            Kind = kind,
            Seasons = seasons
        };
    }

    public ulong GetTrailerSeed(MovieCore core) => SeedMix.Mix(core.RecordSeed, TrailerStream);

    private static MovieDto ToDto(MovieCore core, double likesAverage, double reviewsAverage)
    {
        var likesRng = new DeterministicRandom(SeedMix.Mix(core.RecordSeed, LikesStream));
        var likes = ProbabilisticCount(likesAverage, likesRng);

        var reviewsCountRng = new DeterministicRandom(SeedMix.Mix(core.RecordSeed, ReviewsCountStream));
        var reviewCount = ProbabilisticCount(reviewsAverage, reviewsCountRng);
        var reviews = new List<ReviewDto>(reviewCount);
        for (var i = 0; i < reviewCount; i++)
            reviews.Add(GenerateReview(core, i));

        var query = $"locale={Uri.EscapeDataString(core.Locale.Code)}&seed={core.Seed}&index={core.Index}";
        return new MovieDto
        {
            Index = core.Index,
            Title = core.Title,
            Actors = core.Actors,
            Year = core.Year,
            Genre = core.Genre,
            Kind = core.Kind,
            Seasons = core.Seasons,
            Likes = likes,
            Reviews = reviews,
            FrameUrl = $"/api/frame?{query}",
            TrailerUrl = $"/api/trailer?{query}"
        };
    }

    private static ReviewDto GenerateReview(MovieCore core, int reviewIndex)
    {
        var rng = new DeterministicRandom(SeedMix.Mix(core.RecordSeed, ReviewContentStream, (ulong)(reviewIndex + 1)));
        var rating = 1 + rng.NextInt(10);
        var category = rating >= 7 ? "positive" : rating >= 4 ? "mixed" : "negative";
        var templates = core.Locale.ReviewTemplates[category];
        var slots = core.Locale.ReviewSlots[category];
        var text = FillTemplate(rng.Pick(templates), slots, rng);
        var author = FakePersonName(core.Locale.BogusLocale, rng.NextUInt64());
        return new ReviewDto(author, rating, text);
    }

    private static int ProbabilisticCount(double average, DeterministicRandom rng)
    {
        if (double.IsNaN(average)) average = 0;
        average = Math.Clamp(average, 0, 10);
        var whole = (int)Math.Floor(average);
        var fraction = average - whole;
        return whole + (rng.NextDouble() < fraction ? 1 : 0);
    }

    private static string FillTemplate(string template, IReadOnlyDictionary<string, List<string>> slots, DeterministicRandom rng)
    {
        var result = new System.Text.StringBuilder(template.Length + 16);
        var i = 0;
        while (i < template.Length)
        {
            if (template[i] == '{')
            {
                var end = template.IndexOf('}', i + 1);
                if (end > i)
                {
                    var key = template.Substring(i + 1, end - i - 1);
                    if (slots.TryGetValue(key, out var values) && values.Count > 0)
                    {
                        result.Append(rng.Pick(values));
                        i = end + 1;
                        continue;
                    }
                }
            }

            result.Append(template[i]);
            i++;
        }

        return result.ToString();
    }

    private static string FakePersonName(string bogusLocale, ulong seed)
    {
        var faker = new Faker<NameHolder>(bogusLocale)
            .UseSeed(unchecked((int)seed))
            .RuleFor(holder => holder.Value, faker => faker.Name.FullName());
        return faker.Generate().Value;
    }

    private sealed class NameHolder
    {
        public string Value { get; set; } = "";
    }
}
