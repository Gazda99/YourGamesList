using YourGamesList.Api.Model;
using YourGamesList.Api.Model.Requests.Users;
using YourGamesList.Contracts;

namespace YourGamesList.Api.Services.YourGamesList.Model;

public class UpdateSelfUserParams
{
    public required UserInformationToken UserInformation { get; set; }
    public Optional<string?> Description { get; set; }
}

public static class UpdateSelfUserParamsMappingExtensions
{
    public static UpdateSelfUserParams ToParams(this UpdateSelfUserRequest request)
    {
        return new UpdateSelfUserParams
        {
            UserInformation = request.UserInformation,
            Description = request.Body.Description.HasValue ? Optional<string?>.Some(request.Body.Description.Value?.Trim()) : default
        };
    }
}
