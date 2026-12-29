using System.Linq;
using YourGamesList.Api.Services.Igdb.Model;
using YourGamesList.Contracts.Dto;

namespace YourGamesList.Api.Mapping;

/// <summary>
/// Single place for converting IGDB API models to API contract DTOs.
/// </summary>
internal static class IgdbToDtoMapper
{
    private const string IgdbImageBaseUrl = "https://images.igdb.com/igdb/image/upload";

    public static GameDto ToDto(this IgdbGame game)
    {
        return new GameDto
        {
            IgdbId = game.Id,
            Cover = game.Cover.ToDto(),
            FirstReleaseDate = game.FirstReleaseDate,
            GameEngines = game.GameEngines.Select(engine => engine.Name).ToArray(),
            GameType = game.GameType.Type,
            Genres = game.Genres.Select(genre => genre.Name).ToArray(),
            GameCompanies = game.InvolvedCompanies.Select(company => company.ToDto()).ToArray(),
            Name = game.Name,
            ReleaseDates = game.ReleaseDates.Select(releaseDate => releaseDate.ToDto()).ToArray(),
            StoryLine = game.StoryLine,
            Summary = game.Summary,
            Themes = game.Themes.Select(theme => theme.Name).ToArray()
        };
    }

    /// <summary>
    /// Returns null when IGDB has no cover for the game.
    /// The URL is built from the image id (instead of IGDB's protocol-relative thumbnail url) so it is absolute and cover-sized.
    /// </summary>
    public static GameCoverDto? ToDto(this IgdbCover? cover)
    {
        if (cover is null || string.IsNullOrWhiteSpace(cover.ImageId))
        {
            return null;
        }

        return new GameCoverDto
        {
            ImageId = cover.ImageId,
            ImageType = cover.ImageType.Name,
            Url = BuildImageUrl(cover.ImageId, IgdbImageSize.CoverBig)
        };
    }

    public static GameCompanyDto ToDto(this IgdbInvolvedCompanies involvedCompany)
    {
        return new GameCompanyDto
        {
            CompanyName = involvedCompany.Company.Name,
            Developer = involvedCompany.Developer,
            Publisher = involvedCompany.Publisher
        };
    }

    public static GameReleaseDateDto ToDto(this IgdbReleaseDate releaseDate)
    {
        return new GameReleaseDateDto
        {
            Date = releaseDate.Date,
            PlatformName = releaseDate.Platform.Name
        };
    }

    public static string BuildImageUrl(string imageId, string imageSize)
    {
        return $"{IgdbImageBaseUrl}/t_{imageSize}/{imageId}.jpg";
    }
}
