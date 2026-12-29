using System;
using FluentValidation;

namespace YourGamesList.Api.Services.Games.Options;

public class GamesServiceOptions
{
    public const string SectionName = "GamesService";

    /// <summary>
    /// How long game data fetched from IGDB is kept in the cache.
    /// </summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromDays(1);
}

public class GamesServiceOptionsValidator : AbstractValidator<GamesServiceOptions>
{
    public static readonly TimeSpan MinimumCacheDuration = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaximumCacheDuration = TimeSpan.FromDays(30);

    public GamesServiceOptionsValidator()
    {
        RuleFor(x => x.CacheDuration)
            .InclusiveBetween(MinimumCacheDuration, MaximumCacheDuration);
    }
}
