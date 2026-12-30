using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

internal sealed class TrailerRenderResources : IDisposable
{
    private const float W = TrailerPlan.Width;
    private const float H = TrailerPlan.Height;

    private readonly SKImage[] _grain;

    private TrailerRenderResources(
        TypefaceSet fonts,
        SKImage vignette,
        SKImage[] grain,
        IReadOnlyList<SKImage?>? images,
        bool imagesAreGraded)
    {
        Fonts = fonts;
        Vignette = vignette;
        _grain = grain;
        Images = images;
        ImagesAreGraded = imagesAreGraded;
    }

    public TypefaceSet Fonts { get; }
    public SKImage Vignette { get; }
    public IReadOnlyList<SKImage?>? Images { get; }
    public bool ImagesAreGraded { get; }

    public static TrailerRenderResources Create(TrailerPlan plan, string fontsDirectory, IReadOnlyList<SKImage?>? images)
    {
        var fonts = new TypefaceSet(fontsDirectory);
        SKImage? vignette = null;
        var grain = Array.Empty<SKImage>();
        SKImage?[]? prepared = null;
        try
        {
            vignette = CreateVignette(plan.VignetteAlpha);
            grain = CreateGrain(plan.TrailerSeed);
            if (images is { Count: > 0 })
            {
                var needed = new HashSet<int>();
                foreach (var scene in plan.Scenes)
                {
                    if (scene.ImageIndex >= 0 && scene.ImageIndex < images.Count && scene.ImageIndex < plan.Images.Count)
                        needed.Add(scene.ImageIndex);
                }
                if (needed.Count > 0)
                {
                    prepared = new SKImage?[images.Count];
                    foreach (var i in needed)
                    {
                        if (images[i] is { } source)
                            prepared[i] = GeneratedSceneRenderer.PrepareImage(source, plan.Images[i].Grade);
                    }
                }
            }

            return new TrailerRenderResources(
                fonts,
                vignette,
                grain,
                prepared,
                prepared is not null);
        }
        catch
        {
            fonts.Dispose();
            vignette?.Dispose();
            foreach (var image in grain) image.Dispose();
            if (prepared is not null)
                foreach (var image in prepared) image?.Dispose();
            throw;
        }
    }

    public SKImage Grain(int frameIndex) => _grain[Math.Abs(frameIndex) % _grain.Length];

    private static SKImage CreateVignette(byte alpha)
    {
        var info = new SKImageInfo((int)W, (int)H, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        using var shader = SKShader.CreateRadialGradient(
            new SKPoint(W / 2, H / 2), W * 0.62f,
            new[]
            {
                new SKColor(0, 0, 0, 0),
                new SKColor(0, 0, 0, (byte)(alpha * 0.25f)),
                new SKColor(0, 0, 0, alpha)
            },
            new[] { 0.45f, 0.75f, 1f }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(new SKRect(0, 0, W, H), paint);
        canvas.Flush();
        return SKImage.FromPixelCopy(info, bitmap.GetPixels(), bitmap.RowBytes);
    }

    private static SKImage[] CreateGrain(ulong seed)
    {
        const int width = 480;
        const int height = 270;
        var rng = new DeterministicRandom(seed ^ 0xA5A5_5A5A_1234_9876UL);
        var pixelCount = width * height * 4;
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var result = new SKImage[3];
        try
        {
            for (var k = 0; k < result.Length; k++)
            {
                using var bitmap = new SKBitmap(info);
                var span = bitmap.GetPixelSpan();
                for (var i = 0; i < pixelCount; i += 4)
                {
                    var n = rng.NextDouble() * 2 - 1;
                    var alpha = (byte)(Math.Abs(n) * 14);
                    var shade = n > 0 ? alpha : (byte)0;
                    span[i] = shade;
                    span[i + 1] = shade;
                    span[i + 2] = shade;
                    span[i + 3] = alpha;
                }
                result[k] = SKImage.FromPixelCopy(info, bitmap.GetPixels(), bitmap.RowBytes);
            }
            return result;
        }
        catch
        {
            foreach (var image in result) image?.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Fonts.Dispose();
        Vignette.Dispose();
        foreach (var image in _grain) image.Dispose();
        if (Images is not null)
            foreach (var image in Images) image?.Dispose();
    }
}
