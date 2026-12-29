using System;
using System.Collections.Generic;
using System.Linq;
using YourGamesList.Api.Mapping;
using YourGamesList.Contracts.Dto;
using YourGamesList.Database.Entity;

namespace YourGamesList.Api.UnitTests.Mapping;

/// <summary>
/// Enum tests guard against drift between database entity enums and API contract enums:
/// both directions are iterated, so a member added to only one side fails here.
/// </summary>
public class EntityToDtoMapperTests
{
    private const int UndefinedValue = 9999;

    #region Classes

    [Test]
    public void OwnershipInfo_ToDto_MapsAllFields()
    {
        //ARRANGE
        var ownership = CreateOwnershipInfo();

        //ACT
        var dto = ownership.ToDto();

        //ASSERT
        Assert.That(dto.Id, Is.EqualTo(ownership.Id));
        Assert.That(dto.IsLegit, Is.EqualTo(ownership.IsLegit));
        Assert.That(dto.Platform, Is.EqualTo(PlatformDto.PSP));
        Assert.That(dto.GameDistribution, Is.EqualTo(GameDistributionDto.Physical));
        Assert.That(dto.WasEmulated, Is.True);
        Assert.That(dto.EmulatedOn, Is.EqualTo(EmulatorDto.PPSSPP));
    }

    [Test]
    public void OwnershipInfo_ToDto_NullEmulator_MapsToNull()
    {
        //ARRANGE
        var ownership = CreateOwnershipInfo();
        ownership.WasEmulated = false;
        ownership.EmulatedOn = null;

        //ACT
        var dto = ownership.ToDto();

        //ASSERT
        Assert.That(dto.EmulatedOn, Is.Null);
    }

    [Test]
    public void GamesListEntry_ToDto_MapsAllFieldsAndOwnershipInfos()
    {
        //ARRANGE
        var entry = CreateEntry(Guid.NewGuid());
        var ownership = CreateOwnershipInfo();
        entry.OwnershipInfo.Add(ownership);

        //ACT
        var dto = entry.ToDto();

        //ASSERT
        Assert.That(dto.Id, Is.EqualTo(entry.Id));
        Assert.That(dto.GamesListId, Is.EqualTo(entry.GamesListId));
        Assert.That(dto.CreatedAt, Is.EqualTo(entry.CreatedAt));
        Assert.That(dto.ModifiedAt, Is.EqualTo(entry.ModifiedAt));
        Assert.That(dto.CompletionStatus, Is.EqualTo(CompletionStatusDto.Finished));
        Assert.That(dto.Description, Is.EqualTo(entry.Description));
        Assert.That(dto.IgdbId, Is.EqualTo(entry.IgdbId));
        Assert.That(dto.Rating, Is.EqualTo(entry.Rating));
        Assert.That(dto.IsStarred, Is.True);
        Assert.That(dto.OwnershipInfos.Select(x => x.Id), Is.EqualTo(new[] { ownership.Id }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void GamesList_ToDto_MapsAllFieldsAndEntriesOnlyWhenRequested(bool includeEntries)
    {
        //ARRANGE
        var list = CreateList();
        var entry = CreateEntry(list.Id);
        list.GamesListEntries.Add(entry);

        //ACT
        var dto = list.ToDto(includeEntries);

        //ASSERT
        Assert.That(dto.Id, Is.EqualTo(list.Id));
        Assert.That(dto.Name, Is.EqualTo(list.Name));
        Assert.That(dto.Description, Is.EqualTo(list.Description));
        Assert.That(dto.CreatedAt, Is.EqualTo(list.CreatedAt));
        Assert.That(dto.ModifiedAt, Is.EqualTo(list.ModifiedAt));
        Assert.That(dto.Editable, Is.EqualTo(list.Editable));
        Assert.That(dto.IsPrivate, Is.EqualTo(list.IsPrivate));
        Assert.That(dto.IsStarred, Is.True);
        Assert.That(dto.GameListEntries.Select(x => x.Id), Is.EqualTo(includeEntries ? new[] { entry.Id } : Array.Empty<Guid>()));
    }

    [Test]
    public void User_ToDto_MapsAllFieldsAndListsWithoutEntries()
    {
        //ARRANGE
        var user = new User
        {
            Id = Guid.NewGuid(),
            CreatedAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            DateOfBirth = new DateOnly(2000, 1, 1),
            Description = "About me",
            Email = "user@example.com",
            PasswordHash = "hash",
            SecurityStamp = "stamp",
            UserStatus = UserStatus.Active,
            Username = "Gamer",
            NormalizedUsername = "gamer"
        };
        var list = CreateList();
        list.GamesListEntries.Add(CreateEntry(list.Id));
        user.GamesLists.Add(list);

        //ACT
        var dto = user.ToDto();

        //ASSERT
        Assert.That(dto.Id, Is.EqualTo(user.Id));
        Assert.That(dto.CreatedAt, Is.EqualTo(user.CreatedAt));
        Assert.That(dto.Username, Is.EqualTo("Gamer"));
        Assert.That(dto.Description, Is.EqualTo(user.Description));
        Assert.That(dto.DateOfBirth, Is.EqualTo(user.DateOfBirth));
        Assert.That(dto.GamesLists.Select(x => x.Id), Is.EqualTo(new[] { list.Id }));
        Assert.That(dto.GamesLists.Single().GameListEntries, Is.Empty);
    }

    private static GamesList CreateList() => new()
    {
        Id = Guid.NewGuid(),
        CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        ModifiedAt = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
        Editable = true,
        IsPrivate = false,
        IsStarred = true,
        Name = "Favourites",
        NormalizedName = "favourites",
        Description = "Best games"
    };

    private static GamesListEntry CreateEntry(Guid gamesListId) => new()
    {
        Id = Guid.NewGuid(),
        CreatedAt = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero),
        ModifiedAt = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero),
        CompletionStatus = CompletionStatus.Finished,
        Description = "Great",
        IgdbId = 1942,
        Rating = 5,
        IsStarred = true,
        GamesListId = gamesListId
    };

    private static OwnershipInfo CreateOwnershipInfo() => new()
    {
        Id = Guid.NewGuid(),
        CreatedAt = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero),
        IsLegit = true,
        Platform = Platform.PSP,
        GameDistribution = GameDistribution.Physical,
        WasEmulated = true,
        EmulatedOn = Emulator.PPSSPP
    };

