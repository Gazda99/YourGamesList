using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using YourGamesList.Api.Services.Igdb.Model;
using YourGamesList.Common;

namespace YourGamesList.Api.Services.Igdb;

public interface IIgdbGamesService
{
    /// <summary>
    /// Searches for games by name using IGDB relevance search.
    /// </summary>
    Task<ValueResult<IgdbGame[]>> SearchGames(string term, int limit, int offset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets games by their IGDB IDs. Duplicates are ignored; IDs that do not exist in IGDB are simply absent from the result.
    /// Large inputs are split into several IGDB requests; if any of them fails, the whole call fails.
    /// </summary>
    Task<ValueResult<IgdbGame[]>> GetGamesByIds(IEnumerable<long> gameIds, CancellationToken cancellationToken = default);
}

public class IgdbGamesService : IIgdbGamesService
{
    /// <summary>
    /// IGDB returns at most 500 records per request (and only 10 when no limit is given).
    /// </summary>
    public const int MaxIdsPerRequest = 500;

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

    private readonly ILogger<IgdbGamesService> _logger;
    private readonly IIgdbService _igdbService;

    public IgdbGamesService(ILogger<IgdbGamesService> logger, IIgdbService igdbService)
    {
        _logger = logger;
        _igdbService = igdbService;
    }

    public async Task<ValueResult<IgdbGame[]>> SearchGames(string term, int limit, int offset, CancellationToken cancellationToken = default)
    {
        // "search" ranks by relevance; IGDB does not allow combining it with "sort".
        var query = ApiCalypseQueryBuilder.Build()
            .WithSearch(term)
            .WithFields(RequestGameFields)
            .WithLimit(limit)
            .WithOffset(offset)
            .CreateQuery();

        _logger.LogInformation("Searching IGDB games for term {SearchTerm} (limit {Limit}, offset {Offset}).", term, limit, offset);

        return await _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, query, cancellationToken);
    }

    public async Task<ValueResult<IgdbGame[]>> GetGamesByIds(IEnumerable<long> gameIds, CancellationToken cancellationToken = default)
    {
        var distinctIds = gameIds.Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return ValueResult<IgdbGame[]>.Success([]);
        }

        var games = new List<IgdbGame>(distinctIds.Length);

        // Sequential on purpose: IGDB allows only ~4 requests per second.
        // TODO: allow 4 requests per second and up to 8 connections? 
        foreach (var chunk in distinctIds.Chunk(MaxIdsPerRequest))
        {
            var ids = string.Join(",", chunk);
            var query = ApiCalypseQueryBuilder.Build()
                .WithWhere($"id = ({ids})")
                .WithFields(RequestGameFields)
                .WithLimit(chunk.Length)
                .CreateQuery();

            _logger.LogInformation("Getting {GamesCount} IGDB games by ids: [{GameIds}]", chunk.Length, ids);

            var result = await _igdbService.CallIgdb<IgdbGame[]>(IgdbEndpoints.Game, query, cancellationToken);
            if (result.IsFailure)
            {
                _logger.LogWarning("Getting IGDB games by ids failed.");
                return ValueResult<IgdbGame[]>.Failure();
            }

            games.AddRange(result.Value!);
        }

        return ValueResult<IgdbGame[]>.Success(games.ToArray());
    }
}
