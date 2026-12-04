using System;
using System.Linq;
using YourGamesList.Contracts.Dto;
using YourGamesList.Database.Entity;

namespace YourGamesList.Api.Mapping;

/// <summary>
/// Single place for converting database entities to API contract DTOs (and API enums back to entity enums).
/// Enum members are mapped explicitly by name, so a value added to only one side fails loudly instead of being cast to an undefined value.
/// </summary>
internal static class EntityToDtoMapper
{
    #region Classes

    public static UserDto ToDto(this User user)
    {
        return new UserDto
        {
            Id = user.Id,
            CreatedAt = user.CreatedAt,
            Username = user.Username,
            Description = user.Description,
            DateOfBirth = user.DateOfBirth,
            GamesLists = user.GamesLists.Select(list => list.ToDto(includeEntries: false)).ToList()
        };
    }

    public static GamesListDto ToDto(this GamesList list, bool includeEntries)
    {
        return new GamesListDto
        {
            CreatedAt = list.CreatedAt,
            Description = list.Description,
            Id = list.Id,
            ModifiedAt = list.ModifiedAt,
            Editable = list.Editable,
            IsPrivate = list.IsPrivate,
            IsStarred = list.IsStarred,
            Name = list.Name,
            GameListEntries = includeEntries
                ? list.GamesListEntries.Select(entry => entry.ToDto()).ToList()
                : []
        };
    }

    public static GamesListEntryDto ToDto(this GamesListEntry entry)
    {
        return new GamesListEntryDto
        {
            CreatedAt = entry.CreatedAt,
            ModifiedAt = entry.ModifiedAt,
            CompletionStatus = entry.CompletionStatus.ToDto(),
            Description = entry.Description,
            Id = entry.Id,
            GamesListId = entry.GamesListId,
            IgdbId = entry.IgdbId,
            Rating = entry.Rating,
            IsStarred = entry.IsStarred,
            OwnershipInfos = entry.OwnershipInfo.Select(ownership => ownership.ToDto()).ToList()
        };
    }

    public static OwnershipInfoDto ToDto(this OwnershipInfo ownership)
    {
        return new OwnershipInfoDto
        {
            Id = ownership.Id,
            IsLegit = ownership.IsLegit,
            Platform = ownership.Platform.ToDto(),
            GameDistribution = ownership.GameDistribution.ToDto(),
            WasEmulated = ownership.WasEmulated,
            EmulatedOn = ownership.EmulatedOn?.ToDto()
        };
    }

    #endregion

    #region CompletionStatus

    public static CompletionStatusDto ToDto(this CompletionStatus value) => value switch
    {
        CompletionStatus.Unspecified    => CompletionStatusDto.Unspecified,
        CompletionStatus.JustTried      => CompletionStatusDto.JustTried,
        CompletionStatus.Playing        => CompletionStatusDto.Playing,
        CompletionStatus.Played         => CompletionStatusDto.Played,
        CompletionStatus.Finished       => CompletionStatusDto.Finished,
        CompletionStatus.FullyCompleted => CompletionStatusDto.FullyCompleted,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped CompletionStatus value.")
    };

    public static CompletionStatus ToEntity(this CompletionStatusDto value) => value switch
    {
        CompletionStatusDto.Unspecified    => CompletionStatus.Unspecified,
        CompletionStatusDto.JustTried      => CompletionStatus.JustTried,
        CompletionStatusDto.Playing        => CompletionStatus.Playing,
        CompletionStatusDto.Played         => CompletionStatus.Played,
        CompletionStatusDto.Finished       => CompletionStatus.Finished,
        CompletionStatusDto.FullyCompleted => CompletionStatus.FullyCompleted,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped CompletionStatusDto value.")
    };

    #endregion

    #region Platform

    public static PlatformDto ToDto(this Platform value) => value switch
    {
        Platform.Unspecified         => PlatformDto.Unspecified,
        Platform.PC                  => PlatformDto.PC,
        Platform.PlayStation1        => PlatformDto.PlayStation1,
        Platform.PlayStation2        => PlatformDto.PlayStation2,
        Platform.PlayStation3        => PlatformDto.PlayStation3,
        Platform.PlayStation4        => PlatformDto.PlayStation4,
        Platform.PlayStation5        => PlatformDto.PlayStation5,
        Platform.PSP                 => PlatformDto.PSP,
        Platform.PSVita              => PlatformDto.PSVita,
        Platform.Xbox                => PlatformDto.Xbox,
        Platform.Xbox360             => PlatformDto.Xbox360,
        Platform.XboxOne             => PlatformDto.XboxOne,
        Platform.XboxSeriesX         => PlatformDto.XboxSeriesX,
        Platform.XboxSeriesS         => PlatformDto.XboxSeriesS,
        Platform.NintendoSwitch      => PlatformDto.NintendoSwitch,
        Platform.AndroidMobileDevice => PlatformDto.AndroidMobileDevice,
        Platform.IOSMobileDevice     => PlatformDto.IOSMobileDevice,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped Platform value.")
    };

