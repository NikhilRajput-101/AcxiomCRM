
#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using AcxiomCRM.Services;

namespace AcxiomCRM.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class LoginModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<LoginModel> _logger;
        private readonly AuditService _auditService;

        public LoginModel(
            SignInManager<IdentityUser> signInManager,
            UserManager<IdentityUser> userManager,
            ILogger<LoginModel> logger,
            AuditService auditService)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
            _auditService = auditService;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public IList<AuthenticationScheme> ExternalLogins
        {
            get;
            set;
        }

        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; }

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        public async Task OnGetAsync(
            string returnUrl = null)
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(
                    string.Empty, ErrorMessage);
            }

            if (string.IsNullOrEmpty(returnUrl) ||
                !Url.IsLocalUrl(returnUrl))
            {
                returnUrl = Url.Content("~/");
            }

            await HttpContext.SignOutAsync(
                IdentityConstants.ExternalScheme);

            ExternalLogins = (
                await _signInManager
                    .GetExternalAuthenticationSchemesAsync()
            ).ToList();

            ReturnUrl = returnUrl;
        }

        public async Task<IActionResult> OnPostAsync(
            string returnUrl = null)
        {
            if (string.IsNullOrEmpty(returnUrl) ||
                !Url.IsLocalUrl(returnUrl))
            {
                returnUrl = Url.Content("~/");
            }

            ReturnUrl = returnUrl;

            ExternalLogins = (
                await _signInManager
                    .GetExternalAuthenticationSchemesAsync()
            ).ToList();

            if (!ModelState.IsValid)
                return Page();

            var user = await _userManager
                .FindByEmailAsync(Input.Email.Trim());

            var result = user == null
                ? Microsoft.AspNetCore.Identity.SignInResult.Failed
                : await _signInManager.PasswordSignInAsync(
                    user,
                    Input.Password,
                    Input.RememberMe,
                    lockoutOnFailure: true);

            // SUCCESSFUL LOGIN
            if (result.Succeeded)
            {
                _logger.LogInformation("User logged in.");

                await _auditService.LogAsync(
                    action: "Login",
                    entityName: "Authentication",
                    recordId: user.Id,
                    newValue: "Successful login",
                    result: "Success",
                    userId: user.Id);

                return LocalRedirect(returnUrl);
            }

            // TWO-FACTOR AUTHENTICATION
            if (result.RequiresTwoFactor)
            {
                return RedirectToPage(
                    "./LoginWith2fa",
                    new
                    {
                        ReturnUrl = returnUrl,
                        RememberMe = Input.RememberMe
                    });
            }

            // ACCOUNT LOCKOUT
            if (result.IsLockedOut)
            {
                _logger.LogWarning(
                    "Login blocked by account lockout.");

                await _auditService.LogAsync(
                    action: "Failed Login",
                    entityName: "Authentication",
                    recordId: user?.Id,
                    newValue: "Login blocked: account locked",
                    result: "Locked Out",
                    userId: user?.Id);

                return RedirectToPage("./Lockout");
            }

            // FAILED LOGIN
            await _auditService.LogAsync(
                action: "Failed Login",
                entityName: "Authentication",
                recordId: user?.Id,
                newValue: result.IsNotAllowed
                    ? "Login not permitted"
                    : "Invalid credentials",
                result: "Failed",
                userId: user?.Id);

            ModelState.AddModelError(
                string.Empty,
                "Invalid login attempt.");

            return Page();
        }
    }
}
