namespace YourGamesList.Contracts.Requests.Users;

public record UpdateSelfUserRequestBody
{
    public Optional<string?> Description { get; init; }
}
