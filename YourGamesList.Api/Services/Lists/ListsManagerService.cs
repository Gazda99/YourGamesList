using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using YourGamesList.Api.Mapping;
using YourGamesList.Api.Services.Games;
using YourGamesList.Api.Services.Games.Model;
using YourGamesList.Api.Services.Lists.Model;
using YourGamesList.Common;
using YourGamesList.Contracts.Dto;
using YourGamesList.Database;
using YourGamesList.Database.Entity;

namespace YourGamesList.Api.Services.Lists;

public interface IListsManagerService
{
    #region Lists

    /// <summary>
    /// Creates a list for the current user.
    /// </summary>
    Task<CombinedResult<Guid, ListsError>> Create(AddListParams addListParams);

    /// <summary>
    /// Gets a single list with its entries. Private lists are returned only to their owner.
    /// </summary>
    Task<CombinedResult<GamesListDto, ListsError>> Get(GetListParams getListParams);

    /// <summary>
    /// Updates metadata on a list owned by the current user.
    /// </summary>
    Task<ErrorResult<ListsError>> Update(UpdateListParams updateListParams);

    /// <summary>
    /// Deletes a list owned by the current user.
    /// </summary>
    Task<ErrorResult<ListsError>> Delete(DeleteListParams deleteListParams);

    /// <summary>
    /// Gets the current user's lists.
    /// </summary>
    Task<CombinedResult<List<GamesListDto>, ListsError>> GetSelf(GetSelfListParams getSelfListParams);

    /// <summary>
    /// Searches visible lists by owner username or list name.
    /// </summary>
    Task<List<GamesListDto>> Search(SearchListsParams searchListsParams);

    #endregion

    #region Game list entries

    /// <summary>
    /// Adds a game to a list owned by the current user.
    /// </summary>
    Task<CombinedResult<Guid, ListsError>> AddGameListEntry(AddGameListEntryParams addParams);

    /// <summary>
    /// Gets a single game entry. Entries of private lists are returned only to the list owner.
    /// </summary>
    Task<CombinedResult<GamesListEntryDto, ListsError>> GetGameListEntry(GetGameListEntryParams getParams);

    /// <summary>
    /// Updates a game entry in a list owned by the current user.
    /// </summary>
    Task<ErrorResult<ListsError>> UpdateGameListEntry(UpdateGameListEntryParams updateParams);

    /// <summary>
    /// Removes a game from a list owned by the current user.
    /// </summary>
    Task<ErrorResult<ListsError>> RemoveGameListEntry(RemoveGameListEntryParams removeParams);

    /// <summary>
    /// Copies or moves a game entry (including its ownership info) to another list owned by the current user.
    /// Returns the id of the entry in the target list.
    /// </summary>
    Task<CombinedResult<Guid, ListsError>> TransferGameListEntry(TransferGameListEntryParams transferParams);

    #endregion

    #region OwnershipInfo

    /// <summary>
    /// Adds ownership info to a game entry in a list owned by the current user.
    /// </summary>
    Task<CombinedResult<Guid, ListsError>> AddOwnershipInfo(AddOwnershipInfoParams addParams);

    /// <summary>
    /// Updates ownership info on a game entry in a list owned by the current user.
    /// </summary>
    Task<ErrorResult<ListsError>> UpdateOwnershipInfo(UpdateOwnershipInfoParams updateParams);

    /// <summary>
    /// Removes ownership info from a game entry in a list owned by the current user.
    /// </summary>
    Task<ErrorResult<ListsError>> RemoveOwnershipInfo(RemoveOwnershipInfoParams removeParams);

    #endregion
}

public class ListsManagerService : IListsManagerService
{
    private readonly ILogger<ListsManagerService> _logger;
    private readonly YourGamesListDbContext _yglDbContext;
    private readonly TimeProvider _timeProvider;
    private readonly IGamesService _gamesService;

    public ListsManagerService(
        ILogger<ListsManagerService> logger,
        YourGamesListDbContext yglDbContext,
        TimeProvider timeProvider,
        IGamesService gamesService)
    {
        _logger = logger;
        _yglDbContext = yglDbContext;
        _timeProvider = timeProvider;
        _gamesService = gamesService;
    }

    #region Lists

