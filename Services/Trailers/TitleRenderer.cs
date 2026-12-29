using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

internal sealed class TypefaceSet : IDisposable
{
    public SKTypeface SerifBlack { get; }
    public SKTypeface SerifBold { get; }
    public SKTypeface SerifMedium { get; }
    public SKTypeface SansBold { get; }

    public TypefaceSet(string directory)
    {
        SerifBlack = SKTypeface.FromFile(Path.Combine(directory, "NotoSerif-Black.ttf"), 0)
            ?? throw new InvalidOperationException("Missing font NotoSerif-Black.ttf");
        SerifBold = SKTypeface.FromFile(Path.Combine(directory, "NotoSerif-Bold.ttf"), 0)
            ?? throw new InvalidOperationException("Missing font NotoSerif-Bold.ttf");
        SerifMedium = SKTypeface.FromFile(Path.Combine(directory, "NotoSerif-Medium.ttf"), 0)
            ?? throw new InvalidOperationException("Missing font NotoSerif-Medium.ttf");
        SansBold = SKTypeface.FromFile(Path.Combine(directory, "NotoSans-Bold.ttf"), 0)
            ?? throw new InvalidOperationException("Missing font NotoSans-Bold.ttf");
    }

    public SKTypeface TitleFace(int index) => index switch
    {
        0 => SerifBlack,
        1 => SansBold,
        _ => SerifBold
    };

    public void Dispose()
    {
        SerifBlack.Dispose();
        SerifBold.Dispose();
        SerifMedium.Dispose();
        SansBold.Dispose();
    }
}

internal static class TitleRenderer
{
    private const float W = TrailerPlan.Width;
    private const float H = TrailerPlan.Height;
    private const float CenterX = W / 2f;
    private const float CenterY = 262f;

    private static SKColor Mix(SKColor a, SKColor b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new SKColor(
            (byte)(a.Red + (b.Red - a.Red) * t),
            (byte)(a.Green + (b.Green - a.Green) * t),
            (byte)(a.Blue + (b.Blue - a.Blue) * t),
            (byte)(a.Alpha + (b.Alpha - a.Alpha) * t));
    }

    private static SKColor A(SKColor c, float alpha) =>
        c.WithAlpha((byte)Math.Clamp(alpha * 255f, 0f, 255f));

