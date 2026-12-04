using YourGamesList.Api.Model.Requests.Games;

namespace YourGamesList.Api.Services.Games.Model;

public class SearchGamesParams
{
    public required string Name { get; init; }
    public required int Limit { get; init; }
    public required int Offset { get; init; }
}

public static class SearchGamesParamsMappingExtensions
{
    public static SearchGamesParams ToParams(this SearchGamesRequest request)
    {
        return new SearchGamesParams
        {
            Name = request.Name!.Trim(),
            Limit = request.Limit,
            Offset = request.Offset
        };
    }
}
