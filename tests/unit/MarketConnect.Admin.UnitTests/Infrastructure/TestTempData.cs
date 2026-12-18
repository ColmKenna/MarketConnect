using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace MarketConnect.Admin.Tests.Infrastructure;

internal static class TestTempData
{
    public static TempDataDictionary Create(HttpContext? httpContext = null) =>
        new(httpContext ?? new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
}
