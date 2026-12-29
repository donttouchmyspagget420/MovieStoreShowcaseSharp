using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

internal static class SceneRenderer
{
    private const float W = TrailerPlan.Width;
    private const float H = TrailerPlan.Height;
    private const float Tau = MathF.PI * 2f;

    public static void Draw(SKCanvas canvas, ScenePlan scene, double time)
    {
        var progress = (float)Math.Clamp((time - scene.Start) / Math.Max(0.001, scene.End - scene.Start), 0, 1);
        var local = (float)(time - scene.Start);
        var zoom = (float)(scene.ZoomStart + (scene.ZoomEnd - scene.ZoomStart) * progress);
        var panX = (float)(scene.PanXStart + (scene.PanXEnd - scene.PanXStart) * progress) * W;
        var panY = (float)(scene.PanYStart + (scene.PanYEnd - scene.PanYStart) * progress) * H;

        canvas.Save();
        canvas.Translate(W / 2 + panX, H / 2 + panY);
        canvas.Scale(zoom);
        canvas.Translate(-W / 2, -H / 2);

        switch (scene.Type)
        {
            case SceneType.Mountains: DrawMountains(canvas, scene, local); break;
            case SceneType.Ocean: DrawOcean(canvas, scene, local); break;
            case SceneType.City: DrawCity(canvas, scene, local); break;
            case SceneType.Forest: DrawForest(canvas, scene, local); break;
            case SceneType.Space: DrawSpace(canvas, scene, local); break;
            case SceneType.Rain: DrawRain(canvas, scene, local); break;
            case SceneType.Desert: DrawDesert(canvas, scene, local); break;
            case SceneType.Aurora: DrawAurora(canvas, scene, local); break;
        }

        canvas.Restore();
    }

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

