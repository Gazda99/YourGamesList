using System;
using YourGamesList.Api.Model;
using YourGamesList.Api.Model.Requests.Lists;
using YourGamesList.Contracts;

namespace YourGamesList.Api.Services.Lists.Model;

public class UpdateListParams
{
    public required UserInformationToken UserInformation { get; set; }
    public required Guid Id { get; set; }
    public string? Name { get; set; }
    public Optional<string?> Description { get; set; }
    public bool? IsPrivate { get; set; }
    public bool? IsStarred { get; set; }
}

public static class UpdateListParamsMappingExtensions
{
    public static UpdateListParams ToParams(this UpdateListRequest request)
    {
        var body = request.Body;
        return new UpdateListParams
        {
            UserInformation = request.UserInformation,
            Id = request.ListId,
            Name = body.Name.HasValue ? body.Name.Value?.Trim() : null,
            Description = body.Description.HasValue ? Optional<string?>.Some(body.Description.Value?.Trim()) : default,
            IsPrivate = body.IsPrivate.HasValue ? body.IsPrivate.Value : null,
            IsStarred = body.IsStarred.HasValue ? body.IsStarred.Value : null
        };
    }
}