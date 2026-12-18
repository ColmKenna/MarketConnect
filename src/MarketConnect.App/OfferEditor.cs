using System.ComponentModel.DataAnnotations;
using MarketConnect.Data;
using MarketConnect.Domain;
using SkiaSharp;

namespace MarketConnect.App;

public sealed class OfferEditor
{
    [Required, StringLength(100)] public string Title { get; set; } = "";
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    [Required, StringLength(200)] public string Pickup { get; set; } = "";
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public DateOnly? SpoilBy { get; set; }
    public Guid[] PhotoIds { get; set; } = [];
    public static string[] Units => ["kg", "litres", "individual items", "bunches"];

    public IEnumerable<string> Errors(OfferKind kind, DateOnly today) =>
        FieldErrors(kind, today).Select(e => e.Message).Distinct();

    public IEnumerable<FieldError> FieldErrors(OfferKind kind, DateOnly today)
    {
        const string contactMessage = "Remove email addresses and telephone numbers from the title and description.";
        if (ContactDetails.AppearIn(Title))
            yield return new FieldError(nameof(Title), contactMessage);
        if (ContactDetails.AppearIn(Description))
            yield return new FieldError(nameof(Description), contactMessage);
        if (Localities.Find(Pickup) == null)
            yield return new FieldError(nameof(Pickup), "Select a recognised pickup town and county.");
        if (kind == OfferKind.Item && PhotoIds.Length == 0)
            yield return new FieldError("", "Add at least one item photograph.");
        if (kind != OfferKind.Produce) yield break;
        if (!Units.Contains(Unit))
            yield return new FieldError(nameof(Unit), "Select a quantity unit.");
        if (Quantity is not { } quantity || !ExchangeRules.ValidQuantity(quantity, Unit))
            yield return new FieldError(nameof(Quantity), "Enter a positive quantity with up to three decimals. Use whole items and bunches.");
        if (SpoilBy == null || SpoilBy < today)
            yield return new FieldError(nameof(SpoilBy), "Choose today or a later spoil-by date.");
    }

    public bool RequiresPreview(Listing prior, IReadOnlyList<Guid>? priorPhotoIds = null) => prior.Title != Title || prior.Description != Description
        || prior.PickupId != Localities.Find(Pickup)?.Id
        || !(priorPhotoIds ?? prior.Photos.OrderBy(p => p.Position).Select(p => p.Id)).SequenceEqual(PhotoIds);

    // The listing details a Seeker relies on, named as their change alert names them. Pausing isn't one of them.
    public IReadOnlyList<string> MaterialChanges(Listing prior, IReadOnlyList<Guid> photoIds, IReadOnlyList<Guid>? priorPhotoIds = null)
    {
        List<string> changed = [];
        if (prior.Title != Title) changed.Add("title");
        if (prior.Description != Description) changed.Add("description");
        if (prior.PickupId != Localities.Find(Pickup)?.Id) changed.Add("pickup area");
        if (!(priorPhotoIds ?? prior.Photos.OrderBy(p => p.Position).Select(p => p.Id)).SequenceEqual(photoIds)) changed.Add("photographs");
        if (prior.Kind != OfferKind.Produce) return changed;
        if (prior.Quantity != Quantity) changed.Add("quantity");
        if (prior.Unit != Unit) changed.Add("unit");
        if (prior.SpoilBy != SpoilBy) changed.Add("spoil-by date");
        return changed;
    }

    public void Apply(Listing listing)
    {
        listing.Title = Title;
        listing.Description = Description;
        listing.PickupId = Localities.Find(Pickup)!.Id;
        if (listing.Kind != OfferKind.Produce) return;
        listing.Quantity = Quantity;
        listing.Unit = Unit;
        listing.SpoilBy = SpoilBy;
    }
}

public static class PhotoProcessor
{
    public const int Limit = 5;
    public const int MaxBytes = 6 * 1024 * 1024;

    public static byte[]? Clean(Stream input)
    {
        using var codec = SKCodec.Create(input);
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png)
            || (long)codec.Info.Width * codec.Info.Height > 16000000) return null;
        using var bitmap = new SKBitmap(codec.Info.Width, codec.Info.Height);
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) return null;
        // Render pixels onto a new opaque canvas. No source metadata or EXIF is copied.
        var scale = Math.Min(1d, 1600d / Math.Max(bitmap.Width, bitmap.Height));
        int width = Math.Max(1, (int)(bitmap.Width * scale)), height = Math.Max(1, (int)(bitmap.Height * scale));
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(SKColors.White);
        using var image = SKImage.FromBitmap(bitmap);
        surface.Canvas.DrawImage(image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear));
        using var clean = surface.Snapshot();
        using var data = clean.Encode(SKEncodedImageFormat.Jpeg, 85);
        return data?.ToArray();
    }
}
