using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.Model.Requests.Games;

public class SearchGamesRequest
{
    public const int DefaultLimit = 10;

    [FromQuery] public string? Name { get; init; }
    [FromQuery] public int Limit { get; init; } = DefaultLimit;
    [FromQuery] public int Offset { get; init; }
}

public class SearchGamesRequestValidator : AbstractValidator<SearchGamesRequest>
{
    public SearchGamesRequestValidator(IOptions<RequestValidatorOptions> options)
    {
        var minimumSearchTermLength = options.Value.Games.MinimumSearchTermLength;
        var maximumSearchTermLength = options.Value.Games.MaximumSearchTermLength;
        var maximumSearchLimit = options.Value.Games.MaximumSearchLimit;

        RuleFor(x => x.Name)
            .Must(name => name is not null && name.Trim().Length >= minimumSearchTermLength && name.Trim().Length <= maximumSearchTermLength)
            .WithErrorCode(ErrorCodes.Games.InvalidSearchTerm)
            .WithMessage($"Search term must be between {minimumSearchTermLength} and {maximumSearchTermLength} characters.");

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, maximumSearchLimit)
            .WithErrorCode(ErrorCodes.Games.InvalidSearchLimit)
            .WithMessage($"Limit must be between 1 and {maximumSearchLimit}.");

        RuleFor(x => x.Offset)
            .GreaterThanOrEqualTo(0)
            .WithErrorCode(ErrorCodes.Games.InvalidSearchOffset)
            .WithMessage("Offset must not be negative.");
    }
}
