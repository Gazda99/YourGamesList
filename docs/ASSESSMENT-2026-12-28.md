# YourGamesList: project assessment and next steps

_Assessment date: 2026-12-28. Branch: `gazda/igdb-games-integration` (commit `dc29093`)._
_Baseline: the solution builds, and all 784 unit tests pass (729 API, 55 Common)._

## Where it stands

The backend is ready for a first web client, but not for public signup. It already supports private libraries, list sharing between members, game search, ratings and ownership tracking. The next milestone should be a user who can register, build a library and reliably get it back after a restart, deployment or IGDB outage.

Keep the controller → service → Result structure, FluentValidation and shared error codes. Other strengths include libsodium/Argon2 password hashing, token invalidation on password change, background email retries, correlation IDs, OpenTelemetry and cached, batched IGDB lookups.

## 1. Blockers for production

| # | Issue | Where |
|---|---|---|
| 1 | **No EF migrations are committed.** EF can create a test schema from the model, but there's no versioned path to provision or upgrade a deployed database. The script also adds and then removes `EF.Design` on every run. | `scripts/generate_database_schema.ps1`, `YourGamesList.Database/` |
| 2 | **NuGet reports a high-severity advisory** for `Microsoft.Bcl.Cryptography 10.0.2` (GHSA-jhxf-6qff-p2jg). Update the dependency chain or pin a patched version and verify the resolved graph. | API, both unit test projects and TestsUtils |
| 3 | **No rate limiting** on login, register or confirmEmail. Login can be brute-forced, and each Argon2 hash allocates about 19 MB, so login is also a cheap way to exhaust server memory. | `YourGamesList.Api/Program.cs` |
| 4 | **Unbounded list reads.** `GET /lists`, `GET /lists/{listId}` and list search with `includeEntries=true` load all matching entries and ownership records before resolving uncached games. Page list summaries and entries separately, before enrichment. Game search already supports `limit` and `offset`. | `ListsManagerService.cs` (`GetSelf`, `Get`, `Search`) |
| 5 | **Concurrent duplicate writes.** Two requests can both pass the duplicate check. Map known unique constraint violations to the same 409 as the initial check, without treating unrelated database failures as duplicates. Include renames and transfers. | `ListsManagerService.cs`, `UserManagerService.cs` (`Register`) |
| 6 | **Startup depends on local files.** Custom `ENV` can disagree with the ASP.NET Core environment. Base, environment and logging JSON files are mandatory even with environment overrides; only samples are tracked. Use one environment selector and verify startup from a clean release artifact with externally supplied secrets. | `AppBuilder.cs` (`AddConfigAndVariables`), `Program.cs` |
| 7 | **No repeatable release or recovery process.** CI builds on PRs or manual runs, not on merge to `main`. Publish a versioned artifact, enforce a dependency advisory policy and add liveness and database readiness checks. Rehearse rollback and restore before accepting real libraries. | `.github/workflows/`, `Program.cs` |
| 8 | **Logins reveal which usernames exist.** An unknown user gets a 404 and a wrong password gets a 401. Return the same 401 for both. | `Controllers/Users/UserAuthController.cs` (`Login`) |
| 9 | **Verification needs a working end-to-end flow.** With confirmation enabled, the email links to a browser page (`/confirm-email?token=...` in the sample), but the API accepts a JSON POST. Ship the landing page and verify that following the link activates the account and enables login. | `VerificationEmailSender.cs`, `UserAuthController.cs` (`ConfirmEmail`) |

**Release checks beyond the current build:**

- **Library availability.** Sequential batches of 500 IDs don't enforce IGDB's request budget across concurrent searches and list reads. Share a rate limit across calls and respect throttling. If one batch fails, `GamesService.GetByIds` currently discards even cache hits from the response. Keep resolved titles visible and mark unresolved entries without losing ratings or notes. Keep rejecting unverified additions with 503 during outages, distinct from a confirmed 404.
- **Data recovery.** Set a maximum tolerable data loss and restore time. Automate off-host backups, restore one into a clean environment and verify a user's lists, entries and ownership records. Check that the previous release still works after a schema change or document how to recover.
- **Operations.** Use the existing OpenTelemetry setup to alert on slow or failed requests, IGDB throttling, missing game details and stalled verification mail. A list can return 200 with every `Game` null, so HTTP error rates alone miss a broken library view.

## 2. Prerequisites for the web frontend

These are much cheaper to settle before a client depends on the API:

- **Browser access.** Same-origin hosting needs no CORS. If the web app uses a different origin, allow only the intended origins and check preflight for authenticated requests and PATCH.
- **Sessions.** The sample sets a two-hour access token, with no refresh or logout endpoint. Decide whether users must sign in again on expiry or can stay signed in. Define what logout revokes before choosing token storage.
- **API shape.**
  - Routes mix styles (`users/getSelf`, `users/auth/changePassword`, `DELETE users/auth/remove`).
  - Creates return 200 with a bare GUID instead of 201 with a `Location` header.
  - `Register` is declared to return a `Guid` but actually returns a string.
  - There's no versioning (e.g. `/v1`).
