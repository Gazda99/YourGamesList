using System;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using YourGamesList.Api.Attributes;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Contracts.Requests.Lists;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.Model.Requests.Lists;

public class UpdateGameListEntryRequest
{
    [FromAuthorizeHeader] public required UserInformationToken UserInformation { get; init; }
    [FromRoute] public required Guid ListId { get; init; }
    [FromRoute] public required Guid EntryId { get; init; }
    [FromBody] public required UpdateGameListEntryRequestBody Body { get; init; }
}

public class UpdateGameListEntryRequestValidator : AbstractValidator<UpdateGameListEntryRequest>
{
    public UpdateGameListEntryRequestValidator(IOptions<RequestValidatorOptions> options)
    {
        var maximumDescriptionLength = options.Value.Lists.MaximumGameListEntryDescriptionLength;
        var minimumRating = options.Value.Lists.MinimumGameListEntryRating;
        var maximumRating = options.Value.Lists.MaximumGameListEntryRating;

        RuleFor(x => x.ListId)
            .NotEmpty();

        RuleFor(x => x.EntryId)
            .NotEmpty();

        RuleFor(x => x.Body)
            .NotNull()
            .WithErrorCode(ErrorCodes.Validation.RequestBodyRequired)
            .WithMessage("Proper request body is required.")
            .ChildRules(body =>
            {
                body.RuleFor(x => x.CompletionStatus)
                    .Must(status => status.Value.HasValue && Enum.IsDefined(status.Value.Value))
                    .When(x => x.CompletionStatus.HasValue)
                    .WithErrorCode(ErrorCodes.Lists.InvalidGameListEntryCompletionStatus)
                    .WithMessage("Invalid game completion status.");

                body.RuleFor(x => x.Description)
                    .Must(description =>
                        description.Value == null ||
                        NormalizeDescription(description.Value).Length <= maximumDescriptionLength)
                    .When(x => x.Description.HasValue)
                    .WithErrorCode(ErrorCodes.Lists.InvalidGameListEntryDescription)
                    .WithMessage($"Description must be no longer than {maximumDescriptionLength} characters, or null.");

                body.RuleFor(x => x.Rating)
                    .Must(rating =>
                        rating.Value == null ||
                        (rating.Value >= minimumRating && rating.Value <= maximumRating))
                    .When(x => x.Rating.HasValue)
                    .WithErrorCode(ErrorCodes.Lists.InvalidGameListEntryRating)
                    .WithMessage($"Rating must be between {minimumRating} and {maximumRating}, or null.");

                body.RuleFor(x => x.IsStarred)
                    .Must(isStarred => isStarred.Value.HasValue)
                    .When(x => x.IsStarred.HasValue)
                    .WithErrorCode(ErrorCodes.Lists.InvalidGameListEntryStarred)
                    .WithMessage("IsStarred must be a boolean.");
            });

        RuleFor(x => x.UserInformation)
            .NotEmpty();

        return;

        static string NormalizeDescription(string description)
        {
            return description.Trim();
        }
    }
}
