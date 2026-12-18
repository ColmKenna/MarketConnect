using MarketConnect.Admin.Services.Validation;

namespace MarketConnect.Admin.Tests.Validation;

public sealed class UriValidationHelperTests
{
    [Fact]
    public void TrimDistinct_NullInput_ReturnsEmptyList()
    {
        List<string> result = UriValidationHelper.TrimDistinct(null);

        Assert.Empty(result);
    }

    [Fact]
    public void TrimDistinct_SkipsWhitespaceTrimsAndDeduplicatesOrdinally()
    {
        string[] values =
        [
            "  https://example.com/a  ",
            "",
            "   ",
            "\t\r\n",
            "https://example.com/a",
            "https://Example.com/a",
            " https://example.com/b "
        ];

        List<string> result = UriValidationHelper.TrimDistinct(values);

        Assert.Equal(
            ["https://example.com/a", "https://Example.com/a", "https://example.com/b"],
            result);
    }

    [Fact]
    public void NormalizeCorsOrigins_NullOrWhitespaceOnly_ReturnsEmptyListWithNoErrors()
    {
        var nullErrors = new ValidationErrorDictionary();
        var blankErrors = new ValidationErrorDictionary();

        List<string> nullResult = UriValidationHelper.NormalizeCorsOrigins(
            null,
            ValidationConstants.MaxClientCorsOriginLength,
            nullErrors,
            "CorsOrigins",
            origin => $"Invalid: {origin}");

        List<string> blankResult = UriValidationHelper.NormalizeCorsOrigins(
            ["", "   ", "\t"],
            ValidationConstants.MaxClientCorsOriginLength,
            blankErrors,
            "CorsOrigins",
            origin => $"Invalid: {origin}");

        Assert.Empty(nullResult);
        Assert.False(nullErrors.HasErrors);
        Assert.Empty(blankResult);
        Assert.False(blankErrors.HasErrors);
    }

    [Fact]
    public void NormalizeCorsOrigins_ValidOrigins_NormalizesAndDeduplicatesCaseInsensitively()
    {
        var errors = new ValidationErrorDictionary();
        string[] origins =
        [
            " https://Example.com:443/ ",
            "   ",
            "https://example.com",
            "http://LOCALHOST:3000/",
            "http://localhost:3000"
        ];

        List<string> result = UriValidationHelper.NormalizeCorsOrigins(
            origins,
            ValidationConstants.MaxClientCorsOriginLength,
            errors,
            "CorsOrigins",
            origin => $"Invalid: {origin}");

        Assert.False(errors.HasErrors);
        Assert.Equal(["https://example.com", "http://localhost:3000"], result);
    }

    [Fact]
    public void NormalizeCorsOrigins_MultipleInvalidOrigins_ShortCircuitsOnFirstAndPassesTrimmedValue()
    {
        var errors = new ValidationErrorDictionary();
        var formattedOrigins = new List<string>();
        string[] origins =
        [
            " https://valid.example.com/ ",
            "  https://first.invalid.example.com/path  ",
            "ftp://second.invalid.example.com"
        ];

        List<string> result = UriValidationHelper.NormalizeCorsOrigins(
            origins,
            ValidationConstants.MaxClientCorsOriginLength,
            errors,
            "Custom.CorsOrigins",
            origin =>
            {
                formattedOrigins.Add(origin);
                return $"Bad origin '{origin}'";
            });

        Assert.Equal(["https://valid.example.com"], result);
        Assert.Equal(["https://first.invalid.example.com/path"], formattedOrigins);
        Assert.True(errors.ContainsKey("Custom.CorsOrigins"));
        Assert.Equal(
            ["Bad origin 'https://first.invalid.example.com/path'"],
            errors["Custom.CorsOrigins"]);
    }

    [Fact]
    public void NormalizeCorsOrigins_ExceedsMaxLength_RecordsErrorUnderProvidedKey()
    {
        var errors = new ValidationErrorDictionary();
        string origin = "https://example.com";

        List<string> result = UriValidationHelper.NormalizeCorsOrigins(
            [origin],
            maxLength: 10,
            errors,
            "Input.CorsOrigins",
            static _ => "Static invalid CORS origin message.");

        Assert.Empty(result);
        Assert.True(errors.ContainsKey("Input.CorsOrigins"));
        Assert.Equal(["Static invalid CORS origin message."], errors["Input.CorsOrigins"]);
    }
}
