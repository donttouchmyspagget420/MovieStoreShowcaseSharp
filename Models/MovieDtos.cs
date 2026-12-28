namespace MovieStoreShowcaseSharp.Models;

public sealed class MoviePageDto
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<MovieDto> Items { get; set; } = new();
}

public sealed class MovieDto
{
    public int Index { get; set; }
    public string Title { get; set; } = "";
    public List<string> Actors { get; set; } = new();
    public int Year { get; set; }
    public string Genre { get; set; } = "";
    public string Kind { get; set; } = "movie";
    public List<SeasonDto>? Seasons { get; set; }
    public int Likes { get; set; }
    public List<ReviewDto> Reviews { get; set; } = new();
    public string FrameUrl { get; set; } = "";
    public string TrailerUrl { get; set; } = "";
}

public sealed record SeasonDto(int Number, int Year, int Episodes);
public sealed record ReviewDto(string Author, int Rating, string Text);
