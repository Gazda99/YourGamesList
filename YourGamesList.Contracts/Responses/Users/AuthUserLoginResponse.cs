namespace YourGamesList.Contracts.Responses.Users;

public class AuthLoginResponse
{
    public required string Token { get; set; }

    /// <summary>Expiration of the issued token as a Unix timestamp in seconds, matching its JWT exp claim.</summary>
    public required long ExpiresAt { get; set; }
}