using FluentValidation;

namespace YourGamesList.Api.Services.Auth.Options;

public class RequestValidatorOptions
{
    public const string SectionName = "RequestValidator";

    public EmailValidatorOptions Email { get; set; } = new();
    public ListsValidatorOptions Lists { get; set; } = new();
    public UsernameValidatorOptions Username { get; set; } = new();
    public PasswordValidatorOptions Password { get; set; } = new();
    public DateOfBirthValidatorOptions DateOfBirth { get; set; } = new();
    public GamesValidatorOptions Games { get; set; } = new();
    public UsersValidatorOptions Users { get; set; } = new();
}

public class EmailValidatorOptions
{
    public int MaximumEmailLength { get; init; }
}

public class ListsValidatorOptions
{
    public int MinimumListNameLength { get; init; }
    public int MaximumListNameLength { get; init; }
    public int MaximumGameListEntryDescriptionLength { get; init; }
    public int MinimumGameListEntryRating { get; init; }
    public int MaximumGameListEntryRating { get; init; }
}

public class UsernameValidatorOptions
{
    public string AllowedCharactersRegex { get; init; } = "";
    public int MinimumUsernameLength { get; init; }
    public int MaximumUsernameLength { get; init; }
}

public class PasswordValidatorOptions
{
    public int MinimumPasswordLength { get; init; }
    public int MaximumPasswordLength { get; init; }
}

public class DateOfBirthValidatorOptions
{
    public int MinimumAge { get; init; }
    public int MaximumAge { get; init; }
}

/// <summary>
/// Defaults are set in code so existing configurations without a "Games" section keep working.
/// </summary>
public class GamesValidatorOptions
{
    public int MinimumSearchTermLength { get; init; } = 2;
    public int MaximumSearchTermLength { get; init; } = 100;
    public int MaximumSearchLimit { get; init; } = 50;
}

/// <summary>
/// Defaults are set in code so existing configurations without a "Users" section keep working.
/// </summary>
public class UsersValidatorOptions
{
    public int MaximumUserDescriptionLength { get; init; } = 500;
}

public class UserValuesValidatorOptionsValidator : AbstractValidator<RequestValidatorOptions>
{
    public UserValuesValidatorOptionsValidator()
    {
        RuleFor(x => x.Email).SetValidator(new EmailValidatorOptionsValidator());
        RuleFor(x => x.Lists).SetValidator(new ListsValidatorOptionsValidator());
        RuleFor(x => x.Username).SetValidator(new UsernameValidatorOptionsValidator());
        RuleFor(x => x.Password).SetValidator(new PasswordValidatorOptionsValidator());
        RuleFor(x => x.DateOfBirth).SetValidator(new DateOfBirthValidatorOptionsValidator());
        RuleFor(x => x.Games).SetValidator(new GamesValidatorOptionsValidator());
        RuleFor(x => x.Users).SetValidator(new UsersValidatorOptionsValidator());
    }
}

public class EmailValidatorOptionsValidator : AbstractValidator<EmailValidatorOptions>
{
    public EmailValidatorOptionsValidator()
    {
        RuleFor(x => x.MaximumEmailLength)
            .NotEmpty()
            .GreaterThan(0);
    }
}

public class ListsValidatorOptionsValidator : AbstractValidator<ListsValidatorOptions>
{
    public ListsValidatorOptionsValidator()
    {
        RuleFor(x => x.MinimumListNameLength)
            .NotEmpty()
            .GreaterThan(0);
        RuleFor(x => x.MaximumListNameLength)
            .NotEmpty()
            .GreaterThan(0);
        RuleFor(x => x.MaximumGameListEntryDescriptionLength)
            .NotEmpty()
            .GreaterThan(0);

        RuleFor(x => x.MinimumGameListEntryRating)
            .GreaterThanOrEqualTo(byte.MinValue);
        RuleFor(x => x.MaximumGameListEntryRating)
            .NotEmpty()
            .GreaterThan(0)
            .LessThanOrEqualTo(byte.MaxValue);

        RuleFor(x => new { x.MinimumListNameLength, x.MaximumListNameLength })
            .Must(x => x.MinimumListNameLength <= x.MaximumListNameLength)
            .WithMessage("Minimum list name length must be less or equal than maximum list name length.");

        RuleFor(x => new { x.MinimumGameListEntryRating, x.MaximumGameListEntryRating })
            .Must(x => x.MinimumGameListEntryRating <= x.MaximumGameListEntryRating)
            .WithMessage("Minimum game list entry rating must be less or equal than maximum game list entry rating.");
    }
}

public class UsernameValidatorOptionsValidator : AbstractValidator<UsernameValidatorOptions>
{
    public UsernameValidatorOptionsValidator()
    {
        RuleFor(x => x.MinimumUsernameLength)
            .NotEmpty()
            .GreaterThan(0);
        RuleFor(x => x.MaximumUsernameLength)
            .NotEmpty()
            .GreaterThan(0);

        RuleFor(x => new { x.MinimumUsernameLength, x.MaximumUsernameLength })
            .Must(x => x.MinimumUsernameLength <= x.MaximumUsernameLength)
            .WithMessage("Minimum username length must be less or equal than maximum username length.");

        RuleFor(x => x.AllowedCharactersRegex)
            .NotEmpty();
    }
}

public class PasswordValidatorOptionsValidator : AbstractValidator<PasswordValidatorOptions>
{
    public PasswordValidatorOptionsValidator()
    {
        RuleFor(x => x.MinimumPasswordLength)
            .NotEmpty()
            .GreaterThan(0);
        RuleFor(x => x.MaximumPasswordLength)
            .NotEmpty()
            .GreaterThan(0);

        RuleFor(x => new { x.MinimumPasswordLength, x.MaximumPasswordLength })
            .Must(x => x.MinimumPasswordLength <= x.MaximumPasswordLength)
            .WithMessage("Minimum password length must be less or equal than maximum password length.");
    }
}

public class DateOfBirthValidatorOptionsValidator : AbstractValidator<DateOfBirthValidatorOptions>
{
    public DateOfBirthValidatorOptionsValidator()
    {
        RuleFor(x => x.MinimumAge)
            .NotEmpty()
            .GreaterThan(0);

        RuleFor(x => x.MaximumAge)
            .NotEmpty()
            .GreaterThan(0);
        
        RuleFor(x => new { x.MinimumAge, x.MaximumAge })
            .Must(x => x.MinimumAge <= x.MaximumAge)
            .WithMessage("Minimum age must be less or equal than maximum age.");
    }
}

public class GamesValidatorOptionsValidator : AbstractValidator<GamesValidatorOptions>
{
    public GamesValidatorOptionsValidator()
    {
        RuleFor(x => x.MinimumSearchTermLength)
            .GreaterThan(0);
        RuleFor(x => x.MaximumSearchTermLength)
            .GreaterThan(0);
        // IGDB returns at most 500 records per request.
        RuleFor(x => x.MaximumSearchLimit)
            .InclusiveBetween(1, 500);

        RuleFor(x => new { x.MinimumSearchTermLength, x.MaximumSearchTermLength })
            .Must(x => x.MinimumSearchTermLength <= x.MaximumSearchTermLength)
            .WithMessage("Minimum search term length must be less or equal than maximum search term length.");
    }
}

public class UsersValidatorOptionsValidator : AbstractValidator<UsersValidatorOptions>
{
    public UsersValidatorOptionsValidator()
    {
        // 512 is the User.Description column limit.
        RuleFor(x => x.MaximumUserDescriptionLength)
            .GreaterThan(0)
            .LessThanOrEqualTo(512);
    }
}