    #endregion

    #region CompletionStatus

    private static IEnumerable<CompletionStatus> CompletionStatusEntities() => Enum.GetValues<CompletionStatus>();
    private static IEnumerable<CompletionStatusDto> CompletionStatusDtos() => Enum.GetValues<CompletionStatusDto>();

    [TestCaseSource(nameof(CompletionStatusEntities))]
    public void CompletionStatus_EntityValue_MapsToSameNamedDtoAndBack(CompletionStatus entity)
    {
        //ACT
        var dto = entity.ToDto();

        //ASSERT
        Assert.That(dto.ToString(), Is.EqualTo(entity.ToString()));
        Assert.That((int) dto, Is.EqualTo((int) entity));
        Assert.That(dto.ToEntity(), Is.EqualTo(entity));
    }

    [TestCaseSource(nameof(CompletionStatusDtos))]
    public void CompletionStatus_DtoValue_MapsToSameNamedEntityAndBack(CompletionStatusDto dto)
    {
        //ACT
        var entity = dto.ToEntity();

        //ASSERT
        Assert.That(entity.ToString(), Is.EqualTo(dto.ToString()));
        Assert.That((int) entity, Is.EqualTo((int) dto));
        Assert.That(entity.ToDto(), Is.EqualTo(dto));
    }

