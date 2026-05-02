using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Upstair.Api.Data;
using Upstair.Api.DTOs;
using Upstair.Api.Models;
using Upstair.Api.Services;

namespace Upstair.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly ApplicationDbContext dbContex;
        private readonly IAuthService authService;

        public UsersController(ApplicationDbContext db, IAuthService auth)
        {
            dbContex = db;
            authService = auth;
        }

        /// <summary>Full profile for the authenticated user (from JWT).</summary>
        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> GetMe()
        {
            var userId = GetCurrentUserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var user = await dbContex.Users.FindAsync(userId.Value);
            if (user == null)
            {
                return NotFound();
            }

            return Ok(ToDto(user));
        }

        /// <summary>Public registration — no login required.</summary>
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Create([FromBody] UserCreateDto dto)
        {
            try
            {
                var created = await authService.CreateUserAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int size = 20)
        {
            var skip = (page - 1) * size;
            var users = await dbContex
                .Users
                .OrderBy(u => u.Email)
                .Skip(skip)
                .Take(size)
                .Select(u => new UserReadDto
                {
                    Id = u.Id,
                    Name = u.Name,
                    Email = u.Email,
                    Hobby = u.Hobby,
                    DateOfBirth = u.DateOfBirth,
                    Gender = u.Gender,
                    IsActive = u.IsActive,
                    IsAdmin = u.IsAdmin,
                    CreatedAt = u.CreatedAt,
                    UpdatedAt = u.UpdatedAt
                })
                .ToListAsync();

            return Ok(users);
        }

        [HttpGet("{id}")]
        [Authorize]
        public async Task<IActionResult> GetById(Guid id)
        {
            if (!IsAdmin() && !IsSelf(id))
            {
                return Forbid();
            }

            var user = await dbContex.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            return Ok(ToDto(user));
        }

        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> Update(Guid id, [FromBody] UserUpdateDto dto)
        {
            var user = await dbContex.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var admin = IsAdmin();
            if (!admin && !IsSelf(id))
            {
                return Forbid();
            }

            if (admin
                && !string.IsNullOrWhiteSpace(dto.Email)
                && !string.Equals(dto.Email, user.Email, StringComparison.OrdinalIgnoreCase)
                && await dbContex.Users.AnyAsync(u => u.Email == dto.Email && u.Id != id))
            {
                return BadRequest(new { message = "Email already in use" });
            }

            if (admin)
            {
                ApplyAdminUpdates(user, dto);
            }
            else
            {
                var err = await TryApplySelfServiceUpdatesAsync(user, dto);
                if (err != null)
                {
                    return err;
                }
            }

            user.UpdatedAt = DateTimeOffset.UtcNow;

            await dbContex.SaveChangesAsync();
            return NoContent();
        }

        private static void ApplyAdminUpdates(User user, UserUpdateDto dto)
        {
            if (!string.IsNullOrWhiteSpace(dto.Name))
            {
                user.Name = dto.Name;
            }

            if (!string.IsNullOrWhiteSpace(dto.Email))
            {
                user.Email = dto.Email;
            }

            if (dto.Hobby != null)
            {
                user.Hobby = dto.Hobby;
            }

            if (dto.DateOfBirth.HasValue)
            {
                user.DateOfBirth = dto.DateOfBirth;
            }

            if (dto.Gender != null)
            {
                user.Gender = dto.Gender;
            }

            if (dto.IsActive.HasValue)
            {
                user.IsActive = dto.IsActive.Value;
            }
        }

        private async Task<IActionResult?> TryApplySelfServiceUpdatesAsync(User user, UserUpdateDto dto)
        {
            if (!string.IsNullOrWhiteSpace(dto.Name))
            {
                user.Name = dto.Name;
            }

            if (!string.IsNullOrWhiteSpace(dto.Email)
                && !string.Equals(dto.Email, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                var taken = await dbContex.Users.AnyAsync(u => u.Email == dto.Email && u.Id != user.Id);
                if (taken)
                {
                    return BadRequest(new { message = "Email already in use" });
                }

                user.Email = dto.Email;
            }

            if (dto.Hobby != null)
            {
                user.Hobby = dto.Hobby;
            }

            if (dto.DateOfBirth.HasValue)
            {
                user.DateOfBirth = dto.DateOfBirth;
            }

            if (dto.Gender != null)
            {
                user.Gender = dto.Gender;
            }

            return null;
        }

        [HttpDelete("{id}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var user = await dbContex.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            dbContex.Users.Remove(user);
            await dbContex.SaveChangesAsync();
            return NoContent();
        }

        [HttpPost("{id}/change-password")]
        [Authorize]
        public async Task<IActionResult> ChangePassword(Guid id, [FromBody] ChangePasswordDto dto)
        {
            if (!IsAdmin() && !IsSelf(id))
            {
                return Forbid();
            }

            var user = await dbContex.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            if (!BCrypt.Net.BCrypt.Verify(dto.OldPassword, user.PasswordHash))
            {
                return BadRequest(new { message = "Old password is incorrect" });
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContex.SaveChangesAsync();
            return NoContent();
        }

        private static UserReadDto ToDto(User user) => new()
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            Hobby = user.Hobby,
            DateOfBirth = user.DateOfBirth,
            Gender = user.Gender,
            IsActive = user.IsActive,
            IsAdmin = user.IsAdmin,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt
        };

        private bool IsAdmin() =>
            User.IsInRole("Admin")
            || string.Equals(User.FindFirst("role")?.Value, "Admin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(User.FindFirst(ClaimTypes.Role)?.Value, "Admin", StringComparison.OrdinalIgnoreCase);

        private bool IsSelf(Guid id)
        {
            var self = GetCurrentUserId();
            return self != null && self.Value == id;
        }

        private Guid? GetCurrentUserId()
        {
            var raw =
                User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value
                ?? User.FindFirst("nameid")?.Value;

            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }
}
