
#nullable disable

using System.Threading.Tasks;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using AcxiomCRM.Services;

namespace AcxiomCRM.Areas.Identity.Pages.Account
{
    [Authorize]
    public class LogoutModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<LogoutModel> _logger;
        private readonly AuditService _auditService;

        public LogoutModel(
            SignInManager<IdentityUser> signInManager,
            ILogger<LogoutModel> logger,
            AuditService auditService)
        {
            _signInManager = signInManager;
            _logger = logger;
            _auditService = auditService;
        }

        public async Task<IActionResult> OnPost(
            string returnUrl = null)
        {
            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            await _signInManager.SignOutAsync();

            _logger.LogInformation("User logged out.");

            await _auditService.LogAsync(
                action: "Logout",
                entityName: "Authentication",
                recordId: userId,
                newValue: "User logged out",
                result: "Success",
                userId: userId);

            if (!string.IsNullOrEmpty(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToPage("./Login");
        }
    }
}
