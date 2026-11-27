using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AcxiomCRM.Areas.Identity.Pages.Account;

[Authorize(Roles = "Admin")]
public class RegisterModel : PageModel
{
    public IActionResult OnGet()
    {
        return RedirectToAction(
            "Create",
            "AdminUsers",
            new { area = "" });
    }

    public IActionResult OnPost()
    {
        return RedirectToAction(
            "Create",
            "AdminUsers",
            new { area = "" });
    }
}