using System;
using System.Threading.Channels;

namespace YourGamesList.Api.Services.Auth;

/// <summary>
/// A verification email waiting to be sent by <see cref="VerificationEmailBackgroundService"/>.
/// </summary>
public sealed record VerificationEmailMessage(Guid UserId, string Email, string Username, string RawToken);

public interface IVerificationEmailQueue
{
    bool TryEnqueue(VerificationEmailMessage message);
    ChannelReader<VerificationEmailMessage> Reader { get; }
}

public class VerificationEmailQueue : IVerificationEmailQueue
{
    public const int Capacity = 1000;

    private readonly Channel<VerificationEmailMessage> _channel = Channel.CreateBounded<VerificationEmailMessage>(
        new BoundedChannelOptions(Capacity)
        {
            // With Wait, TryWrite returns false when full instead of silently dropping a message.
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });

    public ChannelReader<VerificationEmailMessage> Reader => _channel.Reader;

    public bool TryEnqueue(VerificationEmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return _channel.Writer.TryWrite(message);
    }
}
