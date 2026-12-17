using MarketConnect.Data;
using PDFtoImage;
using SkiaSharp;

namespace MarketConnect.App;

public static class Evidence
{
    public const int Limit = 10 * 1024 * 1024;
    private const int RenderedLimit = 64 * 1024 * 1024;
    // Both limits are quoted in the unreadable-file message.
    private const int MaxPdfPages = 30;
    private const long MaxImagePixels = 32_000_000;

    public static async Task<List<byte[]>> Render(IFormFileCollection files, CancellationToken ct)
    {
        if (files.Count is < 1 or > 3) throw new InvalidDataException("Choose one to three files.");
        List<byte[]> pages = [];
        long rendered = 0;
        var tooLarge = false;
        foreach (var file in files)
        {
            if (file.Length is <= 0 or > Limit) throw new InvalidDataException("Each file must be non-empty and at most 10 MB.");
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, ct);
            var data = buffer.ToArray();
            try
            {
                if (data.AsSpan().StartsWith("%PDF-"u8))
                    RenderDocument(data, ct, Add);
                else
                    RenderImage(data, Add);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (tooLarge)
                    throw new InvalidDataException("These files are too large to review together. Upload fewer pages or smaller files.");
                throw new InvalidDataException("Replace the unreadable file. Use JPEG, PNG (up to 32 megapixels) or an unlocked PDF up to 30 pages.");
            }
        }
        return pages;

        void Add(SKBitmap bitmap)
        {
            using var jpeg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
            rendered += jpeg.Size;
            if (rendered > RenderedLimit)
            {
                tooLarge = true;
                throw new InvalidDataException();
            }
            pages.Add(jpeg.ToArray());
        }
    }

    private static void RenderDocument(byte[] data, CancellationToken ct, Action<SKBitmap> add)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            RenderPdf(data, ct, add);
        else throw new PlatformNotSupportedException();
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    [System.Runtime.Versioning.SupportedOSPlatform("macos")]
    private static void RenderPdf(byte[] data, CancellationToken ct, Action<SKBitmap> add)
    {
        var count = Conversion.GetPageCount(data);
        if (count is < 1 or > MaxPdfPages) throw new InvalidDataException();
        for (int i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            using var bitmap = Conversion.ToImage(data, i, options: new RenderOptions(
                Width: 2000, Height: 2000, WithAspectRatio: true));
            add(bitmap);
        }
    }

    private static void RenderImage(byte[] data, Action<SKBitmap> add)
    {
        using var codec = SKCodec.Create(new MemoryStream(data));
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png)
            || (long)codec.Info.Width * codec.Info.Height > MaxImagePixels) throw new InvalidDataException();
        using var bitmap = new SKBitmap(codec.Info.Width, codec.Info.Height);
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) throw new InvalidDataException();
        if (codec.EncodedOrigin == SKEncodedOrigin.TopLeft)
        {
            add(bitmap);
            return;
        }
        // The JPEG is re-encoded without EXIF, so apply the camera's orientation to the pixels now.
        using var upright = Orient(bitmap, codec.EncodedOrigin);
        add(upright);
    }

    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        float w = source.Width, h = source.Height;
        var transform = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity
        };
        var swapsAxes = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var upright = swapsAxes ? new SKBitmap(source.Height, source.Width) : new SKBitmap(source.Width, source.Height);
        using var canvas = new SKCanvas(upright);
        canvas.SetMatrix(transform);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        return upright;
    }
}

public sealed class ReviewClock(IServiceScopeFactory scopes, TimeProvider time, ILogger<ReviewClock> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        do
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<VerificationWorkflow>().CheckWaiting();
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Unable to check pending reviews. Retrying next minute.");
            }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
