using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Database;
using YourGamesList.Database.Entity;

namespace YourGamesList.Api.Services.Auth;

/// <summary>
/// Sends queued verification emails outside the registration request, retrying failed sends.
/// When every attempt fails, the still-pending user is removed so the username and email can be registered again.
/// </summary>
public class VerificationEmailBackgroundService : BackgroundService
{
    private readonly ILogger<VerificationEmailBackgroundService> _logger;
    private readonly IVerificationEmailQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly IOptions<VerificationEmailSenderOptions> _options;

    public VerificationEmailBackgroundService(
        ILogger<VerificationEmailBackgroundService> logger,
        IVerificationEmailQueue queue,
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        IOptions<VerificationEmailSenderOptions> options
    )
    {
        _logger = logger;
        _queue = queue;
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _options = options;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                await ProcessMessage(message, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Verification email sender is stopping.");
        }
    }

    internal async Task ProcessMessage(VerificationEmailMessage message, CancellationToken cancellationToken)
    {
        var maxAttempts = _options.Value.RetryCount + 1;
        var retryDelay = _options.Value.RetryDelay;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            if (await TrySend(message, attempt))
            {
                _logger.LogInformation("Verification email for user {UserId} sent on attempt {Attempt}.", message.UserId, attempt);
                return;
            }

            if (attempt < maxAttempts)
            {
                try
                {
                    await Task.Delay(retryDelay, _timeProvider, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // The user stays Pending with ExpiryAt, so it becomes replaceable by Register once expired.
                    _logger.LogWarning("Stopping before verification email for user {UserId} was sent.", message.UserId);
                    throw;
                }
            }
        }

        _logger.LogError("Verification email for user {UserId} was not sent after {Attempts} attempts.", message.UserId, maxAttempts);
        await RemovePendingUser(message.UserId);
    }

    private async Task<bool> TrySend(VerificationEmailMessage message, int attempt)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<IVerificationEmailSender>();
            return await sender.SendVerificationEmail(message.Email, message.Username, message.RawToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Verification email for user {UserId} failed on attempt {Attempt} with an exception.", message.UserId, attempt);
            return false;
        }
    }

    private async Task RemovePendingUser(Guid userId)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<YourGamesListDbContext>();

            // Only a still-pending user is removed; an Active user has already confirmed the email.
            var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId && u.UserStatus == UserStatus.Pending);
            if (user == null)
            {
                _logger.LogInformation("Pending user {UserId} not found. Nothing to remove after failed verification email.", userId);
                return;
            }

            // Db cascades remove the email verification and default lists.
            dbContext.Users.Remove(user);
            await dbContext.SaveChangesAsync();
            _logger.LogInformation("Removed pending user {UserId} after failed verification email.", userId);
        }
        catch (Exception ex)
        {
            // User stays Pending with ExpiryAt, so it becomes replaceable by Register once expired.
            _logger.LogError(ex, "Failed to remove pending user {UserId} after failed verification email.", userId);
        }
    }
}
