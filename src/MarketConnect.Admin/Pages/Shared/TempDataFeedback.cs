using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace MarketConnect.Admin.Pages.Shared;

public sealed record StatusBannersModel(
    string? StatusMessage = null,
    string? WarningMessage = null,
    string? ErrorMessage = null);

public sealed record ConflictBannerModel(
    string Title,
    string Message,
    string RecoveryPage,
    string RecoveryLinkText,
    IDictionary<string, string>? RecoveryRouteValues = null);

public static class TempDataFeedback
{
    public const string StatusMessageKey = "StatusMessage";
    public const string WarningMessageKey = "WarningMessage";
    public const string ErrorMessageKey = "ErrorMessage";

    public static void SetStatusMessage(this ITempDataDictionary tempData, string? message) =>
        SetValue(tempData, StatusMessageKey, message);

    public static void SetWarningMessage(this ITempDataDictionary tempData, string? message) =>
        SetValue(tempData, WarningMessageKey, message);

    public static void SetErrorMessage(this ITempDataDictionary tempData, string? message) =>
        SetValue(tempData, ErrorMessageKey, message);

    public static string? GetStatusMessage(this ITempDataDictionary tempData) =>
        GetValue(tempData, StatusMessageKey);

    public static string? GetWarningMessage(this ITempDataDictionary tempData) =>
        GetValue(tempData, WarningMessageKey);

    public static string? GetErrorMessage(this ITempDataDictionary tempData) =>
        GetValue(tempData, ErrorMessageKey);

    public static StatusBannersModel ReadStatusBanners(
        this ITempDataDictionary tempData,
        string? statusMessage = null,
        string? warningMessage = null,
        string? errorMessage = null)
    {
        ArgumentNullException.ThrowIfNull(tempData);
        return new StatusBannersModel(
            StatusMessage: !string.IsNullOrWhiteSpace(statusMessage) ? statusMessage : GetValue(tempData, StatusMessageKey),
            WarningMessage: !string.IsNullOrWhiteSpace(warningMessage) ? warningMessage : GetValue(tempData, WarningMessageKey),
            ErrorMessage: !string.IsNullOrWhiteSpace(errorMessage) ? errorMessage : GetValue(tempData, ErrorMessageKey));
    }

    private static void SetValue(ITempDataDictionary tempData, string key, string? message)
    {
        ArgumentNullException.ThrowIfNull(tempData);
        if (string.IsNullOrWhiteSpace(message))
            tempData.Remove(key);
        else
            tempData[key] = message;
    }

    private static string? GetValue(ITempDataDictionary tempData, string key)
    {
        ArgumentNullException.ThrowIfNull(tempData);
        return tempData[key] as string;
    }
}
