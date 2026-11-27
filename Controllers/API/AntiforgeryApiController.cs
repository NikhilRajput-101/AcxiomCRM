
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers.Api;

[ApiController]
[Route("api/antiforgery")]
[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class AntiforgeryApiController : ControllerBase
{
    [HttpGet]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public IActionResult GetToken(
        [FromServices] IAntiforgery antiforgery)
    {
        var tokens =
            antiforgery.GetAndStoreTokens(HttpContext);

        return Ok(new
        {
            requestToken = tokens.RequestToken,
            headerName = tokens.HeaderName
        });
    }
}
