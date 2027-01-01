using System.Net.Mail;
using System.Security.Claims;
using ChargeDisputeDesk.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChargeDisputeDesk.Accounts;

public record SignUpRequest(string? FullName, string? Email, string? Password);
public record LoginRequest(string? Email, string? Password);
public record UserResponse(string FullName, string Email, string Role);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapPost("/signup", SignUpAsync).AllowAnonymous();
        group.MapPost("/login", LoginAsync).AllowAnonymous();
        // The cast matters: a method taking only HttpContext binds as a RequestDelegate, which drops the result.
        group.MapPost("/logout", (Delegate)LogoutAsync).RequireAuthorization();
        group.MapGet("/me", Me).RequireAuthorization();
    }

    // The request has no role. Everyone who signs up is a customer; agents are only created by the seeder.
    private static async Task<IResult> SignUpAsync(
        SignUpRequest request, AppDbContext db, IPasswordHasher<User> hasher,
        HttpContext http, CancellationToken cancellationToken)
    {
        var fullName = request.FullName?.Trim() ?? "";
        var email = NormalizeEmail(request.Email);
        var password = request.Password ?? "";

        var errors = new Dictionary<string, string[]>();
        if (fullName.Length is 0 or > 100)
        {
            errors["fullName"] = ["Enter your name, up to 100 characters."];
        }
        if (email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
        {
            errors["email"] = ["Enter a valid email address."];
        }
        if (password.Length is < 8 or > 128)
        {
            errors["password"] = ["Use a password of 8 to 128 characters."];
        }
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = fullName,
            Email = email,
            PasswordHash = "",
            Role = UserRole.Customer
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Problem(title: "This email is already registered.", statusCode: StatusCodes.Status409Conflict);
        }

        await SignInAsync(http, user);
        return Results.Created("/api/auth/me", ToResponse(user));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request, AppDbContext db, IPasswordHasher<User> hasher,
        HttpContext http, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Same answer for an unknown email and a wrong password.
        if (user is null ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? "") == PasswordVerificationResult.Failed)
        {
            return Results.Problem(title: "Wrong email or password.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await SignInAsync(http, user);
        return Results.Ok(ToResponse(user));
    }

    private static async Task<IResult> LogoutAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.NoContent();
    }

    private static IResult Me(ClaimsPrincipal principal) => Results.Ok(new UserResponse(
        principal.FindFirstValue(ClaimTypes.Name)!,
        principal.FindFirstValue(ClaimTypes.Email)!,
        principal.FindFirstValue(ClaimTypes.Role)!));

    // The signed cookie carries the id and role. Every later permission check reads them from here.
    private static Task SignInAsync(HttpContext http, User user)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }

    private static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";

    private static UserResponse ToResponse(User user) => new(user.FullName, user.Email, user.Role.ToString());
}
