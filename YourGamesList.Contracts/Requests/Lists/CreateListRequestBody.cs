namespace YourGamesList.Contracts.Requests.Lists;

public record CreateListRequestBody(
    string Name,
    bool IsStarred = false
);