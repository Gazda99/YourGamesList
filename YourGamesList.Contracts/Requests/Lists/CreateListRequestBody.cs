namespace YourGamesList.Contracts.Requests.Lists;

public record CreateListRequestBody(
    string Name,
    bool IsStarred = false,
    string? Description = null,
    // New lists are private unless the client explicitly asks otherwise.
    bool IsPrivate = true
);