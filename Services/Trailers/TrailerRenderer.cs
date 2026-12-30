using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

public sealed class TrailerRenderer : IDisposable
{
    private const float W = TrailerPlan.Width;
    private const float H = TrailerPlan.Height;

    private readonly TrailerPlan _plan;
    private readonly TrailerRenderResources _resources;
    private readonly bool _ownsResources;

    public TrailerRenderer(TrailerPlan plan, string fontsDirectory, IReadOnlyList<SKImage>? images = null)
        : this(plan, TrailerRenderResources.Create(plan, fontsDirectory, images), true)
    {
    }

    internal TrailerRenderer(TrailerPlan plan, TrailerRenderResources resources, bool ownsResources)
    {
        _plan = plan;
        _resources = resources;
        _ownsResources = ownsResources;
    }

    public TrailerPlan Plan => _plan;

    public void RenderFrame(SKCanvas canvas, int frameIndex)
    {
        canvas.Clear(SKColors.Black);
        var time = frameIndex / (double)TrailerPlan.Fps;

        RenderScenes(canvas, time);
        DrawTint(canvas);
        DrawVignette(canvas);
        TitleRenderer.Draw(canvas, _plan, time, _resources.Fonts);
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
        if (_resources.Images is { Count: > 0 } images &&
            scene.ImageIndex >= 0 &&
            scene.ImageIndex < images.Count &&
            scene.ImageIndex < _plan.Images.Count &&
            images[scene.ImageIndex] is { } image)
        {
            GeneratedSceneRenderer.Draw(
                canvas,
                scene,
                time,
                image,
                _plan.Images[scene.ImageIndex].Grade,
                applyColorGrade: !_resources.ImagesAreGraded);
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
        canvas.DrawImage(_resources.Vignette, new SKRect(0, 0, W, H), new SKSamplingOptions(SKFilterMode.Nearest), paint);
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
        var bitmap = _resources.Grain(frameIndex);
        using var paint = new SKPaint();
        var sampling = new SKSamplingOptions(SKFilterMode.Nearest);
        canvas.Save();
        canvas.ClipRect(new SKRect(0, bar, W, H - bar));
        if ((frameIndex & 1) == 1)
        {
            canvas.Translate(W, 0);
            canvas.Scale(-1, 1);
        }
        canvas.DrawImage(bitmap, new SKRect(0, 0, W, H), sampling, paint);
        canvas.Restore();
    }

    public void Dispose()
    {
        if (_ownsResources) _resources.Dispose();
    }
}
