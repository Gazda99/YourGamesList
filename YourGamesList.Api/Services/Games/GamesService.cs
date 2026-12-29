using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YourGamesList.Api.Mapping;
using YourGamesList.Api.Services.Games.Model;
using YourGamesList.Api.Services.Games.Options;
using YourGamesList.Api.Services.Igdb;
using YourGamesList.Common;
using YourGamesList.Common.Caching;
using YourGamesList.Contracts.Dto;

namespace YourGamesList.Api.Services.Games;

public interface IGamesService
{
    /// <summary>
    /// Resolves IGDB IDs to games, using the cache first and fetching only the misses from IGDB.
    /// IDs that IGDB does not know are absent from the result. Fails with <see cref="GamesError.ExternalServiceUnavailable"/>
    /// when IGDB is needed for cache misses but cannot be reached.
    /// </summary>
    Task<CombinedResult<IReadOnlyDictionary<long, GameDto>, GamesError>> GetByIds(IEnumerable<long> igdbIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a single game by its IGDB ID.
    /// </summary>
    Task<CombinedResult<GameDto, GamesError>> GetById(GetGameParams getGameParams, CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches IGDB for games by name.
    /// </summary>
    Task<CombinedResult<List<GameDto>, GamesError>> Search(SearchGamesParams searchGamesParams, CancellationToken cancellationToken = default);
}

public class GamesService : IGamesService
{
    private const string CacheKeyPrefix = "igdb:game:v1:";

    private readonly ILogger<GamesService> _logger;
    private readonly IIgdbGamesService _igdbGamesService;
    private readonly ICacheProvider _cacheProvider;
    private readonly IOptions<GamesServiceOptions> _options;

    public GamesService(
        ILogger<GamesService> logger,
        IIgdbGamesService igdbGamesService,
        ICacheProvider cacheProvider,
        IOptions<GamesServiceOptions> options
    )
    {
        _logger = logger;
        _igdbGamesService = igdbGamesService;
        _cacheProvider = cacheProvider;
        _options = options;
    }

    public async Task<CombinedResult<IReadOnlyDictionary<long, GameDto>, GamesError>> GetByIds(IEnumerable<long> igdbIds, CancellationToken cancellationToken = default)
    {
        var distinctIds = igdbIds.Distinct().ToArray();
        var games = new Dictionary<long, GameDto>(distinctIds.Length);
        if (distinctIds.Length == 0)
        {
            return CombinedResult<IReadOnlyDictionary<long, GameDto>, GamesError>.Success(games);
        }

        var missingIds = new List<long>();
        foreach (var igdbId in distinctIds)
        {
            var cachedGame = await TryGetCachedGame(igdbId, cancellationToken);
            if (cachedGame is not null)
            {
                games[igdbId] = cachedGame;
            }
            else
            {
                missingIds.Add(igdbId);
            }
        }

        _logger.LogInformation("Resolving {GamesCount} games: {CachedCount} from cache, {MissingCount} from IGDB.",
            distinctIds.Length, games.Count, missingIds.Count);

        if (missingIds.Count == 0)
        {
            return CombinedResult<IReadOnlyDictionary<long, GameDto>, GamesError>.Success(games);
        }

        var igdbResult = await _igdbGamesService.GetGamesByIds(missingIds, cancellationToken);
        if (igdbResult.IsFailure)
        {
            _logger.LogWarning("Could not fetch {MissingCount} games from IGDB.", missingIds.Count);
            return CombinedResult<IReadOnlyDictionary<long, GameDto>, GamesError>.Failure(GamesError.ExternalServiceUnavailable);
        }

        foreach (var igdbGame in igdbResult.Value!)
        {
            var game = igdbGame.ToDto();
            games[game.IgdbId] = game;
            await TryCacheGame(game, cancellationToken);
        }

        var notFoundIds = missingIds.Where(id => !games.ContainsKey(id)).ToList();
        if (notFoundIds.Count > 0)
        {
            _logger.LogInformation("{NotFoundCount} requested games do not exist in IGDB: {NotFoundIds}.", notFoundIds.Count, notFoundIds);
        }

        return CombinedResult<IReadOnlyDictionary<long, GameDto>, GamesError>.Success(games);
    }

    public async Task<CombinedResult<GameDto, GamesError>> GetById(GetGameParams getGameParams, CancellationToken cancellationToken = default)
    {
        var gamesResult = await GetByIds([getGameParams.IgdbId], cancellationToken);
        if (gamesResult.IsFailure)
        {
            return CombinedResult<GameDto, GamesError>.Failure(gamesResult.Error);
        }

        if (gamesResult.Value.TryGetValue(getGameParams.IgdbId, out var game))
        {
            return CombinedResult<GameDto, GamesError>.Success(game);
        }

        // Not-found IDs are already logged by GetByIds.
        return CombinedResult<GameDto, GamesError>.Failure(GamesError.GameNotFound);
    }

    public async Task<CombinedResult<List<GameDto>, GamesError>> Search(SearchGamesParams searchGamesParams, CancellationToken cancellationToken = default)
    {
        var igdbResult = await _igdbGamesService.SearchGames(searchGamesParams.Name, searchGamesParams.Limit, searchGamesParams.Offset, cancellationToken);
        if (igdbResult.IsFailure)
        {
            _logger.LogWarning("Searching games in IGDB failed.");
            return CombinedResult<List<GameDto>, GamesError>.Failure(GamesError.ExternalServiceUnavailable);
        }

        var games = igdbResult.Value!.Select(igdbGame => igdbGame.ToDto()).ToList();

        // Warm the cache: a game picked from search results is usually added to a list right after.
        foreach (var game in games)
        {
            await TryCacheGame(game, cancellationToken);
        }

        return CombinedResult<List<GameDto>, GamesError>.Success(games);
    }

    private async Task<GameDto?> TryGetCachedGame(long igdbId, CancellationToken cancellationToken)
    {
        try
        {
            var cacheResult = await _cacheProvider.Get<GameDto>(CacheKey(igdbId), cancellationToken);
            return cacheResult.IsSuccess ? cacheResult.Value : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The cache is an optimisation only; a failing provider must not break reads.
            _logger.LogWarning(ex, "Reading game {IgdbId} from cache failed. Treating as cache miss.", igdbId);
            return null;
        }
    }

    private async Task TryCacheGame(GameDto game, CancellationToken cancellationToken)
    {
        try
        {
            var cacheOptions = new CacheOptions { AbsoluteExpiration = _options.Value.CacheDuration };
            await _cacheProvider.Set(CacheKey(game.IgdbId), game, cacheOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Writing game {IgdbId} to cache failed.", game.IgdbId);
        }
    }

    private static string CacheKey(long igdbId) => $"{CacheKeyPrefix}{igdbId}";
}
