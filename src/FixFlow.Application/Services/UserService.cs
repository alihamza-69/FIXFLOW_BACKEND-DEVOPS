using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Enums;
using FixFlow.Domain.Exceptions;

namespace FixFlow.Application.Services;

public sealed class UserService
{
    private readonly IUserRepository _users;

    public UserService(IUserRepository users)
    {
        _users = users;
    }

    public async Task<IReadOnlyList<UserDto>> GetAllAsync(UserRole? roleFilter = null, CancellationToken ct = default)
    {
        var list = await _users.GetAllAsync(roleFilter, ct);
        return list.Select(AuthService.ToDto).ToList();
    }

    public async Task<UserDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"User {id} not found.");
        return AuthService.ToDto(user);
    }

    public async Task<UserDto> UpdateStatusAsync(Guid id, UpdateUserStatusDto dto, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"User {id} not found.");

        user.Role = dto.Role;
        user.IsActive = dto.IsActive;
        await _users.UpdateAsync(user, ct);
        return AuthService.ToDto(user);
    }
}
