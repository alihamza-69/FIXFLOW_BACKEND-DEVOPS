using System.ComponentModel.DataAnnotations;
using FixFlow.Domain.Enums;

namespace FixFlow.Application.DTOs;

public record RegisterRequestDto(
    [Required, MinLength(2), MaxLength(100)] string Name,
    [Required, EmailAddress, MaxLength(160)] string Email,
    [Required, MinLength(6), MaxLength(100)] string Password,
    UserRole Role = UserRole.Requester);

public record LoginRequestDto(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserDto(
    Guid Id,
    string Name,
    string Email,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAt);

public record AuthResponseDto(
    string Token,
    DateTime ExpiresAtUtc,
    UserDto User);

public record UpdateUserStatusDto(
    UserRole Role,
    bool IsActive);
