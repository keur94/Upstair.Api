using Upstair.Api.DTOs;
using Upstair.Api.Models;

namespace Upstair.Api.Services
{
    public interface IAuthService
    {
        Task<AuthResponse> AuthenticateAsync(LoginRequest request);
        Task<AuthResponse> RefreshTokenAsync(string refreshToken);
        Task<UserReadDto> CreateUserAsync(UserCreateDto dto);
        Task<bool> RevokeRefreshTokenAsync(string refreshToken);
        Task<User?> GetUserByIdAsync(Guid id);
    }
}