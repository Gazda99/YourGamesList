using System;
using System.Collections.Generic;

namespace YourGamesList.Contracts.Dto;

public class GamesListEntryDto
{
    public required DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ModifiedAt { get; set; }
    public required CompletionStatusDto CompletionStatus { get; set; }
    public string? Description { get; set; }
    public required Guid Id { get; set; }
    public required Guid GamesListId { get; set; }
    public required long IgdbId { get; set; }
    public byte? Rating { get; set; }
    public required bool IsStarred { get; set; }
    public List<OwnershipInfoDto> OwnershipInfos { get; set; }= [];
    public GameDto? Game { get; set; }
}