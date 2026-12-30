using System;
using YourGamesList.Api.Model;
using YourGamesList.Api.Model.Requests.Lists;
using YourGamesList.Api.Services.Lists.Model;
using YourGamesList.Contracts.Requests.Lists;

namespace YourGamesList.Api.UnitTests.Services.Lists.Model;

public class AddListParamsTests
{
    [Test]
    public void ToParams_MapsName()
    {
        var request = new AddListRequest
        {
            UserInformation = CreateUserInformation(),
            Body = new CreateListRequestBody(" My games")
        };

        var result = request.ToParams();

        Assert.That(result.Name, Is.EqualTo("My games"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ToParams_MapsIsStarred(bool isStarred)
    {
        var request = new AddListRequest
        {
            UserInformation = CreateUserInformation(),
            Body = new CreateListRequestBody("My games", isStarred)
        };

        var result = request.ToParams();

        Assert.That(result.IsStarred, Is.EqualTo(isStarred));
    }

    [Test]
    public void ToParams_MapsDescriptionAndPrivacy()
    {
        var request = new AddListRequest
        {
            UserInformation = CreateUserInformation(),
            Body = new CreateListRequestBody("My games", Description: "Games to play next", IsPrivate: false)
        };

        var result = request.ToParams();

        Assert.That(result.Description, Is.EqualTo("Games to play next"));
        Assert.That(result.IsPrivate, Is.False);
    }

    [TestCase("   ", "")]
    [TestCase("", "")]
    [TestCase("  Games to play next  ", "Games to play next")]
    public void ToParams_TrimsDescription(string description, string expected)
    {
        var request = new AddListRequest
        {
            UserInformation = CreateUserInformation(),
            Body = new CreateListRequestBody("My games", Description: description)
        };

        var result = request.ToParams();

        Assert.That(result.Description, Is.EqualTo(expected));
    }

    [Test]
    public void Deserialize_OnlyName_DefaultsToPrivateUnstarredWithoutDescription()
    {
        var body = System.Text.Json.JsonSerializer.Deserialize<CreateListRequestBody>(
            """{"name":"My games"}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        Assert.That(body, Is.Not.Null);
        Assert.That(body!.Description, Is.Null);
        Assert.That(body.IsPrivate, Is.True);
        Assert.That(body.IsStarred, Is.False);
    }

    [Test]
    public void Deserialize_AllFields_AreRead()
    {
        var body = System.Text.Json.JsonSerializer.Deserialize<CreateListRequestBody>(
            """{"name":"Backlog","description":"Games to play next","isPrivate":false,"isStarred":true}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        Assert.That(body!.Name, Is.EqualTo("Backlog"));
        Assert.That(body.Description, Is.EqualTo("Games to play next"));
        Assert.That(body.IsPrivate, Is.False);
        Assert.That(body.IsStarred, Is.True);
    }

    [Test]
    public void Deserialize_OmittedIsStarred_DefaultsToFalse()
    {
        var body = System.Text.Json.JsonSerializer.Deserialize<CreateListRequestBody>(
            """{"name":"My games"}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        Assert.That(body, Is.Not.Null);
        Assert.That(body!.Name, Is.EqualTo("My games"));
        Assert.That(body.IsStarred, Is.False);
    }

    [Test]
    public void Deserialize_IsStarredTrue_IsRead()
    {
        var body = System.Text.Json.JsonSerializer.Deserialize<CreateListRequestBody>(
            """{"name":"My games","isStarred":true}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        Assert.That(body!.IsStarred, Is.True);
    }

    private static UserInformationToken CreateUserInformation()
    {
        return new UserInformationToken
        {
            RawToken = "token",
            NormalizedUsername = "testuser",
            UserId = Guid.NewGuid()
        };
    }
}
