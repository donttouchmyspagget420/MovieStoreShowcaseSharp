using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

public enum SceneType
{
    Mountains,
    Ocean,
    City,
    Forest,
    Space,
    Rain,
    Desert,
    Aurora
}

public readonly record struct Palette(
    SKColor SkyTop,
    SKColor SkyBottom,
    SKColor Sun,
    SKColor Far,
    SKColor Mid,
    SKColor Near,
    SKColor Foreground,
    SKColor Accent,
    SKColor Haze);

public struct Building
{
    public float X;
    public float BaseY;
    public float Width;
    public float Height;
    public int Layer;
    public int Cols;
    public int Rows;
    public byte[] Windows;
    public bool Neon;
    public float NeonX;
    public float NeonY;
    public float NeonW;
    public float NeonH;
    public SKColor NeonColor;
    public float FlickerPhase;
}

public struct Star
{
    public float X;
    public float Y;
    public float Size;
    public float Phase;
    public float Speed;
    public float Layer;
    public float Brightness;
}

public struct Particle
{
    public float X;
    public float Y;
    public float A;
    public float B;
    public float C;
    public float D;
}

public struct Cloud
{
    public float X;
    public float Y;
    public float W;
    public float H;
    public float Speed;
    public float Alpha;
}

public struct Tree
{
    public float X;
    public float BaseY;
    public float Height;
    public float Width;
    public int Layer;
}

public sealed class ImageGradePlan
{
    public float Saturation = 1f;
    public float Contrast = 1f;
    public float Brightness;
    public float RedScale = 1f;
    public float GreenScale = 1f;
    public float BlueScale = 1f;
    public SKColor TintColor;
    public byte TintAlpha;
    public int OverlayStyle;
    public SKColor OverlayStart;
    public SKColor OverlayEnd;
    public byte OverlayAlpha;
    public float OverlayX = 0.5f;
    public float OverlayY = 0.5f;
    public float OverlayScale = 0.75f;
}

public sealed class TrailerImageSpec
{
    public int Index;
    public int Seed;
    public string Prompt = "";
    public string SceneKey = "";
    public SceneType Scene;
    public ImageGradePlan Grade = new();
}

public sealed class ScenePlan
{
    public SceneType Type;
    public double Start;
    public double End;
    public Palette Palette;
    public double ZoomStart;
    public double ZoomEnd;
    public double PanXStart;
    public double PanXEnd;
    public double PanYStart;
    public double PanYEnd;
    public double[] P = new double[8];
    public int Variant;
    public int ImageIndex = -1;
    public float[][] Ridges = Array.Empty<float[]>();
    public List<Building> Buildings = new();
    public List<Star> Stars = new();
    public List<Particle> Particles = new();
    public List<Particle> Birds = new();
    public List<Cloud> Clouds = new();
    public List<Tree> Trees = new();
}

public sealed class TransitionPlan
{
    public double Time;
    public double Duration;
    public int Type;
    public int Direction;
}

public sealed class AudioPlan
{
    public int Bpm;
    public double RootHz;
    public int Mode;
    public int[] Progression = Array.Empty<int>();
    public int ArpPattern;
    public int DrumPattern;
    public double ImpactTime;
    public double[] TransitionTimes = Array.Empty<double>();
    public ulong NoiseSeed;
}

public sealed class TrailerPlan
{
    public const int Width = 960;
    public const int Height = 540;
    public const int Fps = 24;
    public const float LetterboxAspect = 2.35f;

    public int FrameCount;
    public double Duration;
    public ulong TrailerSeed;
    public string Title = "";
    public List<string> Actors = new();
    public string Kind = "movie";
    public string Genre = "";
    public int Year;
    public string LocaleCode = "";
    public string Tagline = "";
    public string ReleaseLine = "";
    public string StarringLabel = "";
    public double TitleStart;
    public double ActorStart;
    public double ActorEnd;
    public double TaglineStart;
    public double TaglineEnd;
    public double ReleaseStart;
    public double FrameTime;
    public int TitleStyle;
    public int TitleTypeface;
    public int TaglineStyle;
    public int ActorsLayout;
    public int ReleaseStyle;
    public List<ScenePlan> Scenes = new();
    public List<TrailerImageSpec> Images = new();
    public List<TransitionPlan> Transitions = new();
    public AudioPlan Audio = new();
    public SKColor Tint;
    public byte TintAlpha;
    public byte VignetteAlpha;
}
