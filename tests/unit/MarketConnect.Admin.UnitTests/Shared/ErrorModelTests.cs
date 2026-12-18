using MarketConnect.Admin.Pages;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.UnitTests.Shared;

public class ErrorModelTests
{
    private sealed class FakeStatusCodeReExecuteFeature : IStatusCodeReExecuteFeature
    {
        public string OriginalPathBase { get; set; } = string.Empty;
        public string OriginalPath { get; set; } = "/missing";
        public string? OriginalQueryString { get; set; }
    }

    private static ErrorModel CreateModel(int statusCode, bool withReExecuteFeature, string traceId)
    {
        var httpContext = new DefaultHttpContext
        {
            TraceIdentifier = traceId
        };
        httpContext.Response.StatusCode = statusCode;
        if (withReExecuteFeature)
        {
            httpContext.Features.Set<IStatusCodeReExecuteFeature>(new FakeStatusCodeReExecuteFeature());
        }

        return new ErrorModel
        {
            PageContext = new PageContext { HttpContext = httpContext }
        };
    }

    [Fact]
    public void OnGet_PopulatesRequestIdAndStatusCode_WhenReExecuted()
    {
        ErrorModel model = CreateModel(StatusCodes.Status404NotFound, withReExecuteFeature: true, traceId: "trace-get-404");

        model.OnGet();

        Assert.True(model.ShowRequestId);
        Assert.False(string.IsNullOrEmpty(model.RequestId));
        Assert.Equal(StatusCodes.Status404NotFound, model.ErrorStatusCode);
    }

    [Fact]
    public void OnPost_PopulatesRequestIdAndStatusCode_WhenReExecuted()
    {
        ErrorModel model = CreateModel(StatusCodes.Status400BadRequest, withReExecuteFeature: true, traceId: "trace-post-400");

        model.OnPost();

        Assert.True(model.ShowRequestId);
        Assert.False(string.IsNullOrEmpty(model.RequestId));
        Assert.Equal(StatusCodes.Status400BadRequest, model.ErrorStatusCode);
    }

    [Fact]
    public void OnPost_LeavesErrorStatusCodeNull_WhenNotReExecuted()
    {
        ErrorModel model = CreateModel(StatusCodes.Status200OK, withReExecuteFeature: false, traceId: "trace-post-direct");

        model.OnPost();

        Assert.True(model.ShowRequestId);
        Assert.False(string.IsNullOrEmpty(model.RequestId));
        Assert.Null(model.ErrorStatusCode);
    }
}
