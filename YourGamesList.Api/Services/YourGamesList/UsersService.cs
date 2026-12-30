using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using YourGamesList.Api.Mapping;
using YourGamesList.Api.Services.YourGamesList.Model;
using YourGamesList.Common;
using YourGamesList.Contracts.Dto;
using YourGamesList.Database;
using YourGamesList.Database.Entity;

namespace YourGamesList.Api.Services.YourGamesList;

public interface IUsersService
{
    /// <summary>
    /// Gets the current user's profile.
    /// </summary>
    public Task<CombinedResult<UserDto, UsersError>> GetSelfUser(UserGetSelfParams userGetSelfParams);

    /// <summary>
    /// Updates the current user's profile. Fields that are not provided are left unchanged.
    /// </summary>
    public Task<ErrorResult<UsersError>> UpdateSelfUser(UpdateSelfUserParams updateSelfUserParams);
}

public class UsersService : IUsersService
{
    private readonly ILogger<UsersService> _logger;
    private readonly YourGamesListDbContext _yglDbContext;
    private readonly TimeProvider _timeProvider;

    public UsersService(
        ILogger<UsersService> logger,
        YourGamesListDbContext yglDbContext,
        TimeProvider timeProvider
    )
    {
        _logger = logger;
        _yglDbContext = yglDbContext;
        _timeProvider = timeProvider;
    }

    public async Task<CombinedResult<UserDto, UsersError>> GetSelfUser(UserGetSelfParams userGetSelfParams)
    {
        var userId = userGetSelfParams.UserInformation.UserId;

        var getUserRes = await FindUser(userId);
        if (getUserRes.IsFailure)
        {
            _logger.LogInformation("Cannot find user.");
            return CombinedResult<UserDto, UsersError>.Failure(getUserRes.Error);
        }

        var user = getUserRes.Value;
        return CombinedResult<UserDto, UsersError>.Success(user.ToDto());
    }

    public async Task<ErrorResult<UsersError>> UpdateSelfUser(UpdateSelfUserParams updateSelfUserParams)
    {
        var userId = updateSelfUserParams.UserInformation.UserId;
        var user = await _yglDbContext.Users.FirstOrDefaultAsync(x => x.Id == userId);

        if (user == null)
        {
            _logger.LogInformation("Cannot find user.");
            return ErrorResult<UsersError>.Failure(UsersError.UserNotFound);
        }

        var descriptionChanged = updateSelfUserParams.Description.HasValue && updateSelfUserParams.Description.Value != user.Description;

        if (!descriptionChanged)
        {
            return ErrorResult<UsersError>.Success();
        }

        user.Description = updateSelfUserParams.Description.Value;
        user.ModifiedAt = _timeProvider.GetUtcNow();
        await _yglDbContext.SaveChangesAsync();

        return ErrorResult<UsersError>.Success();
    }

    private async Task<CombinedResult<User, UsersError>> FindUser(Guid userId)
    {
        var user = await _yglDbContext.Users
            .AsNoTracking()
            .AsSplitQuery()
            .Include(user => user.GamesLists)
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (user == null)
        {
            return CombinedResult<User, UsersError>.Failure(UsersError.UserNotFound);
        }

        return CombinedResult<User, UsersError>.Success(user);
    }
}