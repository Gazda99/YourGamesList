using FluentValidation.TestHelper;
using YourGamesList.Api.Model.Requests.Games;
using YourGamesList.Api.Services.Games.Model;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.UnitTests.Model.Requests.Games;

public class GetGameRequestTests
{
    [Test]
    public void Validate_PositiveIgdbId_IsValid()
    {
        //ACT
        var result = new GetGameRequestValidator().TestValidate(new GetGameRequest { IgdbId = 1942 });

        //ASSERT
        Assert.That(result.IsValid, Is.True);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Validate_NonPositiveIgdbId_ReturnsInvalidIgdbId(long igdbId)
    {
        //ACT
        var result = new GetGameRequestValidator().TestValidate(new GetGameRequest { IgdbId = igdbId });

        //ASSERT
        Assert.That(result.IsValid, Is.False);
        result.ShouldHaveValidationErrorFor(x => x.IgdbId)
            .WithErrorCode(ErrorCodes.Games.InvalidIgdbId);
    }

    [Test]
    public void ToParams_CopiesIgdbId()
    {
        //ACT
        var parameters = new GetGameRequest { IgdbId = 1942 }.ToParams();

        //ASSERT
        Assert.That(parameters.IgdbId, Is.EqualTo(1942));
    }
}
