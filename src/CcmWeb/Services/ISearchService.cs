using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>
/// The global search behind the topbar box (M16). One query for the whole page: the procedure decides
/// which sections the role may see and returns the best rows of each, with the number of matches.
/// </summary>
public interface ISearchService
{
    /// <summary>
    /// Every section the role may see that matches <paramref name="keyword"/>. A keyword shorter than
    /// <c>WorkConstants.Search.MinKeywordLength</c> never reaches the database; the result then carries
    /// <see cref="GlobalSearchViewModel.TooShort"/>.
    /// </summary>
    Task<GlobalSearchViewModel> SearchAsync(
        string? keyword, string? role, CancellationToken ct = default);
}
