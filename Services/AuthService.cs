using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Upstair.Api.Data;
using Upstair.Api.DTOs;
using Upstair.Api.Models;
using BCrypt.Net;

namespace Upstair.Api.Services
{
    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext dbContex;
        private readonly IConfiguration appConfiguration;

        public AuthService(ApplicationDbContext db, IConfiguration config)
        {
            dbContex = db;
            appConfiguration = config;
        }

        public async Task<AuthResponse> AuthenticateAsync(LoginRequest request)
        {
            var user = await dbContex.Users.FirstOrDefaultAsync(u => u.Email == request.Email);
            if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            {
                throw new Exception("Invalid credentials");
            }

            var accessToken = GenerateJwtToken(user);
            var refreshToken = GenerateRefreshToken();

            var tokenEntity = new RefreshToken
            {
                Id = Guid.NewGuid(),
                Token = refreshToken,
                UserId = user.Id,
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(appConfiguration.GetValue<int>("Jwt:RefreshTokenDays", 7))
            };

            dbContex.RefreshTokens.Add(tokenEntity);
            await dbContex.SaveChangesAsync();

            return new AuthResponse
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresIn = appConfiguration.GetValue<int>("Jwt:AccessTokenMinutes", 15) * 60,
                UserId = user.Id
            };
        }

        public async Task<AuthResponse> RefreshTokenAsync(string refreshToken)
        {
            var token = await dbContex
                                .RefreshTokens
                                .Include(t => t.User)
                                .FirstOrDefaultAsync(t => t.Token == refreshToken);

            if (token == null)
            {
                throw new Exception("Invalid refresh token");
            }

            if (!token.IsActive)
            {
                throw new Exception("Refresh token expired or revoked");
            }

            if (!string.IsNullOrEmpty(token.ReplacedByToken))
            {
                throw new Exception("Refresh token has been replaced");
            }

            token.RevokedAt = DateTimeOffset.UtcNow;
            var newRefresh = GenerateRefreshToken();
            var newTokenEntity = new RefreshToken
            {
                Id = Guid.NewGuid(),
                Token = newRefresh,
                UserId = token.UserId,
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(appConfiguration.GetValue<int>("Jwt:RefreshTokenDays", 1)), // default 2 days
                CreatedAt = DateTimeOffset.UtcNow,
                ReplacedByToken = null
            };

            token.ReplacedByToken = newRefresh;
            dbContex.RefreshTokens.Add(newTokenEntity);
            await dbContex.SaveChangesAsync();

            var access = GenerateJwtToken(token.User!);
            return new AuthResponse
            {
                AccessToken = access,
                RefreshToken = newRefresh,
                ExpiresIn = appConfiguration.GetValue<int>("Jwt:AccessTokenMinutes", 15) * 60,
                UserId = token.UserId
            };
        }

        public async Task<UserReadDto> CreateUserAsync(UserCreateDto dto)
        {
            var exists = await dbContex
                                    .Users
                                    .AnyAsync(u => u.Email == dto.Email);

            if (exists)
            {
                throw new Exception("Email already registered");
            }

            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = dto.Name,
                Email = dto.Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
                Hobby = dto.Hobby,
                DateOfBirth = dto.DateOfBirth,
                Gender = dto.Gender,
                CreatedAt = DateTimeOffset.UtcNow
            };

            dbContex.Users.Add(user);
            await dbContex.SaveChangesAsync();

            return new UserReadDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                Hobby = user.Hobby,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                IsActive = user.IsActive,
                IsAdmin = user.IsAdmin,
                CreatedAt = user.CreatedAt
            };
        }

        public async Task<bool> RevokeRefreshTokenAsync(string refreshToken)
        {
            var token = await dbContex.RefreshTokens.FirstOrDefaultAsync(t => t.Token == refreshToken);
            if (token == null) return false;
            token.RevokedAt = DateTimeOffset.UtcNow;
            await dbContex.SaveChangesAsync();
            return true;
        }

        public async Task<User?> GetUserByIdAsync(Guid id)
        {
            return await dbContex.Users.FirstOrDefaultAsync(u => u.Id == id);
        }

        private string GenerateJwtToken(User user)
        {
            var jwtSection = appConfiguration.GetSection("Jwt");
            var secret = jwtSection.GetValue<string>("Secret");
            var issuer = jwtSection.GetValue<string>("Issuer");
            var audience = jwtSection.GetValue<string>("Audience");
            var minutes = jwtSection.GetValue<int>("AccessTokenMinutes", 15);

            var key = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(secret));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim("name", user.Name),
                new Claim("role", user.IsAdmin ? "Admin" : "User"),
            };

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(minutes),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private string GenerateRefreshToken()
        {
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        }
    }
}