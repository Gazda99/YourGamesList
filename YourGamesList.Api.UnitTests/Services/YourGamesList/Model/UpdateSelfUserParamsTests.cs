using System;
using YourGamesList.Api.Model;
using YourGamesList.Api.Model.Requests.Users;
using YourGamesList.Api.Services.YourGamesList.Model;
using YourGamesList.Contracts;
using YourGamesList.Contracts.Requests.Users;

namespace YourGamesList.Api.UnitTests.Services.YourGamesList.Model;

public class UpdateSelfUserParamsTests
{
    [Test]
    public void ToParams_DescriptionProvided_MapsUserInformationAndDescription()
    {
        var userInformation = CreateUserInformation();
        var request = new UpdateSelfUserRequest
        {
            UserInformation = userInformation,
            Body = new UpdateSelfUserRequestBody { Description = Optional<string?>.Some("About me") }
        };

        var result = request.ToParams();

        Assert.That(result.UserInformation, Is.SameAs(userInformation));
        Assert.That(result.Description.HasValue, Is.True);
        Assert.That(result.Description.Value, Is.EqualTo("About me"));
    }

    [Test]
    public void ToParams_DescriptionNull_MapsAsClear()
    {
        var request = new UpdateSelfUserRequest
        {
            UserInformation = CreateUserInformation(),
            Body = new UpdateSelfUserRequestBody { Description = Optional<string?>.Some(null) }
        };

        var result = request.ToParams();

        Assert.That(result.Description.HasValue, Is.True);
        Assert.That(result.Description.Value, Is.Null);
    }

    [Test]
    public void ToParams_DescriptionOmitted_MapsAsNotProvided()
    {
        var request = new UpdateSelfUserRequest
        {
            UserInformation = CreateUserInformation(),
            Body = new UpdateSelfUserRequestBody()
        };

        var result = request.ToParams();

        Assert.That(result.Description.HasValue, Is.False);
    }

    [TestCase("   ", "")]
    [TestCase("", "")]
    [TestCase("  About me  ", "About me")]
    public void ToParams_TrimsProvidedDescription(string description, string expected)
    {
        var request = new UpdateSelfUserRequest
        {
            UserInformation = CreateUserInformation(),
            Body = new UpdateSelfUserRequestBody { Description = Optional<string?>.Some(description) }
        };

        var result = request.ToParams();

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
