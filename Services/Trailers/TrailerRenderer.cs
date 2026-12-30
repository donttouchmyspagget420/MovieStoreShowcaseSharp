using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

public sealed class TrailerRenderer : IDisposable
{
    private const float W = TrailerPlan.Width;
    private const float H = TrailerPlan.Height;

    private readonly TrailerPlan _plan;
    private readonly TypefaceSet _fonts;
    private readonly IReadOnlyList<SKImage>? _images;
    private readonly SKBitmap[] _grain;
    private readonly SKBitmap _vignette;

    public TrailerRenderer(TrailerPlan plan, string fontsDirectory, IReadOnlyList<SKImage>? images = null)
    {
        _plan = plan;
        _fonts = new TypefaceSet(fontsDirectory);
        _images = images;
        _grain = CreateGrain(plan.TrailerSeed);
        _vignette = CreateVignette(plan.VignetteAlpha);
    }

    public TrailerPlan Plan => _plan;

    public void RenderFrame(SKCanvas canvas, int frameIndex)
    {
        canvas.Clear(SKColors.Black);
        var time = frameIndex / (double)TrailerPlan.Fps;

        RenderScenes(canvas, time);
        DrawTint(canvas);
        DrawVignette(canvas);
        TitleRenderer.Draw(canvas, _plan, time, _fonts);
        DrawLetterbox(canvas);
        DrawGrain(canvas, frameIndex);
    }

    private void RenderScenes(SKCanvas canvas, double time)
    {
        TransitionPlan? active = null;
        foreach (var transition in _plan.Transitions)
        {
            if (time >= transition.Time - transition.Duration / 2 && time <= transition.Time + transition.Duration / 2)
            {
                active = transition;
                break;
            }
        }

        if (active is null)
        {
            DrawScene(canvas, FindScene(time), time);
            return;
        }

        var index = _plan.Transitions.IndexOf(active);
        var from = _plan.Scenes[index];
        var to = _plan.Scenes[Math.Min(index + 1, _plan.Scenes.Count - 1)];
        var p = (float)Math.Clamp((time - (active.Time - active.Duration / 2)) / active.Duration, 0, 1);
        var smooth = p * p * (3 - 2 * p);
        var dir = active.Direction == 0 ? 1 : -1;

        switch (active.Type % 5)
        {
            case 0:
            {
                DrawScene(canvas, from, time);
                using var layerPaint = new SKPaint { Color = new SKColor(255, 255, 255, (byte)(smooth * 255)) };
                canvas.SaveLayer(layerPaint);
                DrawScene(canvas, to, time);
                canvas.Restore();
                break;
            }
            case 1:
            {
                canvas.Save();
                canvas.Translate(-dir * W * smooth, 0);
                DrawScene(canvas, from, time);
                canvas.Restore();
                canvas.Save();
                canvas.Translate(dir * W * (1 - smooth), 0);
                DrawScene(canvas, to, time);
                canvas.Restore();
                using var edge = new SKPaint
                {
                    IsAntialias = true,
                    Color = to.Palette.Sun.WithAlpha((byte)(80 * MathF.Sin(p * MathF.PI)))
                };
                var edgeX = (1 - smooth) * W;
                canvas.DrawRect(new SKRect(Math.Clamp(edgeX - 2, 0, W), 0, Math.Clamp(edgeX + 2, 0, W), H), edge);
                break;
            }
            case 2:
            {
                var scaleA = 1f + 0.14f * smooth;
                using (var layerPaint = new SKPaint { Color = new SKColor(255, 255, 255, (byte)(255 * (1 - smooth * 0.75f))) })
                {
                    canvas.SaveLayer(layerPaint);
                    canvas.Save();
                    canvas.Translate(W / 2, H / 2);
                    canvas.Scale(scaleA);
                    canvas.Translate(-W / 2, -H / 2);
                    DrawScene(canvas, from, time);
                    canvas.Restore();
                    canvas.Restore();
                }
                var scaleB = 1.15f - 0.15f * smooth;
                using (var layerPaint = new SKPaint { Color = new SKColor(255, 255, 255, (byte)(smooth * 255)) })
                {
                    canvas.SaveLayer(layerPaint);
                    canvas.Save();
                    canvas.Translate(W / 2, H / 2);
                    canvas.Scale(scaleB);
                    canvas.Translate(-W / 2, -H / 2);
                    DrawScene(canvas, to, time);
                    canvas.Restore();
                    canvas.Restore();
                }
                break;
            }
            case 3:
            {
                DrawScene(canvas, from, time);
                canvas.Save();
                var rect = dir > 0
                    ? new SKRect(0, 0, W * smooth, H)
                    : new SKRect(W * (1 - smooth), 0, W, H);
                canvas.ClipRect(rect);
                DrawScene(canvas, to, time);
                canvas.Restore();
                using var edge = new SKPaint
                {
                    IsAntialias = true,
                    Color = to.Palette.Haze.WithAlpha((byte)(110 * MathF.Sin(p * MathF.PI)))
                };
                var edgeX = dir > 0 ? W * smooth : W * (1 - smooth);
                canvas.DrawRect(new SKRect(edgeX - 2, 0, edgeX + 2, H), edge);
                break;
            }
            default:
            {
                DrawScene(canvas, from, time);
                using (var layerPaint = new SKPaint { Color = new SKColor(255, 255, 255, (byte)(smooth * 255)) })
                {
                    canvas.SaveLayer(layerPaint);
                    DrawScene(canvas, to, time);
                    canvas.Restore();
                }
                var flash = MathF.Sin(p * MathF.PI);
                using var flashShader = SKShader.CreateRadialGradient(
                    new SKPoint(W / 2, H / 2), W * 0.62f,
                    new[]
                    {
                        to.Palette.Sun.WithAlpha((byte)(150 * flash)),
                        to.Palette.Accent.WithAlpha((byte)(90 * flash)),
                        to.Palette.Accent.WithAlpha(0)
                    },
                    new[] { 0f, 0.5f, 1f }, SKShaderTileMode.Clamp);
                using var flashPaint = new SKPaint { Shader = flashShader, IsAntialias = true, BlendMode = SKBlendMode.Screen };
                canvas.DrawRect(new SKRect(0, 0, W, H), flashPaint);
                break;
            }
        }
    }

