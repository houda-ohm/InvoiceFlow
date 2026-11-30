using System.Text.Json;
using InvoiceFlow.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace InvoiceFlow.ApiTests;

public sealed class ProblemDetailsExceptionHandlerTests
{
    [Fact]
    public async Task ConcurrencyExceptionReturnsSafeConflict()
    {
        var exception = new DbUpdateConcurrencyException("INTERNAL SQL CONFLICT DETAIL");

        var problem = await HandleAsync(exception);

        Assert.Equal(StatusCodes.Status409Conflict,
            problem.GetProperty("status").GetInt32());
        Assert.Equal("Resource conflict",
            problem.GetProperty("title").GetString());
        Assert.DoesNotContain("INTERNAL",
            problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UnknownDbUpdateExceptionReturnsSafeServerError()
    {
        var exception = new DbUpdateException(
            "server=secret;password=secret",
            new InvalidOperationException("SQL STATEMENT SECRET"));

        var problem = await HandleAsync(exception);

        Assert.Equal(StatusCodes.Status500InternalServerError,
            problem.GetProperty("status").GetInt32());
        Assert.Equal("An unexpected error occurred",
            problem.GetProperty("title").GetString());
        Assert.Equal("Please try again later.",
            problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("secret",
            problem.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnexpectedExceptionDoesNotExposeInternalDetails()
    {
        var problem = await HandleAsync(new Exception("INTERNAL IMPLEMENTATION DETAIL"));

        Assert.Equal(StatusCodes.Status500InternalServerError,
            problem.GetProperty("status").GetInt32());
        Assert.DoesNotContain("INTERNAL IMPLEMENTATION DETAIL",
            problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task BusinessConflictDoesNotExposeExceptionMessage()
    {
        var problem = await HandleAsync(new InvalidOperationException("INTERNAL IMPLEMENTATION DETAIL"));

        Assert.Equal(StatusCodes.Status409Conflict,
            problem.GetProperty("status").GetInt32());
        Assert.DoesNotContain("INTERNAL IMPLEMENTATION DETAIL",
            problem.GetProperty("detail").GetString());
    }

    private static async Task<JsonElement> HandleAsync(Exception exception)
    {
        var handler = new ProblemDetailsExceptionHandler(
            NullLogger<ProblemDetailsExceptionHandler>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/test";

        await handler.TryHandleAsync(context, exception, CancellationToken.None);

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        return document.RootElement.Clone();
    }
}
