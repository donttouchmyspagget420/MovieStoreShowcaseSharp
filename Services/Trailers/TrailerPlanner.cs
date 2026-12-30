using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

public static class TrailerPlanner
{
    private static Palette P(uint skyTop, uint skyBottom, uint sun, uint far, uint mid, uint near, uint foreground, uint accent, uint haze) =>
        new(C(skyTop), C(skyBottom), C(sun), C(far), C(mid), C(near), C(foreground), C(accent), C(haze));

    private static SKColor C(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static readonly Dictionary<SceneType, Palette[]> Palettes = new()
    {
        [SceneType.Mountains] = new[]
        {
            P(0x16213e, 0xe37b5b, 0xffd89b, 0x6b5978, 0x453f63, 0x25223d, 0x0e0d1a, 0xffb26b, 0xe9a07a),
            P(0x1b3a5c, 0xf3b27a, 0xfff0c9, 0x6a7f99, 0x3f5a72, 0x22374a, 0x0d1c28, 0xffd08a, 0xf5cfa6),
            P(0x2c6fa7, 0xc7e7f4, 0xfff8dc, 0x9bb9cc, 0x6c93ac, 0x3d6278, 0x17313f, 0xffe7ad, 0xdff1f7),
            P(0x221a44, 0xc06b92, 0xffd6c9, 0x6d5480, 0x453863, 0x261f43, 0x100c20, 0xff9fc4, 0xd999b5)
        },
        [SceneType.Ocean] = new[]
        {
            P(0x2b2d5e, 0xff8c5a, 0xffe29a, 0x4b3f6b, 0x2a2c55, 0x161c38, 0x0a0e1e, 0xffb86b, 0xf59a78),
            P(0x2a86b8, 0xd8f1f6, 0xfff4cc, 0x5c96ab, 0x2c7896, 0x1c5c7a, 0x0f3a50, 0xffd987, 0xc6edf1),
            P(0x07142b, 0x264d74, 0xd7e8ff, 0x3b5978, 0x243f5e, 0x152944, 0x081426, 0xa8d4ff, 0x6b93b8),
            P(0x2a0f2d, 0xd94f4f, 0xffd19a, 0x5d2b4b, 0x3a1d3b, 0x21142d, 0x0d0917, 0xff8a7a, 0xcf5b68)
        },
        [SceneType.City] = new[]
        {
            P(0x080b1f, 0x2a1a4a, 0xffb8e6, 0x1c1a3a, 0x131230, 0x0a0a1e, 0x050510, 0xff4fd8, 0x6e4bb8),
            P(0x071923, 0x123b47, 0xffe0a3, 0x12313d, 0x0c222c, 0x07161e, 0x030a0e, 0xffb347, 0x3b7f8a),
            P(0x110a2b, 0x2f2460, 0xb6f4ff, 0x241f55, 0x17143a, 0x0b0922, 0x050412, 0x4fe3ff, 0x7a6bd6),
            P(0x1a0a10, 0x44202a, 0xffd0b0, 0x2f1a26, 0x1e111b, 0x110a12, 0x080508, 0xff4b4b, 0x8a3d4a)
        },
        [SceneType.Forest] = new[]
        {
            P(0x27494f, 0xd3dfc4, 0xfdf2c4, 0x6f8e83, 0x466966, 0x284546, 0x11292b, 0xffe59a, 0xdce8d5),
            P(0x0d2330, 0x3a7c7c, 0xd5fff2, 0x1f4b52, 0x12353d, 0x0a222a, 0x041217, 0x8ef2d0, 0x5ba6a1),
            P(0x3a2a1f, 0xe0a85b, 0xfff0bd, 0x8a5a3b, 0x5c3a28, 0x35221a, 0x190e0a, 0xffc56b, 0xe5bd84),
            P(0x071420, 0x24455c, 0xd9ecff, 0x3b5f78, 0x233f55, 0x132838, 0x071420, 0xa9d8ff, 0x7d9fb8)
        },
        [SceneType.Space] = new[]
        {
            P(0x05030f, 0x1b1040, 0xc9b8ff, 0x2b1b5e, 0x42277a, 0x7b4fd0, 0xff6ad5, 0xb388ff, 0x6a4bc4),
            P(0x020810, 0x08213b, 0xa6f7ff, 0x0d3d5c, 0x125e7a, 0x24a3b8, 0x7df9ff, 0x4fd8ff, 0x2b7ea1),
            P(0x0d0306, 0x34101a, 0xffb199, 0x5c1a2b, 0x8f2a3c, 0xc9544e, 0xff7a5c, 0xff5c73, 0x8e2c3f),
            P(0x080604, 0x2a1d0a, 0xffe9b0, 0x4d3716, 0x7a5720, 0xb98c38, 0xffd27a, 0xffc35c, 0x8a6224)
        },
        [SceneType.Rain] = new[]
        {
            P(0x050d17, 0x132b3a, 0xffd9b0, 0x132d3c, 0x0c202c, 0x07141d, 0x03080d, 0xff4757, 0x2e6474),
            P(0x0a0718, 0x1d2145, 0xbff3ff, 0x1c2048, 0x111531, 0x090c1d, 0x04050c, 0x4fe0ff, 0x4a4f96),
            P(0x080d0a, 0x152a20, 0xffe4a8, 0x173326, 0x0e2119, 0x08130f, 0x020706, 0xffb347, 0x32634d),
            P(0x07090c, 0x1a222a, 0xe8ecef, 0x1c262e, 0x11181e, 0x0a0f13, 0x040608, 0xdfe8ef, 0x42515c)
        },
        [SceneType.Desert] = new[]
        {
            P(0x2b1e45, 0xf5935a, 0xffe3a0, 0xb46a4a, 0x8c4a3a, 0x5a2d2c, 0x2a1519, 0xffc46b, 0xf3b482),
            P(0x3d86b5, 0xf7e2bd, 0xfff6d5, 0xd6ab75, 0xb57f4d, 0x8a5a35, 0x52321f, 0xffe2a1, 0xeed9b5),
            P(0x2a1026, 0xd94a3c, 0xffd08a, 0xa8443a, 0x7a2c2e, 0x4a1b24, 0x1f0c15, 0xff9e5e, 0xdd7360),
            P(0x07152b, 0x2f5375, 0xe3f0ff, 0x3d5878, 0x2a4160, 0x182a45, 0x09172a, 0xb2d7ff, 0x6e8fae)
        },
        [SceneType.Aurora] = new[]
        {
            P(0x040a16, 0x12283d, 0xd9f2ff, 0x2a4b63, 0x1b3449, 0x102233, 0x07111c, 0x62ffb0, 0x4d7c9a),
            P(0x031018, 0x0e2f3b, 0xc9f6ff, 0x23505d, 0x173844, 0x0c222c, 0x051219, 0x4ff5e0, 0x3f8894),
            P(0x0b0618, 0x271d46, 0xf2dcff, 0x3d3265, 0x28224c, 0x171333, 0x0a081c, 0xff7ad9, 0x6c5fa8)
        }
    };

    private static readonly SKColor[] NeonColors =
    {
        C(0xff4fd8), C(0x4fe3ff), C(0xffb347), C(0xff4757), C(0x62ff9e), C(0xb388ff)
    };

    private static readonly int[][] Progressions =
    {
        new[] { 0, 5, 2, 6 },
        new[] { 0, 3, 4, 0 },
        new[] { 0, 5, 3, 4 },
        new[] { 0, 2, 5, 6 },
        new[] { 0, 6, 5, 4 }
    };

    private const ulong ImageStream = 0x494D_4745UL;

    private static readonly string[] CinematicStyles =
    {
        "volumetric rays, anamorphic lens flare, rich contrast, 35mm film grain",
        "low-key lighting, deep shadows, cool highlights, 35mm film grain",
        "golden-hour glow, atmospheric haze, shallow depth of field, cinematic film still",
        "bold graphic composition, dramatic backlight, saturated color, epic scale",
        "muted painterly palette, soft diffused light, realistic textures, cinematic film still",
        "high-contrast chiaroscuro, dramatic rim light, sweeping composition, 35mm film grain"
    };

    public static TrailerPlan Create(MovieCore core, ulong trailerSeed)
    {
        var rng = new DeterministicRandom(trailerSeed);
        var plan = new TrailerPlan
        {
            TrailerSeed = trailerSeed,
            Title = core.Title,
            Actors = new List<string>(core.Actors),
            Kind = core.Kind,
            Genre = core.Genre,
            Year = core.Year,
            LocaleCode = core.Locale.Code,
            StarringLabel = core.Locale.Trailer.Starring
        };

        var frameCount = (int)(6.5 * TrailerPlan.Fps) + rng.NextInt((int)(2.5 * TrailerPlan.Fps) + 1);
        plan.FrameCount = frameCount;
        plan.Duration = frameCount / (double)TrailerPlan.Fps;

        plan.TitleStart = RoundToFrame(plan.Duration - (2.45 + rng.NextDouble() * 0.35));
        plan.ActorStart = RoundToFrame(Math.Min(2.0, plan.TitleStart * 0.45));
        plan.ActorEnd = plan.TitleStart - 0.12;
        plan.TaglineStart = 0.3;
        plan.TaglineEnd = plan.ActorStart + 0.12;
        plan.ReleaseStart = plan.TitleStart + 0.88;
        plan.FrameTime = plan.TitleStart + 1.4;

        var taglines = core.Kind == "series" && core.Locale.Trailer.SeriesTaglines.Count > 0
            ? core.Locale.Trailer.SeriesTaglines
            : core.Locale.Trailer.Taglines;
        plan.Tagline = rng.Pick(taglines);
        plan.ReleaseLine = rng.Pick(core.Locale.Trailer.ReleaseLines);

        plan.TitleStyle = rng.NextInt(6);
        plan.TitleTypeface = rng.NextInt(3);
        plan.TaglineStyle = rng.NextInt(2);
        plan.ActorsLayout = rng.NextInt(2);
        plan.ReleaseStyle = rng.NextInt(2);

        var sceneTypes = Enum.GetValues<SceneType>();
        for (var i = sceneTypes.Length - 1; i > 0; i--)
        {
            var j = rng.NextInt(i + 1);
            (sceneTypes[i], sceneTypes[j]) = (sceneTypes[j], sceneTypes[i]);
        }

        var sceneCount = rng.NextDouble() < 0.72 ? 3 : 2;
        var lastBoundary = Math.Max(2.6, plan.TitleStart - 0.35);
        var boundaries = new List<double>();
        if (sceneCount == 3)
            boundaries.Add(RoundToFrame(1.55 + rng.NextDouble() * 0.45));
        boundaries.Add(lastBoundary);

        var transitions = new List<TransitionPlan>();
        foreach (var boundary in boundaries)
        {
            transitions.Add(new TransitionPlan
            {
                Time = boundary,
                Duration = 0.45 + rng.NextDouble() * 0.25,
                Type = rng.NextInt(5),
                Direction = rng.NextInt(2)
            });
        }
        plan.Transitions = transitions;

        var starts = new double[sceneCount];
        var ends = new double[sceneCount];
        starts[0] = 0;
        for (var i = 0; i < transitions.Count; i++)
        {
            ends[i] = transitions[i].Time + transitions[i].Duration / 2;
            starts[i + 1] = transitions[i].Time - transitions[i].Duration / 2;
        }
        ends[sceneCount - 1] = plan.Duration;

        for (var i = 0; i < sceneCount; i++)
            plan.Scenes.Add(CreateScene(sceneTypes[i], starts[i], ends[i], rng));

        var finalPalette = plan.Scenes[^1].Palette;
        if (rng.NextDouble() < 0.6)
        {
            var tintChoices = new[] { finalPalette.Accent, finalPalette.Haze, finalPalette.Sun };
            plan.Tint = rng.Pick(tintChoices);
            plan.TintAlpha = (byte)(10 + rng.NextInt(16));
        }
        plan.VignetteAlpha = (byte)(70 + rng.NextInt(55));

        plan.Audio = new AudioPlan
        {
            Bpm = 84 + rng.NextInt(34),
            RootHz = 110.0 * Math.Pow(2, (rng.NextInt(9) - 2) / 12.0),
            Mode = rng.NextInt(4),
            Progression = Progressions[rng.NextInt(Progressions.Length)].ToArray(),
            ArpPattern = rng.NextInt(5),
            DrumPattern = rng.NextInt(4),
            ImpactTime = plan.TitleStart,
            TransitionTimes = transitions.Select(t => t.Time).ToArray(),
            NoiseSeed = rng.NextUInt64()
        };

        BuildImagePlan(plan, core, trailerSeed);
        return plan;
    }

    private static void BuildImagePlan(TrailerPlan plan, MovieCore core, ulong trailerSeed)
    {
        var rng = new DeterministicRandom(SeedMix.Mix(trailerSeed, ImageStream));
        var sceneCount = plan.Scenes.Count;
        for (var i = 0; i < sceneCount; i++)
        {
            var scene = plan.Scenes[i];
            var seed = (int)(SeedMix.Mix(trailerSeed, ImageStream + (ulong)i + 1) & 0x7FFF_FFFFUL);
            var style = CinematicStyles[rng.NextInt(CinematicStyles.Length)];
            plan.Images.Add(new TrailerImageSpec
            {
                Index = i,
                Seed = seed,
                Scene = scene.Type,
                SceneKey = scene.Type.ToString(),
                Prompt = BuildImagePrompt(core, scene.Type, style),
                Grade = BuildGrade(rng, scene.Palette)
            });
        }

        var order = new int[sceneCount];
        for (var i = 0; i < sceneCount; i++) order[i] = i;
        for (var i = sceneCount - 1; i > 0; i--)
        {
            var j = rng.NextInt(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        for (var i = 0; i < sceneCount; i++)
            plan.Scenes[i].ImageIndex = order[i];
    }

    private static string BuildImagePrompt(MovieCore core, SceneType sceneType, string style)
    {
        var format = core.Kind == "series" ? "serialized television series" : "feature film";
        var genre = string.IsNullOrWhiteSpace(core.Genre) ? "cinematic" : core.Genre;
        var scene = sceneType switch
        {
            SceneType.Mountains => "a sweeping mountain range at golden hour with layered peaks fading into mist and a lone silhouette on a ridge",
            SceneType.Ocean => "a vast dramatic ocean with towering waves, a distant island silhouette, and storm light breaking across the water",
            SceneType.City => "a rain-slick neon metropolis at night with a towering skyline, glowing windows, and reflections across wet streets",
            SceneType.Forest => "an ancient misty forest with towering pines, shafts of light between the trees, and drifting fireflies",
            SceneType.Space => "a vast alien cosmos with a glowing ringed planet, luminous nebula clouds, and distant stars",
            SceneType.Rain => "a film-noir city street in heavy rain with neon reflections on wet asphalt and a moody solitary silhouette",
            SceneType.Desert => "endless desert dunes and towering red-rock buttes beneath a dramatic twilight sky",
            SceneType.Aurora => "a polar night landscape with vivid aurora ribbons above snowy peaks and dark pine silhouettes",
            _ => "a dramatic cinematic landscape"
        };

        return $"Cinematic widescreen still for a {genre} {format} ({core.Year}). {char.ToUpperInvariant(scene[0])}{scene[1..]}. {char.ToUpperInvariant(style[0])}{style[1..]}. Epic theatrical key art, atmospheric lighting, rich color, highly detailed. No text, no title, no letters, no captions, no logos, no watermark, no border.";
    }

    private static ImageGradePlan BuildGrade(DeterministicRandom rng, Palette palette)
    {
        var strength = 0.78 + rng.NextDouble() * 0.44;
        var grade = new ImageGradePlan();
        switch (rng.NextInt(7))
        {
            case 0:
                grade.Saturation = F(0.98 + 0.16 * strength);
                grade.Contrast = F(1.04 + 0.06 * strength);
                grade.Brightness = F(-0.01 + 0.025 * strength);
                grade.RedScale = F(1.03 + 0.04 * strength);
                grade.BlueScale = F(0.96 + 0.04 * strength);
                grade.TintColor = C(0xFF8A4C);
                grade.TintAlpha = Byte(4 + 6 * strength);
                break;
            case 1:
                grade.Saturation = F(0.98 + 0.11 * strength);
                grade.Contrast = F(1.02 + 0.06 * strength);
                grade.Brightness = F(0.012 + 0.028 * strength);
                grade.RedScale = F(1.05 + 0.06 * strength);
                grade.GreenScale = F(1.0 + 0.03 * strength);
                grade.BlueScale = F(0.9 + 0.06 * strength);
                grade.TintColor = C(0xFFB45A);
                grade.TintAlpha = Byte(5 + 8 * strength);
                break;
            case 2:
                grade.Saturation = F(0.78 + 0.14 * strength);
                grade.Contrast = F(1.05 + 0.07 * strength);
                grade.Brightness = F(-0.015 + 0.025 * strength);
                grade.RedScale = F(0.9 + 0.06 * strength);
                grade.BlueScale = F(1.05 + 0.07 * strength);
                grade.TintColor = C(0x4C8CFF);
                grade.TintAlpha = Byte(6 + 8 * strength);
                break;
            case 3:
                grade.Saturation = F(0.14 + 0.2 * strength);
                grade.Contrast = F(1.12 + 0.09 * strength);
                grade.Brightness = F(-0.02 + 0.025 * strength);
                grade.TintColor = rng.Chance(0.5) ? C(0xDCE6FF) : C(0xFFE1C4);
                grade.TintAlpha = Byte(5 + 7 * strength);
                break;
            case 4:
                grade.Saturation = F(0.66 + 0.18 * strength);
                grade.Contrast = F(0.93 + 0.08 * strength);
                grade.Brightness = F(0.012 + 0.026 * strength);
                grade.RedScale = F(1.06 + 0.06 * strength);
                grade.GreenScale = F(1.0 + 0.04 * strength);
                grade.BlueScale = F(0.82 + 0.07 * strength);
                grade.TintColor = C(0xF2C079);
                grade.TintAlpha = Byte(8 + 9 * strength);
                break;
            case 5:
                grade.Saturation = F(1.08 + 0.16 * strength);
                grade.Contrast = F(1.07 + 0.07 * strength);
                grade.Brightness = F(-0.012 + 0.022 * strength);
                grade.RedScale = F(1.03 + 0.05 * strength);
                grade.BlueScale = F(1.05 + 0.08 * strength);
                grade.TintColor = rng.Chance(0.5) ? C(0xFF4FD8) : C(0x4FE3FF);
                grade.TintAlpha = Byte(6 + 7 * strength);
                break;
            default:
                grade.Saturation = F(0.7 + 0.15 * strength);
                grade.Contrast = F(0.98 + 0.07 * strength);
                grade.Brightness = F(-0.015 + 0.03 * strength);
                grade.RedScale = F(0.98 + 0.04 * strength);
                grade.GreenScale = F(0.98 + 0.04 * strength);
                grade.BlueScale = F(0.98 + 0.04 * strength);
                grade.TintColor = C(0xC7D3E0);
                grade.TintAlpha = Byte(3 + 5 * strength);
                break;
        }

        grade.OverlayStyle = rng.NextInt(3);
        if (grade.OverlayStyle != 0)
        {
            var accentChoices = new[] { palette.Accent, palette.Sun, palette.Haze, palette.SkyTop };
            grade.OverlayStart = rng.Pick(accentChoices);
            grade.OverlayEnd = rng.Pick(accentChoices);
            grade.OverlayAlpha = Byte(14 + 22 * strength);
            grade.OverlayX = F(0.12 + rng.NextDouble() * 0.76);
            grade.OverlayY = F(0.1 + rng.NextDouble() * 0.62);
            grade.OverlayScale = F(0.52 + rng.NextDouble() * 0.42);
        }
        return grade;
    }

    private static float F(double value) => (float)value;

    private static byte Byte(double value) => (byte)Math.Clamp((int)Math.Round(value), 0, 255);

    private static double RoundToFrame(double seconds) =>
        Math.Round(seconds * TrailerPlan.Fps) / TrailerPlan.Fps;

    private static ScenePlan CreateScene(SceneType type, double start, double end, DeterministicRandom rng)
    {
        var palettes = Palettes[type];
        var palette = palettes[rng.NextInt(palettes.Length)];
        var zoomIn = rng.NextDouble() < 0.5;
        var zoomLow = 1.04 + rng.NextDouble() * 0.02;
        var zoomHigh = 1.09 + rng.NextDouble() * 0.03;
        var pan = 0.012 + rng.NextDouble() * 0.006;
        var panDir = rng.NextDouble() < 0.5 ? 1 : -1;
        var panY = (rng.NextDouble() - 0.5) * 0.008;

        var scene = new ScenePlan
        {
            Type = type,
            Start = start,
            End = end,
            Palette = palette,
            ZoomStart = zoomIn ? zoomLow : zoomHigh,
            ZoomEnd = zoomIn ? zoomHigh : zoomLow,
            PanXStart = -pan * panDir,
            PanXEnd = pan * panDir,
            PanYStart = -panY,
            PanYEnd = panY,
            Variant = rng.NextInt(16)
        };

        switch (type)
        {
            case SceneType.Mountains:
                BuildMountains(scene, palette, rng);
                break;
            case SceneType.Ocean:
                BuildOcean(scene, palette, rng);
                break;
            case SceneType.City:
                BuildCity(scene, palette, rng);
                break;
            case SceneType.Forest:
                BuildForest(scene, palette, rng);
                break;
            case SceneType.Space:
                BuildSpace(scene, palette, rng);
                break;
            case SceneType.Rain:
                BuildRain(scene, palette, rng);
                break;
            case SceneType.Desert:
                BuildDesert(scene, palette, rng);
                break;
            case SceneType.Aurora:
                BuildAurora(scene, palette, rng);
                break;
        }

        return scene;
    }

    private static void BuildMountains(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = 0.18 + rng.NextDouble() * 0.64;
        s.P[1] = 0.26 + rng.NextDouble() * 0.18;
        s.P[2] = 26 + rng.NextDouble() * 26;
        s.Ridges = new[]
        {
            MakeRidge(rng, 48, 0.57, 0.11),
            MakeRidge(rng, 48, 0.64, 0.12),
            MakeRidge(rng, 48, 0.75, 0.10),
            MakeRidge(rng, 48, 0.90, 0.07)
        };
        s.Clouds = MakeClouds(rng, 5 + rng.NextInt(4), 0.12, 0.42, p);
        s.Birds = MakeBirds(rng, 3 + rng.NextInt(4), 0.16, 0.44);
        var treeCount = 5 + rng.NextInt(5);
        for (var i = 0; i < treeCount; i++)
        {
            var edge = rng.NextDouble() < 0.5 ? rng.NextDouble() * 0.24 : 0.76 + rng.NextDouble() * 0.24;
            var height = 540 * (0.14 + rng.NextDouble() * 0.14);
            s.Trees.Add(new Tree { X = (float)(edge * 960), BaseY = 550, Height = (float)height, Width = (float)(height * 0.42), Layer = 3 });
        }
        if ((s.Variant & 1) == 1) s.Stars = MakeStars(rng, 90);
    }

    private static void BuildOcean(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = 0.2 + rng.NextDouble() * 0.6;
        s.P[1] = 0.56 + rng.NextDouble() * 0.05;
        s.P[2] = 28 + rng.NextDouble() * 28;
        s.Ridges = new[]
        {
            MakeRidge(rng, 18, 0.64, 0.10),
            MakeRidge(rng, 18, 0.66, 0.10)
        };
        s.Clouds = MakeClouds(rng, 4 + rng.NextInt(4), 0.10, 0.38, p);
        s.Birds = MakeBirds(rng, 2 + rng.NextInt(4), 0.14, 0.38);
        var waves = 46 + rng.NextInt(18);
        for (var i = 0; i < waves; i++)
        {
            s.Particles.Add(new Particle
            {
                X = (float)rng.NextDouble(),
                Y = (float)rng.NextDouble(),
                A = (float)(18 + rng.NextDouble() * 46),
                B = (float)(0.01 + rng.NextDouble() * 0.03),
                C = (float)(rng.NextDouble() * Math.PI * 2),
                D = (float)(0.08 + rng.NextDouble() * 0.20)
            });
        }
        if ((s.Variant & 2) == 2) s.Stars = MakeStars(rng, 80);
    }

    private static void BuildCity(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = 0.2 + rng.NextDouble() * 0.6;
        s.P[1] = 0.2 + rng.NextDouble() * 0.15;
        s.P[2] = 0.84;
        s.Buildings.AddRange(MakeBuildings(rng, 0.80, 0.13, 0.26, 28, 70, 0.28, 0.10));
        s.Buildings.AddRange(MakeBuildings(rng, 0.83, 0.20, 0.37, 38, 90, 0.35, 0.28));
        s.Buildings.AddRange(MakeBuildings(rng, 0.87, 0.27, 0.49, 52, 125, 0.38, 0.38));
        for (var i = 0; i < 4; i++)
        {
            s.Particles.Add(new Particle
            {
                X = (float)rng.NextDouble(),
                Y = (float)(0.80 + rng.NextDouble() * 0.14),
                A = (float)(0.08 + rng.NextDouble() * 0.16),
                B = (float)(60 + rng.NextDouble() * 110),
                C = rng.NextDouble() < 0.5 ? 1 : -1,
                D = (float)rng.NextDouble()
            });
        }
        if ((s.Variant & 4) == 4) s.Stars = MakeStars(rng, 80);
    }

    private static void BuildForest(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = 0.2 + rng.NextDouble() * 0.6;
        s.P[1] = 0.22 + rng.NextDouble() * 0.16;
        s.P[2] = 30 + rng.NextDouble() * 30;
        s.P[3] = 0.02 + rng.NextDouble() * 0.03;
        s.P[4] = -0.25 + rng.NextDouble() * 0.5;
        s.Clouds = MakeClouds(rng, 3, 0.08, 0.28, p);
        AddTrees(s, rng, 0, 14, 0.78, 0.16, 0.28, 0.46);
        AddTrees(s, rng, 1, 10, 0.86, 0.28, 0.42, 0.48);
        AddTrees(s, rng, 2, 6, 1.02, 0.46, 0.68, 0.50);
        s.Particles = MakeGlowParticles(rng, 26, 0.45, 0.95);
    }

    private static void BuildSpace(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = 0.2 + rng.NextDouble() * 0.6;
        s.P[1] = 0.3 + rng.NextDouble() * 0.36;
        s.P[2] = 68 + rng.NextDouble() * 78;
        s.P[3] = rng.NextDouble() * Math.PI * 2;
        s.P[4] = rng.NextDouble() < 0.6 ? rng.NextDouble() * 0.5 + 0.2 : -1;
        s.P[5] = (s.Variant & 8) == 8 ? 1 : 0;
        s.Stars = MakeStars(rng, 190);
        s.Clouds = MakeNebulaClouds(rng, 6);
        s.Ridges = new[]
        {
            MakeRidge(rng, 40, 0.5, 0.2)
        };
    }

    private static void BuildRain(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = rng.NextDouble() < 0.5 ? 0.14 + rng.NextDouble() * 0.08 : 0.78 + rng.NextDouble() * 0.08;
        s.P[1] = rng.NextDouble() < 0.45 ? 0.8 + rng.NextDouble() * 1.8 : -1;
        s.P[2] = rng.NextDouble() * 10;
        s.P[3] = 0.22 + rng.NextDouble() * 0.12;
        s.P[4] = rng.NextDouble() < 0.5 ? 1 : -1;
        s.P[5] = 0.78;
        s.Buildings.AddRange(MakeBuildings(rng, 0.78, 0.12, 0.34, 42, 105, 0.18, 0.48));
        var drops = 190 + rng.NextInt(70);
        for (var i = 0; i < drops; i++)
        {
            s.Particles.Add(new Particle
            {
                X = (float)rng.NextDouble(),
                Y = (float)rng.NextDouble(),
                A = (float)(0.7 + rng.NextDouble() * 0.8),
                B = (float)(9 + rng.NextDouble() * 15),
                C = (float)(-0.16 - rng.NextDouble() * 0.14),
                D = (float)(0.18 + rng.NextDouble() * 0.30)
            });
        }
    }

    private static void BuildDesert(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = 0.2 + rng.NextDouble() * 0.6;
        s.P[1] = 0.24 + rng.NextDouble() * 0.18;
        s.P[2] = 28 + rng.NextDouble() * 28;
        s.Ridges = new[]
        {
            MakeRidge(rng, 44, 0.62, 0.045),
            MakeRidge(rng, 44, 0.70, 0.075),
            MakeRidge(rng, 44, 0.81, 0.075),
            MakeRidge(rng, 44, 0.94, 0.06)
        };
        s.Clouds = MakeClouds(rng, 3 + rng.NextInt(3), 0.10, 0.34, p);
        s.Birds = MakeBirds(rng, 2 + rng.NextInt(3), 0.18, 0.38);
        var streaks = 42 + rng.NextInt(24);
        for (var i = 0; i < streaks; i++)
        {
            s.Particles.Add(new Particle
            {
                X = (float)rng.NextDouble(),
                Y = (float)(0.66 + rng.NextDouble() * 0.34),
                A = (float)(20 + rng.NextDouble() * 70),
                B = (float)(0.05 + rng.NextDouble() * 0.08),
                C = (float)rng.NextDouble(),
                D = (float)(0.08 + rng.NextDouble() * 0.16)
            });
        }
        if ((s.Variant & 1) == 1) s.Stars = MakeStars(rng, 90);
    }

    private static void BuildAurora(ScenePlan s, Palette p, DeterministicRandom rng)
    {
        s.P[0] = 0.15 + rng.NextDouble() * 0.7;
        s.P[1] = 0.16 + rng.NextDouble() * 0.15;
        s.P[2] = 22 + rng.NextDouble() * 22;
        s.P[3] = 0.5 + rng.NextDouble() * 0.9;
        s.P[4] = rng.NextDouble() < 0.65 ? 0.18 + rng.NextDouble() * 0.64 : -1;
        s.Stars = MakeStars(rng, 160);
        s.Ridges = new[]
        {
            MakeRidge(rng, 40, 0.62, 0.09),
            MakeRidge(rng, 40, 0.72, 0.075),
            MakeRidge(rng, 40, 0.84, 0.05)
        };
        AddTrees(s, rng, 0, 10, 0.83, 0.08, 0.14, 0.42);
        AddTrees(s, rng, 1, 5, 0.93, 0.16, 0.26, 0.44);
        var flakes = 110 + rng.NextInt(60);
        for (var i = 0; i < flakes; i++)
        {
            s.Particles.Add(new Particle
            {
                X = (float)rng.NextDouble(),
                Y = (float)rng.NextDouble(),
                A = (float)(0.025 + rng.NextDouble() * 0.055),
                B = (float)(1.1 + rng.NextDouble() * 2.2),
                C = (float)(rng.NextDouble() * Math.PI * 2),
                D = (float)(0.35 + rng.NextDouble() * 0.55)
            });
        }
    }

    private static float[] MakeRidge(DeterministicRandom rng, int points, double center, double amp)
    {
        const int waves = 5;
        var freqs = new double[waves];
        var phases = new double[waves];
        var weights = new double[waves];
        var total = 0.0;
        for (var k = 0; k < waves; k++)
        {
            freqs[k] = 0.55 + k * 0.85 + rng.NextDouble() * 1.3;
            phases[k] = rng.NextDouble() * Math.PI * 2;
            weights[k] = 1.0 / Math.Pow(k + 1, 1.15);
            total += weights[k];
        }
        var values = new float[points];
        for (var i = 0; i < points; i++)
        {
            var x = i / (double)(points - 1);
            var sum = 0.0;
            for (var k = 0; k < waves; k++)
                sum += weights[k] * Math.Sin(x * freqs[k] * Math.PI * 2 + phases[k]);
            var value = center + amp * (sum / total) * 1.45;
            values[i] = (float)Math.Clamp(value, 0.03, 0.99);
        }
        return values;
    }

    private static List<Star> MakeStars(DeterministicRandom rng, int count)
    {
        var stars = new List<Star>(count);
        for (var i = 0; i < count; i++)
        {
            stars.Add(new Star
            {
                X = (float)rng.NextDouble(),
                Y = (float)(rng.NextDouble() * 0.92),
                Size = (float)(0.6 + rng.NextDouble() * 1.9),
                Phase = (float)(rng.NextDouble() * Math.PI * 2),
                Speed = (float)(0.5 + rng.NextDouble() * 2.2),
                Layer = (float)rng.NextDouble(),
                Brightness = (float)(0.45 + rng.NextDouble() * 0.55)
            });
        }
        return stars;
    }

    private static List<Cloud> MakeClouds(DeterministicRandom rng, int count, double minY, double maxY, Palette p)
    {
        var clouds = new List<Cloud>(count);
        for (var i = 0; i < count; i++)
        {
            var w = 540 * (0.16 + rng.NextDouble() * 0.3);
            clouds.Add(new Cloud
            {
                X = (float)(-0.1 + rng.NextDouble() * 1.2),
                Y = (float)(minY + rng.NextDouble() * (maxY - minY)),
                W = (float)w,
                H = (float)(w * (0.14 + rng.NextDouble() * 0.16)),
                Speed = (float)(0.004 + rng.NextDouble() * 0.012),
                Alpha = (float)(0.08 + rng.NextDouble() * 0.16)
            });
        }
        return clouds;
    }

    private static List<Cloud> MakeNebulaClouds(DeterministicRandom rng, int count)
    {
        var clouds = new List<Cloud>(count);
        for (var i = 0; i < count; i++)
        {
            var w = 540 * (0.35 + rng.NextDouble() * 0.55);
            clouds.Add(new Cloud
            {
                X = (float)(-0.1 + rng.NextDouble() * 1.2),
                Y = (float)(0.05 + rng.NextDouble() * 0.85),
                W = (float)w,
                H = (float)(540 * (0.22 + rng.NextDouble() * 0.34)),
                Speed = (float)(-0.012 + rng.NextDouble() * 0.024),
                Alpha = (float)(0.10 + rng.NextDouble() * 0.22)
            });
        }
        return clouds;
    }

    private static List<Particle> MakeBirds(DeterministicRandom rng, int count, double minY, double maxY)
    {
        var birds = new List<Particle>(count);
        for (var i = 0; i < count; i++)
        {
            birds.Add(new Particle
            {
                X = (float)(rng.NextDouble() * 0.8),
                Y = (float)(minY + rng.NextDouble() * (maxY - minY)),
                A = (float)(0.018 + rng.NextDouble() * 0.035),
                B = (float)(rng.NextDouble() * Math.PI * 2),
                C = (float)(7 + rng.NextDouble() * 10),
                D = (float)(4 + rng.NextDouble() * 5)
            });
        }
        return birds;
    }

    private static List<Particle> MakeGlowParticles(DeterministicRandom rng, int count, double minY, double maxY)
    {
        var particles = new List<Particle>(count);
        for (var i = 0; i < count; i++)
        {
            particles.Add(new Particle
            {
                X = (float)rng.NextDouble(),
                Y = (float)(minY + rng.NextDouble() * (maxY - minY)),
                A = (float)(0.004 + rng.NextDouble() * 0.012),
                B = (float)(rng.NextDouble() * Math.PI * 2),
                C = (float)(1.2 + rng.NextDouble() * 2.6),
                D = (float)(0.5 + rng.NextDouble() * 1.2)
            });
        }
        return particles;
    }

    private static void AddTrees(ScenePlan s, DeterministicRandom rng, int layer, int count, double baseYNorm, double minH, double maxH, double widthFactor)
    {
        for (var i = 0; i < count; i++)
        {
            var height = 540 * (minH + rng.NextDouble() * (maxH - minH));
            s.Trees.Add(new Tree
            {
                X = (float)(-0.05 * 960 + rng.NextDouble() * 1.1 * 960),
                BaseY = (float)(baseYNorm * 540),
                Height = (float)height,
                Width = (float)(height * widthFactor),
                Layer = layer
            });
        }
    }

    private static List<Building> MakeBuildings(
        DeterministicRandom rng, double baseYNorm, double minH, double maxH,
        int minWidth, int maxWidth, double litProbability, double neonProbability)
    {
        var result = new List<Building>();
        var baseY = (float)(baseYNorm * 540);
        var x = -rng.NextDouble() * 35;
        while (x < 990)
        {
            var width = minWidth + rng.NextInt(maxWidth - minWidth + 1);
            var height = 540 * (minH + rng.NextDouble() * (maxH - minH));
            var cols = Math.Max(1, (int)(width / 12));
            var rows = Math.Max(1, (int)(height / 15));
            var windows = new byte[cols * rows];
            var layer = (byte)(baseYNorm < 0.81 ? 0 : baseYNorm < 0.85 ? 1 : 2);
            for (var i = 0; i < windows.Length; i++)
            {
                if (rng.NextDouble() < litProbability)
                {
                    var roll = rng.NextDouble();
                    windows[i] = (byte)(roll < 0.55 ? 1 : roll < 0.9 ? 2 : 3);
                }
            }

            var building = new Building
            {
                X = (float)x,
                BaseY = baseY,
                Width = width,
                Height = (float)height,
                Layer = layer,
                Cols = cols,
                Rows = rows,
                Windows = windows
            };

            if (rng.NextDouble() < neonProbability)
            {
                var neonW = (float)(width * (0.38 + rng.NextDouble() * 0.34));
                var neonH = (float)(8 + rng.NextDouble() * 11);
                building.Neon = true;
                building.NeonW = neonW;
                building.NeonH = neonH;
                building.NeonX = (float)x + (width - neonW) / 2;
                building.NeonY = baseY - (float)height * (float)(0.14 + rng.NextDouble() * 0.42);
                building.NeonColor = NeonColors[rng.NextInt(NeonColors.Length)];
                building.FlickerPhase = (float)(rng.NextDouble() * 12);
            }

            result.Add(building);
            x += width + (rng.NextDouble() < 0.25 ? 5 + rng.NextDouble() * 18 : rng.NextDouble() * 4);
        }
        return result;
    }
}