    [Test]
    public void CompletionStatus_UndefinedValue_Throws()
    {
        //ASSERT
        Assert.Throws<ArgumentOutOfRangeException>(() => ((CompletionStatus) UndefinedValue).ToDto());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((CompletionStatusDto) UndefinedValue).ToEntity());
    }

    #endregion

    #region Platform

    private static IEnumerable<Platform> PlatformEntities() => Enum.GetValues<Platform>();
    private static IEnumerable<PlatformDto> PlatformDtos() => Enum.GetValues<PlatformDto>();

    [TestCaseSource(nameof(PlatformEntities))]
    public void Platform_EntityValue_MapsToSameNamedDtoAndBack(Platform entity)
    {
        //ACT
        var dto = entity.ToDto();

        //ASSERT
        Assert.That(dto.ToString(), Is.EqualTo(entity.ToString()));
        Assert.That((int) dto, Is.EqualTo((int) entity));
        Assert.That(dto.ToEntity(), Is.EqualTo(entity));
    }

    [TestCaseSource(nameof(PlatformDtos))]
    public void Platform_DtoValue_MapsToSameNamedEntityAndBack(PlatformDto dto)
    {
        //ACT
        var entity = dto.ToEntity();

        //ASSERT
        Assert.That(entity.ToString(), Is.EqualTo(dto.ToString()));
        Assert.That((int) entity, Is.EqualTo((int) dto));
        Assert.That(entity.ToDto(), Is.EqualTo(dto));
    }

    [Test]
    public void Platform_UndefinedValue_Throws()
    {
        //ASSERT
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Platform) UndefinedValue).ToDto());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((PlatformDto) UndefinedValue).ToEntity());
    }

    #endregion

    #region GameDistribution

    private static IEnumerable<GameDistribution> GameDistributionEntities() => Enum.GetValues<GameDistribution>();
    private static IEnumerable<GameDistributionDto> GameDistributionDtos() => Enum.GetValues<GameDistributionDto>();

    [TestCaseSource(nameof(GameDistributionEntities))]
    public void GameDistribution_EntityValue_MapsToSameNamedDtoAndBack(GameDistribution entity)
    {
        //ACT
        var dto = entity.ToDto();

        //ASSERT
        Assert.That(dto.ToString(), Is.EqualTo(entity.ToString()));
        Assert.That((int) dto, Is.EqualTo((int) entity));
        Assert.That(dto.ToEntity(), Is.EqualTo(entity));
    }

    [TestCaseSource(nameof(GameDistributionDtos))]
    public void GameDistribution_DtoValue_MapsToSameNamedEntityAndBack(GameDistributionDto dto)
    {
        //ACT
        var entity = dto.ToEntity();

        //ASSERT
        Assert.That(entity.ToString(), Is.EqualTo(dto.ToString()));
        Assert.That((int) entity, Is.EqualTo((int) dto));
        Assert.That(entity.ToDto(), Is.EqualTo(dto));
    }

    [Test]
    public void GameDistribution_UndefinedValue_Throws()
    {
        //ASSERT
        Assert.Throws<ArgumentOutOfRangeException>(() => ((GameDistribution) UndefinedValue).ToDto());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((GameDistributionDto) UndefinedValue).ToEntity());
    }

    #endregion

    #region Emulator

    private static IEnumerable<Emulator> EmulatorEntities() => Enum.GetValues<Emulator>();
    private static IEnumerable<EmulatorDto> EmulatorDtos() => Enum.GetValues<EmulatorDto>();

    [TestCaseSource(nameof(EmulatorEntities))]
    public void Emulator_EntityValue_MapsToSameNamedDtoAndBack(Emulator entity)
    {
        //ACT
        var dto = entity.ToDto();

        //ASSERT
        Assert.That(dto.ToString(), Is.EqualTo(entity.ToString()));
        Assert.That((int) dto, Is.EqualTo((int) entity));
        Assert.That(dto.ToEntity(), Is.EqualTo(entity));
    }

    [TestCaseSource(nameof(EmulatorDtos))]
    public void Emulator_DtoValue_MapsToSameNamedEntityAndBack(EmulatorDto dto)
    {
        //ACT
        var entity = dto.ToEntity();

        //ASSERT
        Assert.That(entity.ToString(), Is.EqualTo(dto.ToString()));
        Assert.That((int) entity, Is.EqualTo((int) dto));
        Assert.That(entity.ToDto(), Is.EqualTo(dto));
    }

    [Test]
    public void Emulator_UndefinedValue_Throws()
    {
        //ASSERT
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Emulator) UndefinedValue).ToDto());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((EmulatorDto) UndefinedValue).ToEntity());
    }

    #endregion
}
