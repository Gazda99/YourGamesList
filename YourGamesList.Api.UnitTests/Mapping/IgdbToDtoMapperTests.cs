using System.Linq;
using YourGamesList.Api.Mapping;
using YourGamesList.Api.Services.Igdb.Model;

namespace YourGamesList.Api.UnitTests.Mapping;

public class IgdbToDtoMapperTests
{
    [Test]
    public void IgdbGame_ToDto_MapsAllFields()
    {
        //ARRANGE
        var game = new IgdbGame
        {
            Id = 1942,
            Cover = new IgdbCover { Id = 5, ImageId = "co1wyy", ImageType = new IgdbImageType { Name = "cover" }, Url = "//images.igdb.com/igdb/image/upload/t_thumb/co1wyy.jpg" },
            FirstReleaseDate = 1431993600,
            GameEngines = [new IgdbGameEngine { Name = "REDengine 3" }],
            GameType = new IgdbGameType { Type = "Main Game" },
            Genres = [new IgdbGenre { Name = "Role-playing (RPG)" }, new IgdbGenre { Name = "Adventure" }],
            InvolvedCompanies =
            [
                new IgdbInvolvedCompanies { Company = new IgdbCompany { Name = "CD Projekt RED" }, Developer = true, Publisher = false },
                new IgdbInvolvedCompanies { Company = new IgdbCompany { Name = "CD Projekt" }, Developer = false, Publisher = true }
            ],
            Name = "The Witcher 3: Wild Hunt",
            ReleaseDates = [new IgdbReleaseDate { Date = 1431993600, Platform = new IgdbPlatform { Name = "PC (Microsoft Windows)" } }],
            StoryLine = "Story",
            Summary = "Summary",
            Themes = [new IgdbTheme { Name = "Fantasy" }]
        };

        //ACT
        var dto = game.ToDto();

        //ASSERT
        Assert.That(dto.IgdbId, Is.EqualTo(1942));
        Assert.That(dto.Cover, Is.Not.Null);
        Assert.That(dto.Cover!.ImageId, Is.EqualTo("co1wyy"));
        Assert.That(dto.Cover.ImageType, Is.EqualTo("cover"));
        Assert.That(dto.Cover.Url, Is.EqualTo("https://images.igdb.com/igdb/image/upload/t_cover_big/co1wyy.jpg"));
        Assert.That(dto.FirstReleaseDate, Is.EqualTo(1431993600));
        Assert.That(dto.GameEngines, Is.EqualTo(new[] { "REDengine 3" }));
        Assert.That(dto.GameType, Is.EqualTo("Main Game"));
        Assert.That(dto.Genres, Is.EqualTo(new[] { "Role-playing (RPG)", "Adventure" }));
        Assert.That(dto.GameCompanies, Has.Length.EqualTo(2));
        Assert.That(dto.GameCompanies[0].CompanyName, Is.EqualTo("CD Projekt RED"));
        Assert.That(dto.GameCompanies[0].Developer, Is.True);
        Assert.That(dto.GameCompanies[0].Publisher, Is.False);
        Assert.That(dto.GameCompanies[1].CompanyName, Is.EqualTo("CD Projekt"));
        Assert.That(dto.GameCompanies[1].Developer, Is.False);
        Assert.That(dto.GameCompanies[1].Publisher, Is.True);
        Assert.That(dto.Name, Is.EqualTo("The Witcher 3: Wild Hunt"));
        Assert.That(dto.ReleaseDates.Single().Date, Is.EqualTo(1431993600));
        Assert.That(dto.ReleaseDates.Single().PlatformName, Is.EqualTo("PC (Microsoft Windows)"));
        Assert.That(dto.StoryLine, Is.EqualTo("Story"));
        Assert.That(dto.Summary, Is.EqualTo("Summary"));
        Assert.That(dto.Themes, Is.EqualTo(new[] { "Fantasy" }));
    }

    [Test]
    public void IgdbGame_ToDto_DefaultsFromMissingIgdbFields_MapsToEmptyValuesAndNullCover()
    {
        //ARRANGE
        // IGDB omits fields that have no value, so the model defaults are what gets mapped.
        var game = new IgdbGame { Id = 1, Name = "Only name" };

        //ACT
        var dto = game.ToDto();

        //ASSERT
        Assert.That(dto.IgdbId, Is.EqualTo(1));
        Assert.That(dto.Name, Is.EqualTo("Only name"));
        Assert.That(dto.Cover, Is.Null);
        Assert.That(dto.GameEngines, Is.Empty);
        Assert.That(dto.Genres, Is.Empty);
        Assert.That(dto.GameCompanies, Is.Empty);
        Assert.That(dto.ReleaseDates, Is.Empty);
        Assert.That(dto.Themes, Is.Empty);
        Assert.That(dto.GameType, Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void IgdbCover_ToDto_NoImageId_ReturnsNull(string imageId)
    {
        //ARRANGE
        var cover = new IgdbCover { ImageId = imageId };

        //ACT
        var dto = cover.ToDto();

        //ASSERT
        Assert.That(dto, Is.Null);
    }

    [Test]
    public void IgdbCover_ToDto_NullCover_ReturnsNull()
    {
        //ARRANGE
        IgdbCover? cover = null;

        //ACT
        var dto = cover.ToDto();

        //ASSERT
        Assert.That(dto, Is.Null);
    }

    [Test]
    public void BuildImageUrl_ReturnsAbsoluteIgdbImageUrl()
    {
        //ACT
        var url = IgdbToDtoMapper.BuildImageUrl("abc123", IgdbImageSize.Thumb);

        //ASSERT
        Assert.That(url, Is.EqualTo("https://images.igdb.com/igdb/image/upload/t_thumb/abc123.jpg"));
    }
}
