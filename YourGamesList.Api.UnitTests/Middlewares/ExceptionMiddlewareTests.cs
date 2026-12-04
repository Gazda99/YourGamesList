using System;
using System.IO;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AutoFixture;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using NSubstitute;
using YourGamesList.Api.Middlewares;
using YourGamesList.Api.Services.Auth;
using YourGamesList.Contracts.Responses;
using YourGamesList.TestsUtils;

namespace YourGamesList.Api.UnitTests.Middlewares;

public class ExceptionMiddlewareTests
{
    private IFixture _fixture;
    private ILogger<ExceptionMiddleware> _logger;

    [SetUp]
    public void Setup()
    {
        _fixture = new Fixture();
        _logger = Substitute.For<ILogger<ExceptionMiddleware>>();
    }

    [Test]
    public async Task Invoke_OnException_Returns500WithErrorResponse()
    {
        //ARRANGE
        var ex = _fixture.Create<Exception>();
        RequestDelegate next = _ => throw ex;

        var exceptionMiddleware = new ExceptionMiddleware(next, _logger);
        var context = CreateContext();

        //ACT
        await exceptionMiddleware.Invoke(context);

        //ASSERT
        Assert.That(context.Response.StatusCode, Is.EqualTo((int) HttpStatusCode.InternalServerError));
        var body = await ReadBody<ErrorResponse>(context);
        Assert.That(body, Is.Not.Null);
        Assert.That(body!.Errors, Has.Exactly(1).Matches<Error>(e => e.Code == ErrorCodes.General.InternalServerError));
        _logger.ReceivedLog(LogLevel.Error, $"Unhandled exception during executing {context.Request.Path.Value} for user N/A", e => e == ex);
    }

    [Test]
    public async Task Invoke_OnExceptionForAuthenticatedUser_LogsUserId()
    {
        //ARRANGE
        var userId = Guid.NewGuid().ToString();
        RequestDelegate next = _ => throw new InvalidOperationException();

        var exceptionMiddleware = new ExceptionMiddleware(next, _logger);
        var context = CreateContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(JwtCustomClaimNames.UserId, userId)], "Bearer"));

        //ACT
        await exceptionMiddleware.Invoke(context);

        //ASSERT
        _logger.ReceivedLog(LogLevel.Error, $"Unhandled exception during executing {context.Request.Path.Value} for user {userId}");
    }

    [Test]
    public async Task Invoke_OnUnauthorizedAccessException_Returns401WithEmptyBody()
    {
        //ARRANGE
        var ex = _fixture.Create<UnauthorizedAccessException>();
        RequestDelegate next = _ => throw ex;

        var exceptionMiddleware = new ExceptionMiddleware(next, _logger);
        var context = CreateContext();

        //ACT
        await exceptionMiddleware.Invoke(context);

        //ASSERT
        Assert.That(context.Response.StatusCode, Is.EqualTo((int) HttpStatusCode.Unauthorized));
        Assert.That(context.Response.Body.Length, Is.EqualTo(0));
        _logger.ReceivedLog(LogLevel.Information, $"Unauthorized access exception during executing {context.Request.Path.Value}");
    }

    [Test]
    public async Task Invoke_OnExceptionAfterResponseStarted_RethrowsAndKeepsStatus()
    {
        //ARRANGE
        var ex = new InvalidOperationException("boom");
        RequestDelegate next = _ => throw ex;

        var exceptionMiddleware = new ExceptionMiddleware(next, _logger);
        var context = CreateContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature { StatusCode = StatusCodes.Status200OK });

        //ACT & ASSERT
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => exceptionMiddleware.Invoke(context));
        Assert.That(thrown, Is.SameAs(ex));
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
        _logger.ReceivedLog(LogLevel.Error, $"Response for {context.Request.Path.Value} has already started; cannot write an error response.");
    }

    [Test]
    public async Task Invoke_OnUnauthorizedAccessExceptionAfterResponseStarted_Rethrows()
    {
        //ARRANGE
        RequestDelegate next = _ => throw new UnauthorizedAccessException();

        var exceptionMiddleware = new ExceptionMiddleware(next, _logger);
        var context = CreateContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature { StatusCode = StatusCodes.Status200OK });

        //ACT & ASSERT
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => exceptionMiddleware.Invoke(context));
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
    }

    [Test]
    public async Task Invoke_OnOperationCanceledAfterClientDisconnected_LogsInformationAndWritesNoBody()
    {
        //ARRANGE
        using var cts = new CancellationTokenSource();
        RequestDelegate next = _ =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        };

        var exceptionMiddleware = new ExceptionMiddleware(next, _logger);
        var context = CreateContext();
        context.RequestAborted = cts.Token;

        //ACT
        await exceptionMiddleware.Invoke(context);

        //ASSERT
        Assert.That(context.Response.Body.Length, Is.EqualTo(0));
        Assert.That(context.Response.StatusCode, Is.Not.EqualTo((int) HttpStatusCode.InternalServerError));
        _logger.ReceivedLog(LogLevel.Information, $"Request {context.Request.Path.Value} was cancelled by the client.");
        _logger.DidNotReceive().Log(LogLevel.Error, Arg.Any<EventId>(), Arg.Any<object>(), Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Test]
    public async Task Invoke_OnOperationCanceledWithoutClientDisconnect_Returns500()
    {
        //ARRANGE
        // E.g. an internal timeout: the client is still waiting, so it must get an error response.
        RequestDelegate next = _ => throw new OperationCanceledException();

        var exceptionMiddleware = new ExceptionMiddleware(next, _logger);
        var context = CreateContext();

        //ACT
        await exceptionMiddleware.Invoke(context);

        //ASSERT
        Assert.That(context.Response.StatusCode, Is.EqualTo((int) HttpStatusCode.InternalServerError));
        _logger.ReceivedLog(LogLevel.Error, $"Unhandled exception during executing {context.Request.Path.Value} for user N/A",
            e => e is OperationCanceledException);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/lists/self";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<T?> ReadBody<T>(HttpContext context)
    {
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        return await JsonSerializer.DeserializeAsync<T>(context.Response.Body);
    }

    private sealed class StartedResponseFeature : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }
}
