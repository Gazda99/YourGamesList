using YourGamesList.Api.Model.Requests.Games;

namespace YourGamesList.Api.Services.Games.Model;

public class GetGameParams
{
    public required long IgdbId { get; init; }
}

public static class GetGameParamsMappingExtensions
{
    public static GetGameParams ToParams(this GetGameRequest request)
    {
        return new GetGameParams
        {
            IgdbId = request.IgdbId
        };
    }
}