- **Inconsistent error bodies.** Some 404s and 500s return `""` (`YourGamesListBaseController.Result`), others return `ErrorResponse`. Standardise on one shape and preserve stable error codes.
- **OpenAPI** is only served in Development. Publish it from CI and check the generated TypeScript client against real requests. In particular, PATCH uses `Optional<T>`: omitting `rating` preserves it, `null` clears it and `0` sets it.
- **Library browsing.** Return counts with summaries so an omitted entry collection doesn't look like an empty list. Filter by status and use a stable sort with an ID tie-breaker. Start with stored fields (rating, date added). Only `IgdbId` is stored for the game, so sorting each enriched page by title won't give global alphabetical order.
- **Sharing.** Today "public" means visible to other signed-in users. `GamesListDto` doesn't identify the owner, and `EntityToDtoMapper` includes stars and ownership details even for other viewers. Define what a visitor can see before adding share links. Use a public profile shape rather than reusing `UserDto`, which includes date of birth and the owner's lists.

## 3. Features for end users (backend)

**Must-have before launch:**

- Forgot/reset password. Right now a user who forgets their password is locked out for good.
- Resend verification and recover after a restart. Registration saves the user before queuing mail in memory. In the sample, links expire after 2 hours but pending accounts block re-registration for 24 hours. Make delivery recoverable and ensure a resend replaces the previous link.
- A "which of my lists contain this game" endpoint, needed for a game details page.

**Next, if sharing is part of launch:**

- Update profile. `User.Description` exists but there's no endpoint for it. Changing email is also missing.
- A public profile: view another user and their public lists.

**Gaps in the data model users will notice quickly:**

- The `Platform` enum has no GameCube, Wii, Wii U, 3DS, DS, Switch 2 or retro consoles.
- `GameDistribution` has no GOG, Battle.net, PlayStation Store, eShop, Game Pass or itch.io.
- Consider mapping platforms to IGDB platform IDs instead of keeping a hand-maintained enum.
- **Decide what counts as one playthrough before adding statistics or imports.** `TransferGameListEntry` copies status, rating and ownership into independent entries. A game on "Played" and "Favorites" can then have two ratings and count twice. Decide which data belongs to the user and game versus a list entry, and distinguish copies from actual replays when adding dates and hours.
- Entries can't be manually ordered (a position field) or tagged.

**Good next wave:**

- Statistics: finished per year, by platform, by genre.
- CSV/JSON export and import (Steam library import is a strong hook).
- Discovery endpoints: popular and upcoming games from IGDB.
- Later: following users, cloning or liking lists, an activity feed.

## 4. Code quality and testing

- **Extend existing relational tests.** `GameListEntryIndexTests` and `ListsSearchSqliteTests` already exercise SQLite constraints and search. Add `WebApplicationFactory` tests against the deployment provider using migrations, not `EnsureCreated`. Cover concurrent duplicate writes, account deletion cascades, token invalidation and what a second user sees before and after a list becomes private.
- **Test binding failures over HTTP.** `AppBuilder` disables automatic invalid-model responses and `ValidateRequestFilter` checks bound arguments, not `ModelState`. Verify malformed JSON and non-numeric query values (e.g. `limit=abc`) return a consistent 400 rather than using defaults.
- **Duplicated error mapping.** `ListsController` and `UserAuthController` repeat error-to-status branches. Centralise the mappings and response construction.
- **Background cleanup is missing.** A confirmation attempt can remove an expired verification, and re-registration can replace an expired pending user. Neither handles abandoned signups that never return. Schedule expiry cleanup and ensure it never removes a newly confirmed account.
- **JWT audience isn't checked.** An audience is put into tokens but never validated (`ValidateAudience = false` in `AppBuilder.cs`). Turn validation on.
- **Lost updates on PATCH.** There's no concurrency token, so two simultaneous edits silently overwrite each other.
- **Repo hygiene.**
  - The README is just a heading: add setup, config and run instructions.
  - Extend the API's nullable warning policy to the tests.
  - Drop the Playground workflow and the redundant `Microsoft.Extensions.Logging.Abstractions` reference in TestsUtils.
- **Cancellation tokens** are still only on the games path. This was deliberately deferred, so it's listed here for completeness, not as a push.

## 5. Decisions to make

These shape a lot of the work above:

1. **Database: SQLite or PostgreSQL.**
   - SQLite can work on one host with persistent storage, modest write traffic and tested backups. Plan a sortable UTC representation for date pagination because EF's SQLite provider limits `DateTimeOffset` ordering and range comparisons.
   - PostgreSQL supports concurrent writers and shared access across hosts, at the cost of running a database service. Choose before the first migration based on hosting and expected writes.
2. **One instance or several.** The caches, Twitch token lock and mail queue are in-process. Restarts matter even on one instance. Multiple instances also need to coordinate shared IGDB quotas; Redis isn't a prerequisite for launch.
3. **Web sessions:** compare re-authentication on expiry with persistent sessions. If using cookies, account for CSRF protection; if using refresh tokens, define rotation and revocation.
4. **Hosting target** (container on a VPS, Azure App Service, Fly, etc.). It decides what the deploy pipeline looks like.

## Suggested order

1. Fix the dependency warning, startup configuration, login responses and JWT audience validation. Limit authentication traffic.
2. Choose hosting and database, version the schema and exercise migrations, duplicate writes and recovery on that provider.
3. Bound list reads and IGDB traffic. Verify a large library stays usable during an upstream outage.
4. Settle the browser contract, sharing rules and sessions. Deliver one complete flow: register, confirm, sign in, find a game, see which lists contain it, add it, edit it and reopen the list.
5. Before public signup, finish account recovery, deploy a reproducible release, verify health checks and alerts, and rehearse restore and rollback.
6. Expand profiles, platform coverage and tracking. Settle playthrough semantics before statistics and import/export.