    private void DrawScene(SKCanvas canvas, ScenePlan scene, double time)
    {
        if (_images is { Count: > 0 } &&
            scene.ImageIndex >= 0 &&
            scene.ImageIndex < _images.Count &&
            scene.ImageIndex < _plan.Images.Count)
        {
            GeneratedSceneRenderer.Draw(canvas, scene, time, _images[scene.ImageIndex], _plan.Images[scene.ImageIndex].Grade);
            return;
        }

        SceneRenderer.Draw(canvas, scene, time);
    }

    private ScenePlan FindScene(double time)
    {
        foreach (var scene in _plan.Scenes)
        {
            if (time <= scene.End) return scene;
        }
        return _plan.Scenes[^1];
    }

    private void DrawTint(SKCanvas canvas)
    {
        if (_plan.TintAlpha == 0) return;
        using var paint = new SKPaint { Color = _plan.Tint.WithAlpha(_plan.TintAlpha) };
        canvas.DrawRect(new SKRect(0, 0, W, H), paint);
    }

    private void DrawVignette(SKCanvas canvas)
    {
        using var paint = new SKPaint();
        canvas.DrawBitmap(_vignette, new SKRect(0, 0, W, H), new SKSamplingOptions(SKFilterMode.Nearest), paint);
    }

    private static SKBitmap CreateVignette(byte alpha)
    {
        var bitmap = new SKBitmap(new SKImageInfo((int)W, (int)H, SKColorType.Bgra8888, SKAlphaType.Premul));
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
        return bitmap;
    }

    private static void DrawLetterbox(SKCanvas canvas)
    {
        var bar = (H - W / TrailerPlan.LetterboxAspect) / 2f;
        using var paint = new SKPaint { Color = SKColors.Black };
        canvas.DrawRect(new SKRect(0, 0, W, bar), paint);
        canvas.DrawRect(new SKRect(0, H - bar, W, H), paint);
    }

    private void DrawGrain(SKCanvas canvas, int frameIndex)
    {
        var bar = (H - W / TrailerPlan.LetterboxAspect) / 2f;
        var bitmap = _grain[Math.Abs(frameIndex) % _grain.Length];
        using var paint = new SKPaint();
        var sampling = new SKSamplingOptions(SKFilterMode.Nearest);
        canvas.Save();
        canvas.ClipRect(new SKRect(0, bar, W, H - bar));
        if ((frameIndex & 1) == 1)
        {
            canvas.Translate(W, 0);
            canvas.Scale(-1, 1);
        }
        canvas.DrawBitmap(bitmap, new SKRect(0, 0, W, H), sampling, paint);
        canvas.Restore();
    }

    private static SKBitmap[] CreateGrain(ulong seed)
    {
        const int width = 480;
        const int height = 270;
        var rng = new DeterministicRandom(seed ^ 0xA5A5_5A5A_1234_9876UL);
        var pixelCount = width * height * 4;
        var result = new SKBitmap[3];
        for (var k = 0; k < result.Length; k++)
        {
            var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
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
            result[k] = bitmap;
        }
        return result;
    }

    public void Dispose()
    {
        _fonts.Dispose();
        _vignette.Dispose();
        foreach (var bitmap in _grain) bitmap.Dispose();
    }
}
