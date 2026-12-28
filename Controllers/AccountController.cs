using System.Security.Claims;
using BookApp.Data;
using BookApp.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookApp.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public AccountController(AppDbContext db) => _db = db;

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "Books");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedInput = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .OrderByDescending(u => u.Role == "Admin")
            .FirstOrDefaultAsync(u =>
                u.Email.ToLower() == normalizedInput ||
                u.FullName.ToLower() == normalizedInput);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "ឈ្មោះគណនី/អ៊ីមែល ឬពាក្យសម្ងាត់មិនត្រឹមត្រូវទេ។ សូមព្យាយាមម្ដងទៀត!");
            return View(model);
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "ឈ្មោះគណនី/អ៊ីមែល ឬពាក្យសម្ងាត់មិនត្រឹមត្រូវទេ។ សូមព្យាយាមម្ដងទៀត!");
            return View(model);
        }

        await SignInUserAsync(user, model.RememberMe);
        TempData["SuccessMessage"] = user.Role == "Admin"
            ? $"សូមស្វាគមន៍ Admin {user.FullName}!"
            : $"សូមស្វាគមន៍ការត្រឡប់មកវិញ, {user.FullName}!";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Books");
    }

    [HttpGet]
    public IActionResult SignUp(string? returnUrl = null) => RedirectToAction(nameof(Register), new { returnUrl });

    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "Books");
        }

        return View(new RegisterViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var trimmedName = model.FullName.Trim();
        if (trimmedName.Equals("BroPheap_Admin", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.FullName), "ឈ្មោះនេះត្រូវបានរក្សាទុកសម្រាប់គណនី Admin រួចហើយ។");
            return View(model);
        }

        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        var emailExists = await _db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail);
        if (emailExists)
        {
            ModelState.AddModelError(nameof(model.Email), "អ៊ីមែលនេះត្រូវបានចុះឈ្មោះរួចហើយ (Email is already registered)");
            return View(model);
        }

        var user = new User
        {
            FullName = trimmedName,
            Email = normalizedEmail,
            Role = "User",
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        await SignInUserAsync(user, isPersistent: true);
        TempData["SuccessMessage"] = $"គណនីរបស់អ្នកត្រូវបានបង្កើតដោយជោគជ័យ! សូមស្វាគមន៍ {user.FullName}។";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Books");
    }

    [HttpGet]
    public IActionResult AccessDenied(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(string? returnUrl = null)
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["SuccessMessage"] = "អ្នកបានចាកចេញពីគណនីដោយជោគជ័យ។";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return RedirectToAction(nameof(Login), new { returnUrl });
        }
        return RedirectToAction(nameof(Login));
    }

    private async Task SignInUserAsync(User user, bool isPersistent)
    {
        var role = string.IsNullOrWhiteSpace(user.Role) ? "User" : user.Role;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, role)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = isPersistent,
            ExpiresUtc = isPersistent ? DateTimeOffset.UtcNow.AddDays(7) : DateTimeOffset.UtcNow.AddHours(12)
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            authProperties);
    }
}
