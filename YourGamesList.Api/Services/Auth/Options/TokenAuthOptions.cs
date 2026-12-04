using System.Text;
using FluentValidation;

namespace YourGamesList.Api.Services.Auth.Options;

public class TokenAuthOptions
{
    public const string SectionName = "TokenAuth";

    public required string Audience { get; init; }
    public required string Issuer { get; init; }
    public required string JwtSecret { get; init; }
    public required int ExpirationInMinutes { get; init; }
}

public class TokenAuthOptionsValidator : AbstractValidator<TokenAuthOptions>
{
    public const int MinimumJwtSecretBytes = 32;

    public TokenAuthOptionsValidator()
    {
        RuleFor(x => x.Audience).NotEmpty();
        RuleFor(x => x.Issuer).NotEmpty();
        RuleFor(x => x.JwtSecret)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            // Counted in UTF-8 bytes because the signing key is built with Encoding.UTF8.GetBytes(JwtSecret).
            .Must(secret => Encoding.UTF8.GetByteCount(secret) >= MinimumJwtSecretBytes)
            .WithMessage($"JwtSecret must be at least {MinimumJwtSecretBytes} bytes long (UTF-8) for HMAC-SHA256 signing.");
        RuleFor(x => x.ExpirationInMinutes).NotEmpty().GreaterThan(0);
    }
}