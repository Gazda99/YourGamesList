using System;
using YourGamesList.Api.Model;
using YourGamesList.Api.Model.Requests.Lists;
using YourGamesList.Api.Services.Lists.Model;
using YourGamesList.Contracts;
using YourGamesList.Contracts.Dto;
using YourGamesList.Contracts.Requests.Lists;

namespace YourGamesList.Api.UnitTests.Services.Lists.Model;

public class UpdateGameListEntryParamsTests
{
    [Test]
    public void ToParams_MapsRequestValues()
    {
        //ARRANGE
        var userInformation = CreateUserInformation();
        var listId = Guid.NewGuid();
        var entryId = Guid.NewGuid();
        var completionStatus = Optional<CompletionStatusDto?>.Some(CompletionStatusDto.Played);
        var description = Optional<string?>.Some("A favorite");
        var rating = Optional<byte?>.Some(9);
        var isStarred = Optional<bool?>.Some(true);
        var request = new UpdateGameListEntryRequest
        {
            UserInformation = userInformation,
            ListId = listId,
            EntryId = entryId,
            Body = new UpdateGameListEntryRequestBody
            {
                CompletionStatus = completionStatus,
                Description = description,
                Rating = rating,
                IsStarred = isStarred
            }
        };

        //ACT
        var result = request.ToParams();

        //ASSERT
        Assert.That(result.UserInformation, Is.SameAs(userInformation));
        Assert.That(result.GamesListId, Is.EqualTo(listId));
        Assert.That(result.Id, Is.EqualTo(entryId));
        Assert.That(result.CompletionStatus, Is.EqualTo(completionStatus));
        Assert.That(result.Description, Is.EqualTo(description));
        Assert.That(result.Rating, Is.EqualTo(rating));
        Assert.That(result.IsStarred, Is.EqualTo(isStarred));
    }

    [TestCase("   ", "")]
    [TestCase("", "")]
    [TestCase("  A favorite  ", "A favorite")]
    public void ToParams_TrimsProvidedDescription(string description, string expected)
    {
        //ARRANGE
        var request = new UpdateGameListEntryRequest
        {
            UserInformation = CreateUserInformation(),
            ListId = Guid.NewGuid(),
            EntryId = Guid.NewGuid(),
            Body = new UpdateGameListEntryRequestBody
            {
                Description = Optional<string?>.Some(description)
            }
        };

        //ACT
        var result = request.ToParams();

        //ASSERT
        Assert.That(result.Description.HasValue, Is.True);
        Assert.That(result.Description.Value, Is.EqualTo(expected));
    }

    private static UserInformationToken CreateUserInformation() => new()
    {
        RawToken = "token",
        NormalizedUsername = "testuser",
        UserId = Guid.NewGuid()
    };
}
