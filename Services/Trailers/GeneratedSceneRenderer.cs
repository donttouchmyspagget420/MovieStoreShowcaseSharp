using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

internal static class GeneratedSceneRenderer
{
    private const float W = TrailerPlan.Width;
    private const float H = TrailerPlan.Height;

    public static void Draw(SKCanvas canvas, ScenePlan scene, double time, SKImage image, ImageGradePlan? grade, bool applyColorGrade = true)
    {
        var progress = (float)Math.Clamp((time - scene.Start) / Math.Max(0.001, scene.End - scene.Start), 0, 1);
        var local = (float)(time - scene.Start);
        var zoom = (float)(scene.ZoomStart + (scene.ZoomEnd - scene.ZoomStart) * progress);
        var panX = (float)(scene.PanXStart + (scene.PanXEnd - scene.PanXStart) * progress) * W;
        var panY = (float)(scene.PanYStart + (scene.PanYEnd - scene.PanYStart) * progress) * H;

        using var filter = applyColorGrade ? CreateColorFilter(grade) : null;
        using var paint = new SKPaint
        {
            IsAntialias = true,
            ColorFilter = filter
        };
        var sampling = new SKSamplingOptions(SKFilterMode.Linear);

        canvas.Save();
        canvas.Translate(W / 2 + panX, H / 2 + panY);
        canvas.Scale(zoom);
        canvas.Translate(-W / 2, -H / 2);

        var cover = MathF.Max(W / image.Width, H / image.Height);
        var drawW = image.Width * cover;
        var drawH = image.Height * cover;
        var dest = new SKRect(W / 2 - drawW / 2, H / 2 - drawH / 2, W / 2 + drawW / 2, H / 2 + drawH / 2);
        canvas.DrawImage(image, dest, sampling, paint);
        canvas.Restore();

        DrawOverlays(canvas, grade, local);
    }

    public static SKImage PrepareImage(SKImage source, ImageGradePlan? grade)
    {
        var info = new SKImageInfo(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        using var filter = CreateColorFilter(grade);
        using var paint = new SKPaint { ColorFilter = filter };
        canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
        canvas.Flush();
        return SKImage.FromPixelCopy(info, bitmap.GetPixels(), bitmap.RowBytes);
    }

    private static SKColorFilter? CreateColorFilter(ImageGradePlan? grade)
    {
        if (grade is null) return null;

        const float lumR = 0.213f;
        const float lumG = 0.715f;
        const float lumB = 0.072f;

        var saturation = Math.Clamp(grade.Saturation, 0f, 2f);
        var contrast = Math.Clamp(grade.Contrast, 0.5f, 1.8f);
        var brightness = Math.Clamp(grade.Brightness, -0.25f, 0.25f);
        var redScale = Math.Clamp(grade.RedScale, 0.5f, 1.5f);
        var greenScale = Math.Clamp(grade.GreenScale, 0.5f, 1.5f);
        var blueScale = Math.Clamp(grade.BlueScale, 0.5f, 1.5f);

        var inverse = 1f - saturation;
        var sr = inverse * lumR;
        var sg = inverse * lumG;
        var sb = inverse * lumB;
        var offset = 0.5f - 0.5f * contrast + brightness;

        var matrix = new float[]
        {
            (sr + saturation) * contrast * redScale, sg * contrast * redScale, sb * contrast * redScale, 0f, offset * redScale,
            sr * contrast * greenScale, (sg + saturation) * contrast * greenScale, sb * contrast * greenScale, 0f, offset * greenScale,
            sr * contrast * blueScale, sg * contrast * blueScale, (sb + saturation) * contrast * blueScale, 0f, offset * blueScale,
            0f, 0f, 0f, 1f, 0f
        };
        return SKColorFilter.CreateColorMatrix(matrix);
    }

    private static void DrawOverlays(SKCanvas canvas, ImageGradePlan? grade, float local)
    {
        if (grade is null) return;

        if (grade.TintAlpha > 0)
        {
            using var tintPaint = new SKPaint { Color = grade.TintColor.WithAlpha(grade.TintAlpha) };
            canvas.DrawRect(new SKRect(0, 0, W, H), tintPaint);
        }

        if (grade.OverlayAlpha == 0 || grade.OverlayStyle == 0) return;

        var alpha = (float)grade.OverlayAlpha;
        if (grade.OverlayStyle == 1)
        {
            var drift = MathF.Sin(local * 0.35f) * 0.06f;
            using var shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(W * 0.28f, H),
                new[]
                {
                    grade.OverlayStart.WithAlpha(ClampAlpha(alpha)),
                    grade.OverlayStart.WithAlpha(0),
                    grade.OverlayEnd.WithAlpha(0),
                    grade.OverlayEnd.WithAlpha(ClampAlpha(alpha * 0.75f))
                },
                new[] { 0f, Math.Clamp(0.34f + drift, 0.2f, 0.5f), 0.64f, 1f },
                SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true, BlendMode = SKBlendMode.Screen };
            canvas.DrawRect(new SKRect(0, 0, W, H), paint);
        }
        else
        {
            var cx = W * Math.Clamp(grade.OverlayX + MathF.Sin(local * 0.25f) * 0.02f, 0f, 1f);
            var cy = H * Math.Clamp(grade.OverlayY + MathF.Cos(local * 0.2f) * 0.015f, 0f, 1f);
            var radius = W * Math.Clamp(grade.OverlayScale, 0.2f, 1.5f);
            using var shader = SKShader.CreateRadialGradient(
                new SKPoint(cx, cy), radius,
                new[]
                {
                    grade.OverlayStart.WithAlpha(ClampAlpha(alpha)),
                    grade.OverlayEnd.WithAlpha(ClampAlpha(alpha * 0.35f)),
                    grade.OverlayEnd.WithAlpha(0)
                },
                new[] { 0f, 0.48f, 1f },
                SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true, BlendMode = SKBlendMode.Screen };
            canvas.DrawRect(new SKRect(0, 0, W, H), paint);
        }
    }

    private static byte ClampAlpha(float value) => (byte)Math.Clamp((int)Math.Round(value), 0, 255);
}
