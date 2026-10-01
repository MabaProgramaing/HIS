# GreenLand HIS — HR mobile app

A Flutter app for the tasks HR people actually do standing up: the next shift, a
balance, a credential about to expire, an approval, a preference submission. It
is **not** a small copy of `frontend/his-hr`, which carries 109 nav entries of
settings, policies and reports nobody opens from a phone.

The structure, and every package except the localization ones, is borrowed from
`CuraTrack/mobile` rather than chosen again.

## Identity

`com.greenland.his.hr` — the same string on both platforms.

Flutter's own scaffolding does not do this: `flutter create` emitted
`com.greenland.his.greenland_hr` for Android and `com.greenland.his.greenlandHr`
for iOS, because Apple rejects underscores in a bundle id and Android allows
them. CuraTrack still carries that split. A name with no underscore keeps the two
identical, which keeps one Firebase registration per platform instead of two
spellings to track. Both stores treat this string as permanent, so it is not
something to revisit after the first release.

## Running it

```bash
flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5080   # Android emulator -> host
flutter run --dart-define=API_BASE_URL=http://localhost:5080  # iOS simulator
```

`10.0.2.2` is how the Android emulator reaches the host machine; `localhost`
inside the emulator is the emulator itself. With no `--dart-define` the app
targets the deployed host (see `lib/core/config/env.dart`).

The backend must be running:

```bash
docker run -d --name glhr-pg -e POSTGRES_PASSWORD=postgres -e POSTGRES_USER=postgres \
  -e POSTGRES_DB=greenland_his -p 5432:5432 postgres:18
docker run -d --name glhr-redis -p 6379:6379 redis:8
dotnet run --project ../backend/src/Presentation/GreenLand.API --urls http://localhost:5080
```

It migrates and seeds on startup; the seeded credentials are in
`backend/src/Presentation/GreenLand.API/appsettings.Development.json`.

## Giving the signed-in account something to look at

A freshly seeded database has an app user and no employee, so every self-service endpoint answers
`Ess.NoLinkedEmployee` and every screen built on one has nothing to render. `backend/tools/seed-ess-demo.mjs`
builds the shortest chain that fixes that -- organization through position, one employee linked to
the signed-in account plus two who report to them, a published roster with tomorrow on it, an
opening leave balance, a verified licence inside its expiry window, and one of each thing a manager
is asked to decide:

```bash
node backend/tools/seed-ess-demo.mjs
```

It runs entirely through the API, so a step that passes is a step the API really supports, and it is
idempotent -- re-running it adds nothing.

## Who can sign in, and why that is three accounts

The seeder ends by printing them:

| Login | Password | Employee | What the app shows |
| --- | --- | --- | --- |
| `admin` | `admin123` | Noura K (EMP-04913) | Everything. Administrator holds every permission, so the manager half appears too. |
| `sara.h` | `Employee@2026` | Sara H (EMP-04182) | Her own record only, with something pending on nearly every screen. |
| `layla.m` | `Employee@2026` | Layla M (EMP-04517) | Her own record only, with nothing pending -- the ordinary case. |

Sara and Layla both report to Noura and neither manages anyone. That is what makes them worth
having: the bottom navigation bar and the "My team" group are absent from their app, not because
they have no reports but because the role they were given does not carry `hr:mss:access`. Until
these two existed the only account that could open the app was the administrator's, and the
employee-facing half of every screen had never been seen.

## Linking an employee to a login

An `Employee` and an `AppUser` are separate records. Authentication knows nothing about HR, and
`ICurrentEmployeeResolver` -- which every `hr/ess/*` and `hr/mss/*` endpoint resolves the caller
through -- reads `Employee.UserId`. Until that field is set, a perfectly valid login answers
`Ess.NoLinkedEmployee` on every self-service call.

Access Management owns the join (spec §96) and offers two doors, both needing
`hr:access-management:write`:

```http
POST /api/v1/hr/access-management/employees/{employeeId}/provision
{ "username": "sara.h", "password": "Employee@2026" }
```

creates the account and links it in one transaction. The first and last name and the email come
off the employee record rather than the request, so the login cannot disagree with the file it
belongs to -- which is also why it refuses with `Employee.NoEmailOnFile` when there is no work or
personal email to use.

```http
PUT /api/v1/hr/access-management/employees/{employeeId}/link
{ "userId": "..." }
```

links an account that already exists -- somebody who was hired into a second post, or who had a
login before HR had a record for them. `.../unlink` and `.../revoke` undo it, and
`GET .../status` answers who is linked to whom.

Both grant the baseline **Employee** role in the same save. That role is where `hr:ess:access`
comes from, and it is the whole reason a provisioned account can see anything at all.

**It does not grant Manager.** `hr:mss:access` lives on a separate `Manager` role that nothing
grants automatically, so somebody who has people reporting to them still sees only their own
record until an administrator assigns it:

```http
POST /api/v1/app-users/{userId}/roles
{ "roleId": "..." }        # the Manager role, from GET /api/v1/roles
```

Having direct reports and being able to act on them are two different facts here, and the second
one is a deliberate administrative act.

## One deployment, no facility picker

The API host is baked in at build time. There is no server field and no facility
selector on the login screen, because one deployment serves this app. Pointing a
build at a different host is a `--dart-define`, not a user-facing choice.

## Why the session works the way it does

The API was built for the web apps, so `POST /auth/login` returns the access
token in the body but puts the **refresh token in an HttpOnly cookie**, guarded
by a double-submit CSRF cookie (`AuthController.SetSessionCookies`).

Rather than add a mobile-only endpoint returning the refresh token in the body —
a backend change that also weakens that guard — this app behaves like the browser
the API already expects:

- a `PersistCookieJar` on disk holds the refresh cookie, so a session survives a
  restart exactly as it does in a browser;
- every refresh echoes the readable `XSRF-TOKEN` cookie back as the
  `X-XSRF-TOKEN` header;
- only the short-lived access token is kept in secure storage, because it is the
  only credential the app itself ever sends.

**No backend change was needed for any of this.**

`AuthService` owns a plain Dio; `apiClientProvider` owns a second one that
attaches the bearer token and, on a 401, refreshes once and replays the request.
They are separate so a failing refresh can never recurse into itself.

## Not supported yet

- **MFA.** `POST /auth/login` can answer `{ requiresMfa: true, ... }`. The app
  cannot complete that exchange, so it says so plainly instead of failing as if
  the password were wrong.
- **Push notifications.** No Firebase project exists, and the backend has no push
  path either: `NotificationChannel.Push` is declared but `Notification.Create`
  throws if asked for it. In-app notifications and email both already work.
- **Offline reads.** `drift` is in CuraTrack for this and will be borrowed when a
  screen actually needs it.