    public async Task<CombinedResult<Guid, ListsError>> Create(AddListParams addListParams)
    {
        var userId = addListParams.UserInformation.UserId;
        var user = await _yglDbContext.Users.FirstOrDefaultAsync(x => x.Id == userId);
        if (user == null)
        {
            _logger.LogInformation("Cannot find user.");
            return CombinedResult<Guid, ListsError>.Failure(ListsError.UserNotFound);
        }

        var normalizedName = addListParams.Name.ToLowerInvariant();
        var listAlreadyExists = await _yglDbContext.GamesLists
            .AnyAsync(list => list.UserId == userId && list.NormalizedName == normalizedName);
        if (listAlreadyExists)
        {
            _logger.LogInformation("User already has a list named {ListName}.", addListParams.Name);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.ListAlreadyExists);
        }

        var gamesList = new GamesList
        {
            CreatedAt = _timeProvider.GetUtcNow(),
            Editable = true,
            Description = addListParams.Description,
            IsPrivate = addListParams.IsPrivate,
            IsStarred = addListParams.IsStarred,
            Name = addListParams.Name,
            NormalizedName = normalizedName,
            User = user
        };

        _yglDbContext.GamesLists.Add(gamesList);
        await _yglDbContext.SaveChangesAsync();

        return CombinedResult<Guid, ListsError>.Success(gamesList.Id);
    }


    public async Task<CombinedResult<GamesListDto, ListsError>> Get(GetListParams getListParams)
    {
        var userId = getListParams.UserInformation.UserId;

        var gamesList = await _yglDbContext.GamesLists
            .AsNoTracking()
            .AsSplitQuery()
            .Include(list => list.GamesListEntries)
            .ThenInclude(entry => entry.OwnershipInfo)
            .FirstOrDefaultAsync(list =>
                list.Id == getListParams.GamesListId &&
                (!list.IsPrivate || list.UserId == userId));

        if (gamesList == null)
        {
            _logger.LogInformation("Cannot find list {GamesListId} visible to the requesting user.", getListParams.GamesListId);
            return CombinedResult<GamesListDto, ListsError>.Failure(ListsError.ListNotFound);
        }

        var gamesListDto = gamesList.ToDto(includeEntries: true);
        await EnrichWithGames(gamesListDto.GameListEntries);

        return CombinedResult<GamesListDto, ListsError>.Success(gamesListDto);
    }


    public async Task<ErrorResult<ListsError>> Update(UpdateListParams updateListParams)
    {
        var userId = updateListParams.UserInformation.UserId;
        var gamesList = await _yglDbContext.GamesLists
            .FirstOrDefaultAsync(list => list.Id == updateListParams.Id && list.UserId == userId);

        if (gamesList == null)
        {
            _logger.LogInformation("Cannot find list {GamesListId} for the requesting user.", updateListParams.Id);
            return ErrorResult<ListsError>.Failure(ListsError.ListNotFound);
        }

        var nameChanged = updateListParams.Name != null && updateListParams.Name != gamesList.Name;
        var descriptionChanged = updateListParams.Description.HasValue && updateListParams.Description.Value != gamesList.Description;
        var privacyChanged = updateListParams.IsPrivate.HasValue && updateListParams.IsPrivate.Value != gamesList.IsPrivate;
        var starredChanged = updateListParams.IsStarred.HasValue && updateListParams.IsStarred.Value != gamesList.IsStarred;
        var protectedFieldChanged = nameChanged || descriptionChanged || privacyChanged;

        if (!protectedFieldChanged && !starredChanged)
        {
            return ErrorResult<ListsError>.Success();
        }

        // Starring is a personal marker and is allowed on protected lists; name, description and privacy are not.
        if (protectedFieldChanged && !gamesList.Editable)
        {
            _logger.LogInformation("Cannot edit protected list {GamesListId}.", updateListParams.Id);
            return ErrorResult<ListsError>.Failure(ListsError.ListCannotBeEdited);
        }

        if (nameChanged)
        {
            var normalizedName = updateListParams.Name!.ToLowerInvariant();
            var listAlreadyExists = await _yglDbContext.GamesLists
                .AnyAsync(list =>
                    list.UserId == userId &&
                    list.Id != gamesList.Id &&
                    list.NormalizedName == normalizedName);

            if (listAlreadyExists)
            {
                _logger.LogInformation("User already has a list named {ListName}.", updateListParams.Name);
                return ErrorResult<ListsError>.Failure(ListsError.ListAlreadyExists);
            }

            gamesList.Name = updateListParams.Name!;
            gamesList.NormalizedName = normalizedName;
        }

        if (descriptionChanged)
        {
            gamesList.Description = updateListParams.Description.Value;
        }

        if (privacyChanged)
        {
            gamesList.IsPrivate = updateListParams.IsPrivate!.Value;
        }

        if (starredChanged)
        {
            gamesList.IsStarred = updateListParams.IsStarred!.Value;
        }

        gamesList.ModifiedAt = _timeProvider.GetUtcNow();
        await _yglDbContext.SaveChangesAsync();

        return ErrorResult<ListsError>.Success();
    }

    public async Task<ErrorResult<ListsError>> Delete(DeleteListParams deleteListParams)
    {
        var userId = deleteListParams.UserInformation.UserId;
        var gamesList = await _yglDbContext.GamesLists
            .FirstOrDefaultAsync(list => list.Id == deleteListParams.Id && list.UserId == userId);

        if (gamesList == null)
        {
            _logger.LogInformation("Cannot find list {GamesListId} for the requesting user.", deleteListParams.Id);
            return ErrorResult<ListsError>.Failure(ListsError.ListNotFound);
        }

        if (!gamesList.Editable)
        {
            _logger.LogInformation("Cannot remove protected list {GamesListId}.", deleteListParams.Id);
            return ErrorResult<ListsError>.Failure(ListsError.ListCannotBeDeleted);
        }

        _yglDbContext.GamesLists.Remove(gamesList);
        await _yglDbContext.SaveChangesAsync();

        return ErrorResult<ListsError>.Success();
    }

    public async Task<CombinedResult<List<GamesListDto>, ListsError>> GetSelf(GetSelfListParams getSelfListParams)
    {
        var userId = getSelfListParams.UserInformation.UserId;

        var user = await _yglDbContext.Users
            .AsNoTracking()
            .AsSplitQuery()
            .Include(user => user.GamesLists)
            .ThenInclude(list => list.GamesListEntries)
            .ThenInclude(listEntry => listEntry.OwnershipInfo)
            .FirstOrDefaultAsync(x => x.Id == userId);

        if (user == null)
        {
            _logger.LogInformation("Cannot find user.");
            return CombinedResult<List<GamesListDto>, ListsError>.Failure(ListsError.UserNotFound);
        }

        var gamesLists = user.GamesLists.Select(list => list.ToDto(includeEntries: true)).ToList();
        await EnrichWithGames(gamesLists.SelectMany(list => list.GameListEntries));

        return CombinedResult<List<GamesListDto>, ListsError>.Success(gamesLists);
    }

    public async Task<List<GamesListDto>> Search(SearchListsParams searchListsParams)
    {
        var ownerName = searchListsParams.OwnerName?.ToLowerInvariant();
        var listName = searchListsParams.ListName?.ToLowerInvariant();
        var gamesListsQuery = _yglDbContext.GamesLists
            .AsNoTracking()
            .Where(list => !list.IsPrivate || list.UserId == searchListsParams.UserInformation.UserId);

        if (ownerName != null)
        {
            gamesListsQuery = gamesListsQuery.Where(list => list.User.NormalizedUsername.Contains(ownerName));
        }

        if (listName != null)
        {
            gamesListsQuery = gamesListsQuery.Where(list => list.NormalizedName.Contains(listName));
        }

        if (searchListsParams.IncludeEntries)
        {
            gamesListsQuery = gamesListsQuery
                .AsSplitQuery()
                .Include(list => list.GamesListEntries)
                .ThenInclude(entry => entry.OwnershipInfo);
        }

        var gamesLists = await gamesListsQuery.ToListAsync();
        var gamesListDtos = gamesLists.Select(list => list.ToDto(searchListsParams.IncludeEntries)).ToList();

        if (searchListsParams.IncludeEntries)
        {
            await EnrichWithGames(gamesListDtos.SelectMany(list => list.GameListEntries));
        }

        return gamesListDtos;
    }

    #endregion

    #region Game list entries

    public async Task<CombinedResult<Guid, ListsError>> AddGameListEntry(AddGameListEntryParams addParams)
    {
        var userId = addParams.UserInformation.UserId;
        var gamesList = await _yglDbContext.GamesLists.FirstOrDefaultAsync(list => list.Id == addParams.GamesListId && list.UserId == userId);

        if (gamesList == null)
        {
            _logger.LogInformation("Cannot find list {GamesListId} for the requesting user.", addParams.GamesListId);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.ListNotFound);
        }

        var entryAlreadyExists = await _yglDbContext.GameListEntries.AnyAsync(entry => entry.GamesListId == gamesList.Id && entry.IgdbId == addParams.IgdbId);

        if (entryAlreadyExists)
        {
            _logger.LogInformation("Game {IgdbId} already exists in list {GamesListId}.", addParams.IgdbId, gamesList.Id);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.GameListEntryAlreadyExists);
        }

        // Only references to games that exist in IGDB are stored.
        var gameResult = await _gamesService.GetById(new GetGameParams { IgdbId = addParams.IgdbId });
        if (gameResult.IsFailure)
        {
            if (gameResult.Error is GamesError.GameNotFound)
            {
                _logger.LogInformation("Game {IgdbId} does not exist in IGDB. Not adding it to list {GamesListId}.", addParams.IgdbId, gamesList.Id);
                return CombinedResult<Guid, ListsError>.Failure(ListsError.GameNotFound);
            }

            _logger.LogWarning("Could not verify game {IgdbId} in IGDB. Not adding it to list {GamesListId}.", addParams.IgdbId, gamesList.Id);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.ExternalServiceUnavailable);
        }

        var entry = new GamesListEntry
        {
            Id = Guid.NewGuid(),
            CreatedAt = _timeProvider.GetUtcNow(),
            CompletionStatus = addParams.CompletionStatus.ToEntity(),
            Description = addParams.Description,
            IgdbId = addParams.IgdbId,
            Rating = addParams.Rating,
            IsStarred = addParams.IsStarred,
            GamesListId = gamesList.Id
        };

        _yglDbContext.GameListEntries.Add(entry);

        await _yglDbContext.SaveChangesAsync();

        return CombinedResult<Guid, ListsError>.Success(entry.Id);
    }

    public async Task<CombinedResult<GamesListEntryDto, ListsError>> GetGameListEntry(GetGameListEntryParams getParams)
    {
        var userId = getParams.UserInformation.UserId;
        var entry = await _yglDbContext.GameListEntries
            .AsNoTracking()
            .Include(gameListEntry => gameListEntry.OwnershipInfo)
            .FirstOrDefaultAsync(gameListEntry =>
                gameListEntry.Id == getParams.EntryId &&
                gameListEntry.GamesListId == getParams.GamesListId &&
                (!gameListEntry.GamesList.IsPrivate || gameListEntry.GamesList.UserId == userId));

        if (entry == null)
        {
            _logger.LogInformation("Cannot find game list entry {EntryId} in list {GamesListId} visible to the requesting user.", getParams.EntryId,
                getParams.GamesListId);
            return CombinedResult<GamesListEntryDto, ListsError>.Failure(ListsError.GameListEntryNotFound);
        }

        var entryDto = entry.ToDto();
        await EnrichWithGames([entryDto]);

        return CombinedResult<GamesListEntryDto, ListsError>.Success(entryDto);
    }

    public async Task<ErrorResult<ListsError>> UpdateGameListEntry(UpdateGameListEntryParams updateParams)
    {
        var userId = updateParams.UserInformation.UserId;
        var entry = await _yglDbContext.GameListEntries
            .FirstOrDefaultAsync(gameListEntry =>
                gameListEntry.Id == updateParams.Id &&
                gameListEntry.GamesListId == updateParams.GamesListId &&
                gameListEntry.GamesList.UserId == userId);

        if (entry == null)
        {
            _logger.LogInformation("Cannot find game list entry {EntryId} for the requesting user.", updateParams.Id);
            return ErrorResult<ListsError>.Failure(ListsError.GameListEntryNotFound);
        }

        var completionStatusChanged =
            updateParams.CompletionStatus.HasValue && updateParams.CompletionStatus.Value != entry.CompletionStatus.ToDto();
        var descriptionChanged = updateParams.Description.HasValue && updateParams.Description.Value != entry.Description;
        var ratingChanged = updateParams.Rating.HasValue && updateParams.Rating.Value != entry.Rating;
        var starredChanged = updateParams.IsStarred.HasValue && updateParams.IsStarred.Value != entry.IsStarred;

        if (!completionStatusChanged && !descriptionChanged && !ratingChanged && !starredChanged)
        {
            return ErrorResult<ListsError>.Success();
        }

        if (completionStatusChanged)
        {
            entry.CompletionStatus = updateParams.CompletionStatus.Value!.Value.ToEntity();
        }

        if (descriptionChanged)
        {
            entry.Description = updateParams.Description.Value;
        }

        if (ratingChanged)
        {
            entry.Rating = updateParams.Rating.Value;
        }

        if (starredChanged)
        {
            entry.IsStarred = updateParams.IsStarred.Value!.Value;
        }

        entry.ModifiedAt = _timeProvider.GetUtcNow();
        await _yglDbContext.SaveChangesAsync();
        return ErrorResult<ListsError>.Success();
    }

    public async Task<ErrorResult<ListsError>> RemoveGameListEntry(RemoveGameListEntryParams removeParams)
    {
        var userId = removeParams.UserInformation.UserId;
        var entry = await _yglDbContext.GameListEntries
            .FirstOrDefaultAsync(gameListEntry =>
                gameListEntry.Id == removeParams.Id &&
                gameListEntry.GamesListId == removeParams.GamesListId &&
                gameListEntry.GamesList.UserId == userId);

        if (entry == null)
        {
            _logger.LogInformation("Cannot find game list entry {EntryId} for the requesting user.", removeParams.Id);
            return ErrorResult<ListsError>.Failure(ListsError.GameListEntryNotFound);
        }

        _yglDbContext.GameListEntries.Remove(entry);
        await _yglDbContext.SaveChangesAsync();
        return ErrorResult<ListsError>.Success();
    }

    public async Task<CombinedResult<Guid, ListsError>> TransferGameListEntry(TransferGameListEntryParams transferParams)
    {
        var userId = transferParams.UserInformation.UserId;
        var entry = await _yglDbContext.GameListEntries
            .Include(gameListEntry => gameListEntry.OwnershipInfo)
            .FirstOrDefaultAsync(gameListEntry =>
                gameListEntry.Id == transferParams.Id &&
                gameListEntry.GamesListId == transferParams.GamesListId &&
                gameListEntry.GamesList.UserId == userId);

        if (entry == null)
        {
            _logger.LogInformation("Cannot find game list entry {EntryId} in list {GamesListId} for the requesting user.", transferParams.Id,
                transferParams.GamesListId);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.GameListEntryNotFound);
        }

        var targetListExists = await _yglDbContext.GamesLists.AnyAsync(list => list.Id == transferParams.TargetGamesListId && list.UserId == userId);

        if (!targetListExists)
        {
            _logger.LogInformation("Cannot find target list {GamesListId} for the requesting user.", transferParams.TargetGamesListId);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.ListNotFound);
        }

        var entryAlreadyExists = await _yglDbContext.GameListEntries.AnyAsync(gameListEntry =>
            gameListEntry.GamesListId == transferParams.TargetGamesListId &&
            gameListEntry.IgdbId == entry.IgdbId);

        if (entryAlreadyExists)
        {
            _logger.LogInformation("Game {IgdbId} already exists in target list {GamesListId}.", entry.IgdbId, transferParams.TargetGamesListId);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.GameListEntryAlreadyExists);
        }

        var now = _timeProvider.GetUtcNow();

        if (transferParams.Move)
        {
            _logger.LogInformation("Moving game list entry {EntryId} to list {GamesListId}.", entry.Id, transferParams.TargetGamesListId);
            entry.GamesListId = transferParams.TargetGamesListId;
            entry.ModifiedAt = now;
            await _yglDbContext.SaveChangesAsync();
            return CombinedResult<Guid, ListsError>.Success(entry.Id);
        }

        var copiedEntry = new GamesListEntry
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
            CompletionStatus = entry.CompletionStatus,
            Description = entry.Description,
            IgdbId = entry.IgdbId,
            Rating = entry.Rating,
            IsStarred = entry.IsStarred,
            GamesListId = transferParams.TargetGamesListId
        };

        foreach (var ownershipInfo in entry.OwnershipInfo)
        {
            copiedEntry.OwnershipInfo.Add(new OwnershipInfo
            {
                Id = Guid.NewGuid(),
                CreatedAt = now,
                IsLegit = ownershipInfo.IsLegit,
                Platform = ownershipInfo.Platform,
                GameDistribution = ownershipInfo.GameDistribution,
                WasEmulated = ownershipInfo.WasEmulated,
                EmulatedOn = ownershipInfo.EmulatedOn,
                GameListEntryId = copiedEntry.Id
            });
        }

        _logger.LogInformation("Copying game list entry {EntryId} to list {GamesListId} as {NewEntryId}.", entry.Id, transferParams.TargetGamesListId,
            copiedEntry.Id);
        _yglDbContext.GameListEntries.Add(copiedEntry);
        await _yglDbContext.SaveChangesAsync();

        return CombinedResult<Guid, ListsError>.Success(copiedEntry.Id);
    }

    #endregion

    #region OwnershipInfo

    public async Task<CombinedResult<Guid, ListsError>> AddOwnershipInfo(AddOwnershipInfoParams addParams)
    {
        var entryExists = await _yglDbContext.GameListEntries.AnyAsync(entry =>
            entry.Id == addParams.GameListEntryId &&
            entry.GamesListId == addParams.GamesListId &&
            entry.GamesList.UserId == addParams.UserInformation.UserId);

        if (!entryExists)
        {
            _logger.LogInformation("Cannot find game list entry {EntryId} in list {GamesListId} for the requesting user.", addParams.GameListEntryId,
                addParams.GamesListId);
            return CombinedResult<Guid, ListsError>.Failure(ListsError.GameListEntryNotFound);
        }

        var ownershipInfo = new OwnershipInfo
        {
            Id = Guid.NewGuid(),
            CreatedAt = _timeProvider.GetUtcNow(),
            IsLegit = addParams.IsLegit,
            Platform = addParams.Platform.ToEntity(),
            GameDistribution = addParams.GameDistribution.ToEntity(),
            WasEmulated = addParams.WasEmulated,
            EmulatedOn = addParams.EmulatedOn?.ToEntity(),
            GameListEntryId = addParams.GameListEntryId
        };

        _yglDbContext.OwnershipInfos.Add(ownershipInfo);
        await _yglDbContext.SaveChangesAsync();

        return CombinedResult<Guid, ListsError>.Success(ownershipInfo.Id);
    }

    public async Task<ErrorResult<ListsError>> UpdateOwnershipInfo(UpdateOwnershipInfoParams updateParams)
    {
        var entryExists = await _yglDbContext.GameListEntries.AnyAsync(entry =>
            entry.Id == updateParams.GameListEntryId &&
            entry.GamesListId == updateParams.GamesListId &&
            entry.GamesList.UserId == updateParams.UserInformation.UserId);

        if (!entryExists)
        {
            _logger.LogInformation("Cannot find game list entry {EntryId} in list {GamesListId} for the requesting user.", updateParams.GameListEntryId,
                updateParams.GamesListId);
            return ErrorResult<ListsError>.Failure(ListsError.GameListEntryNotFound);
        }

        var ownershipInfo = await _yglDbContext.OwnershipInfos.FirstOrDefaultAsync(info =>
            info.Id == updateParams.OwnershipInfoId &&
            info.GameListEntryId == updateParams.GameListEntryId);

        if (ownershipInfo == null)
        {
            _logger.LogInformation("Cannot find ownership info {OwnershipInfoId}.", updateParams.OwnershipInfoId);
            return ErrorResult<ListsError>.Failure(ListsError.OwnershipInfoNotFound);
        }

        var isLegitChanged = updateParams.IsLegit.HasValue && updateParams.IsLegit.Value != ownershipInfo.IsLegit;
        var platformChanged = updateParams.Platform.HasValue && updateParams.Platform.Value != ownershipInfo.Platform.ToDto();
        var gameDistributionChanged = updateParams.GameDistribution.HasValue &&
                                      updateParams.GameDistribution.Value != ownershipInfo.GameDistribution.ToDto();
        var wasEmulatedChanged = updateParams.WasEmulated.HasValue && updateParams.WasEmulated.Value != ownershipInfo.WasEmulated;
        var emulatedOnChanged = updateParams.EmulatedOn.HasValue && updateParams.EmulatedOn.Value != ownershipInfo.EmulatedOn?.ToDto();

        if (!isLegitChanged &&
            !platformChanged &&
            !gameDistributionChanged &&
            !wasEmulatedChanged &&
            !emulatedOnChanged)
        {
            return ErrorResult<ListsError>.Success();
        }

        var resultingWasEmulated = wasEmulatedChanged ? updateParams.WasEmulated.Value!.Value : ownershipInfo.WasEmulated;
        var resultingEmulatedOn = emulatedOnChanged ? updateParams.EmulatedOn.Value : ownershipInfo.EmulatedOn?.ToDto();

        if (!resultingWasEmulated && resultingEmulatedOn != null)
        {
            _logger.LogInformation("Cannot set emulator for ownership info {OwnershipInfoId} that was not emulated.", updateParams.OwnershipInfoId);
            return ErrorResult<ListsError>.Failure(ListsError.InvalidOwnershipInfoEmulation);
        }

        if (isLegitChanged)
        {
            ownershipInfo.IsLegit = updateParams.IsLegit.Value;
        }

        if (platformChanged)
        {
            ownershipInfo.Platform = updateParams.Platform.Value!.Value.ToEntity();
        }

        if (gameDistributionChanged)
        {
            ownershipInfo.GameDistribution = updateParams.GameDistribution.Value!.Value.ToEntity();
        }

        if (wasEmulatedChanged)
        {
            ownershipInfo.WasEmulated = updateParams.WasEmulated.Value!.Value;
        }

        if (emulatedOnChanged)
        {
            ownershipInfo.EmulatedOn = updateParams.EmulatedOn.Value?.ToEntity();
        }

        ownershipInfo.ModifiedAt = _timeProvider.GetUtcNow();
        await _yglDbContext.SaveChangesAsync();
        return ErrorResult<ListsError>.Success();
    }

    public async Task<ErrorResult<ListsError>> RemoveOwnershipInfo(RemoveOwnershipInfoParams removeParams)
    {
        var entryExists = await _yglDbContext.GameListEntries.AnyAsync(entry =>
            entry.Id == removeParams.GameListEntryId &&
            entry.GamesListId == removeParams.GamesListId &&
            entry.GamesList.UserId == removeParams.UserInformation.UserId);

        if (!entryExists)
        {
            _logger.LogInformation("Cannot find game list entry {EntryId} in list {GamesListId} for the requesting user.", removeParams.GameListEntryId,
                removeParams.GamesListId);
            return ErrorResult<ListsError>.Failure(ListsError.GameListEntryNotFound);
        }

        var ownershipInfo = await _yglDbContext.OwnershipInfos.FirstOrDefaultAsync(info =>
            info.Id == removeParams.OwnershipInfoId &&
            info.GameListEntryId == removeParams.GameListEntryId);

        if (ownershipInfo == null)
        {
            _logger.LogInformation("Cannot find ownership info {OwnershipInfoId}.", removeParams.OwnershipInfoId);
            return ErrorResult<ListsError>.Failure(ListsError.OwnershipInfoNotFound);
        }

        _yglDbContext.OwnershipInfos.Remove(ownershipInfo);
        await _yglDbContext.SaveChangesAsync();
        return ErrorResult<ListsError>.Success();
    }

    #endregion

    #region Games

    /// <summary>
    /// Fills <see cref="GamesListEntryDto.Game"/> for all given entries with a single games lookup.
    /// When the games lookup fails, all entries keep <c>Game = null</c>; the caller still gets its own data.
    /// </summary>
    private async Task EnrichWithGames(IEnumerable<GamesListEntryDto> entries)
    {
        var entriesList = entries.ToList();
        if (entriesList.Count == 0)
        {
            return;
        }

        var gamesResult = await _gamesService.GetByIds(entriesList.Select(entry => entry.IgdbId));
        if (gamesResult.IsFailure)
        {
            _logger.LogWarning("Games lookup failed with {GamesError}. Returning {EntriesCount} list entries without game data.",
                gamesResult.Error, entriesList.Count);
            return;
        }

        foreach (var entry in entriesList)
        {
            entry.Game = gamesResult.Value.GetValueOrDefault(entry.IgdbId);
        }
    }

    #endregion
}
