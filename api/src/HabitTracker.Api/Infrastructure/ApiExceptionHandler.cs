using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Infrastructure;

/// <summary>
/// Last line of defence: turns exceptions that escape an endpoint into a
/// problem+json body (see <see cref="ApiProblem"/>) with a sensible status code,
/// so clients never see a raw 500 for something that was really their input.
/// </summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        var (status, message) = Classify(ex);

        if (status >= 500)
            logger.LogError(ex, "Unhandled exception for {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
        else
            logger.LogInformation("Request {Method} {Path} rejected with {Status}: {Reason}",
                ctx.Request.Method, ctx.Request.Path, status, ex.Message);

        if (ctx.Response.HasStarted)
            return false;

        await ApiProblem.Create(status, message).ExecuteAsync(ctx);
        return true;
    }

    private static (int Status, string Message) Classify(Exception ex) => ex switch
    {
        // Malformed JSON, wrong content type, missing body, bad route values, etc.
        BadHttpRequestException bad => (bad.StatusCode, "The request body or parameters are invalid."),

        // Two writes raced past our "already exists?" checks, or a client sent
        // data that breaks a DB rule we didn't pre-validate.
        DbUpdateException db when DbErrors.IsDuplicateKey(db) =>
            (StatusCodes.Status409Conflict, "That record already exists."),
        DbUpdateException db when DbErrors.IsForeignKeyViolation(db) =>
            (StatusCodes.Status400BadRequest, "The request refers to something that doesn't exist."),
        DbUpdateException db when DbErrors.IsValueTooLong(db) =>
            (StatusCodes.Status400BadRequest, "A value is too long."),

        DbUpdateConcurrencyException =>
            (StatusCodes.Status409Conflict, "The data was changed by another request. Reload and try again."),

        OperationCanceledException =>
            (499, "Request was cancelled."),

        _ => (StatusCodes.Status500InternalServerError, "Something went wrong on our side."),
    };
}

/// <summary>
/// Every error the API returns has this shape (RFC 7807 problem details):
/// <c>{ "status": 400, "title": "...", "error": "...", "errors": { "field": ["..."] } }</c>.
/// <c>error</c> repeats <c>title</c> so clients written against the old
/// <c>{ "error": "..." }</c> body keep working. <c>errors</c> appears only for
/// field-level validation failures.
/// </summary>
public static class ApiProblem
{
    public static IResult Create(int status, string message, IDictionary<string, string[]>? errors = null)
    {
        var extensions = new Dictionary<string, object?> { ["error"] = message };
        return errors is { Count: > 0 }
            ? Results.ValidationProblem(errors, title: message, statusCode: status, extensions: extensions)
            : Results.Problem(title: message, statusCode: status, extensions: extensions);
    }

    public static IResult BadRequest(string message, IDictionary<string, string[]>? errors = null) =>
        Create(StatusCodes.Status400BadRequest, message, errors);

    public static IResult NotFound(string message) => Create(StatusCodes.Status404NotFound, message);

    public static IResult Conflict(string message) => Create(StatusCodes.Status409Conflict, message);
}
