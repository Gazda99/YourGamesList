using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.Model.Requests.Games;

public class GetGameRequest
{
    [FromRoute] public required long IgdbId { get; init; }
}

public class GetGameRequestValidator : AbstractValidator<GetGameRequest>
{
    public GetGameRequestValidator()
    {
        RuleFor(x => x.IgdbId)
            .GreaterThan(0)
            .WithErrorCode(ErrorCodes.Games.InvalidIgdbId)
            .WithMessage("IGDB ID must be greater than zero.");
    }
}
