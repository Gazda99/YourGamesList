using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using YourGamesList.Api.Attributes;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Contracts.Requests.Users;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.Model.Requests.Users;

public class UpdateSelfUserRequest
{
    [FromAuthorizeHeader] public required UserInformationToken UserInformation { get; init; }
    [FromBody] public required UpdateSelfUserRequestBody Body { get; init; }
}

public class UpdateSelfUserRequestValidator : AbstractValidator<UpdateSelfUserRequest>
{
    public UpdateSelfUserRequestValidator(IOptions<RequestValidatorOptions> options)
    {
        var maximumDescriptionLength = options.Value.Users.MaximumUserDescriptionLength;

        RuleFor(x => x.Body)
            .NotNull()
            .WithErrorCode(ErrorCodes.Validation.RequestBodyRequired)
            .WithMessage("Proper request body is required.")
            .ChildRules(body =>
            {
                body.RuleFor(x => x.Description)
                    .Must(description =>
                        description.Value == null ||
                        NormalizeDescription(description.Value).Length <= maximumDescriptionLength)
                    .When(x => x.Description.HasValue)
                    .WithErrorCode(ErrorCodes.Users.InvalidUserDescription)
                    .WithMessage($"Description must be no longer than {maximumDescriptionLength} characters, or null.");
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
