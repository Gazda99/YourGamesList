using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using YourGamesList.Api.Attributes;
using YourGamesList.Api.Model.Requests.Games;
using YourGamesList.Api.Services;
using YourGamesList.Api.Services.Games;
using YourGamesList.Api.Services.Games.Model;
using YourGamesList.Contracts.Dto;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.Controllers.Games;

[ApiController]
[Route("games")]
[RequestValidator]
[Authorize]
public class GamesController : YourGamesListBaseController
{
    private readonly ILogger<GamesController> _logger;
    private readonly IGamesService _gamesService;
    private readonly IDomainErrorMapper _domainErrorMapper;

    public GamesController(
        ILogger<GamesController> logger,
        IGamesService gamesService,
        IDomainErrorMapper domainErrorMapper
    )
    {
        _logger = logger;
        _gamesService = gamesService;
        _domainErrorMapper = domainErrorMapper;
    }

    [HttpGet("search")]
    [ProducesResponseType(typeof(List<GameDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SearchGames([FromQuery] SearchGamesRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Requested to search games by name {SearchTerm}.", request.Name);

        var result = await _gamesService.Search(request.ToParams(), cancellationToken);
        if (result.IsFailure)
        {
            return MapFailure(result.Error);
        }

        return Result(StatusCodes.Status200OK, result.Value);
    }

    [HttpGet("{igdbId:long}")]
    [ProducesResponseType(typeof(GameDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetGame([FromRoute] GetGameRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Requested to get game {IgdbId}.", request.IgdbId);

        var result = await _gamesService.GetById(request.ToParams(), cancellationToken);
        if (result.IsFailure)
        {
            return MapFailure(result.Error);
        }

        return Result(StatusCodes.Status200OK, result.Value);
    }

    private IActionResult MapFailure(GamesError error)
    {
        var statusCode = error switch
        {
            GamesError.GameNotFound => StatusCodes.Status404NotFound,
            GamesError.ExternalServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            return Result(statusCode);
        }

        return Result(statusCode, new ErrorResponse
        {
            Errors = [_domainErrorMapper.Map(error)]
        });
    }
}
