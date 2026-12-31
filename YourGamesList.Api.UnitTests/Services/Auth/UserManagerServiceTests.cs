using System;
using System.Linq;
using System.Threading.Tasks;
using AutoFixture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using YourGamesList.Api.Model;
using YourGamesList.Api.Services.Auth;
using YourGamesList.Api.Services.Auth.Model;
using YourGamesList.Api.Services.Auth.Options;
using YourGamesList.Api.Services.Lists;
using YourGamesList.Common;
using YourGamesList.Database;
using YourGamesList.Database.Entity;
using YourGamesList.TestsUtils;

namespace YourGamesList.Api.UnitTests.Services.Auth;

public class UserManagerServiceTests
{
    private IFixture _fixture;
    private ILogger<UserManagerService> _logger;
    private IOptions<UserManagerServiceOptions> _options;
    private IPasswordHasher _passwordHasher;
    private FakeTimeProvider _timeProvider;
    private IVerificationTokenHasher _verificationTokenHasher;
    private IVerificationEmailQueue _verificationEmailQueue;
    private ITokenProvider _tokenProvider;
    private IDefaultListsCreator _defaultListsCreator;
    private YourGamesListDbContext _dbContext;

    [SetUp]
    public void Setup()
    {
        _fixture = new Fixture();
        _fixture.Customize<DateOnly>(composer => composer.FromFactory(() => DateOnly.FromDateTime(_fixture.Create<DateTime>())));
        _logger = Substitute.For<ILogger<UserManagerService>>();
        _options = Substitute.For<IOptions<UserManagerServiceOptions>>();
        _passwordHasher = Substitute.For<IPasswordHasher>();
        _timeProvider = new FakeTimeProvider();
        _verificationTokenHasher = Substitute.For<IVerificationTokenHasher>();
        _verificationEmailQueue = Substitute.For<IVerificationEmailQueue>();
        _verificationEmailQueue.TryEnqueue(Arg.Any<VerificationEmailMessage>()).Returns(true);
        _tokenProvider = Substitute.For<ITokenProvider>();
        _defaultListsCreator = Substitute.For<IDefaultListsCreator>();

        var optionsBuilder = new DbContextOptionsBuilder<YourGamesListDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString());

        _dbContext = new YourGamesListDbContext(optionsBuilder.Options);

