using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using YourGamesList.Api.Services.Games;
using YourGamesList.Api.Services.Games.Model;
using YourGamesList.Api.Services.Games.Options;
using YourGamesList.Api.Services.Igdb;
using YourGamesList.Api.Services.Igdb.Model;
using YourGamesList.Common;
using YourGamesList.Common.Caching;
using YourGamesList.Contracts.Dto;
using YourGamesList.TestsUtils;

namespace YourGamesList.Api.UnitTests.Services.Games;

public class GamesServiceTests
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(6);

    private ILogger<GamesService> _logger = null!;
    private IIgdbGamesService _igdbGamesService = null!;
    private ICacheProvider _cacheProvider = null!;
    private IOptions<GamesServiceOptions> _options = null!;

    [SetUp]
    public void SetUp()
    {
        _logger = Substitute.For<ILogger<GamesService>>();
        _igdbGamesService = Substitute.For<IIgdbGamesService>();
        _cacheProvider = Substitute.For<ICacheProvider>();
        _options = Microsoft.Extensions.Options.Options.Create(new GamesServiceOptions { CacheDuration = CacheDuration });

        // Empty cache by default.
        _cacheProvider.Get<GameDto>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(CombinedResult<GameDto, CacheProviderError>.Failure(CacheProviderError.NotFound));
    }

    #region GetByIds

    [Test]
    public async Task GetByIds_AllCached_ReturnsCachedGamesWithoutCallingIgdb()
    {
        //ARRANGE
        SetCached(CreateGameDto(1), CreateGameDto(2));

        //ACT
        var result = await CreateService().GetByIds([1, 2]);

        //ASSERT
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.Keys, Is.EquivalentTo(new long[] { 1, 2 }));
        await _igdbGamesService.DidNotReceiveWithAnyArgs().GetGamesByIds(default!, default);
    }

    [Test]
    public async Task GetByIds_SomeMissing_FetchesOnlyMissingFromIgdbAndCachesThem()
    {
        //ARRANGE
        SetCached(CreateGameDto(1));
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([new IgdbGame { Id = 2, Name = "Two" }, new IgdbGame { Id = 3, Name = "Three" }]));

        //ACT
        var result = await CreateService().GetByIds([1, 2, 3]);

        //ASSERT
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.Keys, Is.EquivalentTo(new long[] { 1, 2, 3 }));
        Assert.That(result.Value![2].Name, Is.EqualTo("Two"));
        await _igdbGamesService.Received(1).GetGamesByIds(
            Arg.Is<IEnumerable<long>>(ids => ids.OrderBy(id => id).SequenceEqual(new long[] { 2, 3 })),
            Arg.Any<CancellationToken>());
        await _cacheProvider.Received(1).Set("igdb:game:v1:2", Arg.Is<GameDto>(g => g.IgdbId == 2),
            Arg.Is<CacheOptions>(o => o.AbsoluteExpiration == CacheDuration), Arg.Any<CancellationToken>());
        await _cacheProvider.Received(1).Set("igdb:game:v1:3", Arg.Is<GameDto>(g => g.IgdbId == 3),
            Arg.Is<CacheOptions>(o => o.AbsoluteExpiration == CacheDuration), Arg.Any<CancellationToken>());
        await _cacheProvider.DidNotReceive().Set("igdb:game:v1:1", Arg.Any<GameDto>(), Arg.Any<CacheOptions>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetByIds_DuplicateIds_LooksUpEachIdOnce()
    {
        //ARRANGE
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([new IgdbGame { Id = 1 }]));

        //ACT
        var result = await CreateService().GetByIds([1, 1, 1]);

        //ASSERT
        Assert.That(result.Value!, Has.Count.EqualTo(1));
        await _cacheProvider.Received(1).Get<GameDto>("igdb:game:v1:1", Arg.Any<CancellationToken>());
        await _igdbGamesService.Received(1).GetGamesByIds(Arg.Is<IEnumerable<long>>(ids => ids.SequenceEqual(new long[] { 1 })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetByIds_NoIds_ReturnsEmptyWithoutCallingCacheOrIgdb()
    {
        //ACT
        var result = await CreateService().GetByIds([]);

        //ASSERT
        Assert.That(result.Value!, Is.Empty);
        Assert.That(result.IsSuccess, Is.True);
        await _cacheProvider.DidNotReceiveWithAnyArgs().Get<GameDto>(default!, default);
        await _igdbGamesService.DidNotReceiveWithAnyArgs().GetGamesByIds(default!, default);
    }

    [Test]
    public async Task GetByIds_IgdbFails_ReturnsExternalServiceUnavailable()
    {
        //ARRANGE
        SetCached(CreateGameDto(1));
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Failure());

        //ACT
        var result = await CreateService().GetByIds([1, 2]);

        //ASSERT
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(GamesError.ExternalServiceUnavailable));
        _logger.ReceivedLog(LogLevel.Warning, "Could not fetch 1 games from IGDB.");
    }

    [Test]
    public async Task GetByIds_AllCachedAndIgdbDown_ReturnsFullResult()
    {
        //ARRANGE
        SetCached(CreateGameDto(1), CreateGameDto(2));
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Failure());

        //ACT
        var result = await CreateService().GetByIds([1, 2]);

        //ASSERT
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.Keys, Is.EquivalentTo(new long[] { 1, 2 }));
    }

    [Test]
    public async Task GetByIds_IdUnknownToIgdb_IsAbsentAndNotAFailure()
    {
        //ARRANGE
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([]));

        //ACT
        var result = await CreateService().GetByIds([404]);

        //ASSERT
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!, Is.Empty);
        _logger.ReceivedLog(LogLevel.Information, "1 requested games do not exist in IGDB: 404.");
    }

    [Test]
    public async Task GetByIds_CacheReadThrows_TreatsAsMissAndFetchesFromIgdb()
    {
        //ARRANGE
        _cacheProvider.Get<GameDto>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("cache down"));
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([new IgdbGame { Id = 1 }]));

        //ACT
        var result = await CreateService().GetByIds([1]);

        //ASSERT
        Assert.That(result.Value!.Keys, Is.EquivalentTo(new long[] { 1 }));
        _logger.ReceivedLog(LogLevel.Warning, "Reading game 1 from cache failed. Treating as cache miss.", ex => ex is InvalidOperationException);
    }

    [Test]
    public async Task GetByIds_CacheWriteThrows_StillReturnsGames()
    {
        //ARRANGE
        _cacheProvider.Set(Arg.Any<string>(), Arg.Any<GameDto>(), Arg.Any<CacheOptions>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("cache down"));
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([new IgdbGame { Id = 1 }]));

        //ACT
        var result = await CreateService().GetByIds([1]);

        //ASSERT
        Assert.That(result.Value!.Keys, Is.EquivalentTo(new long[] { 1 }));
        _logger.ReceivedLog(LogLevel.Warning, "Writing game 1 to cache failed.", ex => ex is InvalidOperationException);
    }

    [Test]
    public async Task GetByIds_PassesCancellationTokenToCacheAndIgdb()
    {
        //ARRANGE
        using var cts = new CancellationTokenSource();
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([new IgdbGame { Id = 1 }]));

        //ACT
        await CreateService().GetByIds([1], cts.Token);

        //ASSERT
        await _cacheProvider.Received(1).Get<GameDto>("igdb:game:v1:1", cts.Token);
        await _igdbGamesService.Received(1).GetGamesByIds(Arg.Any<IEnumerable<long>>(), cts.Token);
        await _cacheProvider.Received(1).Set("igdb:game:v1:1", Arg.Any<GameDto>(), Arg.Any<CacheOptions>(), cts.Token);
    }

    #endregion

    #region GetById

    [Test]
    public async Task GetById_GameExists_ReturnsGame()
    {
        //ARRANGE
        SetCached(CreateGameDto(7));

        //ACT
        var result = await CreateService().GetById(new GetGameParams { IgdbId = 7 });

        //ASSERT
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.IgdbId, Is.EqualTo(7));
    }

    [Test]
    public async Task GetById_GameUnknownToIgdb_ReturnsGameNotFound()
    {
        //ARRANGE
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Success([]));

        //ACT
        var result = await CreateService().GetById(new GetGameParams { IgdbId = 7 });

        //ASSERT
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(GamesError.GameNotFound));
    }

    [Test]
    public async Task GetById_CachedGame_DoesNotCallIgdb()
    {
        //ARRANGE
        SetCached(CreateGameDto(7));

        //ACT
        await CreateService().GetById(new GetGameParams { IgdbId = 7 });

        //ASSERT
        await _igdbGamesService.DidNotReceiveWithAnyArgs().GetGamesByIds(default!, default);
    }

    [Test]
    public async Task GetById_IgdbFails_ReturnsExternalServiceUnavailable()
    {
        //ARRANGE
        _igdbGamesService.GetGamesByIds(Arg.Any<IEnumerable<long>>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Failure());

        //ACT
        var result = await CreateService().GetById(new GetGameParams { IgdbId = 7 });

        //ASSERT
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(GamesError.ExternalServiceUnavailable));
    }

    #endregion

    #region Search

    [Test]
    public async Task Search_Success_ReturnsMappedGamesAndCachesThem()
    {
        //ARRANGE
        using var cts = new CancellationTokenSource();
        _igdbGamesService.SearchGames("witcher", 5, 10, cts.Token)
            .Returns(ValueResult<IgdbGame[]>.Success([new IgdbGame { Id = 1, Name = "The Witcher" }, new IgdbGame { Id = 2, Name = "The Witcher 2" }]));

        //ACT
        var result = await CreateService().Search(new SearchGamesParams { Name = "witcher", Limit = 5, Offset = 10 }, cts.Token);

        //ASSERT
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value!.Select(game => game.Name), Is.EqualTo(new[] { "The Witcher", "The Witcher 2" }));
        await _cacheProvider.Received(1).Set("igdb:game:v1:1", Arg.Any<GameDto>(), Arg.Any<CacheOptions>(), cts.Token);
        await _cacheProvider.Received(1).Set("igdb:game:v1:2", Arg.Any<GameDto>(), Arg.Any<CacheOptions>(), cts.Token);
    }

    [Test]
    public async Task Search_IgdbFails_ReturnsExternalServiceUnavailable()
    {
        //ARRANGE
        _igdbGamesService.SearchGames(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ValueResult<IgdbGame[]>.Failure());

        //ACT
        var result = await CreateService().Search(new SearchGamesParams { Name = "witcher", Limit = 5, Offset = 0 });

        //ASSERT
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(GamesError.ExternalServiceUnavailable));
        await _cacheProvider.DidNotReceiveWithAnyArgs().Set<GameDto>(default!, default!, default, default);
    }

    #endregion

    private GamesService CreateService() => new(_logger, _igdbGamesService, _cacheProvider, _options);

    private void SetCached(params GameDto[] games)
    {
        foreach (var game in games)
        {
            _cacheProvider.Get<GameDto>($"igdb:game:v1:{game.IgdbId}", Arg.Any<CancellationToken>())
                .Returns(CombinedResult<GameDto, CacheProviderError>.Success(game));
        }
    }

    private static GameDto CreateGameDto(long igdbId) => new()
    {
        IgdbId = igdbId,
        FirstReleaseDate = 0,
        GameEngines = [],
        GameType = "Main Game",
        Genres = [],
        GameCompanies = [],
        Name = $"Game {igdbId}",
        ReleaseDates = [],
        StoryLine = string.Empty,
        Summary = string.Empty,
        Themes = []
    };
}
