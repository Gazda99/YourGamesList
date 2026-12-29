using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoFixture;
using Microsoft.Extensions.Logging;
using NSubstitute;
using YourGamesList.Api.Services.Igdb;
using YourGamesList.Api.Services.Igdb.Model;
using YourGamesList.Common;
using YourGamesList.TestsUtils;

namespace YourGamesList.Api.UnitTests.Services.Igdb;

public class IgdbGamesServiceTests
{
    private const string RequestGameFields = """
                                             cover.id,
                                             cover.image_id,
                                             cover.image_type.name,
                                             cover.url,
                                             first_release_date,
                                             game_engines.name,
                                             game_type.type,
                                             genres.name,
                                             id,
                                             involved_companies.company.name,
                                             involved_companies.developer,
                                             involved_companies.publisher,
                                             name,
                                             release_dates.date,
                                             release_dates.platform.name,
                                             storyline,
                                             summary,
                                             themes.name;
                                             """;

    private IFixture _fixture;
    private ILogger<IgdbGamesService> _logger;
    private IIgdbService _igdbService;

    [SetUp]
    public void Setup()
    {
        _fixture = new Fixture();
        _logger = Substitute.For<ILogger<IgdbGamesService>>();
        _igdbService = Substitute.For<IIgdbService>();
    }

    [Test]
    public async Task SearchGames_SuccessfulScenario_SendsRelevanceSearchQueryAndReturnsGames()
    {
        //ARRANGE
        var games = _fixture.CreateMany<IgdbGame>().ToArray();
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success(games));
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        var res = await igdbGameService.SearchGames("witcher", 10, 20);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value, Is.EqualTo(games));
        _logger.ReceivedLog(LogLevel.Information, "Searching IGDB games for term witcher (limit 10, offset 20).");
        await _igdbService.Received(1).CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x =>
            x.Contains(RequestGameFields)
            && x.Contains("search \"witcher\";")
            && x.Contains("limit 10;")
            && x.Contains("offset 20;")
            && !x.Contains("sort")
        ), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SearchGames_TermWithQuotes_CannotBreakOutOfSearchLiteral()
    {
        //ARRANGE
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([]));
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        await igdbGameService.SearchGames("x\"; where id = 1; fields *; \\", 10, 0);

        //ASSERT
        await _igdbService.Received(1).CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x =>
            x.Contains("search \"x; where id = 1; fields *; \";")
        ), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SearchGames_IgdbFails_ReturnsFailure()
    {
        //ARRANGE
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Failure());
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        var res = await igdbGameService.SearchGames("witcher", 10, 0);

        //ASSERT
        Assert.That(res.IsFailure, Is.True);
    }

    [Test]
    public async Task SearchGames_PassesCancellationToken()
    {
        //ARRANGE
        using var cts = new CancellationTokenSource();
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([]));
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        await igdbGameService.SearchGames("witcher", 10, 0, cts.Token);

        //ASSERT
        await _igdbService.Received(1).CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), cts.Token);
    }

    [Test]
    public async Task GetGamesByIds_SuccessfulScenario_SendsIdsWithExplicitLimitAndReturnsGames()
    {
        //ARRANGE
        var gameIds = _fixture.CreateMany<long>(3).ToArray();
        var ids = string.Join(",", gameIds);
        var games = _fixture.CreateMany<IgdbGame>().ToArray();
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success(games));
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        var res = await igdbGameService.GetGamesByIds(gameIds);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value, Is.EqualTo(games));
        _logger.ReceivedLog(LogLevel.Information, $"Getting 3 IGDB games by ids: [{ids}]");
        // Without an explicit limit IGDB returns only 10 records.
        await _igdbService.Received(1).CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x =>
            x.Contains(RequestGameFields)
            && x.Contains($"id = ({ids})")
            && x.Contains("limit 3;")
        ), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetGamesByIds_DuplicateIds_RequestsEachIdOnce()
    {
        //ARRANGE
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([]));
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        await igdbGameService.GetGamesByIds([1, 2, 1, 2]);

        //ASSERT
        await _igdbService.Received(1).CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x =>
            x.Contains("id = (1,2)") && x.Contains("limit 2;")
        ), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetGamesByIds_NoIds_DoesNotCallIgdb()
    {
        //ARRANGE
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        var res = await igdbGameService.GetGamesByIds([]);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value, Is.Empty);
        await _igdbService.DidNotReceiveWithAnyArgs().CallIgdb<IgdbGame[]>(default!, default!, default);
    }

    [Test]
    public async Task GetGamesByIds_MoreIdsThanIgdbLimit_SplitsIntoChunksAndConcatenatesResults()
    {
        //ARRANGE
        var gameIds = Enumerable.Range(1, IgdbGamesService.MaxIdsPerRequest + 1).Select(i => (long) i).ToArray();
        var firstChunkGame = new IgdbGame { Id = 1 };
        var secondChunkGame = new IgdbGame { Id = IgdbGamesService.MaxIdsPerRequest + 1 };
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x => x.Contains($"limit {IgdbGamesService.MaxIdsPerRequest};")),
                Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([firstChunkGame]));
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x => x.Contains("limit 1;")), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([secondChunkGame]));
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        var res = await igdbGameService.GetGamesByIds(gameIds);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value, Is.EqualTo(new[] { firstChunkGame, secondChunkGame }));
        await _igdbService.Received(2).CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _igdbService.Received(1).CallIgdb<IgdbGame[]>(IgdbEndpoints.Game,
            Arg.Is<string>(x => x.Contains($"id = ({IgdbGamesService.MaxIdsPerRequest + 1})")), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetGamesByIds_OneChunkFails_ReturnsFailure()
    {
        //ARRANGE
        var gameIds = Enumerable.Range(1, IgdbGamesService.MaxIdsPerRequest + 1).Select(i => (long) i).ToArray();
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x => x.Contains($"limit {IgdbGamesService.MaxIdsPerRequest};")),
                Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([new IgdbGame { Id = 1 }]));
        _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, Arg.Is<string>(x => x.Contains("limit 1;")), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Failure());
        var igdbGameService = new IgdbGamesService(_logger, _igdbService);

        //ACT
        var res = await igdbGameService.GetGamesByIds(gameIds);

        //ASSERT
        Assert.That(res.IsFailure, Is.True);
        _logger.ReceivedLog(LogLevel.Warning, "Getting IGDB games by ids failed.");
    }
}
