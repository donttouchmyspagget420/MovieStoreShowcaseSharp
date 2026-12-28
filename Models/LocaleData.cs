namespace MovieStoreShowcaseSharp.Models;

public sealed class LocaleData
{
    public string Code { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string HtmlLang { get; set; } = "";
    public string BogusLocale { get; set; } = "en";
    public bool IsDefault { get; set; }
    public Dictionary<string, string> Ui { get; set; } = new();
    public List<string> TitleTemplates { get; set; } = new();
    public Dictionary<string, List<string>> TitleSlots { get; set; } = new();
    public List<string> Genres { get; set; } = new();
    public Dictionary<string, List<string>> ReviewTemplates { get; set; } = new();
    public Dictionary<string, Dictionary<string, List<string>>> ReviewSlots { get; set; } = new();
    public TrailerLocaleData Trailer { get; set; } = new();
}

public sealed class TrailerLocaleData
{
    public List<string> Taglines { get; set; } = new();
    public List<string> SeriesTaglines { get; set; } = new();
    public List<string> ReleaseLines { get; set; } = new();
    public string Starring { get; set; } = "";
}
