using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MovieStoreShowcaseSharp.Models;
using SkiaSharp;

namespace MovieStoreShowcaseSharp.Services.Trailers;

public sealed class TrailerService
{
    private readonly MovieGenerator _movies;
    private readonly TrailerImageService _images;
    private readonly string _fontsDirectory;
    private readonly string _cacheDirectory;
    private readonly string _ffmpegPath;
    private readonly ILogger<TrailerService> _logger;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _keyLocks = new();
    private readonly ConcurrentDictionary<string, Lazy<Task<string>>> _jobs = new();
    private readonly SemaphoreSlim _encodeSlots;

    public TrailerService(MovieGenerator movies, TrailerImageService images, IHostEnvironment environment, IConfiguration configuration, ILogger<TrailerService> logger)
    {
        _movies = movies;
        _images = images;
        _logger = logger;
        var fontsRelative = configuration["TrailerFontsPath"] ?? "Assets/fonts";
        _fontsDirectory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, fontsRelative));
        if (!Directory.Exists(_fontsDirectory))
            _fontsDirectory = Path.Combine(AppContext.BaseDirectory, fontsRelative);

        var cacheConfigured = configuration["TrailerCachePath"];
        _cacheDirectory = string.IsNullOrWhiteSpace(cacheConfigured)
            ? Path.Combine(Path.GetTempPath(), "moviestore-showcase-trailers")
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, cacheConfigured));

        _ffmpegPath = ResolveFfmpeg(configuration, environment);
        _encodeSlots = new SemaphoreSlim(Math.Clamp(Environment.ProcessorCount / 4, 1, 3));
    }

    private static string ResolveFfmpeg(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration["FfmpegPath"];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        var bundledRelative = configuration["FfmpegBundledPath"]
            ?? Path.Combine("Assets", "ffmpeg", PlatformId(), OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
        var candidates = new[]
        {
            Path.GetFullPath(Path.Combine(environment.ContentRootPath, bundledRelative)),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, bundledRelative))
        };
        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate)) continue;
            if (!OperatingSystem.IsWindows())
            {
                try
                {
                    var mode = File.GetUnixFileMode(candidate);
                    var execute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
                    if ((mode & execute) != execute) File.SetUnixFileMode(candidate, mode | execute);
                }
                catch
                {
                }
            }
            return candidate;
        }

        return "ffmpeg";
    }

    private static string PlatformId()
    {
        var os = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsLinux() ? "linux" : "unknown";
        var arch = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture switch
        {
            System.Runtime.InteropServices.Architecture.X64 => "x64",
            System.Runtime.InteropServices.Architecture.Arm64 => "arm64",
            System.Runtime.InteropServices.Architecture.X86 => "x86",
            System.Runtime.InteropServices.Architecture.Arm => "arm",
            _ => "unknown"
        };
        return $"{os}-{arch}";
    }

    public TrailerPlan GetPlan(LocaleData locale, ulong seed, int index)
    {
        var core = _movies.GetCore(locale, seed, Math.Max(1, index));
        return TrailerPlanner.Create(core, _movies.GetTrailerSeed(core));
    }

    public async Task<byte[]> GetFrameJpegAsync(LocaleData locale, ulong seed, int index, double? at = null)
    {
        try
        {
            return await GetFrameJpegCoreAsync(locale, seed, index, at);
        }
        catch (TrailerFailureException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to access the trailer frame cache");
            throw TrailerFailureException.Create(TrailerErrorCodes.CacheError, ex, providerMessage: Trim(ex.Message, 300));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to render trailer frame for seed {Seed} index {Index}", seed, index);
            throw TrailerFailureException.Create(TrailerErrorCodes.RenderFailed, ex, providerMessage: Trim(ex.Message, 300));
        }
    }

    private async Task<byte[]> GetFrameJpegCoreAsync(LocaleData locale, ulong seed, int index, double? at)
    {
        index = Math.Max(1, index);
        if (at.HasValue)
        {
            var currentPlan = GetPlan(locale, seed, index);
            using var currentImages = await _images.GetImagesAsync(currentPlan, includeUnused: false);
            using var currentResources = TrailerRenderResources.Create(currentPlan, _fontsDirectory, currentImages.Images);
            return RenderFrameJpeg(currentPlan, at.Value, currentResources);
        }

        var key = CacheKey(locale, seed, index);
        var path = Path.Combine(_cacheDirectory, $"{key}.frame.jpg");
        if (File.Exists(path))
            return await File.ReadAllBytesAsync(path);

        var gate = _keyLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            if (File.Exists(path))
                return await File.ReadAllBytesAsync(path);

            Directory.CreateDirectory(_cacheDirectory);
            var plan = GetPlan(locale, seed, index);
            using var images = await _images.GetImagesAsync(plan, includeUnused: false);
            using var resources = TrailerRenderResources.Create(plan, _fontsDirectory, images.Images);
            var bytes = RenderFrameJpeg(plan, plan.FrameTime, resources);
            var temp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                await File.WriteAllBytesAsync(temp, bytes);
                File.Move(temp, path, true);
            }
            finally
            {
                TryDelete(temp);
            }
            return bytes;
        }
        finally
        {
            gate.Release();
            if (gate.CurrentCount == 1) _keyLocks.TryRemove(key, out _);
        }
    }

    public Task<string> GetTrailerPathAsync(LocaleData locale, ulong seed, int index)
    {
        index = Math.Max(1, index);
        var key = CacheKey(locale, seed, index);
        var finalPath = Path.Combine(_cacheDirectory, $"{key}.mp4");
        if (File.Exists(finalPath))
            return Task.FromResult(finalPath);

        var lazy = _jobs.GetOrAdd(key, _ => new Lazy<Task<string>>(() => EncodeAsync(locale, seed, index, key, finalPath),
            LazyThreadSafetyMode.ExecutionAndPublication));
        return AwaitJobAsync(key, lazy);
    }

    private async Task<string> AwaitJobAsync(string key, Lazy<Task<string>> lazy)
    {
        try
        {
            return await lazy.Value;
        }
        finally
        {
            _jobs.TryRemove(new KeyValuePair<string, Lazy<Task<string>>>(key, lazy));
        }
    }

    private async Task<string> EncodeAsync(LocaleData locale, ulong seed, int index, string key, string finalPath)
    {
        try
        {
            return await EncodeCoreAsync(locale, seed, index, key, finalPath);
        }
        catch (TrailerFailureException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to access the trailer cache for {Key}", key);
            throw TrailerFailureException.Create(TrailerErrorCodes.CacheError, ex, providerMessage: Trim(ex.Message, 300));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to render trailer {Key}", key);
            throw TrailerFailureException.Create(TrailerErrorCodes.RenderFailed, ex, providerMessage: Trim(ex.Message, 300));
        }
    }

    private async Task<string> EncodeCoreAsync(LocaleData locale, ulong seed, int index, string key, string finalPath)
    {
        var plan = GetPlan(locale, seed, index);
        using var images = await _images.GetImagesAsync(plan);
        using var resources = TrailerRenderResources.Create(plan, _fontsDirectory, images.Images);
        await _encodeSlots.WaitAsync();
        try
        {
            if (File.Exists(finalPath)) return finalPath;

            Directory.CreateDirectory(_cacheDirectory);
            var wavPath = Path.Combine(_cacheDirectory, $"{key}.{Guid.NewGuid():N}.wav.tmp");
            var tempOutput = Path.Combine(_cacheDirectory, $"{key}.{Guid.NewGuid():N}.tmp.mp4");
            try
            {
                var wavBytes = TrailerAudio.Synthesize(plan);
                await File.WriteAllBytesAsync(wavPath, wavBytes);

                var args = new[]
                {
                    "-hide_banner", "-loglevel", "error", "-y",
                    "-f", "rawvideo", "-pix_fmt", "bgra",
                    "-s", $"{TrailerPlan.Width}x{TrailerPlan.Height}",
                    "-r", TrailerPlan.Fps.ToString(),
                    "-i", "pipe:0",
                    "-i", wavPath,
                    "-c:v", "libx264", "-preset", "veryfast", "-crf", "23",
                    "-x264-params", "me=dia:subme=1",
                    "-pix_fmt", "yuv420p", "-profile:v", "main",
                    "-threads", "1",
                    "-c:a", "aac", "-b:a", "128k", "-ar", "44100",
                    "-movflags", "+faststart", "-shortest",
                    tempOutput
                };

                var startInfo = new ProcessStartInfo(_ffmpegPath)
                {
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                foreach (var arg in args) startInfo.ArgumentList.Add(arg);

                using var process = StartFfmpeg(startInfo);
                var stdoutTask = process.StandardOutput.ReadToEndAsync();
                var stderrTask = process.StandardError.ReadToEndAsync();

                try
                {
                    var stdin = process.StandardInput.BaseStream;
                    var workerCount = Math.Clamp((Environment.ProcessorCount + 1) / 2, 1, 4);
                    var frameBytes = TrailerPlan.Width * TrailerPlan.Height * 4;
                    var slots = new byte[workerCount][];
                    var workers = new RenderWorker[workerCount];
                    try
                    {
                        for (var i = 0; i < workerCount; i++)
                        {
                            slots[i] = new byte[frameBytes];
                            workers[i] = new RenderWorker(plan, resources);
                        }
                        var options = new ParallelOptions { MaxDegreeOfParallelism = workerCount };
                        for (var frameStart = 0; frameStart < plan.FrameCount; frameStart += workerCount)
                        {
                            var count = Math.Min(workerCount, plan.FrameCount - frameStart);
                            var start = frameStart;
                            Parallel.For(0, count, options, i => workers[i].Render(start + i, slots[i]));
                            for (var i = 0; i < count; i++)
                            {
                                var buffer = slots[i];
                                for (var offset = 0; offset < frameBytes; offset += 64 * 1024)
                                {
                                    var length = Math.Min(64 * 1024, frameBytes - offset);
                                    await stdin.WriteAsync(buffer.AsMemory(offset, length));
                                }
                            }
                        }
                    }
                    finally
                    {
                        foreach (var worker in workers) worker?.Dispose();
                    }
                    await stdin.FlushAsync();
                    process.StandardInput.Close();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    var hadExited = false;
                    try { hadExited = process.HasExited; } catch { }
                    try { if (!hadExited) process.Kill(true); } catch { }
                    try { await process.WaitForExitAsync(); } catch { }
                    var error = await stderrTask;
                    await stdoutTask;
                    var detail = string.IsNullOrWhiteSpace(error) ? ex.Message : error;
                    var failureCode = hadExited || ex is IOException
                        ? TrailerErrorCodes.EncodeFailed
                        : TrailerErrorCodes.RenderFailed;
                    _logger.LogError(ex, "Trailer encoding failed for {Key}: {Error}", key, Trim(detail, 600));
                    throw TrailerFailureException.Create(failureCode, ex, providerMessage: Trim(detail, 600));
                }

                await process.WaitForExitAsync();
                await stdoutTask;
                var stderr = await stderrTask;
                if (process.ExitCode != 0)
                {
                    var detail = $"ffmpeg exited with code {process.ExitCode}: {stderr}";
                    _logger.LogError("Trailer encode failed for {Key}: {Error}", key, Trim(detail, 600));
                    throw TrailerFailureException.Create(TrailerErrorCodes.EncodeFailed, providerMessage: Trim(detail, 600));
                }

                File.Move(tempOutput, finalPath, true);
                _logger.LogInformation("Encoded trailer {Key} ({Frames} frames, {Seconds:0.0}s)", key, plan.FrameCount, plan.Duration);
                return finalPath;
            }
            finally
            {
                TryDelete(wavPath);
                TryDelete(tempOutput);
            }
        }
        finally
        {
            _encodeSlots.Release();
        }
    }

    private static Process StartFfmpeg(ProcessStartInfo startInfo)
    {
        try
        {
            return Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start ffmpeg.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw TrailerFailureException.Create(TrailerErrorCodes.EncodeFailed, ex, providerMessage: Trim(ex.Message, 300));
        }
    }

    private byte[] RenderFrameJpeg(TrailerPlan plan, double at, TrailerRenderResources resources)
    {
        var time = Math.Clamp(at, 0, Math.Max(0, plan.Duration - 1.0 / TrailerPlan.Fps));
        var frameIndex = (int)Math.Clamp(Math.Round(time * TrailerPlan.Fps), 0, plan.FrameCount - 1);
        using var renderer = new TrailerRenderer(plan, resources, false);
        using var bitmap = new SKBitmap(new SKImageInfo(TrailerPlan.Width, TrailerPlan.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        renderer.RenderFrame(canvas, frameIndex);
        canvas.Flush();
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 88);
        return data.ToArray();
    }

    private string CacheKey(LocaleData locale, ulong seed, int index)
    {
        var core = _movies.GetCore(locale, seed, index);
        var trailerSeed = _movies.GetTrailerSeed(core);
        return $"v6-{_images.BackendKey}-{trailerSeed:x16}";
    }

    private sealed class RenderWorker : IDisposable
    {
        private readonly TrailerRenderer _renderer;
        private readonly SKBitmap _bitmap;
        private readonly SKCanvas _canvas;

        public RenderWorker(TrailerPlan plan, TrailerRenderResources resources)
        {
            _renderer = new TrailerRenderer(plan, resources, false);
            _bitmap = new SKBitmap(new SKImageInfo(TrailerPlan.Width, TrailerPlan.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
            _canvas = new SKCanvas(_bitmap);
        }

        public void Render(int frameIndex, byte[] destination)
        {
            _renderer.RenderFrame(_canvas, frameIndex);
            _canvas.Flush();
            System.Runtime.InteropServices.Marshal.Copy(_bitmap.GetPixels(), destination, 0, destination.Length);
        }

        public void Dispose()
        {
            _canvas.Dispose();
            _bitmap.Dispose();
            _renderer.Dispose();
        }
    }

    private static string Trim(string value, int maxLength)
    {
        value = value.Trim();
        return value.Length <= maxLength ? value : value[..maxLength] + "...";
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
        }
    }
}