    private static float Noise(int n)
    {
        unchecked
        {
            uint x = (uint)n * 747796405u + 2891336453u;
            x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0xFFFFFF) / 16777215f;
        }
    }

    private static void DrawPath(SKCanvas c, SKPathBuilder builder, SKPaint paint)
    {
        using var path = builder.Detach();
        c.DrawPath(path, paint);
    }

    private static void ClipPath(SKCanvas c, SKPathBuilder builder)
    {
        using var path = builder.Detach();
        c.ClipPath(path);
    }

    private static void FillGradient(SKCanvas c, SKRect rect, SKColor top, SKColor bottom)
    {
        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, rect.Top), new SKPoint(0, rect.Bottom),
            new[] { top, bottom }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        c.DrawRect(rect, paint);
    }

    private static void DrawSky(SKCanvas c, Palette p, float horizon = 1f)
    {
        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, -40), new SKPoint(0, H * horizon),
            new[] { p.SkyTop, Mix(p.SkyTop, p.SkyBottom, 0.55f), p.SkyBottom },
            new[] { 0f, 0.58f, 1f }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        c.DrawRect(new SKRect(-60, -60, W + 60, H * horizon + 2), paint);
    }

    private static void DrawStars(SKCanvas c, List<Star> stars, float time, float drift = 0f)
    {
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var star in stars)
        {
            var twinkle = 0.55f + 0.45f * MathF.Sin(time * star.Speed + star.Phase);
            var x = ((star.X + time * drift * (0.3f + star.Layer)) % 1f + 1f) % 1f * W;
            var y = star.Y * H;
            var alpha = Clamp01(star.Brightness * twinkle);
            paint.Color = A(Mix(SKColors.White, new SKColor(0xff, 0xe9, 0xc4), star.Layer * 0.5f), alpha);
            c.DrawCircle(x, y, star.Size * (0.75f + 0.35f * twinkle), paint);
            if (star.Size > 1.9f)
            {
                paint.Color = A(new SKColor(0xff, 0xf2, 0xd0), alpha * 0.28f);
                c.DrawCircle(x, y, star.Size * 2.4f, paint);
            }
        }
    }

    private static void DrawSun(SKCanvas c, Palette p, float x, float y, float radius, float halo = 1f)
    {
        using var glowShader = SKShader.CreateRadialGradient(
            new SKPoint(x, y), radius * 5.2f,
            new[] { A(p.Sun, 0.42f * halo), A(p.Accent, 0.18f * halo), A(p.Accent, 0f) },
            new[] { 0f, 0.35f, 1f }, SKShaderTileMode.Clamp);
        using var glowPaint = new SKPaint { Shader = glowShader, IsAntialias = true };
        c.DrawCircle(x, y, radius * 5.2f, glowPaint);

        using var discShader = SKShader.CreateRadialGradient(
            new SKPoint(x - radius * 0.25f, y - radius * 0.25f), radius * 1.25f,
            new[] { Mix(p.Sun, SKColors.White, 0.55f), p.Sun, Mix(p.Sun, p.Accent, 0.55f) },
            new[] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
        using var discPaint = new SKPaint { Shader = discShader, IsAntialias = true };
        c.DrawCircle(x, y, radius, discPaint);
    }

    private static void DrawClouds(SKCanvas c, List<Cloud> clouds, Palette p, float time, float alphaScale = 1f)
    {
        using var paint = new SKPaint { IsAntialias = true };
        for (var i = 0; i < clouds.Count; i++)
        {
            var cloud = clouds[i];
            var x = ((cloud.X + time * cloud.Speed) % 1.45f + 0.1f) * W;
            var y = cloud.Y * H;
            var color = Mix(p.Haze, p.Sun, 0.35f + 0.25f * MathF.Sin(i * 1.7f));
            paint.Color = A(color, cloud.Alpha * alphaScale);
            c.DrawOval(x, y, cloud.W, cloud.H * 0.55f, paint);
            paint.Color = A(color, cloud.Alpha * alphaScale * 0.8f);
            c.DrawOval(x - cloud.W * 0.38f, y + cloud.H * 0.12f, cloud.W * 0.62f, cloud.H * 0.45f, paint);
            c.DrawOval(x + cloud.W * 0.34f, y + cloud.H * 0.05f, cloud.W * 0.55f, cloud.H * 0.42f, paint);
            c.DrawOval(x + cloud.W * 0.05f, y - cloud.H * 0.3f, cloud.W * 0.5f, cloud.H * 0.5f, paint);
        }
    }

    private static void DrawRidge(SKCanvas c, float[] ridge, float topY, SKColor top, SKColor bottom, SKColor rim, float rimAlpha, float rimWidth = 1.6f)
    {
        using var path = new SKPathBuilder();
        var count = ridge.Length;
        path.MoveTo(-40, H + 40);
        path.LineTo(-40, ridge[0] * H + topY);
        for (var i = 1; i < count; i++)
        {
            var px = -40 + (W + 80) * (i - 1) / (count - 1);
            var x = -40 + (W + 80) * i / (count - 1);
            var py = ridge[i - 1] * H + topY;
            var y = ridge[i] * H + topY;
            path.QuadTo(px, py, (px + x) / 2, (py + y) / 2);
        }
        path.LineTo(W + 40, ridge[^1] * H + topY);
        path.LineTo(W + 40, H + 40);
        path.Close();

        using var fillShader = SKShader.CreateLinearGradient(
            new SKPoint(0, ridge.Min() * H + topY), new SKPoint(0, H),
            new[] { top, bottom }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = fillShader, IsAntialias = true };
        DrawPath(c, path, paint);

        using var rimPaint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeWidth = rimWidth,
            IsAntialias = true,
            Color = A(rim, rimAlpha)
        };
        using var rimPath = new SKPathBuilder();
        rimPath.MoveTo(-40, ridge[0] * H + topY);
        for (var i = 1; i < count; i++)
        {
            var px = -40 + (W + 80) * (i - 1) / (count - 1);
            var x = -40 + (W + 80) * i / (count - 1);
            var py = ridge[i - 1] * H + topY;
            var y = ridge[i] * H + topY;
            rimPath.QuadTo(px, py, (px + x) / 2, (py + y) / 2);
        }
        rimPath.LineTo(W + 40, ridge[^1] * H + topY);
        DrawPath(c, rimPath, rimPaint);
    }

    private static void DrawBirdsFlock(SKCanvas c, List<Particle> birds, Palette p, float time)
    {
        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.7f,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true,
            Color = A(Mix(p.Foreground, p.Near, 0.35f), 0.8f)
        };
        foreach (var b in birds)
        {
            var x = (((b.X + time * b.A) % 1.25f) - 0.1f) * W;
            var y = b.Y * H + MathF.Sin(time * 1.3f + b.B) * 7f;
            var flap = MathF.Sin(time * b.C + b.B) * (b.D * 0.55f);
            var span = b.D * 1.9f;
            using var path = new SKPathBuilder();
            path.MoveTo(x - span, y - flap);
            path.QuadTo(x - span * 0.45f, y - b.D * 0.7f, x, y);
            path.QuadTo(x + span * 0.45f, y - b.D * 0.7f, x + span, y - flap);
            DrawPath(c, path, paint);
        }
    }

    private static void DrawPine(SKCanvas c, float x, float baseY, float height, float width, SKColor color)
    {
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        var trunkW = Math.Max(2.5f, width * 0.09f);
        c.DrawRect(new SKRect(x - trunkW / 2, baseY - height * 0.25f, x + trunkW / 2, baseY + 6), paint);
        var layers = 3 + (int)(width / 40);
        var top = baseY - height;
        for (var i = 0; i < layers; i++)
        {
            var f = (i + 1f) / layers;
            var layerTop = top + height * 0.72f * (i / (float)layers) * 0.82f;
            var layerBottom = layerTop + height * 0.42f * (0.72f + 0.28f * f);
            var half = width * 0.5f * (0.42f + 0.62f * f);
            using var path = new SKPathBuilder();
            path.MoveTo(x, layerTop);
            path.LineTo(x + half, Math.Min(layerBottom, baseY + 2));
            path.LineTo(x - half, Math.Min(layerBottom, baseY + 2));
            path.Close();
            DrawPath(c, path, paint);
        }
    }

    private static void DrawTrees(SKCanvas c, List<Tree> trees, int layer, SKColor color)
    {
        foreach (var tree in trees)
        {
            if (tree.Layer != layer) continue;
            DrawPine(c, tree.X, tree.BaseY, tree.Height, tree.Width, color);
        }
    }

    private static void DrawGlowDot(SKCanvas c, float x, float y, float radius, SKColor color, float alpha)
    {
        using var shader = SKShader.CreateRadialGradient(
            new SKPoint(x, y), radius,
            new[] { A(color, alpha), A(color, alpha * 0.35f), A(color, 0f) },
            new[] { 0f, 0.4f, 1f }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        c.DrawCircle(x, y, radius, paint);
    }

    private static void DrawBottomHaze(SKCanvas c, Palette p, float fromY, float alpha, SKColor? color = null)
    {
        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, fromY), new SKPoint(0, H),
            new[] { A(color ?? p.Haze, 0f), A(color ?? p.Haze, alpha) },
            new[] { 0f, 1f }, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        c.DrawRect(new SKRect(0, fromY, W, H), paint);
    }

    private static void DrawMountains(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        DrawSky(c, p);
        var horizon = 0.64f;
        using (var glowShader = SKShader.CreateLinearGradient(
            new SKPoint(0, H * 0.2f), new SKPoint(0, H * horizon),
            new[] { A(p.Haze, 0f), A(p.Haze, 0.42f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var glowPaint = new SKPaint { Shader = glowShader, IsAntialias = true })
            c.DrawRect(new SKRect(-40, 0, W + 40, H * horizon + 20), glowPaint);

        if (s.Stars.Count > 0) DrawStars(c, s.Stars, local, 0.004f);
        DrawSun(c, p, (float)s.P[0] * W, (float)s.P[1] * H, (float)s.P[2], 0.9f);
        DrawClouds(c, s.Clouds, p, local, 0.9f);

        for (var i = 0; i < s.Ridges.Length; i++)
        {
            var top = Mix(p.Far, p.Haze, 0.34f - i * 0.1f);
            if (i == 1) top = Mix(p.Mid, p.Haze, 0.2f);
            if (i == 2) top = Mix(p.Near, p.Haze, 0.08f);
            if (i == 3) top = Mix(p.Foreground, p.Near, 0.12f);
            var bottom = i == 0 ? Mix(p.Far, p.Mid, 0.4f) : i == 1 ? Mix(p.Mid, p.Near, 0.5f) : i == 2 ? Mix(p.Near, p.Foreground, 0.55f) : p.Foreground;
            DrawRidge(c, s.Ridges[i], 0f, top, bottom, Mix(p.Haze, p.Sun, 0.45f), 0.55f - i * 0.11f, 2.0f - i * 0.3f);
        }

        DrawBottomHaze(c, p, H * 0.7f, 0.38f);
        DrawBirdsFlock(c, s.Birds, p, local);
        DrawTrees(c, s.Trees, 3, p.Foreground);
        using var groundShader = SKShader.CreateLinearGradient(
            new SKPoint(0, H * 0.82f), new SKPoint(0, H),
            new[] { A(p.Foreground, 0f), A(p.Foreground, 0.96f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
        using var groundPaint = new SKPaint { Shader = groundShader, IsAntialias = true };
        c.DrawRect(new SKRect(-40, H * 0.82f, W + 40, H + 40), groundPaint);
    }

    private static void DrawOcean(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        var horizon = (float)s.P[1] * H;
        DrawSky(c, p, horizon / H);
        if (s.Stars.Count > 0) DrawStars(c, s.Stars, local, 0.003f);
        var sunX = (float)s.P[0] * W;
        DrawSun(c, p, sunX, horizon - 34f, (float)s.P[2] * 0.95f, 0.95f);
        DrawClouds(c, s.Clouds, p, local, 0.8f);

        using (var island = new SKPathBuilder())
        {
            var ridge = s.Ridges[0];
            float PeakY(float v, float centerX, float width, float amp) =>
                horizon - Math.Max(0f, (v - 0.56f)) * amp;
            island.MoveTo(-40, horizon + 2);
            for (var i = 0; i < ridge.Length; i++)
            {
                var x = (float)(0.18 + 0.64 * i / (ridge.Length - 1)) * W;
                var y = PeakY(ridge[i], x, 0, H * 1.35f);
                island.LineTo(x, Math.Min(y, horizon));
            }
            island.LineTo(W * 0.86f, horizon + 2);
            island.Close();
            using var islandPaint = new SKPaint { Color = Mix(p.Mid, p.Haze, 0.34f), IsAntialias = true };
            DrawPath(c, island, islandPaint);
        }

        using (var seaShader = SKShader.CreateLinearGradient(
            new SKPoint(0, horizon), new SKPoint(0, H),
            new[] { Mix(p.SkyBottom, p.Haze, 0.45f), Mix(p.SkyBottom, p.Mid, 0.45f), Mix(p.Mid, p.Foreground, 0.72f), p.Foreground },
            new[] { 0f, 0.22f, 0.62f, 1f }, SKShaderTileMode.Clamp))
        using (var seaPaint = new SKPaint { Shader = seaShader, IsAntialias = true })
            c.DrawRect(new SKRect(-40, horizon, W + 40, H + 40), seaPaint);

        using (var horizonGlow = SKShader.CreateLinearGradient(
            new SKPoint(0, horizon - 8), new SKPoint(0, horizon + 80),
            new[] { A(p.Sun, 0.38f), A(p.Sun, 0f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var hg = new SKPaint { Shader = horizonGlow, IsAntialias = true })
            c.DrawRect(new SKRect(-40, horizon - 8, W + 40, horizon + 80), hg);

        using (var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round })
        {
            for (var i = 0; i < 34; i++)
            {
                var f = i / 33f;
                var y = horizon + 4 + MathF.Pow(f, 1.55f) * (H - horizon);
                var half = (6 + f * 78) * (0.55f + 0.45f * MathF.Sin(local * (2.2f + f * 2.5f) + i * 1.9f));
                var alpha = (0.42f - f * 0.22f) * (0.65f + 0.35f * MathF.Sin(local * 2.4f + i * 2.3f));
                paint.Color = A(Mix(p.Sun, p.Accent, f * 0.5f), alpha);
                paint.StrokeWidth = 2.6f + f * 3.4f;
                c.DrawLine(sunX - half, y, sunX + half, y, paint);
            }

            foreach (var wave in s.Particles)
            {
                var x = (((wave.X + local * wave.B * 6f) % 1.12f) - 0.06f) * W;
                var fy = (float)wave.Y;
                var y = horizon + 8 + fy * (H - horizon - 8);
                var len = (float)wave.A * (0.35f + 0.95f * fy);
                var shimmer = 0.35f + 0.65f * MathF.Abs(MathF.Sin(local * (1.3f + wave.D * 2f) + wave.C));
                paint.Color = A(Mix(p.Haze, p.Sun, 0.35f + fy * 0.35f), shimmer * (0.16f + fy * 0.26f));
                paint.StrokeWidth = 1.2f + fy * 1.9f;
                var bend = MathF.Sin(local * 1.2f + wave.C) * 4f;
                c.DrawLine(x - len, y + bend * 0.3f, x + len, y - bend * 0.3f, paint);
            }
        }

        if (s.Variant % 2 == 0)
        {
            var boatX = (float)(s.P[0] * 0.6 + 0.2) * W + local * 9f;
            var boatY = horizon - 26f;
            using var boatPaint = new SKPaint { Color = A(p.Foreground, 0.88f), IsAntialias = true };
            using var sailPaint = new SKPaint { Color = A(Mix(p.Foreground, p.Accent, 0.25f), 0.82f), IsAntialias = true };
            using var hull = new SKPathBuilder();
            hull.MoveTo(boatX - 22, boatY);
            hull.LineTo(boatX + 24, boatY);
            hull.LineTo(boatX + 16, boatY + 8);
            hull.LineTo(boatX - 15, boatY + 8);
            hull.Close();
            DrawPath(c, hull, boatPaint);
            c.DrawRect(new SKRect(boatX - 1, boatY - 36, boatX + 1.5f, boatY), boatPaint);
            using var sail = new SKPathBuilder();
            sail.MoveTo(boatX + 2, boatY - 34);
            sail.LineTo(boatX + 21, boatY - 4);
            sail.LineTo(boatX + 2, boatY - 4);
            sail.Close();
            DrawPath(c, sail, sailPaint);
            using var sail2 = new SKPathBuilder();
            sail2.MoveTo(boatX - 3, boatY - 28);
            sail2.LineTo(boatX - 17, boatY - 4);
            sail2.LineTo(boatX - 3, boatY - 4);
            sail2.Close();
            DrawPath(c, sail2, sailPaint);
        }

        DrawBirdsFlock(c, s.Birds, p, local);
        DrawBottomHaze(c, p, H * 0.78f, 0.22f, p.Foreground);
    }

    private static SKColor BuildingColor(Palette p, int layer) => layer switch
    {
        0 => Mix(p.Mid, p.Haze, 0.28f),
        1 => Mix(p.Near, p.Haze, 0.12f),
        _ => p.Foreground
    };

    private static void DrawWindows(SKCanvas c, ScenePlan s, float local, float intensity)
    {
        var p = s.Palette;
        using var paint = new SKPaint { IsAntialias = true };
        for (var bi = 0; bi < s.Buildings.Count; bi++)
        {
            var b = s.Buildings[bi];
            if (b.Windows.Length == 0) continue;
            var cellW = b.Width / b.Cols;
            var cellH = b.Height / b.Rows;
            var winW = Math.Max(1.6f, cellW * 0.5f);
            var winH = Math.Max(1.8f, cellH * 0.46f);
            for (var r = 0; r < b.Rows; r++)
            {
                for (var col = 0; col < b.Cols; col++)
                {
                    var state = b.Windows[r * b.Cols + col];
                    if (state == 0) continue;
                    var hash = (uint)(bi * 73856093 ^ r * 19349663 ^ col * 83492791);
                    var flicker = 0.72f + 0.28f * MathF.Sin(local * (1.5f + (hash % 5) * 0.7f) + (hash % 13));
                    if ((hash % 11) == 0 && MathF.Sin(local * 7.3f + (hash % 29)) > 0.86f) flicker *= 0.35f;
                    var color = state switch
                    {
                        1 => Mix(p.Sun, SKColors.White, 0.25f),
                        2 => Mix(p.Accent, p.Sun, 0.3f),
                        _ => Mix(p.Haze, SKColors.White, 0.3f)
                    };
                    paint.Color = A(color, (0.45f + (state - 1) * 0.18f) * flicker * intensity);
                    var x = b.X + col * cellW + (cellW - winW) * 0.5f;
                    var y = b.BaseY - b.Height + r * cellH + (cellH - winH) * 0.5f;
                    c.DrawRect(new SKRect(x, y, x + winW, y + winH), paint);
                }
            }
        }
    }

    private static void DrawNeon(SKCanvas c, ScenePlan s, float local, float scale = 1f)
    {
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var b in s.Buildings)
        {
            if (!b.Neon) continue;
            var hash = (uint)(b.X * 13f);
            var flicker = 0.78f + 0.22f * MathF.Sin(local * 9f + b.FlickerPhase);
            if ((hash % 7) == 0 && MathF.Sin(local * 19f + b.FlickerPhase) > 0.9f) flicker *= 0.3f;
            var color = b.NeonColor;
            using var glowShader = SKShader.CreateRadialGradient(
                new SKPoint(b.NeonX + b.NeonW * 0.5f, b.NeonY + b.NeonH * 0.5f), Math.Max(b.NeonW, b.NeonH) * 0.9f,
                new[] { A(color, 0.36f * flicker), A(color, 0f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
            using var glowPaint = new SKPaint { Shader = glowShader, IsAntialias = true };
            c.DrawOval(b.NeonX + b.NeonW * 0.5f, b.NeonY + b.NeonH * 0.5f, b.NeonW * 0.9f, b.NeonH * 2.2f, glowPaint);

            paint.Color = A(color, 0.75f * flicker * scale);
            c.DrawRoundRect(new SKRect(b.NeonX - 3, b.NeonY - 3, b.NeonX + b.NeonW + 3, b.NeonY + b.NeonH + 3), 4, 4, paint);
            paint.Color = A(Mix(color, SKColors.White, 0.62f), 0.95f * flicker);
            c.DrawRoundRect(new SKRect(b.NeonX, b.NeonY, b.NeonX + b.NeonW, b.NeonY + b.NeonH), 2.5f, 2.5f, paint);
        }
    }

    private static void DrawCity(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        DrawSky(c, p);
        if (s.Stars.Count > 0) DrawStars(c, s.Stars, local, 0.002f);
        var sunY = (float)s.P[1] * H;
        DrawSun(c, p, (float)s.P[0] * W, sunY, MathF.Max(22f, (float)s.P[2] * 0.55f), 0.7f);
        DrawClouds(c, s.Clouds, p, local, 0.7f);

        using (var haze = SKShader.CreateLinearGradient(
            new SKPoint(0, H * 0.45f), new SKPoint(0, H * 0.9f),
            new[] { A(p.Haze, 0f), A(p.Haze, 0.38f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var hp = new SKPaint { Shader = haze, IsAntialias = true })
            c.DrawRect(new SKRect(0, H * 0.45f, W, H), hp);

        for (var layer = 0; layer < 3; layer++)
        {
            using var paint = new SKPaint { IsAntialias = true, Color = BuildingColor(p, layer) };
            using var rim = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.2f,
                Color = A(Mix(p.Haze, p.Accent, 0.3f), 0.26f - layer * 0.06f)
            };
            foreach (var b in s.Buildings)
            {
                if (b.Layer != layer) continue;
                var rect = new SKRect(b.X, b.BaseY - b.Height, b.X + b.Width, b.BaseY + 4);
                c.DrawRect(rect, paint);
                c.DrawLine(b.X, rect.Top, b.X + b.Width, rect.Top, rim);
                if (b.Height > 70 && layer < 2)
                {
                    var spireW = MathF.Max(2f, b.Width * 0.08f);
                    var spireH = b.Height * 0.1f;
                    c.DrawRect(new SKRect(b.X + b.Width * 0.5f - spireW / 2, rect.Top - spireH, b.X + b.Width * 0.5f + spireW / 2, rect.Top), paint);
                }
            }
        }

        DrawWindows(c, s, local, 1f);
        DrawNeon(c, s, local, 1f);

        var streetY = H * 0.865f;
        using (var streetShader = SKShader.CreateLinearGradient(
            new SKPoint(0, streetY), new SKPoint(0, H),
            new[] { Mix(p.Foreground, p.Mid, 0.2f), p.Foreground }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var sp = new SKPaint { Shader = streetShader, IsAntialias = true })
            c.DrawRect(new SKRect(-40, streetY, W + 40, H + 40), sp);

        using (var wp = new SKPaint { IsAntialias = true })
        {
            foreach (var car in s.Particles)
            {
                var direction = car.C;
                var x = ((((car.X + local * car.B / 800f * direction) % 1.4f) + 1.4f) % 1.4f - 0.2f) * W;
                var y = streetY + 8 + (float)car.D * (H - streetY - 14);
                var len = 34f + (float)car.A * 210f;
                var color = direction > 0 ? Mix(p.Sun, SKColors.White, 0.55f) : new SKColor(0xff, 0x4b, 0x3c);
                using var shader = SKShader.CreateLinearGradient(
                    new SKPoint(x - len * direction, y), new SKPoint(x + 4 * direction, y),
                    new[] { A(color, 0f), A(color, 0.72f), A(Mix(color, SKColors.White, 0.5f), 0.95f) },
                    new[] { 0f, 0.7f, 1f }, SKShaderTileMode.Clamp);
                using var cp = new SKPaint { Shader = shader, IsAntialias = true };
                c.DrawRoundRect(new SKRect(MathF.Min(x, x - len * direction), y - 1.8f, MathF.Max(x, x - len * direction) + 3, y + 1.8f), 2, 2, cp);
            }
        }

        DrawBottomHaze(c, p, H * 0.82f, 0.26f, p.Foreground);
    }

    private static void DrawForest(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        DrawSky(c, p);
        if (s.Stars.Count > 0) DrawStars(c, s.Stars, local, 0.002f);
        var sunX = (float)s.P[0] * W;
        var sunY = (float)s.P[1] * H;
        DrawSun(c, p, sunX, sunY, (float)s.P[2], 1f);
        DrawClouds(c, s.Clouds, p, local, 0.6f);
        DrawBottomHaze(c, p, H * 0.5f, 0.55f);

        DrawTrees(c, s.Trees, 0, Mix(p.Far, p.Haze, 0.42f));

        using (var fogPaint = new SKPaint { IsAntialias = true })
        {
            for (var i = 0; i < 5; i++)
            {
                var fy = 0.62f + i * 0.07f;
                var fx = 0.5f + 0.45f * MathF.Sin(local * (0.22f + i * 0.05f) + i * 1.9f + (float)s.P[4]);
                fogPaint.Color = A(Mix(p.Haze, p.Sun, 0.25f), 0.12f + 0.04f * MathF.Sin(local * 0.4f + i));
                c.DrawOval(fx * W, fy * H, W * (0.55f + 0.12f * MathF.Sin(i * 2.1f)), H * 0.06f, fogPaint);
            }
        }

        using (var rayPaint = new SKPaint { IsAntialias = true })
        {
            for (var i = 0; i < 4; i++)
            {
                var spread = (float)s.P[3] * 2.6f + 0.012f * i;
                var beat = 0.5f + 0.5f * MathF.Sin(local * 0.5f + i * 1.3f);
                rayPaint.Color = A(Mix(p.Sun, p.Haze, 0.3f), 0.05f + 0.06f * beat);
                var x0 = sunX + (i - 1.5f) * 26;
                var y0 = sunY + 10;
                using var ray = new SKPathBuilder();
                ray.MoveTo(x0 - 7, y0);
                ray.LineTo(x0 + 7, y0);
                ray.LineTo(W * 0.9f + spread * H, H);
                ray.LineTo(W * 0.5f + spread * H, H);
                ray.Close();
                DrawPath(c, ray, rayPaint);
            }
        }

        DrawTrees(c, s.Trees, 1, Mix(p.Near, p.Haze, 0.12f));
        DrawBottomHaze(c, p, H * 0.68f, 0.5f);

        using (var mound = SKShader.CreateRadialGradient(
            new SKPoint(W * 0.5f, H * 1.15f), W * 0.7f,
            new[] { Mix(p.Foreground, p.Near, 0.25f), p.Foreground }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var mp = new SKPaint { Shader = mound, IsAntialias = true })
            c.DrawRect(new SKRect(-40, H * 0.86f, W + 40, H + 40), mp);

        DrawTrees(c, s.Trees, 2, p.Foreground);

        foreach (var particle in s.Particles)
        {
            var x = (float)((particle.X + MathF.Sin(local * (0.3f + particle.D * 0.3f) + particle.B) * 0.025f + local * particle.A * 0.35f) % 1.05) * W;
            var y = (particle.Y * H + MathF.Sin(local * (0.5f + particle.D * 0.4f) + particle.B * 1.7f) * 22f) % H;
            var pulse = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(local * particle.C + particle.B * 2f), 2f);
            DrawGlowDot(c, x, y, 5f + particle.C * 3.4f, Mix(p.Accent, p.Sun, 0.35f), 0.75f * pulse);
        }
    }

    private static void DrawNebula(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        foreach (var cloud in s.Clouds)
        {
            var x = (((cloud.X + local * cloud.Speed * 0.3f) % 1.2f) + 1.2f) % 1.2f * W;
            var y = cloud.Y * H;
            var colorA = Mix(p.Sun, p.Accent, 0.35f);
            using var shader = SKShader.CreateRadialGradient(
                new SKPoint(x, y), cloud.W * 0.85f,
                new[] { A(colorA, cloud.Alpha * 1.25f), A(p.Accent, cloud.Alpha * 0.55f), A(p.Accent, 0f) },
                new[] { 0f, 0.45f, 1f }, SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader, IsAntialias = true };
            c.DrawOval(x, y, cloud.W, cloud.H * 0.7f, paint);
        }
    }

    private static void DrawSpace(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        DrawSky(c, p);
        DrawNebula(c, s, local);
        DrawStars(c, s.Stars, local, 0.005f);

        var planetX = (float)s.P[0] * W + local * 4f;
        var planetY = (float)s.P[1] * H;
        var radius = (float)s.P[2];
        var ringed = s.P[5] > 0.5;

        if (ringed)
        {
            c.Save();
            c.RotateDegrees(-17f, planetX, planetY);
            using var ringPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 5.5f,
                IsAntialias = true,
                Color = A(Mix(p.Haze, p.Sun, 0.35f), 0.38f)
            };
            c.DrawOval(new SKRect(planetX - radius * 1.85f, planetY - radius * 0.42f, planetX + radius * 1.85f, planetY + radius * 0.42f), ringPaint);
            ringPaint.StrokeWidth = 2f;
            ringPaint.Color = A(Mix(p.Sun, SKColors.White, 0.3f), 0.35f);
            c.DrawOval(new SKRect(planetX - radius * 2.05f, planetY - radius * 0.48f, planetX + radius * 2.05f, planetY + radius * 0.48f), ringPaint);
            c.Restore();
        }

        using (var bodyShader = SKShader.CreateRadialGradient(
            new SKPoint(planetX - radius * 0.42f, planetY - radius * 0.45f), radius * 1.65f,
            new[] { Mix(p.Sun, SKColors.White, 0.35f), p.Sun, Mix(p.Accent, p.Mid, 0.45f), Mix(p.Mid, p.Foreground, 0.75f) },
            new[] { 0f, 0.28f, 0.62f, 1f }, SKShaderTileMode.Clamp))
        using (var bodyPaint = new SKPaint { Shader = bodyShader, IsAntialias = true })
            c.DrawCircle(planetX, planetY, radius, bodyPaint);

        using (var shadeShader = SKShader.CreateRadialGradient(
            new SKPoint(planetX + radius * 0.62f, planetY + radius * 0.55f), radius * 1.95f,
            new[] { A(p.Foreground, 0f), A(p.Foreground, 0.1f), A(p.Foreground, 0.82f), A(p.Foreground, 0.95f) },
            new[] { 0f, 0.42f, 0.78f, 1f }, SKShaderTileMode.Clamp))
        using (var shadePaint = new SKPaint { Shader = shadeShader, IsAntialias = true })
        {
            c.Save();
            using var clip = new SKPathBuilder();
            clip.AddCircle(planetX, planetY, radius);
            ClipPath(c, clip);
            c.DrawCircle(planetX, planetY, radius * 1.02f, shadePaint);
            c.Restore();
        }

        using (var rimShader = SKShader.CreateRadialGradient(
            new SKPoint(planetX + radius * 0.35f, planetY + radius * 0.3f), radius * 1.25f,
            new[] { A(p.Haze, 0f), A(p.Haze, 0.34f), A(p.Sun, 0.62f) },
            new[] { 0f, 0.75f, 1f }, SKShaderTileMode.Clamp))
        using (var rimPaint = new SKPaint
        {
            Shader = rimShader,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 3.2f,
            IsAntialias = true
        })
            c.DrawCircle(planetX, planetY, radius - 0.5f, rimPaint);

        if (ringed)
        {
            c.Save();
            using var frontClip = new SKPathBuilder();
            frontClip.AddRect(new SKRect(planetX - W, planetY, planetX + W, planetY + W));
            ClipPath(c, frontClip);
            c.RotateDegrees(-17f, planetX, planetY);
            using var ringPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 5.5f,
                IsAntialias = true,
                Color = A(Mix(p.Haze, p.Sun, 0.45f), 0.55f)
            };
            c.DrawOval(new SKRect(planetX - radius * 1.85f, planetY - radius * 0.42f, planetX + radius * 1.85f, planetY + radius * 0.42f), ringPaint);
            c.Restore();
        }

        if (s.P[4] >= 0)
        {
            var moonX = (float)s.P[4] * W;
            var moonY = H * 0.2f;
            var moonR = 16f + (s.Variant % 4) * 4f;
            using var moonShader = SKShader.CreateRadialGradient(
                new SKPoint(moonX - moonR * 0.35f, moonY - moonR * 0.35f), moonR * 1.5f,
                new[] { Mix(p.Haze, SKColors.White, 0.5f), p.Haze, Mix(p.Haze, p.Foreground, 0.5f) },
                new[] { 0f, 0.5f, 1f }, SKShaderTileMode.Clamp);
            using var moonPaint = new SKPaint { Shader = moonShader, IsAntialias = true };
            c.DrawCircle(moonX + local * 2.4f, moonY + MathF.Sin(local * 0.6f + moonR) * 2f, moonR, moonPaint);
        }

        foreach (var particle in s.Particles)
        {
            var px = (((particle.X + local * (0.02f + particle.A)) % 1.1f) - 0.05f) * W;
            var py = particle.Y * H;
            DrawGlowDot(c, px, py, 10f + particle.C * 6f, p.Haze, 0.22f);
        }

        using (var dustPaint = new SKPaint { IsAntialias = true })
        {
            for (var i = 0; i < 26; i++)
            {
                var t = local * (0.25f + Noise(i) * 0.3f) + Noise(i + 40);
                var x = ((Noise(i + 7) + t * (0.05f + Noise(i + 13) * 0.06f)) % 1.1f - 0.05f) * W;
                var y = Noise(i + 21) * H;
                dustPaint.Color = A(p.Haze, 0.15f + 0.2f * Noise(i + 55));
                c.DrawCircle(x, y, 0.8f + Noise(i + 31) * 1.8f, dustPaint);
            }
        }

        if (s.Ridges.Length > 0)
        {
            var ridge = s.Ridges[0];
            using var path = new SKPathBuilder();
            path.MoveTo(-40, H + 40);
            for (var i = 0; i < ridge.Length; i++)
            {
                var x = -40 + (W + 80) * i / (ridge.Length - 1);
                var y = H * 0.84f + ridge[i] * H * 0.62f;
                if (i == 0) path.LineTo(x, y);
                else path.LineTo(x, y);
            }
            path.LineTo(W + 40, H + 40);
            path.Close();
            using var ridgeShader = SKShader.CreateLinearGradient(
                new SKPoint(0, H * 0.84f), new SKPoint(0, H + 20),
                new[] { Mix(p.Foreground, p.Mid, 0.3f), p.Foreground }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
            using var ridgePaint = new SKPaint { Shader = ridgeShader, IsAntialias = true };
            DrawPath(c, path, ridgePaint);

            using var crest = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.6f,
                IsAntialias = true,
                Color = A(Mix(p.Haze, p.Sun, 0.4f), 0.42f)
            };
            using var crestPath = new SKPathBuilder();
            for (var i = 0; i < ridge.Length; i++)
            {
                var x = -40 + (W + 80) * i / (ridge.Length - 1);
                var y = H * 0.84f + ridge[i] * H * 0.62f;
                if (i == 0) crestPath.MoveTo(x, y);
                else crestPath.LineTo(x, y);
            }
            DrawPath(c, crestPath, crest);
        }
    }

    private static void DrawRain(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        DrawSky(c, p);
        if (s.Stars.Count > 0) DrawStars(c, s.Stars, local, 0.002f);
        var moonX = (float)s.P[0] * W;
        DrawSun(c, p, moonX, MathF.Max(70f, (float)s.P[1] * H), 24f, 0.45f);

        using (var haze = SKShader.CreateLinearGradient(
            new SKPoint(0, H * 0.3f), new SKPoint(0, H * 0.8f),
            new[] { A(p.Haze, 0f), A(p.Haze, 0.28f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var hp = new SKPaint { Shader = haze, IsAntialias = true })
            c.DrawRect(new SKRect(0, H * 0.3f, W, H), hp);

        var baseY = (float)s.P[5] * H;
        using (var cityPaint = new SKPaint { IsAntialias = true, Color = Mix(p.Near, p.SkyBottom, 0.32f) })
        using (var rimPaint = new SKPaint { IsAntialias = true, StrokeWidth = 1.1f, Style = SKPaintStyle.Stroke, Color = A(p.Accent, 0.24f) })
        {
            foreach (var b in s.Buildings)
            {
                var rect = new SKRect(b.X, b.BaseY - b.Height, b.X + b.Width, b.BaseY + 4);
                c.DrawRect(rect, cityPaint);
                c.DrawLine(b.X, rect.Top, b.X + b.Width, rect.Top, rimPaint);
            }
        }

        DrawWindows(c, s, local, 0.9f);
        DrawNeon(c, s, local, 0.9f);

        using (var streetShader = SKShader.CreateLinearGradient(
            new SKPoint(0, baseY), new SKPoint(0, H),
            new[] { Mix(p.Foreground, p.Mid, 0.22f), Mix(p.Foreground, p.Near, 0.35f), p.Foreground },
            new[] { 0f, 0.35f, 1f }, SKShaderTileMode.Clamp))
        using (var sp = new SKPaint { Shader = streetShader, IsAntialias = true })
            c.DrawRect(new SKRect(-40, baseY, W + 40, H + 40), sp);

        using (var reflectionPaint = new SKPaint { IsAntialias = true })
        {
            foreach (var b in s.Buildings)
            {
                if (b.Neon)
                {
                    var wobble = MathF.Sin(local * 3.2f + b.FlickerPhase) * 5f;
                    var x = b.NeonX + b.NeonW * 0.5f + wobble;
                    using var shader = SKShader.CreateLinearGradient(
                        new SKPoint(x, baseY), new SKPoint(x, H),
                        new[] { A(b.NeonColor, 0.5f), A(b.NeonColor, 0.16f), A(b.NeonColor, 0f) },
                        new[] { 0f, 0.5f, 1f }, SKShaderTileMode.Clamp);
                    using var rp = new SKPaint { Shader = shader, IsAntialias = true };
                    c.DrawRect(new SKRect(x - b.NeonW * 0.36f, baseY, x + b.NeonW * 0.36f, H), rp);
                }
                for (var k = 0; k < 3; k++)
                {
                    var hash = (uint)(b.X * 17 + k * 131);
                    if ((hash % 5) == 0) continue;
                    var x = b.X + b.Width * (0.2f + 0.3f * k);
                    var color = k == 0 ? p.Sun : k == 1 ? p.Accent : p.Haze;
                    var alpha = (0.12f + 0.1f * Noise((int)(b.X * 3 + k))) * (0.65f + 0.35f * MathF.Sin(local * 2.1f + hash % 17));
                    using var shader = SKShader.CreateLinearGradient(
                        new SKPoint(x, baseY), new SKPoint(x + 6f, H),
                        new[] { A(color, alpha), A(color, 0f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
                    using var rp = new SKPaint { Shader = shader, IsAntialias = true };
                    c.DrawRect(new SKRect(x - 5, baseY, x + 8, H), rp);
                }
            }

            using var moonShader = SKShader.CreateLinearGradient(
                new SKPoint(moonX, baseY), new SKPoint(moonX, H),
                new[] { A(p.Sun, 0.16f), A(p.Sun, 0f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp);
            using var mp = new SKPaint { Shader = moonShader, IsAntialias = true };
            c.DrawRect(new SKRect(moonX - 34, baseY, moonX + 34, H), mp);
        }

        using (var rainPaint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round })
        {
            foreach (var drop in s.Particles)
            {
                var fy = ((drop.Y + local * drop.B * 0.45f) % 1.12f + 1.12f) % 1.12f;
                var fx = (((drop.X + local * drop.A * drop.C * 0.7f) % 1.12f) + 1.12f) % 1.12f;
                var x = (fx - 0.06f) * W;
                var y = (fy - 0.06f) * H;
                var len = drop.A * 17f;
                rainPaint.Color = A(Mix(p.Haze, SKColors.White, 0.45f), 0.16f + 0.34f * drop.D);
                rainPaint.StrokeWidth = 0.9f + drop.A * 0.5f;
                c.DrawLine(x, y, x + drop.C * len * 1.5f, y + len, rainPaint);
            }
        }

        using (var splashPaint = new SKPaint { IsAntialias = true })
        {
            for (var i = 0; i < 22; i++)
            {
                var seed = Noise(i * 3 + 5);
                var phase = (local * (0.9f + seed * 0.8f) + seed * 5f) % 1f;
                var x = Noise(i * 7 + 11) * W;
                var y = baseY + 12 + (0.4f + 0.6f * Noise(i * 11 + 3)) * (H - baseY - 16);
                splashPaint.Color = A(p.Haze, (1 - phase) * 0.28f);
                var rx = 4 + phase * 14;
                c.DrawOval(x, y, rx, rx * 0.28f, splashPaint);
            }
        }

        DrawBottomHaze(c, p, H * 0.84f, 0.24f, p.Foreground);
    }

    private static void DrawDesert(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        DrawSky(c, p);
        if (s.Stars.Count > 0) DrawStars(c, s.Stars, local, 0.003f);
        DrawSun(c, p, (float)s.P[0] * W, (float)s.P[1] * H, (float)s.P[2] * 1.15f, 1.05f);
        DrawClouds(c, s.Clouds, p, local, 0.75f);

        using (var horizonGlow = SKShader.CreateLinearGradient(
            new SKPoint(0, H * 0.45f), new SKPoint(0, H * 0.75f),
            new[] { A(p.Haze, 0f), A(p.Haze, 0.42f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var hg = new SKPaint { Shader = horizonGlow, IsAntialias = true })
            c.DrawRect(new SKRect(-40, H * 0.45f, W + 40, H * 0.78f), hg);

        using (var buttePaint = new SKPaint { IsAntialias = true, Color = Mix(p.Mid, p.Haze, 0.24f) })
        {
            var bx = (float)(s.P[0] * 0.5 + 0.12 + (s.Variant % 5) * 0.07) * W;
            using var butte = new SKPathBuilder();
            butte.MoveTo(bx - 76, H * 0.7f);
            butte.LineTo(bx - 58, H * 0.56f);
            butte.LineTo(bx - 22, H * 0.55f);
            butte.LineTo(bx - 4, H * 0.66f);
            butte.LineTo(bx + 58, H * 0.7f);
            butte.Close();
            DrawPath(c, butte, buttePaint);
            using var butte2 = new SKPathBuilder();
            var bx2 = bx + 190;
            butte2.MoveTo(bx2 - 50, H * 0.7f);
            butte2.LineTo(bx2 - 34, H * 0.6f);
            butte2.LineTo(bx2 + 22, H * 0.6f);
            butte2.LineTo(bx2 + 44, H * 0.7f);
            butte2.Close();
            DrawPath(c, butte2, buttePaint);
        }

        for (var i = 0; i < s.Ridges.Length; i++)
        {
            var top = i switch
            {
                0 => Mix(p.Far, p.Haze, 0.3f),
                1 => Mix(p.Mid, p.Haze, 0.14f),
                2 => Mix(p.Near, p.Haze, 0.06f),
                _ => Mix(p.Foreground, p.Near, 0.2f)
            };
            var bottom = i switch
            {
                0 => Mix(p.Far, p.Mid, 0.45f),
                1 => Mix(p.Mid, p.Near, 0.5f),
                2 => Mix(p.Near, p.Foreground, 0.5f),
                _ => p.Foreground
            };
            DrawRidge(c, s.Ridges[i], 0f, top, bottom, Mix(p.Sun, p.Haze, 0.4f), 0.5f - i * 0.08f, 2.2f - i * 0.35f);
        }

        using (var sandPaint = new SKPaint { IsAntialias = true })
        {
            foreach (var streak in s.Particles)
            {
                var x = (((streak.X + local * streak.B * 2.6f) % 1.2f) - 0.1f) * W;
                var y = streak.Y * H;
                var len = streak.A * 1.2f * (0.6f + 0.4f * MathF.Sin(local * 2f + streak.C * 6f));
                sandPaint.Color = A(Mix(p.Haze, p.Sun, 0.5f), 0.15f + 0.18f * streak.D);
                sandPaint.StrokeWidth = 1.4f;
                c.DrawLine(x - len, y, x + len, y - len * 0.08f, sandPaint);
            }
        }

        DrawBirdsFlock(c, s.Birds, p, local);
        DrawBottomHaze(c, p, H * 0.78f, 0.3f, p.Foreground);
    }

    private static void DrawAurora(SKCanvas c, ScenePlan s, float local)
    {
        var p = s.Palette;
        DrawSky(c, p);
        DrawStars(c, s.Stars, local, 0.002f);
        if (s.P[4] >= 0)
        {
            var moonX = (float)s.P[4] * W;
            var moonY = H * 0.2f;
            DrawGlowDot(c, moonX, moonY, 70f, p.Sun, 0.3f);
            using var moonPaint = new SKPaint { IsAntialias = true, Color = A(Mix(p.Sun, SKColors.White, 0.55f), 0.92f) };
            c.DrawCircle(moonX, moonY, 15f, moonPaint);
        }

        DrawAuroraRibbon(c, s, local, 0, Mix(p.Accent, p.Sun, 0.25f), p.Haze, -20f, 0f);
        DrawAuroraRibbon(c, s, local, 1, Mix(p.Accent, new SKColor(0x7a, 0x7c, 0xff), 0.45f), p.Haze, 12f, 1.9f);
        DrawAuroraRibbon(c, s, local, 2, Mix(p.Haze, p.Accent, 0.55f), p.Sun, 38f, 3.7f);

        for (var i = 0; i < s.Ridges.Length; i++)
        {
            var top = i == 0 ? Mix(p.Mid, p.Haze, 0.42f) : i == 1 ? Mix(p.Mid, p.Haze, 0.24f) : Mix(p.Near, p.Haze, 0.12f);
            var bottom = i == 0 ? Mix(p.Mid, p.Near, 0.5f) : i == 1 ? Mix(p.Near, p.Foreground, 0.5f) : p.Foreground;
            DrawRidge(c, s.Ridges[i], 0f, top, bottom, Mix(p.Haze, SKColors.White, 0.35f), 0.45f - i * 0.09f, 2f - i * 0.35f);
        }

        DrawTrees(c, s.Trees, 0, Mix(p.Foreground, p.Mid, 0.25f));
        using (var snow = SKShader.CreateLinearGradient(
            new SKPoint(0, H * 0.86f), new SKPoint(0, H),
            new[] { A(Mix(p.Haze, p.Mid, 0.45f), 0.25f), A(p.Foreground, 0.9f) }, new[] { 0f, 1f }, SKShaderTileMode.Clamp))
        using (var sp = new SKPaint { Shader = snow, IsAntialias = true })
            c.DrawRect(new SKRect(-40, H * 0.86f, W + 40, H + 40), sp);
        DrawTrees(c, s.Trees, 1, p.Foreground);

        using var flakePaint = new SKPaint { IsAntialias = true };
        foreach (var flake in s.Particles)
        {
            var fy = (flake.Y + local * flake.B * 0.09f) % 1f;
            var fx = (((flake.X + MathF.Sin(local * flake.D + flake.C) * 0.03f + local * 0.012f * (flake.A * 20)) % 1f) + 1f) % 1f;
            var alpha = 0.35f + 0.55f * (0.5f + 0.5f * MathF.Sin(local * 1.2f + flake.C));
            flakePaint.Color = A(SKColors.White, alpha * 0.75f);
            c.DrawCircle(fx * W, fy * H, flake.A * 26f, flakePaint);
        }
    }

    private static void DrawAuroraRibbon(SKCanvas c, ScenePlan s, float local, int index, SKColor color, SKColor secondary, float yOffset, float phaseOffset)
    {
        var p = s.Palette;
        var baseY = (float)s.P[1] * H * 0.72f + yOffset + 60f;
        var amp = 20f + index * 8f;
        var freq = 0.9f + (s.Variant % 4) * 0.18f + index * 0.14f;
        var speed = 0.42f + index * 0.09f;
        var height = 150f + index * 22f;
        var bottomEdge = baseY + height;

        float TopY(float x) =>
            baseY + MathF.Sin(x / W * Tau * freq + local * speed + phaseOffset + (float)s.P[3]) * amp
            + MathF.Sin(x / W * Tau * freq * 2.1f - local * speed * 0.6f + index * 2.3f) * amp * 0.32f;

        float HeightAt(float x) =>
            height * (0.72f + 0.28f * MathF.Sin(x / W * Tau * 1.6f + local * 0.35f + phaseOffset * 2f));

        using var ribbon = new SKPathBuilder();
        const int steps = 34;
        ribbon.MoveTo(-30, TopY(-30));
        for (var i = 1; i <= steps; i++)
        {
            var x = -30 + (W + 60) * i / steps;
            ribbon.LineTo(x, TopY(x));
        }
        for (var i = steps; i >= 0; i--)
        {
            var x = -30 + (W + 60) * i / steps;
            ribbon.LineTo(x, TopY(x) + HeightAt(x));
        }
        ribbon.Close();

        using (var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, baseY - amp), new SKPoint(0, bottomEdge + amp),
            new[] { A(color, 0.05f), A(color, 0.5f), A(secondary, 0.34f), A(color, 0f) },
            new[] { 0f, 0.38f, 0.72f, 1f }, SKShaderTileMode.Clamp))
        using (var paint = new SKPaint { Shader = shader, IsAntialias = true })
            DrawPath(c, ribbon, paint);

        using (var edgeShader = SKShader.CreateLinearGradient(
            new SKPoint(0, baseY - amp), new SKPoint(0, baseY + height * 0.5f),
            new[] { A(Mix(color, SKColors.White, 0.35f), 0.1f), A(Mix(color, SKColors.White, 0.3f), 0.55f), A(color, 0f) },
            new[] { 0f, 0.42f, 1f }, SKShaderTileMode.Clamp))
        using (var edgePaint = new SKPaint { Shader = edgeShader, IsAntialias = true })
        {
            using var edge = new SKPathBuilder();
            edge.MoveTo(-30, TopY(-30));
            for (var i = 1; i <= steps; i++)
            {
                var x = -30 + (W + 60) * i / steps;
                edge.LineTo(x, TopY(x));
            }
            for (var i = steps; i >= 0; i--)
            {
                var x = -30 + (W + 60) * i / steps;
                edge.LineTo(x, TopY(x) + 5f);
            }
            edge.Close();
            DrawPath(c, edge, edgePaint);
        }

        using var rayPaint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round };
        for (var i = 0; i < 46; i++)
        {
            var x = (i + 0.5f) / 46f * W;
            var n = Noise(i * 7 + index * 101);
            var pulse = 0.5f + 0.5f * MathF.Sin(local * (0.8f + n * 1.1f) + i * 0.9f + index);
            rayPaint.Color = A(Mix(color, SKColors.White, 0.25f + n * 0.3f), (0.05f + 0.14f * n) * pulse);
            rayPaint.StrokeWidth = 2f + n * 3.5f;
            var top = TopY(x) + 8f;
            var len = HeightAt(x) * (0.55f + 0.35f * n);
            c.DrawLine(x, top, x + 4f * MathF.Sin(local * 0.5f + i), top + len, rayPaint);
        }

        DrawBottomHaze(c, p, H * 0.8f, 0.14f, p.Foreground);
    }
}
