namespace YourGamesList.Contracts.Responses;

public static class ErrorCodes
{
    public static class General
    {
        public const string InternalServerError = "InternalServerError";
        public const string ExternalServiceUnavailable = "ExternalServiceUnavailable";
    }

    public static class UserAuth
    {
        public const string InvalidUsername = "InvalidUsername";
        public const string UsernameIsTooShort = "UsernameIsTooShort";
        public const string UsernameIsTooLong = "UsernameIsTooLong";
        public const string UsernameAlreadyTaken = "UsernameAlreadyTaken";

        public const string InvalidEmail = "InvalidEmail";
        public const string EmailIsTooLong = "EmailIsTooLong";
        public const string EmailAlreadyTaken = "EmailAlreadyTaken";
        public const string EmailVerificationInvalid = "EmailVerificationInvalid";
        public const string EmailVerificationExpired = "EmailVerificationExpired";

        public const string UserNotActiveEmailActivation = "UserNotActiveEmailActivation";
        public const string UserNotActive = "UserNotActive";
        public const string ForbiddenUser = "ForbiddenUser";

        public const string InvalidPassword = "InvalidPassword";
        public const string PasswordIsTooShort = "PasswordIsTooShort";
        public const string PasswordIsTooLong = "PasswordIsTooLong";
        public const string NewPasswordSameAsCurrent = "NewPasswordSameAsCurrent";

        public const string InvalidDateOfBirth = "InvalidDateOfBirth";
        public const string UnderMinimumAge = "UnderMinimumAge";
        public const string ExceedsMaximumAge = "ExceedsMaximumAge";
    }

    public static class Users
    {
        public const string UserNotFound = "UserNotFound";
        public const string InvalidUserDescription = "InvalidUserDescription";
    }

    public static class Lists
    {
        public const string UserNotFound = "UserNotFound";
        public const string ListAlreadyExists = "ListAlreadyExists";
        public const string ListNameTooLong = "ListNameTooLong";
        public const string InvalidListName = "InvalidListName";
        public const string InvalidListDescription = "InvalidListDescription";
        public const string InvalidListPrivacy = "InvalidListPrivacy";
        public const string InvalidListStarred = "InvalidListStarred";
        public const string ListNotFound = "ListNotFound";
        public const string ListCannotBeDeleted = "ListCannotBeDeleted";
        public const string ListCannotBeEdited = "ListCannotBeEdited";
        public const string GameListEntryAlreadyExists = "GameListEntryAlreadyExists";
        public const string GameListEntryNotFound = "GameListEntryNotFound";
        public const string InvalidGameListEntryCompletionStatus = "InvalidGameListEntryCompletionStatus";
        public const string InvalidGameListEntryIgdbId = "InvalidGameListEntryIgdbId";
        public const string InvalidGameListEntryDescription = "InvalidGameListEntryDescription";
        public const string InvalidGameListEntryRating = "InvalidGameListEntryRating";
        public const string InvalidGameListEntryStarred = "InvalidGameListEntryStarred";
        public const string InvalidListSearchCriteria = "InvalidListSearchCriteria";
        public const string InvalidTransferTargetList = "InvalidTransferTargetList";
        public const string OwnershipInfoNotFound = "OwnershipInfoNotFound";
        public const string InvalidOwnershipInfoEmulation = "InvalidOwnershipInfoEmulation";
        public const string GameNotFound = "GameNotFound";
    }

    public static class Games
    {
        public const string GameNotFound = "GameNotFound";
        public const string InvalidIgdbId = "InvalidIgdbId";
        public const string InvalidSearchTerm = "InvalidSearchTerm";
        public const string InvalidSearchLimit = "InvalidSearchLimit";
        public const string InvalidSearchOffset = "InvalidSearchOffset";
    }

    public static class Validation
    {
        public const string RequestBodyRequired = "RequestBodyRequired";
    }
}