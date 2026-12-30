using System;

namespace YourGamesList.Contracts.Responses.Users;

public class AuthLoginResponse
{
    public required string Token { get; set; }

    /// <summary>UTC expiration of the issued token, matching its JWT exp claim.</summary>
    public required DateTimeOffset ExpiresAt { get; set; }
}