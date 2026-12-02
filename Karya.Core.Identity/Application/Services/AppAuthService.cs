using Karya.Core.Identity.Domains.Entities;
using Karya.Core.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;

namespace Karya.Core.Identity.Application.Services;

public class AppAuthService : IAppAuthService
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly DbContext _dbContext;

    public AppAuthService(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager, DbContext dbContext)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _dbContext = dbContext;
    }

    public virtual async Task<ClaimsPrincipal?> LoginAsync(string userName, string password, string tenantId)
    {
        var user = await _userManager.FindByNameAsync(userName);
        if (user is null)
            throw new UnauthorizedAccessException("Invalid username, password or tenant.");

        if (!user.IsActive)
            throw new UnauthorizedAccessException("User is not active.");

        var passwordResult = await _signInManager.CheckPasswordSignInAsync(user, password, false);
        if (!passwordResult.Succeeded)
            throw new UnauthorizedAccessException("Invalid username, password or tenant.");

        if (!string.Equals(user.TenantId, tenantId, StringComparison.Ordinal))
        {
            var hasTenant = await _dbContext.Set<AppUserTenant>().AnyAsync(x => x.UserId == user.Id && x.TenantId == tenantId);

            if (!hasTenant)
                throw new UnauthorizedAccessException("Invalid username, password or tenant.");

            //user.TenantId = tenantId;
            //var updateResult = await _userManager.UpdateAsync(user);
            //if (!updateResult.Succeeded) return null;
        }

        return CreatePrincipal(user, tenantId);
    }

    public virtual async Task<ClaimsPrincipal?> ChangeTenantAsync(ClaimsPrincipal principal, string tenantId)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            throw new UnauthorizedAccessException("Active session is required.");

        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("TenantId is required.", nameof(tenantId));

        var userId = principal.GetClaim(OpenIddictConstants.Claims.Subject) ?? principal.GetClaim("UserId");
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("Invalid active session.");

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
            throw new UnauthorizedAccessException("User not found or inactive.");

        var hasTenant = await _dbContext.Set<AppUserTenant>()
            .AnyAsync(x => x.UserId == user.Id && x.TenantId == tenantId);

        if (!hasTenant)
            throw new UnauthorizedAccessException("User is not assigned to the requested tenant.");

        return CreatePrincipal(user, tenantId);
    }

    public virtual async Task<ClaimsPrincipal?> RefreshAsync(ClaimsPrincipal refreshPrincipal)
    {
        var userId = refreshPrincipal.GetClaim(OpenIddictConstants.Claims.Subject);
        var tenantId = refreshPrincipal.GetClaim("TenantId");

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(tenantId))
            throw new UnauthorizedAccessException("The refresh token is no longer valid.");

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
            throw new UnauthorizedAccessException("The refresh token is no longer valid.");

        var hasTenant = await _dbContext.Set<AppUserTenant>()
            .AnyAsync(x => x.UserId == user.Id && x.TenantId == tenantId);

        if (!hasTenant)
            throw new UnauthorizedAccessException("The refresh token is no longer valid.");

        return CreatePrincipal(user, tenantId);
    }

    private static ClaimsPrincipal CreatePrincipal(AppUser user, string tenantId)
    {
        var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

        identity.AddClaim(OpenIddictConstants.Claims.Subject, user.Id.ToString());
        identity.AddClaim("UserId", user.Id.ToString());
        identity.AddClaim("TenantId", tenantId);
        identity.AddClaim("UserName", user.UserName ?? user.Id.ToString());
        identity.AddClaim("IsSystemAdmin", user.IsSystemAdmin.ToString());
        identity.AddClaim(OpenIddictConstants.Claims.Name, user.UserName ?? string.Empty);

        identity.SetDestinations(_ => new[] { OpenIddictConstants.Destinations.AccessToken });

        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(OpenIddictConstants.Scopes.OfflineAccess);

        return principal;
    }

    public virtual async Task<BaseResult<bool>> ForgotPasswordAsync(string email)
    {
        throw new NotImplementedException();
    }

    public void Dispose()
    {
        _userManager?.Dispose();
        _dbContext?.Dispose();
        GC.SuppressFinalize(this);
    }
}
