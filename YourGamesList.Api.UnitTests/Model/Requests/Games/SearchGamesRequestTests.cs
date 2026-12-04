using FluentValidation.TestHelper;
using Microsoft.Extensions.Options;
using NSubstitute;
using YourGamesList.Api.Model.Requests.Games;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Api.Services.Games.Model;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.UnitTests.Model.Requests.Games;

public class SearchGamesRequestTests
{
    private IOptions<RequestValidatorOptions> _options = null!;

    [SetUp]
    public void Setup()
    {
        _options = Substitute.For<IOptions<RequestValidatorOptions>>();
        _options.Value.Returns(new RequestValidatorOptions
        {
            Games = new GamesValidatorOptions
            {
                MinimumSearchTermLength = 2,
                MaximumSearchTermLength = 10,
                MaximumSearchLimit = 50
            }
        });
    }

    [Test]
    public void Validate_ValidRequest_IsValid()
    {
        //ARRANGE
        var request = new SearchGamesRequest { Name = "witcher", Limit = 50, Offset = 0 };

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void Validate_OnlyName_UsesDefaultLimitAndOffset()
    {
        //ARRANGE
        var request = new SearchGamesRequest { Name = "witcher" };

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.True);
        Assert.That(request.Limit, Is.EqualTo(SearchGamesRequest.DefaultLimit));
        Assert.That(request.Offset, Is.Zero);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(" a ")]
    [TestCase("12345678901")]
    public void Validate_InvalidName_ReturnsInvalidSearchTerm(string? name)
    {
        //ARRANGE
        var request = new SearchGamesRequest { Name = name };

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.False);
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorCode(ErrorCodes.Games.InvalidSearchTerm);
    }

    [Test]
    public void Validate_NameWithSurroundingWhitespaceWithinLimits_IsValid()
    {
        //ARRANGE
        // Length is checked after trimming, so the padding does not count towards the maximum.
        var request = new SearchGamesRequest { Name = "   1234567890   " };

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.True);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(51)]
    public void Validate_InvalidLimit_ReturnsInvalidSearchLimit(int limit)
    {
        //ARRANGE
        var request = new SearchGamesRequest { Name = "witcher", Limit = limit };

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.False);
        result.ShouldHaveValidationErrorFor(x => x.Limit)
            .WithErrorCode(ErrorCodes.Games.InvalidSearchLimit);
    }

    [Test]
    public void Validate_NegativeOffset_ReturnsInvalidSearchOffset()
    {
        //ARRANGE
        var request = new SearchGamesRequest { Name = "witcher", Offset = -1 };

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.False);
        result.ShouldHaveValidationErrorFor(x => x.Offset)
            .WithErrorCode(ErrorCodes.Games.InvalidSearchOffset);
    }

    [Test]
    public void ToParams_TrimsNameAndCopiesPaging()
    {
        //ARRANGE
        var request = new SearchGamesRequest { Name = "  witcher  ", Limit = 5, Offset = 15 };

        //ACT
        var parameters = request.ToParams();

        //ASSERT
        Assert.That(parameters.Name, Is.EqualTo("witcher"));
        Assert.That(parameters.Limit, Is.EqualTo(5));
        Assert.That(parameters.Offset, Is.EqualTo(15));
    }

    private SearchGamesRequestValidator CreateValidator() => new(_options);
}
