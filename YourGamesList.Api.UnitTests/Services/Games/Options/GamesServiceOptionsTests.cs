using System;
using FluentValidation.TestHelper;
using YourGamesList.Api.Services.Games.Options;

namespace YourGamesList.Api.UnitTests.Services.Games.Options;

public class GamesServiceOptionsTests
{
    [Test]
    public void Validate_DefaultOptions_ReturnsTrue()
    {
        //ACT
        var res = new GamesServiceOptionsValidator().TestValidate(new GamesServiceOptions());

        //ASSERT
        Assert.That(res.IsValid, Is.True);
    }

    [TestCase("00:01:00")]
    [TestCase("1.00:00:00")]
    [TestCase("30.00:00:00")]
    public void Validate_CacheDurationWithinBounds_ReturnsTrue(string cacheDuration)
    {
        //ARRANGE
        var options = new GamesServiceOptions { CacheDuration = TimeSpan.Parse(cacheDuration) };

        //ACT
        var res = new GamesServiceOptionsValidator().TestValidate(options);

        //ASSERT
        Assert.That(res.IsValid, Is.True);
    }

    [TestCase("00:00:00")]
    [TestCase("00:00:59")]
    [TestCase("30.00:00:01")]
    [TestCase("-00:10:00")]
    public void Validate_CacheDurationOutOfBounds_ReturnsFalse(string cacheDuration)
    {
        //ARRANGE
        var options = new GamesServiceOptions { CacheDuration = TimeSpan.Parse(cacheDuration) };

        //ACT
        var res = new GamesServiceOptionsValidator().TestValidate(options);

        //ASSERT
        Assert.That(res.IsValid, Is.False);
        res.ShouldHaveValidationErrorFor(x => x.CacheDuration);
    }
}
