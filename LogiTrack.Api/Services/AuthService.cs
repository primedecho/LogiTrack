using LogiTrack.Api.Configuration;
using LogiTrack.Api.Dtos;
using LogiTrack.Api.Exceptions;
using LogiTrack.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace LogiTrack.Api.Services;

public class AuthService
{
    public const string GenericLoginFailureMessage = "Invalid username or password.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly JwtTokenService _jwtTokenService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        SignInManager<ApplicationUser> signInManager,
        JwtTokenService jwtTokenService,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _signInManager = signInManager;
        _jwtTokenService = jwtTokenService;
        _logger = logger;
    }

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await _userManager.FindByNameAsync(request.Username) is not null
            || await _userManager.FindByEmailAsync(request.Email) is not null)
        {
            throw new ConflictException("An account with that username or email already exists.");
        }

        var user = new ApplicationUser
        {
            UserName = request.Username.Trim(),
            Email = request.Email.Trim()
        };

        IdentityResult result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error =>
                    error.Code.Contains("Duplicate", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException("An account with that username or email already exists.");
            }

            string message = string.Join(" ", result.Errors.Select(error => error.Description));
            throw new ArgumentException(message);
        }

        await EnsureRoleExistsAsync(AppRoles.User);
        IdentityResult roleResult = await _userManager.AddToRoleAsync(user, AppRoles.User);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            throw new InvalidOperationException("The account could not be assigned the User role.");
        }

        _logger.LogInformation("Registered a new account for username {Username}.", user.UserName);
        return new RegisterResponse
        {
            Username = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty
        };
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ApplicationUser? user = await _userManager.FindByNameAsync(request.Username)
            ?? await _userManager.FindByEmailAsync(request.Username);

        if (user is null)
        {
            _logger.LogInformation("Login failed.");
            throw new UnauthorizedAccessException(GenericLoginFailureMessage);
        }

        SignInResult signInResult = await _signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);

        if (!signInResult.Succeeded)
        {
            _logger.LogInformation("Login failed.");
            throw new UnauthorizedAccessException(GenericLoginFailureMessage);
        }

        IList<string> roles = await _userManager.GetRolesAsync(user);
        (string token, DateTime expiresAt) = _jwtTokenService.CreateToken(user, roles);
        _logger.LogInformation("Login succeeded for username {Username}.", user.UserName);

        return new LoginResponse
        {
            AccessToken = token,
            TokenType = "Bearer",
            ExpiresAt = expiresAt
        };
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedAccessException("Authentication is required.");
        }

        ApplicationUser? user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            throw new UnauthorizedAccessException("Authentication is required.");
        }

        return new CurrentUserResponse
        {
            Username = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty
        };
    }

    private async Task EnsureRoleExistsAsync(string roleName)
    {
        if (!await _roleManager.RoleExistsAsync(roleName))
        {
            IdentityResult result = await _roleManager.CreateAsync(new IdentityRole(roleName));
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"The {roleName} role could not be created.");
            }
        }
    }
}
