using System;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using YourGamesList.Api.Services.Auth.Options;

namespace YourGamesList.Api.Services.Auth;

public record IssuedToken(string Token, DateTimeOffset ExpiresAt);

public interface ITokenProvider
{
    /// <summary>
    /// Creates an authentication token for a user.
    /// </summary>
    IssuedToken CreateToken(string normalizedUsername, Guid userId, string securityStamp);
}

public class UserInformationTokenProvider : ITokenProvider
{
    private readonly IOptions<TokenAuthOptions> _options;
    private readonly TimeProvider _timeProvider;

    public UserInformationTokenProvider(IOptions<TokenAuthOptions> options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;
    }

    public IssuedToken CreateToken(string normalizedUsername, Guid userId, string securityStamp)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Value.JwtSecret));

        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        // JWT timestamps use whole Unix seconds.
        var now = DateTimeOffset.FromUnixTimeSeconds(_timeProvider.GetUtcNow().ToUnixTimeSeconds());
        var expiresAt = now.AddMinutes(_options.Value.ExpirationInMinutes);
        var tokenDescriptor = new SecurityTokenDescriptor()
        {
            Subject = new ClaimsIdentity(
                [
                    new Claim(JwtRegisteredClaimNames.Sub, normalizedUsername),
                    new Claim(JwtCustomClaimNames.UserId, userId.ToString()),
                    new Claim(JwtCustomClaimNames.SecurityStamp, securityStamp),
                    new Claim(JwtRegisteredClaimNames.Aud, _options.Value.Audience),
                ]
            ),
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = credentials,
            Issuer = _options.Value.Issuer,
            Audience = _options.Value.Audience
        };

        var handler = new JsonWebTokenHandler();
        var token = handler.CreateToken(tokenDescriptor);

        return new IssuedToken(token, expiresAt);
    }
}