    private static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);
    private static float Smooth(float v) { v = Clamp01(v); return v * v * (3 - 2 * v); }
    private static float EaseOut(float v) { v = Clamp01(v); return 1 - (1 - v) * (1 - v); }
    private static float EaseOutCubic(float v) { v = Clamp01(v); var u = 1 - v; return 1 - u * u * u; }

    private static SKFont Font(SKTypeface face, float size) => new(face, size)
    {
        Edging = SKFontEdging.Antialias,
        Subpixel = true
    };

    private static SKPaint FillPaint(SKColor color) => new()
    {
        Color = color,
        IsAntialias = true
    };

    private static SKShader Vertical(SKColor top, SKColor bottom, float yTop, float yBottom) =>
        SKShader.CreateLinearGradient(
            new SKPoint(0, yTop), new SKPoint(0, yBottom),
            new[] { top, bottom }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);

    private static float DrawTracked(SKCanvas canvas, string text, float x, float y, float tracking, SKFont font, SKPaint paint, SKTextAlign align)
    {
        if (text.Length == 0) return 0;
        var widths = new float[text.Length];
        var total = 0f;
        for (var i = 0; i < text.Length; i++)
        {
            widths[i] = font.MeasureText(text.Substring(i, 1), paint);
            total += widths[i] + tracking;
        }
        total -= tracking;
        var cx = align switch
        {
            SKTextAlign.Center => x - total / 2f,
            SKTextAlign.Right => x - total,
            _ => x
        };
        for (var i = 0; i < text.Length; i++)
        {
            canvas.DrawText(text.Substring(i, 1), cx, y, SKTextAlign.Left, font, paint);
            cx += widths[i] + tracking;
        }
        return total;
    }

    private static List<string> Wrap(string text, SKFont font, SKPaint paint, float maxWidth, int maxLines)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var current = "";
        foreach (var word in words)
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && font.MeasureText(candidate, paint) > maxWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }
        if (current.Length > 0) lines.Add(current);
        if (lines.Count > maxLines && maxLines > 0)
        {
            var kept = lines.Take(maxLines).ToList();
            var rest = string.Join(" ", lines.Skip(maxLines));
            var last = kept[^1];
            while (last.Length > 1 && font.MeasureText(last + " " + rest, paint) > maxWidth)
                last = last[..^1];
            kept[^1] = last;
            lines = kept;
        }
        return lines;
    }

    private static (float size, List<string> lines) FitTitle(SKTypeface face, string title, float baseSize, float maxWidth)
    {
        using var probe = FillPaint(SKColors.White);
        var singleMin = baseSize * 0.72f;
        for (var size = baseSize; size >= singleMin; size -= 2f)
        {
            using var font = Font(face, size);
            if (font.MeasureText(title, probe) <= maxWidth)
                return (size, new List<string> { title });
        }
        for (var size = baseSize; size >= 26f; size -= 2f)
        {
            using var font = Font(face, size);
            var lines = Wrap(title, font, probe, maxWidth, 2);
            if (lines.Count <= 2 && lines.All(line => font.MeasureText(line, probe) <= maxWidth))
                return (size, lines);
        }
        using var fallbackFont = Font(face, 26f);
        return (26f, Wrap(title, fallbackFont, probe, maxWidth, 2));
    }

    private static void DrawTitleLine(SKCanvas canvas, string text, float x, float y, float tracking, SKFont font, SKPaint gradientPaint, SKColor glowColor, float alpha, SKTextAlign align)
    {
        using var glowPaint = new SKPaint
        {
            IsAntialias = true,
            Color = A(glowColor, 0.55f * alpha),
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 9f)
        };
        DrawTracked(canvas, text, x, y, tracking, font, glowPaint, align);

        using var shadowPaint = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(0, 0, 0, (byte)(175 * alpha))
        };
        DrawTracked(canvas, text, x, y + 3f, tracking, font, shadowPaint, align);

        gradientPaint.IsAntialias = true;
        gradientPaint.Color = new SKColor(0, 0, 0, (byte)Math.Clamp(alpha * 255f, 0f, 255f));
        DrawTracked(canvas, text, x, y, tracking, font, gradientPaint, align);
    }

    public static void Draw(SKCanvas canvas, TrailerPlan plan, double rawTime, TypefaceSet fonts)
    {
        var t = (float)rawTime;
        var hl = plan.Scenes[^1].Palette;
        var warm = Mix(hl.Sun, hl.Accent, 0.35f);
        var face = fonts.TitleFace(plan.TitleTypeface);

        DrawOpeningFade(canvas, t);

        var dim = 0f;
        if (t >= plan.TaglineStart && t < plan.TaglineEnd) dim = MathF.Max(dim, 0.25f);
        if (t >= plan.ActorStart && t < plan.ActorEnd) dim = MathF.Max(dim, 0.32f);
        if (t >= plan.TitleStart) dim = MathF.Max(dim, 0.5f);
        if (dim > 0f) DrawDimBand(canvas, dim);

        DrawTagline(canvas, plan, t, fonts, hl, warm);
        DrawActors(canvas, plan, t, fonts, hl, warm);
        DrawTitle(canvas, plan, t, fonts, face, hl, warm);
        DrawRelease(canvas, plan, t, fonts, hl, warm);
    }

    private static void DrawOpeningFade(SKCanvas canvas, float t)
    {
        var fade = 1f - Smooth(Clamp01(t / 0.45f));
        if (fade <= 0.001f) return;
        using var paint = new SKPaint { Color = new SKColor(0, 0, 0, (byte)(255 * fade)) };
        canvas.DrawRect(new SKRect(0, 0, W, H), paint);
    }

    private static void DrawDimBand(SKCanvas canvas, float strength)
    {
        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, 265), new SKPoint(0, H),
            new[] { new SKColor(0, 0, 0, 0), new SKColor(0, 0, 0, (byte)(255 * 0.5f * strength)), new SKColor(0, 0, 0, (byte)(255 * 0.34f * strength)) },
            new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(new SKRect(0, 265, W, H), paint);
    }

    private static void DrawTagline(SKCanvas canvas, TrailerPlan plan, float t, TypefaceSet fonts, Palette hl, SKColor warm)
    {
        if (t < plan.TaglineStart || t > plan.TaglineEnd) return;
        var pIn = EaseOut(Clamp01((t - (float)plan.TaglineStart) / 0.38f));
        var pOut = Clamp01(((float)plan.TaglineEnd - t) / 0.28f);
        var alpha = MathF.Min(pIn, pOut);
        if (alpha <= 0.001f) return;

        var text = plan.Tagline.ToUpperInvariant();
        var size = 22f;
        using var measure = FillPaint(SKColors.White);
        using var startFont = Font(fonts.SansBold, size);
        var tracking = 4.5f;
        while (size > 13f)
        {
            var total = TrackedWidth(startFont, text, tracking, measure);
            if (total <= 800f) break;
            size -= 1f;
            startFont.Size = size;
        }

        using var font = Font(fonts.SansBold, size);
        var y = 404f;
        if (plan.TaglineStyle == 0)
        {
            using var shader = Vertical(Mix(SKColors.White, hl.Sun, 0.2f), Mix(SKColors.White, warm, 0.45f), y - size, y + 4);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true };
            using var shadow = new SKPaint { Color = new SKColor(0, 0, 0, (byte)(170 * alpha)), IsAntialias = true };
            DrawTracked(canvas, text, CenterX, y + 2, tracking + (1 - pIn) * 3f, font, shadow, SKTextAlign.Center);
            paint.Color = new SKColor(255, 255, 255, (byte)Math.Clamp(alpha * 255f, 0f, 255f));
            DrawTracked(canvas, text, CenterX, y, tracking + (1 - pIn) * 3f, font, paint, SKTextAlign.Center);
        }
        else
        {
            var x = 84f + (1 - pIn) * 18f;
            using var bar = new SKPaint { Color = A(hl.Accent, alpha), IsAntialias = true };
            canvas.DrawRect(new SKRect(62, y - size * 0.82f, 66, y + 5), bar);
            using var paint = new SKPaint { Color = A(Mix(SKColors.White, hl.Sun, 0.25f), alpha), IsAntialias = true };
            using var shadow = new SKPaint { Color = new SKColor(0, 0, 0, (byte)(170 * alpha)), IsAntialias = true };
            DrawTracked(canvas, text, x, y + 2, tracking, font, shadow, SKTextAlign.Left);
            DrawTracked(canvas, text, x, y, tracking, font, paint, SKTextAlign.Left);
        }
    }

    private static float TrackedWidth(SKFont font, string text, float tracking, SKPaint paint)
    {
        var total = 0f;
        for (var i = 0; i < text.Length; i++)
            total += font.MeasureText(text.Substring(i, 1), paint) + tracking;
        return total - tracking;
    }

    private static void DrawActors(SKCanvas canvas, TrailerPlan plan, float t, TypefaceSet fonts, Palette hl, SKColor warm)
    {
        if (t < plan.ActorStart || t > plan.ActorEnd) return;
        var pIn = EaseOut(Clamp01((t - (float)plan.ActorStart) / 0.3f));
        var pOut = Clamp01(((float)plan.ActorEnd - t) / 0.22f);
        var alpha = MathF.Min(pIn, pOut);
        if (alpha <= 0.001f) return;

        var names = string.Join("  ·  ", plan.Actors);
        var label = plan.StarringLabel.ToUpperInvariant();
        using var probe = FillPaint(SKColors.White);

        var nameSize = 26f;
        using var nameFont = Font(fonts.SerifMedium, nameSize);
        while (nameSize > 15f && nameFont.MeasureText(names, probe) > 800f)
        {
            nameSize -= 1f;
            nameFont.Size = nameSize;
        }
        using var labelFont = Font(fonts.SansBold, 12.5f);
        var labelTracking = 4.2f;

        if (plan.ActorsLayout == 0)
        {
            var slide = (1 - pIn) * 12f;
            using var labelPaint = new SKPaint { Color = A(Mix(SKColors.White, hl.Sun, 0.3f), alpha * 0.85f), IsAntialias = true };
            DrawTracked(canvas, label, CenterX, 344 + slide, labelTracking, labelFont, labelPaint, SKTextAlign.Center);

            using var rule = new SKPaint { Color = A(hl.Accent, alpha * 0.8f), IsAntialias = true };
            var half = 36f * pIn;
            canvas.DrawRect(new SKRect(CenterX - half, 353, CenterX + half, 354.4f), rule);

            using var shadow = new SKPaint { Color = new SKColor(0, 0, 0, (byte)(165 * alpha)), IsAntialias = true };
            using var shader = Vertical(SKColors.White, Mix(SKColors.White, hl.Sun, 0.35f), 356, 386);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true, Color = new SKColor(255, 255, 255, (byte)Math.Clamp(alpha * 255f, 0f, 255f)) };
            canvas.DrawText(names, CenterX + 1.5f, 380 + slide + 2f, SKTextAlign.Center, nameFont, shadow);
            canvas.DrawText(names, CenterX, 380 + slide, SKTextAlign.Center, nameFont, paint);
        }
        else
        {
            var x = 84f + (1 - pIn) * 18f;
            using var bar = new SKPaint { Color = A(hl.Accent, alpha), IsAntialias = true };
            canvas.DrawRect(new SKRect(62, 326, 66, 390), bar);
            using var labelPaint = new SKPaint { Color = A(Mix(SKColors.White, hl.Sun, 0.3f), alpha * 0.85f), IsAntialias = true };
            DrawTracked(canvas, label, x, 342, labelTracking, labelFont, labelPaint, SKTextAlign.Left);
            using var shadow = new SKPaint { Color = new SKColor(0, 0, 0, (byte)(165 * alpha)), IsAntialias = true };
            using var paint = new SKPaint { Color = A(Mix(SKColors.White, hl.Sun, 0.18f), alpha), IsAntialias = true };
            canvas.DrawText(names, x + 1.5f, 379 + 2f, SKTextAlign.Left, nameFont, shadow);
            canvas.DrawText(names, x, 379, SKTextAlign.Left, nameFont, paint);
        }
    }

    private static void DrawTitle(SKCanvas canvas, TrailerPlan plan, float t, TypefaceSet fonts, SKTypeface face, Palette hl, SKColor warm)
    {
        if (t < plan.TitleStart) return;
        var local = t - (float)plan.TitleStart;
        var reveal = EaseOutCubic(Clamp01(local / 0.62f));
        var alpha = Clamp01(local / 0.34f);
        if (alpha <= 0.001f) return;

        var title = plan.Title.ToUpperInvariant();
        var topColor = Mix(SKColors.White, hl.Sun, 0.15f);
        var bottomColor = Mix(Mix(SKColors.White, hl.Sun, 0.45f), warm, 0.5f);

        switch (plan.TitleStyle)
        {
            case 0: DrawTitleClassic(canvas, title, face, reveal, alpha, topColor, bottomColor, warm, 60f, 780f); break;
            case 1: DrawTitleLowerThird(canvas, title, face, reveal, alpha, topColor, bottomColor, warm, hl, 54f, 620f); break;
            case 2: DrawTitleWipe(canvas, title, face, reveal, alpha, topColor, bottomColor, warm, hl, 60f, 780f); break;
            case 3: DrawTitleRise(canvas, title, face, reveal, alpha, topColor, bottomColor, warm, hl, 58f, 780f); break;
            case 4: DrawTitleRules(canvas, title, face, reveal, alpha, topColor, bottomColor, warm, hl, 58f, 780f); break;
            default: DrawTitleWords(canvas, title, face, reveal, alpha, local, topColor, bottomColor, warm, 58f, 780f); break;
        }
    }

    private static float[] Baselines(int lineCount, float size)
    {
        if (lineCount <= 1) return new[] { CenterY + size * 0.3f };
        return new[] { CenterY - size * 0.14f, CenterY + size * 0.94f };
    }

    private static void DrawTitleClassic(SKCanvas canvas, string title, SKTypeface face, float reveal, float alpha, SKColor top, SKColor bottom, SKColor glow, float baseSize, float maxWidth)
    {
        var (size, lines) = FitTitle(face, title, baseSize, maxWidth);
        var scale = 0.9f + 0.1f * EaseOut(reveal);
        var tracking = size * 0.04f;
        var baselines = Baselines(lines.Count, size);
        using var font = Font(face, size);
        using var shader = Vertical(top, bottom, CenterY - size * 1.1f, CenterY + size * 0.9f);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };

        canvas.Save();
        canvas.Translate(CenterX, CenterY);
        canvas.Scale(scale);
        canvas.Translate(-CenterX, -CenterY);
        for (var i = 0; i < lines.Count; i++)
            DrawTitleLine(canvas, lines[i], CenterX, baselines[i], tracking, font, paint, glow, alpha, SKTextAlign.Center);
        canvas.Restore();
    }

    private static void DrawTitleLowerThird(SKCanvas canvas, string title, SKTypeface face, float reveal, float alpha, SKColor top, SKColor bottom, SKColor glow, Palette hl, float baseSize, float maxWidth)
    {
        var (size, lines) = FitTitle(face, title, baseSize, maxWidth);
        var tracking = size * 0.035f;
        var shift = (1 - reveal) * 36f;
        var x = 88f + shift;
        var firstBaseline = lines.Count == 1 ? 372f : 344f;
        var baselines = lines.Count == 1
            ? new[] { firstBaseline }
            : new[] { firstBaseline, firstBaseline + size * 1.06f };
        using var font = Font(face, size);
        using var shader = Vertical(top, bottom, firstBaseline - size, baselines[^1] + 6);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };

        using var bar = new SKPaint { IsAntialias = true };
        bar.Color = A(hl.Accent, alpha);
        var barTop = firstBaseline - size * 0.82f;
        var barBottom = baselines[^1] + 8f;
        canvas.DrawRect(new SKRect(64, barTop, 70, barTop + (barBottom - barTop) * reveal), bar);

        for (var i = 0; i < lines.Count; i++)
            DrawTitleLine(canvas, lines[i], x, baselines[i], tracking, font, paint, glow, alpha, SKTextAlign.Left);

        using var underline = new SKPaint { Color = A(hl.Accent, alpha * 0.9f), IsAntialias = true };
        canvas.DrawRect(new SKRect(88, baselines[^1] + 16, 88 + 110 * reveal, baselines[^1] + 19), underline);
    }

    private static void DrawTitleWipe(SKCanvas canvas, string title, SKTypeface face, float reveal, float alpha, SKColor top, SKColor bottom, SKColor glow, Palette hl, float baseSize, float maxWidth)
    {
        var (size, lines) = FitTitle(face, title, baseSize, maxWidth);
        var tracking = size * 0.015f;
        var baselines = Baselines(lines.Count, size);
        using var font = Font(face, size);
        using var shader = Vertical(top, bottom, CenterY - size * 1.1f, CenterY + size * 0.9f);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };

        canvas.Save();
        var halfWidth = (maxWidth * 0.5f + 20f) * reveal;
        canvas.ClipRect(new SKRect(CenterX - halfWidth, CenterY - size * 1.4f, CenterX + halfWidth, CenterY + size * 1.3f));
        for (var i = 0; i < lines.Count; i++)
            DrawTitleLine(canvas, lines[i], CenterX, baselines[i], tracking, font, paint, glow, alpha, SKTextAlign.Center);
        canvas.Restore();

        using var rule = new SKPaint { Color = A(hl.Accent, alpha * 0.95f), IsAntialias = true };
        var ruleY = lines.Count == 1 ? baselines[0] + 20 : (baselines[0] + baselines[1]) * 0.5f - size * 0.28f;
        var half = 170f * reveal;
        canvas.DrawRect(new SKRect(CenterX - half, ruleY, CenterX + half, ruleY + 2.4f), rule);
        using var dot = new SKPaint { Color = A(Mix(SKColors.White, hl.Accent, 0.4f), alpha), IsAntialias = true };
        canvas.DrawCircle(CenterX, ruleY + 1.2f, 4.2f * reveal, dot);
    }

    private static void DrawTitleRise(SKCanvas canvas, string title, SKTypeface face, float reveal, float alpha, SKColor top, SKColor bottom, SKColor glow, Palette hl, float baseSize, float maxWidth)
    {
        var (size, lines) = FitTitle(face, title, baseSize, maxWidth);
        var tracking = size * 0.05f;
        var baselines = Baselines(lines.Count, size);
        using var font = Font(face, size);
        using var shader = Vertical(top, Mix(bottom, hl.Accent, 0.2f), CenterY - size * 1.1f, CenterY + size * 0.9f);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        var eased = EaseOut(reveal);

        canvas.Save();
        canvas.RotateDegrees(-2.2f * (1 - eased * 0.45f), CenterX, CenterY);
        canvas.Translate(0, (1 - eased) * 28f);
        for (var i = 0; i < lines.Count; i++)
            DrawTitleLine(canvas, lines[i], CenterX, baselines[i], tracking, font, paint, glow, alpha, SKTextAlign.Center);
        canvas.Restore();

        using var rule = new SKPaint { Color = A(hl.Accent, alpha), IsAntialias = true };
        var y = baselines[^1] + 18;
        var half = 130f * eased;
        canvas.DrawRect(new SKRect(CenterX - half, y, CenterX + half, y + 2), rule);
        canvas.DrawRect(new SKRect(CenterX - half * 0.55f, y + 6, CenterX + half * 0.55f, y + 7.4f), rule);
    }

    private static void DrawTitleRules(SKCanvas canvas, string title, SKTypeface face, float reveal, float alpha, SKColor top, SKColor bottom, SKColor glow, Palette hl, float baseSize, float maxWidth)
    {
        var (size, lines) = FitTitle(face, title, baseSize, maxWidth);
        var eased = EaseOut(reveal);
        var tracking = size * (0.035f + 0.075f * (1 - eased));
        var baselines = Baselines(lines.Count, size);
        using var font = Font(face, size);
        using var shader = Vertical(top, bottom, CenterY - size * 1.1f, CenterY + size * 0.9f);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };

        using var rule = new SKPaint { Color = A(Mix(SKColors.White, hl.Accent, 0.35f), alpha * 0.9f), IsAntialias = true };
        var topY = baselines[0] - size * 1.0f;
        var bottomY = baselines[^1] + size * 0.3f;
        var half = 240f * eased;
        canvas.DrawRect(new SKRect(CenterX - half, topY, CenterX + half, topY + 1.8f), rule);
        canvas.DrawRect(new SKRect(CenterX - half, bottomY, CenterX + half, bottomY + 1.8f), rule);
        using var diamond = new SKPaint { Color = A(SKColors.White, alpha * 0.9f), IsAntialias = true };
        foreach (var dy in new[] { topY + 0.9f, bottomY + 0.9f })
        {
            using var path = new SKPathBuilder();
            var r = 5f * eased;
            path.MoveTo(CenterX, dy - r);
            path.LineTo(CenterX + r, dy);
            path.LineTo(CenterX, dy + r);
            path.LineTo(CenterX - r, dy);
            path.Close();
            using var builtPath = path.Detach();
            canvas.DrawPath(builtPath, diamond);
        }

        for (var i = 0; i < lines.Count; i++)
            DrawTitleLine(canvas, lines[i], CenterX, baselines[i], tracking, font, paint, glow, alpha, SKTextAlign.Center);
    }

    private static void DrawTitleWords(SKCanvas canvas, string title, SKTypeface face, float reveal, float alpha, float local, SKColor top, SKColor bottom, SKColor glow, float baseSize, float maxWidth)
    {
        var (size, lines) = FitTitle(face, title, baseSize, maxWidth);
        var baselines = Baselines(lines.Count, size);
        using var font = Font(face, size);
        using var shader = Vertical(top, bottom, CenterY - size * 1.1f, CenterY + size * 0.9f);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        using var probe = FillPaint(SKColors.White);
        var spaceWidth = font.MeasureText(" ", probe);
        var wordIndex = 0;

        for (var i = 0; i < lines.Count; i++)
        {
            var words = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var widths = words.Select(w => font.MeasureText(w, probe)).ToArray();
            var total = widths.Sum() + spaceWidth * Math.Max(0, words.Length - 1);
            var x = CenterX - total / 2f;
            for (var w = 0; w < words.Length; w++)
            {
                var delay = wordIndex * 0.075f;
                var wp = EaseOutCubic(Clamp01((local - delay) / 0.42f));
                var wa = Clamp01((local - delay) / 0.3f);
                if (wp > 0.001f)
                {
                    var oy = (1 - wp) * 18f;
                    using var glowPaint = new SKPaint
                    {
                        IsAntialias = true,
                        Color = A(glow, 0.5f * wa),
                        MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 9f)
                    };
                    canvas.DrawText(words[w], x, baselines[i] + oy, SKTextAlign.Left, font, glowPaint);
                    using var shadowPaint = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, (byte)(175 * wa)) };
                    canvas.DrawText(words[w], x, baselines[i] + oy + 3f, SKTextAlign.Left, font, shadowPaint);
                    using var wpPaint = new SKPaint { Shader = shader, IsAntialias = true, Color = new SKColor(255, 255, 255, (byte)Math.Clamp(wa * 255f, 0f, 255f)) };
                    canvas.DrawText(words[w], x, baselines[i] + oy, SKTextAlign.Left, font, wpPaint);
                }
                x += widths[w] + spaceWidth;
                wordIndex++;
            }
        }
    }

    private static void DrawRelease(SKCanvas canvas, TrailerPlan plan, float t, TypefaceSet fonts, Palette hl, SKColor warm)
    {
        if (t < plan.ReleaseStart) return;
        var local = t - (float)plan.ReleaseStart;
        var p = EaseOut(Clamp01(local / 0.45f));
        if (p <= 0.001f) return;

        var text = plan.ReleaseLine.ToUpperInvariant();
        var tracking = 4.6f + (1 - p) * 3f;
        using var font = Font(fonts.SansBold, 17.5f);
        using var measure = FillPaint(SKColors.White);
        var width = TrackedWidth(font, text, tracking, measure);
        var color = Mix(SKColors.White, hl.Sun, 0.35f);
        var y = 438f;

        using var shadow = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, (byte)(175 * p)) };
        using var paint = new SKPaint { IsAntialias = true, Color = A(color, p) };
        using var line = new SKPaint { IsAntialias = true, Color = A(hl.Accent, p * 0.95f) };

        if (plan.TaglineStyle == 0)
        {
            DrawTracked(canvas, text, CenterX, y + 2, tracking, font, shadow, SKTextAlign.Center);
            DrawTracked(canvas, text, CenterX, y, tracking, font, paint, SKTextAlign.Center);
            var gap = width / 2f + 16f;
            var len = 34f * p;
            canvas.DrawRect(new SKRect(CenterX - gap - len, y - 7, CenterX - gap, y - 5.2f), line);
            canvas.DrawRect(new SKRect(CenterX + gap, y - 7, CenterX + gap + len, y - 5.2f), line);
        }
        else
        {
            DrawTracked(canvas, text, 84, y + 2, tracking, font, shadow, SKTextAlign.Left);
            DrawTracked(canvas, text, 84, y, tracking, font, paint, SKTextAlign.Left);
            canvas.DrawRect(new SKRect(62, y - 13, 66, y + 3), line);
        }
    }
}
