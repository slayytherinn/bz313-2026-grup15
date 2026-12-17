using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Auth;

/// <summary>
/// Personel yönetimi istek ve yanıt modelleri (CONTRACT Bölüm 5.4).
/// PasswordHash ve ApprovalPinHash asla dışarı dönmez.
/// </summary>
public sealed record StaffAdminDto(
    int Id,
    string Username,
    string FullName,
    StaffRole Role,
    bool IsActive);

public sealed record CreateStaffRequest(
    string? Username,
    string? FullName,
    StaffRole? Role,
    string? Password);

public sealed record UpdateStaffRequest(
    string? FullName,
    StaffRole? Role,
    bool? IsActive,
    string? NewPassword);