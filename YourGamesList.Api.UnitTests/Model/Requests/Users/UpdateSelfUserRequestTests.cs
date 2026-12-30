using System;
using System.Text.Json;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Options;
using NSubstitute;
using YourGamesList.Api.Model;
using YourGamesList.Api.Model.Requests.Users;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Contracts;
using YourGamesList.Contracts.Requests.Users;
using YourGamesList.Contracts.Responses;

namespace YourGamesList.Api.UnitTests.Model.Requests.Users;

public class UpdateSelfUserRequestTests
{
    private const int MaximumDescriptionLength = 10;
    private IOptions<RequestValidatorOptions> _options = null!;

    [SetUp]
    public void Setup()
    {
        _options = Substitute.For<IOptions<RequestValidatorOptions>>();
        _options.Value.Returns(new RequestValidatorOptions
        {
            Users = new UsersValidatorOptions
            {
                MaximumUserDescriptionLength = MaximumDescriptionLength
            }
        });
    }

    [Test]
    public void Validate_DescriptionOmitted_IsValid()
    {
        //ARRANGE
        var request = CreateRequest(new UpdateSelfUserRequestBody());

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void Validate_DescriptionCanBeCleared()
    {
        //ARRANGE
        var request = CreateRequest(new UpdateSelfUserRequestBody
        {
            Description = Optional<string?>.Some(null)
        });

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void Validate_DescriptionAtConfiguredLimit_IsValid()
    {
        //ARRANGE
        var request = CreateRequest(new UpdateSelfUserRequestBody
        {
            Description = Optional<string?>.Some(new string('a', MaximumDescriptionLength))
        });

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void Validate_DescriptionWithinConfiguredLimitAfterTrimming_IsValid()
    {
        //ARRANGE
        var request = CreateRequest(new UpdateSelfUserRequestBody
        {
            Description = Optional<string?>.Some($"  {new string('a', MaximumDescriptionLength)}  ")
        });

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void Validate_DescriptionExceedsConfiguredLimit_IsInvalid()
    {
        //ARRANGE
        var request = CreateRequest(new UpdateSelfUserRequestBody
        {
            Description = Optional<string?>.Some(new string('a', MaximumDescriptionLength + 1))
        });

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.False);
        result.ShouldHaveValidationErrorFor(x => x.Body.Description)
            .WithErrorCode(ErrorCodes.Users.InvalidUserDescription);
    }

    [Test]
    public void Validate_BodyMissing_ReturnsRequestBodyRequired()
    {
        //ARRANGE
        var request = CreateRequest(null!);

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.False);
        result.ShouldHaveValidationErrorFor(x => x.Body)
            .WithErrorCode(ErrorCodes.Validation.RequestBodyRequired);
    }

    [Test]
    public void Validate_UserInformationMissing_IsInvalid()
    {
        //ARRANGE
        var request = new UpdateSelfUserRequest
        {
            UserInformation = null!,
            Body = new UpdateSelfUserRequestBody()
        };

        //ACT
        var result = CreateValidator().TestValidate(request);

        //ASSERT
        Assert.That(result.IsValid, Is.False);
        result.ShouldHaveValidationErrorFor(x => x.UserInformation);
    }

    [Test]
    public void DeserializeRequest_DistinguishesOmittedAndNullDescription()
    {
        //ARRANGE
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        //ACT
        var omitted = JsonSerializer.Deserialize<UpdateSelfUserRequestBody>(
            """{}""",
            options);
        var explicitNull = JsonSerializer.Deserialize<UpdateSelfUserRequestBody>(
            """{"description":null}""",
            options);

        //ASSERT
        Assert.That(omitted?.Description.HasValue, Is.False);
        Assert.That(explicitNull?.Description.HasValue, Is.True);
        Assert.That(explicitNull?.Description.Value, Is.Null);
    }

    private static UpdateSelfUserRequest CreateRequest(UpdateSelfUserRequestBody body) => new()
    {
        UserInformation = new UserInformationToken
        {
            RawToken = "token",
            NormalizedUsername = "testuser",
            UserId = Guid.NewGuid()
        },
        Body = body
    };

    private UpdateSelfUserRequestValidator CreateValidator() => new(_options);
}
