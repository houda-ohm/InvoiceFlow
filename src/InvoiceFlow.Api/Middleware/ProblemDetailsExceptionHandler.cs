using System.Text.Json;
using InvoiceFlow.Application.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace InvoiceFlow.Api.Middleware;

public sealed class ProblemDetailsExceptionHandler(
    ILogger<ProblemDetailsExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var statusCode = StatusCodes.Status500InternalServerError;
        var title = "An unexpected error occurred";
        var detail = "Please try again later.";

        switch (exception)
        {
            case ValidationException validationException:
                statusCode = StatusCodes.Status400BadRequest;
                title = "Validation failed";
                detail = validationException.Message;
                break;

            case NotFoundException notFoundException:
                statusCode = StatusCodes.Status404NotFound;
                title = "Resource not found";
                detail = notFoundException.Message;
                break;

            case ConflictException conflictException:
                statusCode = StatusCodes.Status409Conflict;
                title = "Resource conflict";
                detail = conflictException.Message;
                break;

            case InvalidOperationException invalidOperationException:
                statusCode = StatusCodes.Status409Conflict;
                title = "Operation conflicts with invoice state";
                detail = "The requested operation conflicts with the current resource state.";
                break;

            case ArgumentException argumentException:
                statusCode = StatusCodes.Status400BadRequest;
                title = "Invalid request";
                detail = argumentException.Message;
                break;

            case DbUpdateConcurrencyException:
                statusCode = StatusCodes.Status409Conflict;
                title = "Resource conflict";
                detail = "The resource was changed by another request. Refresh and try again.";
                logger.LogWarning(exception, "Database concurrency conflict for {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path);
                break;

            case DbUpdateException dbUpdateException when IsUniqueViolation(dbUpdateException):
                statusCode = StatusCodes.Status409Conflict;
                title = "Resource conflict";
                detail = ConflictException.DuplicateUniqueValueMessage;
                logger.LogWarning(dbUpdateException, "SQL Server unique constraint violation for {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path);
                break;

            case DbUpdateException dbUpdateException when IsForeignKeyViolation(dbUpdateException):
                statusCode = StatusCodes.Status409Conflict;
                title = "Resource conflict";
                detail = "The operation conflicts with an existing relationship.";
                logger.LogWarning(dbUpdateException, "SQL Server foreign-key constraint violation for {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path);
                break;

            case DbUpdateException dbUpdateException:
                logger.LogError(dbUpdateException, "Unhandled database update exception for {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path);
                break;

            default:
                logger.LogError(exception, "Unhandled request error for {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path);
                break;
        }

        if (statusCode >= 400 && statusCode < 500
            && exception is not ValidationException
            and not NotFoundException
            and not InvalidOperationException
            and not ArgumentException
            and not DbUpdateConcurrencyException
            and not DbUpdateException)
        {
            logger.LogWarning("Request error {StatusCode} for {Method} {Path}",
                statusCode, httpContext.Request.Method, httpContext.Request.Path);
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        var json = JsonSerializer.Serialize(problem, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await httpContext.Response.WriteAsync(json, cancellationToken);

        return true;
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return GetSqlException(exception)?.Number is 2601 or 2627;
    }

    private static bool IsForeignKeyViolation(DbUpdateException exception)
    {
        return GetSqlException(exception)?.Number is 547;
    }

    private static SqlException? GetSqlException(Exception exception)
    {
        for (var current = exception.InnerException; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
            {
                return sqlException;
            }
        }

        if (exception is SqlException directSqlException)
        {
            return directSqlException;
        }

        return null;
    }
}
