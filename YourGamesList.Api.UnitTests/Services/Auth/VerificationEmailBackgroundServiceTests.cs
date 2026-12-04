using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using YourGamesList.Api.Services.Auth;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Database;
using YourGamesList.Database.Entity;
using YourGamesList.TestsUtils;

namespace YourGamesList.Api.UnitTests.Services.Auth;

public class VerificationEmailBackgroundServiceTests
{
    private const string Email = "user@example.com";
    private const string Username = "User";
    private const string RawToken = "raw_token";

    private ILogger<VerificationEmailBackgroundService> _logger;
    private IVerificationEmailSender _sender;
    private VerificationEmailQueue _queue;
    private ServiceProvider _serviceProvider;

    [SetUp]
    public void Setup()
    {
        _logger = Substitute.For<ILogger<VerificationEmailBackgroundService>>();
        _sender = Substitute.For<IVerificationEmailSender>();
        _queue = new VerificationEmailQueue();

        var databaseName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddScoped(_ => _sender);
        services.AddDbContext<YourGamesListDbContext>(o => o.UseInMemoryDatabase(databaseName));
        _serviceProvider = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _serviceProvider.DisposeAsync();
    }

    [Test]
    public async Task ProcessMessage_SendSucceedsOnFirstAttempt_SendsOnceAndKeepsUser()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Pending);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(true);
        var service = CreateService();

        //ACT
        await service.ProcessMessage(CreateMessage(userId), CancellationToken.None);

        //ASSERT
        await _sender.Received(1).SendVerificationEmail(Email, Username, RawToken);
        Assert.That(await UserExists(userId), Is.True);
        _logger.ReceivedLog(LogLevel.Information, $"Verification email for user {userId} sent on attempt 1.");
    }

    [Test]
    public async Task ProcessMessage_SendFailsThenSucceeds_RetriesAndKeepsUser()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Pending);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(false, true);
        var service = CreateService();

        //ACT
        await service.ProcessMessage(CreateMessage(userId), CancellationToken.None);

        //ASSERT
        await _sender.Received(2).SendVerificationEmail(Email, Username, RawToken);
        Assert.That(await UserExists(userId), Is.True);
        _logger.ReceivedLog(LogLevel.Information, $"Verification email for user {userId} sent on attempt 2.");
    }

    [Test]
    public async Task ProcessMessage_AllAttemptsFail_RemovesPendingUser()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Pending);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(false);
        var service = CreateService();

        //ACT
        await service.ProcessMessage(CreateMessage(userId), CancellationToken.None);

        //ASSERT
        await _sender.Received(3).SendVerificationEmail(Email, Username, RawToken);
        Assert.That(await UserExists(userId), Is.False);
        _logger.ReceivedLog(LogLevel.Error, $"Verification email for user {userId} was not sent after 3 attempts.");
        _logger.ReceivedLog(LogLevel.Information, $"Removed pending user {userId} after failed verification email.");
    }

    [Test]
    public async Task ProcessMessage_AllAttemptsFailButUserIsActive_KeepsUser()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Active);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(false);
        var service = CreateService();

        //ACT
        await service.ProcessMessage(CreateMessage(userId), CancellationToken.None);

        //ASSERT
        Assert.That(await UserExists(userId), Is.True);
        _logger.ReceivedLog(LogLevel.Information, $"Pending user {userId} not found. Nothing to remove after failed verification email.");
    }

    [Test]
    public async Task ProcessMessage_SenderThrows_TreatedAsFailedAttempt()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Pending);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(
            _ => throw new InvalidOperationException("boom"),
            _ => Task.FromResult(true));
        var service = CreateService();

        //ACT
        await service.ProcessMessage(CreateMessage(userId), CancellationToken.None);

        //ASSERT
        await _sender.Received(2).SendVerificationEmail(Email, Username, RawToken);
        Assert.That(await UserExists(userId), Is.True);
        _logger.ReceivedLog(LogLevel.Error, $"Verification email for user {userId} failed on attempt 1 with an exception.", ex => ex is InvalidOperationException);
    }

    [Test]
    public async Task ProcessMessage_CancelledWhileWaitingToRetry_ThrowsAndKeepsUser()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Pending);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(false);
        var service = CreateService(retryDelay: TimeSpan.FromMinutes(10));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        //ACT & ASSERT
        Assert.That(async () => await service.ProcessMessage(CreateMessage(userId), cts.Token), Throws.InstanceOf<OperationCanceledException>());
        await _sender.Received(1).SendVerificationEmail(Email, Username, RawToken);
        Assert.That(await UserExists(userId), Is.True);
        _logger.ReceivedLog(LogLevel.Warning, $"Stopping before verification email for user {userId} was sent.");
    }

    [Test]
    public async Task ProcessMessage_RetryCountZeroAndSendFails_AttemptsOnceAndRemovesPendingUser()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Pending);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(false);
        var service = CreateService(retryCount: 0);

        //ACT
        await service.ProcessMessage(CreateMessage(userId), CancellationToken.None);

        //ASSERT
        await _sender.Received(1).SendVerificationEmail(Email, Username, RawToken);
        Assert.That(await UserExists(userId), Is.False);
        _logger.ReceivedLog(LogLevel.Error, $"Verification email for user {userId} was not sent after 1 attempts.");
    }

    [Test]
    public async Task ExecuteAsync_MessageQueued_SendsItInBackground()
    {
        //ARRANGE
        var userId = await AddUser(UserStatus.Pending);
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.SendVerificationEmail(Email, Username, RawToken).Returns(_ =>
        {
            sent.TrySetResult();
            return Task.FromResult(true);
        });
        var service = CreateService();

        //ACT
        await service.StartAsync(CancellationToken.None);
        _queue.TryEnqueue(CreateMessage(userId));
        await sent.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await service.StopAsync(CancellationToken.None);

        //ASSERT
        await _sender.Received(1).SendVerificationEmail(Email, Username, RawToken);
        _logger.ReceivedLog(LogLevel.Information, "Verification email sender is stopping.");
    }

    private VerificationEmailBackgroundService CreateService(int retryCount = 2, TimeSpan? retryDelay = null)
    {
        var options = new VerificationEmailSenderOptions
        {
            YglUrl = "https://yourgameslist.com/confirm-email",
            Address = "noreply@yourgameslist.com",
            Username = "smtp_user",
            Password = "smtp_pass",
            SmtpHost = "smtp.yourgameslist.com",
            SmtpPort = 465,
            RetryCount = retryCount,
            RetryDelay = retryDelay ?? TimeSpan.Zero
        };

        return new VerificationEmailBackgroundService(
            _logger,
            _queue,
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            Microsoft.Extensions.Options.Options.Create(options));
    }

    private static VerificationEmailMessage CreateMessage(Guid userId) => new(userId, Email, Username, RawToken);

    private async Task<Guid> AddUser(UserStatus status)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<YourGamesListDbContext>();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = Username,
            NormalizedUsername = Username.ToLowerInvariant(),
            Email = Email,
            PasswordHash = "hashed_password",
            SecurityStamp = "stamp",
            CreatedAt = DateTimeOffset.UtcNow,
            DateOfBirth = new DateOnly(2000, 1, 1),
            UserStatus = status
        };
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    private async Task<bool> UserExists(Guid userId)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<YourGamesListDbContext>();
        return await dbContext.Users.AnyAsync(u => u.Id == userId);
    }
}
