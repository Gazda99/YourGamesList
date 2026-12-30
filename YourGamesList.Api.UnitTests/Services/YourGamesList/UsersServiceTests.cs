using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using YourGamesList.Api.Model;
using YourGamesList.Api.Services.YourGamesList;
using YourGamesList.Api.Services.YourGamesList.Model;
using YourGamesList.Contracts;
using YourGamesList.Database;
using YourGamesList.Database.Entity;
using YourGamesList.TestsUtils;

namespace YourGamesList.Api.UnitTests.Services.YourGamesList;

public class UsersServiceTests
{
    private ILogger<UsersService> _logger = null!;
    private YourGamesListDbContext _dbContext = null!;
    private FakeTimeProvider _timeProvider = null!;

    [SetUp]
    public void Setup()
    {
        _logger = Substitute.For<ILogger<UsersService>>();
        _timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));

        var options = new DbContextOptionsBuilder<YourGamesListDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _dbContext = new YourGamesListDbContext(options);
    }

    [TearDown]
    public void TearDown()
    {
        _dbContext.Database.EnsureDeleted();
        _dbContext.Dispose();
    }

    [Test]
    public async Task GetSelfUser_UserExists_ReturnsMappedUser()
    {
        var userId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        var dateOfBirth = new DateOnly(1995, 3, 14);
        const string username = "testuser";
        const string description = "A test description";
        var gamesListCreatedAt = createdAt.AddMinutes(1);
        const string gamesListName = "Completed games";
        const string gamesListDescription = "Games I finished";
        var gamesListId = Guid.NewGuid();
        _dbContext.Users.Add(new User
        {
            Id = userId,
            CreatedAt = createdAt,
            DateOfBirth = dateOfBirth,
            Description = description,
            Email = "test@example.com",
            PasswordHash = "password-hash",
            SecurityStamp = "test-security-stamp",
            UserStatus = UserStatus.Active,
            Username = username,
            NormalizedUsername = username.ToLowerInvariant()
        });
        _dbContext.GamesLists.Add(new GamesList
        {
            Id = gamesListId,
            CreatedAt = gamesListCreatedAt,
            Editable = true,
            Description = gamesListDescription,
            IsPrivate = false,
            Name = gamesListName,
            NormalizedName = gamesListName.ToLowerInvariant(),
            UserId = userId
        });
        await _dbContext.SaveChangesAsync();

        var service = CreateService();
        var parameters = new UserGetSelfParams
        {
            UserInformation = CreateUserInformation(userId)
        };

        var result = await service.GetSelfUser(parameters);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.Id, Is.EqualTo(userId));
        Assert.That(result.Value.CreatedAt, Is.EqualTo(createdAt));
        Assert.That(result.Value.Username, Is.EqualTo(username));
        Assert.That(result.Value.Description, Is.EqualTo(description));
        Assert.That(result.Value.DateOfBirth, Is.EqualTo(dateOfBirth));

        var gamesList = result.Value.GamesLists.Single();
        Assert.That(gamesList.Id, Is.EqualTo(gamesListId));
        Assert.That(gamesList.CreatedAt, Is.EqualTo(gamesListCreatedAt));
        Assert.That(gamesList.Description, Is.EqualTo(gamesListDescription));
        Assert.That(gamesList.IsPrivate, Is.False);
        Assert.That(gamesList.Editable, Is.True);
        Assert.That(gamesList.ModifiedAt, Is.Null);
        Assert.That(gamesList.Name, Is.EqualTo(gamesListName));
        Assert.That(gamesList.GameListEntries, Is.Empty);
    }

    [Test]
    public async Task GetSelfUser_UserDoesNotExist_ReturnsUserNotFound()
    {
        var service = CreateService();
        var parameters = new UserGetSelfParams
        {
            UserInformation = CreateUserInformation(Guid.NewGuid())
        };

        var result = await service.GetSelfUser(parameters);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(UsersError.UserNotFound));
        _logger.ReceivedLog(LogLevel.Information, "Cannot find user.");
    }

    [Test]
    public async Task UpdateSelfUser_DescriptionProvided_UpdatesDescriptionAndModifiedAt()
    {
        var userId = await SeedUser("Old description");
        var service = CreateService();

        var result = await service.UpdateSelfUser(new UpdateSelfUserParams
        {
            UserInformation = CreateUserInformation(userId),
            Description = Optional<string?>.Some("New description")
        });

        Assert.That(result.IsSuccess, Is.True);
        var user = await _dbContext.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
        Assert.That(user.Description, Is.EqualTo("New description"));
        Assert.That(user.ModifiedAt, Is.EqualTo(_timeProvider.GetUtcNow()));
    }

    [Test]
    public async Task UpdateSelfUser_DescriptionNull_ClearsDescription()
    {
        var userId = await SeedUser("Old description");
        var service = CreateService();

        var result = await service.UpdateSelfUser(new UpdateSelfUserParams
        {
            UserInformation = CreateUserInformation(userId),
            Description = Optional<string?>.Some(null)
        });

        Assert.That(result.IsSuccess, Is.True);
        var user = await _dbContext.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
        Assert.That(user.Description, Is.Null);
        Assert.That(user.ModifiedAt, Is.EqualTo(_timeProvider.GetUtcNow()));
    }

    [Test]
    public async Task UpdateSelfUser_DescriptionOmitted_DoesNotModifyUser()
    {
        var userId = await SeedUser("Old description");
        var service = CreateService();

        var result = await service.UpdateSelfUser(new UpdateSelfUserParams
        {
            UserInformation = CreateUserInformation(userId)
        });

        Assert.That(result.IsSuccess, Is.True);
        var user = await _dbContext.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
        Assert.That(user.Description, Is.EqualTo("Old description"));
        Assert.That(user.ModifiedAt, Is.Null);
    }

    [Test]
    public async Task UpdateSelfUser_SameDescription_DoesNotModifyUser()
    {
        var userId = await SeedUser("Old description");
        var service = CreateService();

        var result = await service.UpdateSelfUser(new UpdateSelfUserParams
        {
            UserInformation = CreateUserInformation(userId),
            Description = Optional<string?>.Some("Old description")
        });

        Assert.That(result.IsSuccess, Is.True);
        var user = await _dbContext.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
        Assert.That(user.Description, Is.EqualTo("Old description"));
        Assert.That(user.ModifiedAt, Is.Null);
    }

    [Test]
    public async Task UpdateSelfUser_UserDoesNotExist_ReturnsUserNotFound()
    {
        var service = CreateService();

        var result = await service.UpdateSelfUser(new UpdateSelfUserParams
        {
            UserInformation = CreateUserInformation(Guid.NewGuid()),
            Description = Optional<string?>.Some("New description")
        });

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(UsersError.UserNotFound));
        _logger.ReceivedLog(LogLevel.Information, "Cannot find user.");
    }

    private async Task<Guid> SeedUser(string? description)
    {
        var userId = Guid.NewGuid();
        const string username = "testuser";
        _dbContext.Users.Add(new User
        {
            Id = userId,
            CreatedAt = DateTimeOffset.UtcNow,
            DateOfBirth = new DateOnly(1995, 3, 14),
            Description = description,
            Email = "test@example.com",
            PasswordHash = "password-hash",
            SecurityStamp = "test-security-stamp",
            UserStatus = UserStatus.Active,
            Username = username,
            NormalizedUsername = username.ToLowerInvariant()
        });
        await _dbContext.SaveChangesAsync();
        _dbContext.ChangeTracker.Clear();
        return userId;
    }

    private UsersService CreateService()
    {
        return new UsersService(_logger, _dbContext, _timeProvider);
    }

    private static UserInformationToken CreateUserInformation(Guid userId)
    {
        return new UserInformationToken
        {
            RawToken = "token",
            NormalizedUsername = "testuser",
            UserId = userId
        };
    }
}
