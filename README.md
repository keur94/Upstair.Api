# Upstair.Api (Backend)

This ASP.NET Core Web API provides User CRUD and JWT-based authentication (access + refresh tokens) using PostgreSQL via EF Core.

Configuration
- Edit `appsettings.json` or set environment variables for connection string and JWT secret.

Required environment variables (recommended):
- `ConnectionStrings__DefaultConnection` - Postgres connection string
- `Jwt__Secret` - JWT signing secret

Run (Windows PowerShell):
```powershell
cd backend\Upstair.Api
dotnet restore
dotnet tool install --global dotnet-ef --version 9.*
dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run
```

Swagger will be available at `https://localhost:{port}/swagger` when running in Development.

Endpoints
- `POST /api/users` - create user
- `GET /api/users` - list users
- `GET /api/users/{id}` - get user
- `PUT /api/users/{id}` - update user
- `DELETE /api/users/{id}` - delete user
- `POST /api/auth/login` - login
- `POST /api/auth/refresh` - refresh token
- `GET /api/auth/validate` - validate access token

Notes
- Change the default JWT secret before production.
- Passwords are hashed with BCrypt.