        _options.Value.Returns(new UserManagerServiceOptions
        {
            EnableEmailConfirmation = false,
            DefaultPendingUserExpiryInMinutes = 1440,
            DefaultEmailVerificationExpiryInMinutes = 1440
        });
    }

    [TearDown]
    public void TearDown()
    {
        _dbContext.Database.EnsureDeleted();
        _dbContext.Dispose();
    }

    #region Login

    [Test]
    public async Task Login_UserNotFound_ReturnsNoUserFoundError()
    {
        //ARRANGE
        var dto = _fixture.Create<UserLoginParams>();
        var service = CreateService();

        //ACT
        var res = await service.Login(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.NoUserFound));
        _logger.ReceivedLog(LogLevel.Information, "Not user found.");
    }

    [Test]
    public async Task Login_UserStatusPending_ReturnsUserNotActiveEmailActivationError()
    {
        //ARRANGE
        const string username = "testuser";
        const string password = "password123";
        const string hashedPassword = "hashed_password";
        var user = CreateUser(username: username, passwordHash: hashedPassword, status: UserStatus.Pending);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(true);

        var dto = new UserLoginParams()
        {
            Username = username,
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Login(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UserNotActiveEmailActivation));
        _logger.ReceivedLog(LogLevel.Information, $"User status is {nameof(UserStatus.Pending)}.");
        _tokenProvider.DidNotReceiveWithAnyArgs().CreateToken(default!, default, default!);
    }

    [TestCase(UserStatus.Inactive)]
    [TestCase(UserStatus.ToBeRemoved)]
    public async Task Login_UserStatusNotActive_ReturnsUserNotActiveError(UserStatus status)
    {
        //ARRANGE
        const string username = "testuser";
        const string password = "password123";
        const string hashedPassword = "hashed_password";
        var userId = Guid.NewGuid();
        var user = CreateUser(id: userId, username: username, passwordHash: hashedPassword, status: status);
        user.LastLoginDate = null;
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(true);

        var dto = new UserLoginParams()
        {
            Username = username,
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Login(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UserNotActive));
        _logger.ReceivedLog(LogLevel.Information, $"User status is {status}. Login is not allowed.");
        _tokenProvider.DidNotReceiveWithAnyArgs().CreateToken(default!, default, default!);

        var dbUser = await _dbContext.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        Assert.That(dbUser.LastLoginDate, Is.Null);
    }

    [TestCase(UserStatus.Pending)]
    [TestCase(UserStatus.Inactive)]
    [TestCase(UserStatus.ToBeRemoved)]
    public async Task Login_UserStatusNotActiveAndInvalidPassword_ReturnsUnauthorizedUserError(UserStatus status)
    {
        //ARRANGE
        const string username = "testuser";
        const string password = "wrong_password";
        const string hashedPassword = "hashed_password";
        var user = CreateUser(username: username, passwordHash: hashedPassword, status: status);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(false);

        var dto = new UserLoginParams()
        {
            Username = username,
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Login(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UnauthorizedUser));
        _logger.ReceivedLog(LogLevel.Information, "Password does not match.");
    }

    [Test]
    public async Task Login_InvalidPassword_ReturnsUnauthorizedUserError()
    {
        //ARRANGE
        const string username = "testuser";
        const string password = "wrong_password";
        const string hashedPassword = "hashed_password";

        var user = CreateUser(username: username, passwordHash: hashedPassword, status: UserStatus.Active);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(false);

        var dto = new UserLoginParams()
        {
            Username = username,
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Login(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UnauthorizedUser));
        _logger.ReceivedLog(LogLevel.Information, "Password does not match.");
    }

    [Test]
    public async Task Login_ValidCredentials_ReturnsTokenAndUpdateLastLoginDate()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);

        const string username = "testuser";
        const string password = "correct_password";
        const string hashedPassword = "hashed_password";
        var expectedToken = new IssuedToken("jwt_token_sample", now.AddHours(2));

        var userId = Guid.NewGuid();
        var user = CreateUser(id: userId, username: username, passwordHash: hashedPassword, status: UserStatus.Active);
        user.LastLoginDate = null;

        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(true);
        _tokenProvider.CreateToken(username, userId, user.SecurityStamp).Returns(expectedToken);

        var dto = new UserLoginParams()
        {
            Username = username,
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Login(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value, Is.EqualTo(expectedToken));

        var dbUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId);
        Assert.That(dbUser, Is.Not.Null);
        Assert.That(dbUser.LastLoginDate, Is.EqualTo(now));
        _logger.ReceivedLog(LogLevel.Information, "Created new user token. User logged in.");
    }

    [Test]
    public async Task Login_UsernameWithDifferentCasing_CreatesTokenWithNormalizedUsername()
    {
        //ARRANGE
        const string storedUsername = "TestUser";
        const string password = "correct_password";
        const string hashedPassword = "hashed_password";
        var expectedToken = new IssuedToken("jwt_token_sample", _timeProvider.GetUtcNow().AddHours(2));
        const string normalizedUsername = "testuser";

        var userId = Guid.NewGuid();
        var user = CreateUser(id: userId, username: storedUsername, passwordHash: hashedPassword, status: UserStatus.Active);

        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(true);
        _tokenProvider.CreateToken(normalizedUsername, userId, user.SecurityStamp).Returns(expectedToken);

        var dto = new UserLoginParams()
        {
            Username = "tESTuSER",
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Login(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value, Is.EqualTo(expectedToken));
        _tokenProvider.Received(1).CreateToken(normalizedUsername, userId, user.SecurityStamp);
    }

    #endregion

    #region Register

    [Test]
    public async Task Register_EmailAlreadyExists_ReturnsEmailAlreadyTaken()
    {
        //ARRANGE
        const string email = "existing@example.com";
        await _dbContext.Users.AddAsync(CreateUser(username: "otheruser", email: email));
        await _dbContext.SaveChangesAsync();

        var dto = new UserRegisterParams()
        {
            Username = "newUser",
            Email = email,
            Password = "password123",
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20))
        };
        var service = CreateService();

        //ACT
        var res = await service.Register(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.EmailAlreadyTaken));
        _logger.ReceivedLog(LogLevel.Information, "Email already registered.");
    }

    [Test]
    public async Task Register_UsernameAlreadyExists_ReturnsUsernameAlreadyTaken()
    {
        //ARRANGE
        const string username = "existinguser";
        await _dbContext.Users.AddAsync(CreateUser(username: username, email: "other@example.com"));
        await _dbContext.SaveChangesAsync();

        var dto = new UserRegisterParams()
        {
            Username = username,
            Email = "new@example.com",
            Password = "password123",
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20))
        };
        var service = CreateService();

        //ACT
        var res = await service.Register(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UsernameAlreadyTaken));
        _logger.ReceivedLog(LogLevel.Information, "Username already registered.");
    }

    [Test]
    public async Task Register_UsernameDiffersOnlyByCase_ReturnsUsernameAlreadyTaken()
    {
        //ARRANGE
        await _dbContext.Users.AddAsync(CreateUser(username: "ExistingUser", email: "other@example.com"));
        await _dbContext.SaveChangesAsync();

        var dto = new UserRegisterParams()
        {
            Username = "existinguser",
            Email = "new@example.com",
            Password = "password123",
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20))
        };
        var service = CreateService();

        //ACT
        var res = await service.Register(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UsernameAlreadyTaken));
        _logger.ReceivedLog(LogLevel.Information, "Username already registered.");
    }

    [Test]
    public async Task Register_PasswordHashingFails_ReturnsInternalServerError()
    {
        //ARRANGE
        var dto = _fixture.Create<UserRegisterParams>();
        _passwordHasher.HashPassword(Arg.Any<string>()).Returns(ValueResult<string>.Failure());

        var service = CreateService();

        //ACT
        var res = await service.Register(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.InternalServerError));
        _logger.ReceivedLog(LogLevel.Error, "Hashing of password failed.");
    }

    [Test]
    public async Task Register_EmailConfirmationDisabled_CreatesActiveUserAndReturnsSuccess()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);

        _options.Value.Returns(new UserManagerServiceOptions
        {
            EnableEmailConfirmation = false
        });

        _passwordHasher.HashPassword(Arg.Any<string>()).Returns(ValueResult<string>.Success("hashed_password"));

        var dto = new UserRegisterParams()
        {
            Username = "NewUser",
            Email = "new@example.com",
            Password = "password123",
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20))
        };
        var service = CreateService();

        //ACT
        var res = await service.Register(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);

        var dbUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Username == "NewUser");
        Assert.That(dbUser, Is.Not.Null);
        Assert.That(dbUser.NormalizedUsername, Is.EqualTo("newuser"));
        Assert.That(dbUser.UserStatus, Is.EqualTo(UserStatus.Active));
        Assert.That(dbUser.CreatedAt, Is.EqualTo(now));
        Assert.That(dbUser.ExpiryAt, Is.Null);
        Assert.That(dbUser.SecurityStamp, Is.Not.Null.And.Not.Empty);
        await _defaultListsCreator.Received(1).AddDefaultListsToGivenUser(_dbContext, dbUser);
        
        _logger.ReceivedLog(LogLevel.Information, $"Email confirmation is disabled. Proceeding with adding the User with status {nameof(UserStatus.Active)}");
        _logger.ReceivedLog(LogLevel.Information, "Added user to database");
    }

    [Test]
    public async Task Register_EmailConfirmationEnabled_EmailQueueFull_ReturnsInternalServerError()
    {
        //ARRANGE
        _options.Value.Returns(new UserManagerServiceOptions
        {
            EnableEmailConfirmation = true,
            DefaultPendingUserExpiryInMinutes = 60
        });

        _passwordHasher.HashPassword(Arg.Any<string>()).Returns(ValueResult<string>.Success("hashed_password"));
        _verificationTokenHasher.GenerateToken().Returns(("raw_token", "hashed_token"));
        _verificationEmailQueue.TryEnqueue(Arg.Any<VerificationEmailMessage>()).Returns(false);

        var dto = new UserRegisterParams()
        {
            Username = "NewUser",
            Email = "new@example.com",
            Password = "password123",
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20))
        };
        var service = CreateService();

        //ACT
        var res = await service.Register(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.InternalServerError));

        Assert.That(await _dbContext.Users.AnyAsync(), Is.False);
        Assert.That(await _dbContext.EmailVerifications.AnyAsync(), Is.False);
        await _defaultListsCreator.Received(1).AddDefaultListsToGivenUser(_dbContext, Arg.Any<User>());

        _logger.ReceivedLog(LogLevel.Information, $"Email confirmation is enabled. Proceeding with adding the User with status {nameof(UserStatus.Pending)}");
        _logger.ReceivedLog(LogLevel.Warning, "Email verification could not be queued!");
        _logger.ReceivedLog(LogLevel.Information, "Removed user from database after failed email verification queueing.");
    }

    [Test]
    public async Task Register_EmailConfirmationEnabled_SavesUserBeforeQueueingEmail()
    {
        //ARRANGE
        const string email = "new@example.com";
        _options.Value.Returns(new UserManagerServiceOptions
        {
            EnableEmailConfirmation = true,
            DefaultPendingUserExpiryInMinutes = 60,
            DefaultEmailVerificationExpiryInMinutes = 30
        });

        _passwordHasher.HashPassword(Arg.Any<string>()).Returns(ValueResult<string>.Success("hashed_password"));
        _verificationTokenHasher.GenerateToken().Returns(("raw_token", "hashed_token"));

        var userSavedBeforeEmail = false;
        var verificationSavedBeforeEmail = false;
        _verificationEmailQueue.TryEnqueue(Arg.Is<VerificationEmailMessage>(m => m.Email == email && m.RawToken == "raw_token")).Returns(_ =>
        {
            userSavedBeforeEmail = _dbContext.Users.AsNoTracking().Any(u => u.Email == email);
            verificationSavedBeforeEmail = _dbContext.EmailVerifications.AsNoTracking().Any(v => v.Token == "hashed_token");
            return true;
        });
        var service = CreateService();

        //ACT
        var res = await service.Register(CreateRegisterParams("NewUser", email));

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(userSavedBeforeEmail, Is.True);
        Assert.That(verificationSavedBeforeEmail, Is.True);
    }

    [Test]
    public async Task Register_EmailConfirmationEnabled_EmailQueued_CreatesPendingUserAndVerification()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        var username = "NewUser2137";
        var password = "password123";
        var email = "email@com.pl";
        var rawToken = _fixture.Create<string>();
        _timeProvider.SetUtcNow(now);

        _options.Value.Returns(new UserManagerServiceOptions
        {
            EnableEmailConfirmation = true,
            DefaultPendingUserExpiryInMinutes = 60,
            DefaultEmailVerificationExpiryInMinutes = 30
        });

        _passwordHasher.HashPassword(password).Returns(ValueResult<string>.Success("hashed_password"));
        _verificationTokenHasher.GenerateToken().Returns((rawToken, "hashed_token_123"));

        var dto = new UserRegisterParams()
        {
            Username = username,
            Email = email,
            Password = password,
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20))
        };
        var service = CreateService();

        //ACT
        var res = await service.Register(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        var dbUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Username == username);
        Assert.That(dbUser, Is.Not.Null);
        
        Assert.That(res.Value, Is.EqualTo(dbUser.Id));

        Assert.That(dbUser.NormalizedUsername, Is.EqualTo("newuser2137"));
        Assert.That(dbUser.UserStatus, Is.EqualTo(UserStatus.Pending));
        Assert.That(dbUser.ExpiryAt, Is.EqualTo(now + TimeSpan.FromMinutes(60)));

        var dbVerification = await _dbContext.EmailVerifications.FirstOrDefaultAsync(ev => ev.UserId == dbUser.Id);
        Assert.That(dbVerification, Is.Not.Null);
        Assert.That(dbVerification.Token, Is.EqualTo("hashed_token_123"));
        Assert.That(dbVerification.ExpiryAt, Is.EqualTo(now + TimeSpan.FromMinutes(30)));
        await _defaultListsCreator.Received(1).AddDefaultListsToGivenUser(_dbContext, dbUser);
        _verificationEmailQueue.Received(1).TryEnqueue(new VerificationEmailMessage(dbUser.Id, email, username, rawToken));

        _logger.ReceivedLog(LogLevel.Information, $"Email confirmation is enabled. Proceeding with adding the User with status {nameof(UserStatus.Pending)}");
        _logger.ReceivedLog(LogLevel.Information, "Email verification queued.");
        _logger.ReceivedLog(LogLevel.Information, "Added user to database");
    }

    [Test]
    public async Task Register_ExpiredPendingUserWithSameEmail_ReplacesUserAndReturnsSuccess()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);
        const string email = "pending@example.com";
        var expiredUser = CreateUser(username: "olduser", email: email, status: UserStatus.Pending, expiryAt: now - TimeSpan.FromMinutes(1));
        await _dbContext.Users.AddAsync(expiredUser);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.HashPassword(Arg.Any<string>()).Returns(ValueResult<string>.Success("hashed_password"));
        var service = CreateService();

        //ACT
        var res = await service.Register(CreateRegisterParams("newUser", email));

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(await _dbContext.Users.AnyAsync(u => u.Id == expiredUser.Id), Is.False);
        var dbUser = await _dbContext.Users.SingleAsync(u => u.Email == email);
        Assert.That(dbUser.Id, Is.EqualTo(res.Value));
        Assert.That(dbUser.NormalizedUsername, Is.EqualTo("newuser"));
        _logger.ReceivedLog(LogLevel.Information, "Replacing 1 expired pending user(s).");
    }

    [Test]
    public async Task Register_ExpiredPendingUserWithSameUsername_ReplacesUserAndReturnsSuccess()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);
        var expiredUser = CreateUser(username: "NewUser", email: "old@example.com", status: UserStatus.Pending, expiryAt: now);
        await _dbContext.Users.AddAsync(expiredUser);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.HashPassword(Arg.Any<string>()).Returns(ValueResult<string>.Success("hashed_password"));
        var service = CreateService();

        //ACT
        var res = await service.Register(CreateRegisterParams("newuser", "new@example.com"));

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(await _dbContext.Users.AnyAsync(u => u.Id == expiredUser.Id), Is.False);
        var dbUser = await _dbContext.Users.SingleAsync(u => u.NormalizedUsername == "newuser");
        Assert.That(dbUser.Email, Is.EqualTo("new@example.com"));
        _logger.ReceivedLog(LogLevel.Information, "Replacing 1 expired pending user(s).");
    }

    [Test]
    public async Task Register_ExpiredPendingUsersMatchingEmailAndUsernameSeparately_RemovesBoth()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);
        var expiredByEmail = CreateUser(username: "first", email: "new@example.com", status: UserStatus.Pending, expiryAt: now - TimeSpan.FromHours(1));
        var expiredByUsername = CreateUser(username: "newuser", email: "second@example.com", status: UserStatus.Pending, expiryAt: now - TimeSpan.FromHours(1));
        await _dbContext.Users.AddRangeAsync(expiredByEmail, expiredByUsername);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.HashPassword(Arg.Any<string>()).Returns(ValueResult<string>.Success("hashed_password"));
        var service = CreateService();

        //ACT
        var res = await service.Register(CreateRegisterParams("newuser", "new@example.com"));

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        var users = await _dbContext.Users.ToListAsync();
        Assert.That(users, Has.Count.EqualTo(1));
        Assert.That(users[0].Id, Is.EqualTo(res.Value));
        _logger.ReceivedLog(LogLevel.Information, "Replacing 2 expired pending user(s).");
    }

    [Test]
    public async Task Register_NonExpiredPendingUserWithSameEmail_ReturnsEmailAlreadyTaken()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);
        const string email = "pending@example.com";
        await _dbContext.Users.AddAsync(CreateUser(username: "olduser", email: email, status: UserStatus.Pending, expiryAt: now + TimeSpan.FromMinutes(1)));
        await _dbContext.SaveChangesAsync();
        var service = CreateService();

        //ACT
        var res = await service.Register(CreateRegisterParams("newUser", email));

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.EmailAlreadyTaken));
        Assert.That(await _dbContext.Users.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Register_PendingUserWithoutExpiry_ReturnsUsernameAlreadyTaken()
    {
        //ARRANGE
        _timeProvider.SetUtcNow(DateTimeOffset.UtcNow);
        await _dbContext.Users.AddAsync(CreateUser(username: "newuser", email: "old@example.com", status: UserStatus.Pending, expiryAt: null));
        await _dbContext.SaveChangesAsync();
        var service = CreateService();

        //ACT
        var res = await service.Register(CreateRegisterParams("newUser", "new@example.com"));

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UsernameAlreadyTaken));
    }

    [Test]
    public async Task Register_ExpiredPendingUserButActiveUserHasSameEmail_ReturnsEmailAlreadyTakenAndKeepsBoth()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);
        await _dbContext.Users.AddRangeAsync(
            CreateUser(username: "active", email: "new@example.com"),
            CreateUser(username: "newuser", email: "pending@example.com", status: UserStatus.Pending, expiryAt: now - TimeSpan.FromHours(1)));
        await _dbContext.SaveChangesAsync();
        var service = CreateService();

        //ACT
        var res = await service.Register(CreateRegisterParams("newuser", "new@example.com"));

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.EmailAlreadyTaken));
        Assert.That(await _dbContext.Users.CountAsync(), Is.EqualTo(2));
    }

    #endregion

    #region Delete

    [Test]
    public async Task Delete_UsernameDoesNotMatchDatabaseUser_ReturnsForbiddenUserError()
    {
        //ARRANGE
        var user = CreateUser(username: "victim");
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        var dto = new UserDeleteParams()
        {
            UserInformation = CreateUserInformation(user.Id, "attacker"),
            Username = "attacker",
            Password = "password"
        };
        var service = CreateService();

        //ACT
        var res = await service.Delete(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.ForbiddenUser));
        _passwordHasher.DidNotReceive().VerifyHashedPassword(Arg.Any<string>(), Arg.Any<string>());
        Assert.That(await _dbContext.Users.AnyAsync(u => u.Id == user.Id), Is.True);
        _logger.ReceivedLog(LogLevel.Information, "Requested username does not match authenticated user.");
    }

    [Test]
    public async Task Delete_UserNotFound_ReturnsNoUserFoundError()
    {
        //ARRANGE
        var dto = new UserDeleteParams()
        {
            UserInformation = CreateUserInformation(Guid.NewGuid(), "missing_user"),
            Username = "missing_user",
            Password = "password"
        };
        var service = CreateService();

        //ACT
        var res = await service.Delete(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.NoUserFound));
        _logger.ReceivedLog(LogLevel.Information, "Not user found.");
    }

    [Test]
    public async Task Delete_InvalidPassword_ReturnsUnauthorizedUserError()
    {
        //ARRANGE
        const string username = "user_to_delete";
        const string password = "wrong_password";
        const string hashedPassword = "hashed_password";

        var user = CreateUser(username: username, passwordHash: hashedPassword);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(false);

        var dto = new UserDeleteParams()
        {
            UserInformation = CreateUserInformation(user.Id, username),
            Username = username,
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Delete(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UnauthorizedUser));
        _logger.ReceivedLog(LogLevel.Information, "Password does not match.");
    }

    [Test]
    public async Task Delete_ValidUserAndPassword_RemovesUserAndReturnsSuccess()
    {
        //ARRANGE
        const string username = "user_to_delete";
        const string password = "correct_password";
        const string hashedPassword = "hashed_password";

        var user = CreateUser(username: username, passwordHash: hashedPassword);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(true);

        var dto = new UserDeleteParams()
        {
            UserInformation = CreateUserInformation(user.Id, username),
            Username = username,
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Delete(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);

        var dbUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Username == username);
        Assert.That(dbUser, Is.Null);
        _logger.ReceivedLog(LogLevel.Information, "Removed user from database.");
    }

    [Test]
    public async Task Delete_UsernameWithDifferentCasing_RemovesUserAndReturnsSuccess()
    {
        //ARRANGE
        const string username = "User_To_Delete";
        const string password = "correct_password";
        const string hashedPassword = "hashed_password";

        var user = CreateUser(username: username, passwordHash: hashedPassword);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();

        _passwordHasher.VerifyHashedPassword(password, hashedPassword).Returns(true);

        var dto = new UserDeleteParams()
        {
            UserInformation = CreateUserInformation(user.Id, "stale-token-username"),
            Username = username.ToUpperInvariant(),
            Password = password
        };
        var service = CreateService();

        //ACT
        var res = await service.Delete(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);

        var dbUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == user.Id);
        Assert.That(dbUser, Is.Null);
        _logger.ReceivedLog(LogLevel.Information, "Removed user from database.");
    }

    #endregion

    #region ConfirmEmail

    [Test]
    public async Task ConfirmEmail_TokenNotFound_ReturnsEmailVerificationInvalid()
    {
        //ARRANGE
        const string rawToken = "invalid_token";
        const string hashedToken = "hashed_invalid_token";

        _verificationTokenHasher.HashToken(rawToken.ToLower()).Returns(hashedToken);

        var dto = new ConfirmEmailParams()
        {
            Token = rawToken
        };
        var service = CreateService();

        //ACT
        var res = await service.ConfirmEmail(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.EmailVerificationInvalid));
        _logger.ReceivedLog(LogLevel.Information, "Email verification not found.");
    }

    [Test]
    public async Task ConfirmEmail_TokenExpired_RemovesTokenAndReturnsEmailVerificationExpired()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);

        const string rawToken = "expired_token";
        const string hashedToken = "hashed_expired_token";

        _verificationTokenHasher.HashToken(rawToken.ToLower()).Returns(hashedToken);

        var emailVerification = new EmailVerification
        {
            CreatedAt = now,
            Id = Guid.NewGuid(),
            Token = hashedToken,
            ExpiryAt = now.AddMinutes(-5),
            UserId = Guid.NewGuid()
        };
        await _dbContext.EmailVerifications.AddAsync(emailVerification);
        await _dbContext.SaveChangesAsync();

        var dto = new ConfirmEmailParams()
        {
            Token = rawToken
        };
        var service = CreateService();

        //ACT
        var res = await service.ConfirmEmail(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.EmailVerificationExpired));

        var dbVerification = await _dbContext.EmailVerifications.FirstOrDefaultAsync(x => x.Token == hashedToken);
        Assert.That(dbVerification, Is.Null);
        _logger.ReceivedLog(LogLevel.Information, "Email verification expired.");
    }

    [Test]
    public async Task ConfirmEmail_UserNotFound_ReturnsInternalServerError()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);

        const string rawToken = "valid_token";
        const string hashedToken = "hashed_valid_token";

        _verificationTokenHasher.HashToken(rawToken.ToLower()).Returns(hashedToken);

        var emailVerification = new EmailVerification
        {
            CreatedAt = now,
            Id = Guid.NewGuid(),
            Token = hashedToken,
            ExpiryAt = now.AddMinutes(30),
            UserId = Guid.NewGuid()
        };
        await _dbContext.EmailVerifications.AddAsync(emailVerification);
        await _dbContext.SaveChangesAsync();

        var dto = new ConfirmEmailParams()
        {
            Token = rawToken
        };
        var service = CreateService();

        //ACT
        var res = await service.ConfirmEmail(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.InternalServerError));
        _logger.ReceivedLog(LogLevel.Information, "User associated with email confirmation not found.");
    }

    [Test]
    public async Task ConfirmEmail_PendingUserExpired_ReturnsEmailVerificationExpired()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);

        const string rawToken = "valid_token";
        const string hashedToken = "hashed_valid_token";
        _verificationTokenHasher.HashToken(rawToken).Returns(hashedToken);

        var user = CreateUser(username: "pendinguser", status: UserStatus.Pending, expiryAt: now - TimeSpan.FromMinutes(1));
        await _dbContext.Users.AddAsync(user);
        await _dbContext.EmailVerifications.AddAsync(new EmailVerification
        {
            CreatedAt = now,
            Id = Guid.NewGuid(),
            Token = hashedToken,
            ExpiryAt = now.AddMinutes(30),
            UserId = user.Id
        });
        await _dbContext.SaveChangesAsync();
        var service = CreateService();

        //ACT
        var res = await service.ConfirmEmail(new ConfirmEmailParams { Token = rawToken });

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.EmailVerificationExpired));
        var dbUser = await _dbContext.Users.SingleAsync(u => u.Id == user.Id);
        Assert.That(dbUser.UserStatus, Is.EqualTo(UserStatus.Pending));
        Assert.That(await _dbContext.EmailVerifications.AnyAsync(x => x.Token == hashedToken), Is.True);
        _logger.ReceivedLog(LogLevel.Information, "User associated with email confirmation has expired.");
    }

    [Test]
    public async Task ConfirmEmail_ValidToken_ActivatesUserRemovesVerificationAndReturnsSuccess()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);

        const string rawToken = "valid_token";
        const string hashedToken = "hashed_valid_token";

        _verificationTokenHasher.HashToken(rawToken.ToLower()).Returns(hashedToken);

        var user = CreateUser(username: "pendinguser", status: UserStatus.Pending);
        user.ExpiryAt = now.AddHours(24);
        await _dbContext.Users.AddAsync(user);

        var emailVerification = new EmailVerification
        {
            CreatedAt = now,
            Id = Guid.NewGuid(),
            Token = hashedToken,
            ExpiryAt = now.AddMinutes(30),
            UserId = user.Id
        };
        await _dbContext.EmailVerifications.AddAsync(emailVerification);
        await _dbContext.SaveChangesAsync();

        var dto = new ConfirmEmailParams()
        {
            Token = rawToken
        };
        var service = CreateService();

        //ACT
        var res = await service.ConfirmEmail(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);

        var dbUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == user.Id);
        Assert.That(dbUser, Is.Not.Null);
        Assert.That(dbUser.UserStatus, Is.EqualTo(UserStatus.Active));
        Assert.That(dbUser.ExpiryAt, Is.Null);
        Assert.That(dbUser.ModifiedAt, Is.EqualTo(now));

        var dbVerification = await _dbContext.EmailVerifications.FirstOrDefaultAsync(x => x.Token == hashedToken);
        Assert.That(dbVerification, Is.Null);
        _logger.ReceivedLog(LogLevel.Information, $"Email confirmed. User {user.Id} is now {nameof(UserStatus.Active)}.");
    }

    #endregion

    #region ChangePassword

    [Test]
    public async Task ChangePassword_UserNotFound_ReturnsNoUserFoundError()
    {
        //ARRANGE
        var dto = CreateChangePasswordParams(Guid.NewGuid(), "missing_user", "current_password", "new_password");
        var service = CreateService();

        //ACT
        var res = await service.ChangePassword(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.NoUserFound));
        _passwordHasher.DidNotReceive().VerifyHashedPassword(Arg.Any<string>(), Arg.Any<string>());
        _logger.ReceivedLog(LogLevel.Information, "Not user found.");
    }

    [Test]
    public async Task ChangePassword_InvalidCurrentPassword_ReturnsUnauthorizedUserErrorAndKeepsCredentials()
    {
        //ARRANGE
        const string hashedPassword = "hashed_password";
        var user = CreateUser(passwordHash: hashedPassword);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();
        var originalStamp = user.SecurityStamp;

        _passwordHasher.VerifyHashedPassword("wrong_password", hashedPassword).Returns(false);

        var dto = CreateChangePasswordParams(user.Id, user.NormalizedUsername, "wrong_password", "new_password");
        var service = CreateService();

        //ACT
        var res = await service.ChangePassword(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.UnauthorizedUser));
        _passwordHasher.DidNotReceive().HashPassword(Arg.Any<string>());
        _tokenProvider.DidNotReceive().CreateToken(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>());

        var dbUser = await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id);
        Assert.That(dbUser.PasswordHash, Is.EqualTo(hashedPassword));
        Assert.That(dbUser.SecurityStamp, Is.EqualTo(originalStamp));
        _logger.ReceivedLog(LogLevel.Information, "Current password does not match.");
    }

    [Test]
    public async Task ChangePassword_HashingFails_ReturnsInternalServerErrorAndKeepsCredentials()
    {
        //ARRANGE
        const string hashedPassword = "hashed_password";
        var user = CreateUser(passwordHash: hashedPassword);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();
        var originalStamp = user.SecurityStamp;

        _passwordHasher.VerifyHashedPassword("current_password", hashedPassword).Returns(true);
        _passwordHasher.HashPassword("new_password").Returns(ValueResult<string>.Failure());

        var dto = CreateChangePasswordParams(user.Id, user.NormalizedUsername, "current_password", "new_password");
        var service = CreateService();

        //ACT
        var res = await service.ChangePassword(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.False);
        Assert.That(res.Error, Is.EqualTo(UserAuthError.InternalServerError));
        _tokenProvider.DidNotReceive().CreateToken(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>());

        var dbUser = await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id);
        Assert.That(dbUser.PasswordHash, Is.EqualTo(hashedPassword));
        Assert.That(dbUser.SecurityStamp, Is.EqualTo(originalStamp));
        _logger.ReceivedLog(LogLevel.Error, "Hashing of new password failed.");
    }

    [Test]
    public async Task ChangePassword_ValidRequest_UpdatesHashRotatesStampAndReturnsNewToken()
    {
        //ARRANGE
        var now = DateTimeOffset.UtcNow;
        _timeProvider.SetUtcNow(now);

        const string oldHash = "old_hash";
        const string newHash = "new_hash";
        var expectedToken = new IssuedToken("new_jwt_token", now.AddHours(2));
        var user = CreateUser(username: "TestUser", passwordHash: oldHash);
        await _dbContext.Users.AddAsync(user);
        await _dbContext.SaveChangesAsync();
        var originalStamp = user.SecurityStamp;

        _passwordHasher.VerifyHashedPassword("current_password", oldHash).Returns(true);
        _passwordHasher.HashPassword("new_password").Returns(ValueResult<string>.Success(newHash));
        _tokenProvider.CreateToken(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>()).Returns(expectedToken);

        var dto = CreateChangePasswordParams(user.Id, user.NormalizedUsername, "current_password", "new_password");
        var service = CreateService();

        //ACT
        var res = await service.ChangePassword(dto);

        //ASSERT
        Assert.That(res.IsSuccess, Is.True);
        Assert.That(res.Value, Is.EqualTo(expectedToken));

        var dbUser = await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id);
        Assert.That(dbUser.PasswordHash, Is.EqualTo(newHash));
        Assert.That(dbUser.SecurityStamp, Is.Not.Null.And.Not.Empty);
        Assert.That(dbUser.SecurityStamp, Is.Not.EqualTo(originalStamp));
        Assert.That(dbUser.ModifiedAt, Is.EqualTo(now));
        _tokenProvider.Received(1).CreateToken("testuser", user.Id, dbUser.SecurityStamp);
        _logger.ReceivedLog(LogLevel.Information, $"Password changed for user {user.Id}. Previously issued tokens are now invalid.");
    }

    #endregion

    private static User CreateUser(
        Guid? id = null,
        string username = "testuser",
        string email = "test@example.com",
        string passwordHash = "hashed_password",
        UserStatus status = UserStatus.Active,
        DateTimeOffset? expiryAt = null)
    {
        return new User
        {
            Id = id ?? Guid.NewGuid(),
            Username = username,
            NormalizedUsername = username.ToLowerInvariant(),
            Email = email,
            PasswordHash = passwordHash,
            SecurityStamp = "test-security-stamp",
            CreatedAt = DateTimeOffset.UtcNow,
            DateOfBirth = new DateOnly(2000, 1, 1),
            UserStatus = status,
            ExpiryAt = expiryAt
        };
    }

    private static UserRegisterParams CreateRegisterParams(string username, string email)
    {
        return new UserRegisterParams()
        {
            Username = username,
            Email = email,
            Password = "password123",
            DateOfBirth = new DateOnly(2000, 1, 1)
        };
    }

    private static UserInformationToken CreateUserInformation(Guid userId, string normalizedUsername)
    {
        return new UserInformationToken
        {
            RawToken = "token",
            NormalizedUsername = normalizedUsername,
            UserId = userId
        };
    }

    private static ChangePasswordParams CreateChangePasswordParams(Guid userId, string normalizedUsername, string currentPassword, string newPassword)
    {
        return new ChangePasswordParams()
        {
            UserInformation = CreateUserInformation(userId, normalizedUsername),
            CurrentPassword = currentPassword,
            NewPassword = newPassword
        };
    }

    private UserManagerService CreateService()
    {
        return new UserManagerService(
            _logger,
            _options,
            _dbContext,
            _passwordHasher,
            _timeProvider,
            _verificationTokenHasher,
            _verificationEmailQueue,
            _tokenProvider,
            _defaultListsCreator
        );
    }
}