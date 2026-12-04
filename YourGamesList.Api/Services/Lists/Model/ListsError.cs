namespace YourGamesList.Api.Services.Lists.Model;

public enum ListsError
{
    InternalServerError,
    UserNotFound,
    ListAlreadyExists,
    ListNotFound,
    ListCannotBeDeleted,
    ListCannotBeEdited,
    GameListEntryAlreadyExists,
    GameListEntryNotFound,
    OwnershipInfoNotFound,
    InvalidOwnershipInfoEmulation,
    GameNotFound,
    ExternalServiceUnavailable
}