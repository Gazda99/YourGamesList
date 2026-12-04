using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using YourGamesList.Api.Services.Auth;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.Middlewares;

/// <summary>
/// Converts unhandled exceptions into HTTP responses. Must be registered right after <see cref="CorrelationIdMiddleware"/>,
/// so it also covers authentication (which hits the database via the security stamp check) and every middleware after it.
/// </summary>
public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogInformation(exception, "Unauthorized access exception during executing {RequestPath}", context.Request.Path.Value);
            if (context.Response.HasStarted)
            {
                LogResponseAlreadyStarted(context);
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client disconnected (request cancellation token is passed down e.g. to IGDB calls). Nobody is listening, so no body is written.
            _logger.LogInformation("Request {RequestPath} was cancelled by the client.", context.Request.Path.Value);
        }
        catch (Exception exception)
        {
            // The UserInformationLoggingMiddleware scope is already disposed here, so the user id is logged explicitly.
            _logger.LogError(exception, "Unhandled exception during executing {RequestPath} for user {UserId}", context.Request.Path.Value, GetUserId(context));
            if (context.Response.HasStarted)
            {
                LogResponseAlreadyStarted(context);
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new ErrorResponse
            {
                Errors =
                [
                    new Error
                    {
                        Code = ErrorCodes.General.InternalServerError,
                        Description = "An unexpected error occurred."
                    }
                ]
            });
        }
    }

    private void LogResponseAlreadyStarted(HttpContext context)
    {
        _logger.LogError("Response for {RequestPath} has already started; cannot write an error response.", context.Request.Path.Value);
    }

    private static string GetUserId(HttpContext context)
    {
        var userId = context.User.FindFirst(JwtCustomClaimNames.UserId)?.Value;
        return !string.IsNullOrEmpty(userId) ? userId : "N/A";
    }
}
