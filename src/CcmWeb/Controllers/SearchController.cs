using CcmWeb.Helpers;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CcmWeb.Controllers;

/// <summary>
/// The global search page (M16). Every signed-in role may use it; which sections come back is decided
/// by the role inside <c>sp_GlobalSearch</c>, so hiding a group here is never the only protection.
/// </summary>
[Authorize]
public class SearchController(ISearchService search) : Controller
{
    [HttpGet("/search")]
    public async Task<IActionResult> Index(string? q, CancellationToken ct)
    {
        var model = await search.SearchAsync(q, User.GetRole(), ct);
        return View("~/Views/Search/Index.cshtml", model);
    }
}
