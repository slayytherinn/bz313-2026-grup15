using System.Text.RegularExpressions;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Auth;

/// <summary>
/// Yönetici personel yönetimi uç noktaları: GET/POST/PATCH /api/staff.
/// CONTRACT Bölüm 1.3 ve Bölüm 5.4.
/// </summary>
public static partial class StaffAdminEndpoints
{
    private const int MinUsernameLength = 3;
    private const int MaxUsernameLength = 32;
    private const int MinPasswordLength = 8;

    [GeneratedRegex("^[a-zA-Z0-9._]+$")]
    private static partial Regex UsernameRegex();

    public static async Task<IResult> ListAsync(AppDbContext db, CancellationToken ct)
    {
        var items = await db.Staff.AsNoTracking()
            .OrderBy(s => s.Id)
            .Select(s => new StaffAdminDto(s.Id, s.Username, s.FullName, s.Role, s.IsActive))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    public static async Task<IResult> CreateAsync(
        CreateStaffRequest request,
        AppDbContext db,
        IPasswordHasher<Staff> hasher,
        CancellationToken ct)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        var errors = new Dictionary<string, string[]>();

        if (username.Length is < MinUsernameLength or > MaxUsernameLength || !UsernameRegex().IsMatch(username))
            errors["username"] = ["Kullanıcı adı 3–32 karakter olmalı; yalnızca harf, rakam, nokta ve alt çizgi içerebilir."];

        if (string.IsNullOrWhiteSpace(fullName))
            errors["fullName"] = ["Ad soyad zorunludur."];

        if (request.Role is null || !Enum.IsDefined(request.Role.Value))
            errors["role"] = ["Geçerli bir rol seçilmelidir."];

        if (password.Length < MinPasswordLength)
            errors["password"] = ["Parola en az 8 karakter olmalıdır."];

        if (errors.Count > 0)
            return ValidationFailed(errors);

        var exists = await db.Staff.AnyAsync(s => s.Username == username, ct);
        if (exists)
            return DuplicateUsername();

        var staff = new Staff
        {
            Username = username,
            FullName = fullName,
            Role = request.Role!.Value,
            PasswordHash = string.Empty,
            IsActive = true
        };
        staff.PasswordHash = hasher.HashPassword(staff, password);

        db.Staff.Add(staff);
        await db.SaveChangesAsync(ct);

        return Results.Created($"/api/staff/{staff.Id}", ToDto(staff));
    }

    public static async Task<IResult> UpdateAsync(
        int id,
        UpdateStaffRequest request,
        AppDbContext db,
        IPasswordHasher<Staff> hasher,
        CancellationToken ct)
    {
        var staff = await db.Staff.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (staff is null)
            return ApiProblems.Create(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Personel bulunamadı.");

        var errors = new Dictionary<string, string[]>();

        if (request.FullName is not null && string.IsNullOrWhiteSpace(request.FullName))
            errors["fullName"] = ["Ad soyad boş olamaz."];

        if (request.Role is not null && !Enum.IsDefined(request.Role.Value))
            errors["role"] = ["Geçerli bir rol seçilmelidir."];

        if (request.NewPassword is not null && request.NewPassword.Length < MinPasswordLength)
            errors["newPassword"] = ["Yeni parola en az 8 karakter olmalıdır."];

        if (errors.Count > 0)
            return ValidationFailed(errors);

        if (request.FullName is not null)
            staff.FullName = request.FullName.Trim();

        if (request.Role is not null)
        {
            staff.Role = request.Role.Value;
            // ApprovalPinHash yalnızca Manager rolünde dolu olabilir (CONTRACT Bölüm 3, Staff).
            if (staff.Role != StaffRole.Manager)
                staff.ApprovalPinHash = null;
        }

        if (request.IsActive is not null)
            staff.IsActive = request.IsActive.Value;

        if (request.NewPassword is not null)
            staff.PasswordHash = hasher.HashPassword(staff, request.NewPassword);

        await db.SaveChangesAsync(ct);

        return Results.Ok(ToDto(staff));
    }

    private static StaffAdminDto ToDto(Staff staff) =>
        new(staff.Id, staff.Username, staff.FullName, staff.Role, staff.IsActive);

    private static IResult DuplicateUsername() =>
        Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Bu kullanıcı adı zaten kullanılıyor.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = ErrorCodes.DuplicateValue,
                ["details"] = new { field = "username" }
            });

    private static IResult ValidationFailed(Dictionary<string, string[]> errors) =>
        Results.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Gönderilen bilgiler geçersiz.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = ErrorCodes.ValidationFailed,
                ["errors"] = errors
            });
}