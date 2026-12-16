using MarketConnect.Data;
using PDFtoImage;
using SkiaSharp;

namespace MarketConnect.App;

public static class Evidence
{
    public const int Limit = 10 * 1024 * 1024;

    public static async Task<List<byte[]>> Render(IFormFileCollection files, CancellationToken ct)
    {
        if (files.Count is < 1 or > 3) throw new InvalidDataException("Choose one to three files.");
        List<byte[]> pages = [];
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
                throw new InvalidDataException("Replace the unreadable file. Use JPEG, PNG (up to 32 megapixels) or an unlocked PDF up to 30 pages.");
            }
        }
        return pages;

        void Add(SKBitmap bitmap)
        {
            using var jpeg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
            if (pages.Sum(x => x.Length) + jpeg.Size > 64 * 1024 * 1024) throw new InvalidDataException();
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
        if (count < 1 || count > 30) throw new InvalidDataException();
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
            || (long)codec.Info.Width * codec.Info.Height > 32_000_000) throw new InvalidDataException();
        using var bitmap = new SKBitmap(codec.Info.Width, codec.Info.Height);
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) throw new InvalidDataException();
        add(bitmap);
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
