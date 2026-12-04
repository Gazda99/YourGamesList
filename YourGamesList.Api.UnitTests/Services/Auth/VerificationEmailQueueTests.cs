using System;
using YourGamesList.Api.Services.Auth;

namespace YourGamesList.Api.UnitTests.Services.Auth;

public class VerificationEmailQueueTests
{
    [Test]
    public void TryEnqueue_QueueHasSpace_ReturnsTrueAndMessageIsReadable()
    {
        //ARRANGE
        var queue = new VerificationEmailQueue();
        var message = new VerificationEmailMessage(Guid.NewGuid(), "user@example.com", "User", "raw_token");

        //ACT
        var res = queue.TryEnqueue(message);

        //ASSERT
        Assert.That(res, Is.True);
        Assert.That(queue.Reader.TryRead(out var read), Is.True);
        Assert.That(read, Is.EqualTo(message));
    }

    [Test]
    public void TryEnqueue_QueueFull_ReturnsFalse()
    {
        //ARRANGE
        var queue = new VerificationEmailQueue();
        for (var i = 0; i < VerificationEmailQueue.Capacity; i++)
        {
            Assert.That(queue.TryEnqueue(new VerificationEmailMessage(Guid.NewGuid(), "user@example.com", "User", $"token_{i}")), Is.True);
        }

        //ACT
        var res = queue.TryEnqueue(new VerificationEmailMessage(Guid.NewGuid(), "user@example.com", "User", "overflow"));

        //ASSERT
        Assert.That(res, Is.False);
    }

    [Test]
    public void TryEnqueue_NullMessage_Throws()
    {
        //ARRANGE
        var queue = new VerificationEmailQueue();

        //ACT & ASSERT
        Assert.Throws<ArgumentNullException>(() => queue.TryEnqueue(null!));
    }
}
