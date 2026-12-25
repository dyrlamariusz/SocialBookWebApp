# SocialBook — social network on .NET microservices

A small social network built as **three ASP.NET Core 8 microservices**, each with its **own SQL Server database**,
and a **Blazor Server** frontend. Users register and log in with JWT, write posts, comment, like and add friends.

![SocialBook home feed](docs/screenshots/home.png)

## Quick start

Requires only [Docker](https://www.docker.com/products/docker-desktop/).

```bash
docker compose up --build
```

Open **http://localhost:5174** and register an account. On first start each service creates its database
with EF Core migrations. Wait about 30 s for SQL Server to come up.

| Service | URL |
|---|---|
| Frontend (Blazor Server) | http://localhost:5174 |
| IdentityAPI (Swagger) | http://localhost:5001/swagger |
| PeopleAPI (Swagger) | http://localhost:5002/swagger |
| PostAPI (Swagger) | http://localhost:5003/swagger |

Passwords and the JWT signing key have development defaults. To change them, copy `.env.example` to `.env`.
`docker compose down -v` removes the databases.

## Features

- Registration and login with ASP.NET Core Identity; JWT access tokens
- Session survives page reloads: the token is stored encrypted with `ProtectedLocalStorage`
- Home feed with post count, likes and comments, plus "People you may know"
- Posts: create, like (once per user), comment
- Friends: send, accept and reject friend requests; add from suggestions; friends list on the profile
- Editable profile (name, e-mail)
- The UI checks each service's `/health` endpoint and degrades gracefully when one is down

## Architecture

```mermaid
flowchart LR
    Browser(["Browser"]) -- "SignalR (Blazor Server)" --> FE["SocialBook<br/>Blazor Server frontend"]

    FE -- "REST + JWT" --> ID["IdentityAPI<br/>register · login · /me"]
    FE -- "REST + JWT" --> PE["PeopleAPI<br/>profiles · friends · requests"]
    FE -- "REST + JWT" --> PO["PostAPI<br/>posts · comments · likes"]

    PE -- "validate token<br/>GET /api/Auth/me" --> ID
    PO -- "validate token<br/>GET /api/Auth/me" --> ID

    ID --> DB1[("IdentityDB<br/>SQL Server")]
    PE --> DB2[("PeopleDB<br/>SQL Server")]
    PO --> DB3[("PostDB<br/>SQL Server")]
```

- **Database per service.** Each API owns its schema and applies its own EF Core migrations on startup.
  Services never read each other's tables.
- **Identity as the token authority.** IdentityAPI issues signed JWTs. PeopleAPI and PostAPI do not share
  the signing key: they forward the caller's token to `IdentityAPI /api/Auth/me` and get back the user's id and name.
- **Denormalised author names.** PostAPI stores the author's display name with each post and comment,
  so rendering the feed does not need a call to another service per post.
- **Frontend.** Blazor Server keeps the UI state on the server. Typed `HttpClient` services attach the user's JWT
  to every API call. Service URLs come from configuration (`Services__IdentityApi`, …).

### Login and an authenticated request

```mermaid
sequenceDiagram
    actor U as User
    participant FE as SocialBook (Blazor)
    participant ID as IdentityAPI
    participant PO as PostAPI

    U->>FE: username + password
    FE->>ID: POST /api/Auth/login
    ID-->>FE: JWT (1 h)
    FE->>FE: store token (ProtectedLocalStorage)
    U->>FE: write a post
    FE->>PO: POST /api/posts (Bearer JWT)
    PO->>ID: GET /api/Auth/me (Bearer JWT)
    ID-->>PO: user id + full name
    PO->>PO: save post with author
    PO-->>FE: 200 OK
```

### Project layout

```
IdentityAPI/   ASP.NET Core Identity, JWT issuing, /api/Auth/{register,login,me}
PeopleAPI/     profiles, friendships, friend requests
PostAPI/       posts, comments, likes
SocialBook/    Blazor Server frontend
docker-compose.yml   3× SQL Server 2022 + 3 APIs + frontend, with health checks
```

## Tech stack

C# · .NET 8 · ASP.NET Core Web API · Blazor Server · ASP.NET Core Identity · JWT · Entity Framework Core ·
SQL Server 2022 · Swagger · Docker Compose

## Screenshots

| | |
|---|---|
| ![Login](docs/screenshots/login.png) | ![Posts](docs/screenshots/posts.png) |
| Login | Posts with likes and comments |
| ![Friend requests](docs/screenshots/friends.png) | ![Profile](docs/screenshots/profile.png) |
| Incoming friend request | Profile with friends list |

## Known limitations and next steps

- Every request to PeopleAPI or PostAPI makes a round trip to IdentityAPI to validate the token. Validating the JWT
  locally in each service, with a shared signing key or JWKS, would remove that coupling.
- No paging in the feed and no image uploads yet (`Post.ImageUrl` is reserved for that).
- No automated tests yet.
