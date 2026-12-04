using System.Collections.Generic;
using YourGamesList.Contracts.Dto;

namespace YourGamesList.Api.Services.Games.Model;

/// <summary>
/// Result of resolving IGDB IDs to games.
/// </summary>
/// <param name="Games">Games that were resolved, keyed by IGDB ID. IDs that IGDB does not know, or that could not be fetched, are absent.</param>
/// <param name="IgdbFailed">True when IGDB could not be reached; <paramref name="Games"/> then contains only cached games.</param>
public record GamesLookup(IReadOnlyDictionary<long, GameDto> Games, bool IgdbFailed);
