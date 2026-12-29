using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoFixture;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;
using YourGamesList.Api.Controllers.Games;
using YourGamesList.Api.Model.Requests.Games;
using YourGamesList.Api.Services;
using YourGamesList.Api.Services.Games;
using YourGamesList.Api.Services.Games.Model;
using YourGamesList.Common;
using YourGamesList.Contracts.Dto;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.UnitTests.Controllers.Games;

public class GamesControllerTests
{
    private IFixture _fixture = null!;
    private ILogger<GamesController> _logger = null!;
    private IGamesService _gamesService = null!;
    private IDomainErrorMapper _domainErrorMapper = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _logger = Substitute.For<ILogger<GamesController>>();
        _gamesService = Substitute.For<IGamesService>();
        _domainErrorMapper = Substitute.For<IDomainErrorMapper>();
    }

    #region SearchGames

    [Test]
    public async Task SearchGames_Success_ReturnsGamesAndPassesTrimmedParamsAndToken()
    {
        //ARRANGE
        using var cts = new CancellationTokenSource();
        var games = _fixture.CreateMany<GameDto>().ToList();
        _gamesService.Search(Arg.Any<SearchGamesParams>(), Arg.Any<CancellationToken>())
            .Returns(CombinedResult<List<GameDto>, GamesError>.Success(games));

        //ACT
        var result = await CreateController().SearchGames(new SearchGamesRequest { Name = " witcher ", Limit = 5, Offset = 10 }, cts.Token);

        //ASSERT
        var objectResult = result as ObjectResult;
        Assert.That(objectResult, Is.Not.Null);
        Assert.That(objectResult!.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
        Assert.That(objectResult.Value, Is.EqualTo(games));
        await _gamesService.Received(1).Search(
            Arg.Is<SearchGamesParams>(p => p.Name == "witcher" && p.Limit == 5 && p.Offset == 10),
            cts.Token);
    }

    [Test]
    public async Task SearchGames_IgdbUnavailable_ReturnsServiceUnavailable()
    {
        //ARRANGE
        var error = _fixture.Create<Error>();
        _domainErrorMapper.Map(GamesError.ExternalServiceUnavailable).Returns(error);
        _gamesService.Search(Arg.Any<SearchGamesParams>(), Arg.Any<CancellationToken>())
            .Returns(CombinedResult<List<GameDto>, GamesError>.Failure(GamesError.ExternalServiceUnavailable));

        //ACT
        var result = await CreateController().SearchGames(new SearchGamesRequest { Name = "witcher" }, CancellationToken.None);

        //ASSERT
        AssertErrorResult(result, StatusCodes.Status503ServiceUnavailable, error);
    }

    #endregion

    #region GetGame

    [Test]
    public async Task GetGame_Success_ReturnsGame()
    {
        //ARRANGE
        using var cts = new CancellationTokenSource();
        var game = _fixture.Create<GameDto>();
        _gamesService.GetById(Arg.Any<GetGameParams>(), Arg.Any<CancellationToken>())
            .Returns(CombinedResult<GameDto, GamesError>.Success(game));

        //ACT
        var result = await CreateController().GetGame(new GetGameRequest { IgdbId = 1942 }, cts.Token);

        //ASSERT
        var objectResult = result as ObjectResult;
        Assert.That(objectResult, Is.Not.Null);
        Assert.That(objectResult!.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
        Assert.That(objectResult.Value, Is.EqualTo(game));
        await _gamesService.Received(1).GetById(Arg.Is<GetGameParams>(p => p.IgdbId == 1942), cts.Token);
    }

    [Test]
    public async Task GetGame_GameNotFound_ReturnsNotFound()
    {
        //ARRANGE
        var error = _fixture.Create<Error>();
        _domainErrorMapper.Map(GamesError.GameNotFound).Returns(error);
        _gamesService.GetById(Arg.Any<GetGameParams>(), Arg.Any<CancellationToken>())
            .Returns(CombinedResult<GameDto, GamesError>.Failure(GamesError.GameNotFound));

        //ACT
        var result = await CreateController().GetGame(new GetGameRequest { IgdbId = 1 }, CancellationToken.None);

        //ASSERT
        AssertErrorResult(result, StatusCodes.Status404NotFound, error);
    }

    [Test]
    public async Task GetGame_IgdbUnavailable_ReturnsServiceUnavailable()
    {
        //ARRANGE
        var error = _fixture.Create<Error>();
        _domainErrorMapper.Map(GamesError.ExternalServiceUnavailable).Returns(error);
        _gamesService.GetById(Arg.Any<GetGameParams>(), Arg.Any<CancellationToken>())
            .Returns(CombinedResult<GameDto, GamesError>.Failure(GamesError.ExternalServiceUnavailable));

        //ACT
        var result = await CreateController().GetGame(new GetGameRequest { IgdbId = 1 }, CancellationToken.None);

        //ASSERT
        AssertErrorResult(result, StatusCodes.Status503ServiceUnavailable, error);
    }

    [Test]
    public async Task GetGame_UnknownError_ReturnsInternalServerError()
    {
        //ARRANGE
        _gamesService.GetById(Arg.Any<GetGameParams>(), Arg.Any<CancellationToken>())
            .Returns(CombinedResult<GameDto, GamesError>.Failure((GamesError) 999));

        //ACT
        var result = await CreateController().GetGame(new GetGameRequest { IgdbId = 1 }, CancellationToken.None);

        //ASSERT
        var objectResult = result as ObjectResult;
        Assert.That(objectResult, Is.Not.Null);
        Assert.That(objectResult!.StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
    }

    #endregion

    private GamesController CreateController() => new(_logger, _gamesService, _domainErrorMapper);

    private static void AssertErrorResult(IActionResult result, int expectedStatusCode, Error expectedError)
    {
        var objectResult = result as ObjectResult;
        Assert.That(objectResult, Is.Not.Null);
        Assert.That(objectResult!.StatusCode, Is.EqualTo(expectedStatusCode));
        var errorResponse = objectResult.Value as ErrorResponse;
        Assert.That(errorResponse, Is.Not.Null);
        Assert.That(errorResponse!.Errors, Is.EqualTo(new[] { expectedError }));
    }
}