    public static Platform ToEntity(this PlatformDto value) => value switch
    {
        PlatformDto.Unspecified         => Platform.Unspecified,
        PlatformDto.PC                  => Platform.PC,
        PlatformDto.PlayStation1        => Platform.PlayStation1,
        PlatformDto.PlayStation2        => Platform.PlayStation2,
        PlatformDto.PlayStation3        => Platform.PlayStation3,
        PlatformDto.PlayStation4        => Platform.PlayStation4,
        PlatformDto.PlayStation5        => Platform.PlayStation5,
        PlatformDto.PSP                 => Platform.PSP,
        PlatformDto.PSVita              => Platform.PSVita,
        PlatformDto.Xbox                => Platform.Xbox,
        PlatformDto.Xbox360             => Platform.Xbox360,
        PlatformDto.XboxOne             => Platform.XboxOne,
        PlatformDto.XboxSeriesX         => Platform.XboxSeriesX,
        PlatformDto.XboxSeriesS         => Platform.XboxSeriesS,
        PlatformDto.NintendoSwitch      => Platform.NintendoSwitch,
        PlatformDto.AndroidMobileDevice => Platform.AndroidMobileDevice,
        PlatformDto.IOSMobileDevice     => Platform.IOSMobileDevice,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped PlatformDto value.")
    };

    #endregion

    #region GameDistribution

    public static GameDistributionDto ToDto(this GameDistribution value) => value switch
    {
        GameDistribution.Unspecified => GameDistributionDto.Unspecified,
        GameDistribution.Physical    => GameDistributionDto.Physical,
        GameDistribution.Crack       => GameDistributionDto.Crack,
        GameDistribution.Steam       => GameDistributionDto.Steam,
        GameDistribution.Origin      => GameDistributionDto.Origin,
        GameDistribution.Uplay       => GameDistributionDto.Uplay,
        GameDistribution.Epic        => GameDistributionDto.Epic,
        GameDistribution.Xbox        => GameDistributionDto.Xbox,
        GameDistribution.Other       => GameDistributionDto.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped GameDistribution value.")
    };

    public static GameDistribution ToEntity(this GameDistributionDto value) => value switch
    {
        GameDistributionDto.Unspecified => GameDistribution.Unspecified,
        GameDistributionDto.Physical    => GameDistribution.Physical,
        GameDistributionDto.Crack       => GameDistribution.Crack,
        GameDistributionDto.Steam       => GameDistribution.Steam,
        GameDistributionDto.Origin      => GameDistribution.Origin,
        GameDistributionDto.Uplay       => GameDistribution.Uplay,
        GameDistributionDto.Epic        => GameDistribution.Epic,
        GameDistributionDto.Xbox        => GameDistribution.Xbox,
        GameDistributionDto.Other       => GameDistribution.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped GameDistributionDto value.")
    };

    #endregion

    #region Emulator

    public static EmulatorDto ToDto(this Emulator value) => value switch
    {
        Emulator.Unspecified => EmulatorDto.Unspecified,
        Emulator.Xenia       => EmulatorDto.Xenia,
        Emulator.PPSSPP      => EmulatorDto.PPSSPP,
        Emulator.RPCS3       => EmulatorDto.RPCS3,
        Emulator.CEMU        => EmulatorDto.CEMU,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped Emulator value.")
    };

    public static Emulator ToEntity(this EmulatorDto value) => value switch
    {
        EmulatorDto.Unspecified => Emulator.Unspecified,
        EmulatorDto.Xenia       => Emulator.Xenia,
        EmulatorDto.PPSSPP      => Emulator.PPSSPP,
        EmulatorDto.RPCS3       => Emulator.RPCS3,
        EmulatorDto.CEMU        => Emulator.CEMU,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unmapped EmulatorDto value.")
    };

    #endregion
}
