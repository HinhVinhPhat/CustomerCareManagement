using System.Text;
using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace CcmWeb.Services;

/// <summary>
/// One call to <c>sp_GlobalSearch</c> for the whole <c>/search</c> page. The procedure already applies
/// the role filter and the per-section cap; this class only turns its rows into the sentences the page
/// prints, so no text is built inside the view and no keyword reaches a concatenated SQL string.
/// </summary>
public sealed class SearchService(
    ApplicationDbContext db,
    IStringLocalizer<SharedResource> localizer,
    ILogger<SearchService> logger) : ISearchService
{
    // The order the page draws the sections in; it matches the ORDER BY of the procedure.
    private static readonly string[] SectionOrder =
    [
        WorkConstants.Search.Sections.Customer,
        WorkConstants.Search.Sections.Contract,
        WorkConstants.Search.Sections.Feedback,
        WorkConstants.Search.Sections.Care
    ];

    public async Task<GlobalSearchViewModel> SearchAsync(
        string? keyword, string? role, CancellationToken ct = default)
    {
        var term = keyword?.Trim();

        if (string.IsNullOrEmpty(term))
        {
            return new GlobalSearchViewModel();
        }

        if (term.Length < WorkConstants.Search.MinKeywordLength)
        {
            return new GlobalSearchViewModel { Keyword = term, TooShort = true };
        }

        List<GlobalSearchRow> rows;

        try
        {
            rows = await db.Database
                .SqlQueryRaw<GlobalSearchRow>(
                    """
                    EXEC dbo.sp_GlobalSearch
                         @Keyword = {0}, @Role = {1}, @Take = {2}
                    """,
                    term,
                    role ?? string.Empty,
                    WorkConstants.Search.PerSectionRows)
                .ToListAsync(ct);
        }
        catch (SqlException ex)
        {
            // The bell and the lists already treat a failed read as a section that stays quiet; the
            // search page is the whole screen, so it says so instead of drawing an empty result.
            logger.LogError(ex, "sp_GlobalSearch failed.");
            return new GlobalSearchViewModel
            {
                Keyword = term,
                ErrorKey = Utils.TranslateSqlError(ex) ?? "Error_Unexpected"
            };
        }

        var groups = SectionOrder
            .Select(section => BuildGroup(section, term, rows.Where(row => row.Section == section).ToList()))
            .OfType<GlobalSearchGroup>()
            .ToList();

        return new GlobalSearchViewModel { Keyword = term, Groups = groups };
    }

    /// <summary>Null when the section has no match, so the page can simply skip it.</summary>
    private GlobalSearchGroup? BuildGroup(
        string section, string keyword, IReadOnlyList<GlobalSearchRow> rows)
    {
        if (rows.Count == 0)
        {
            return null;
        }

        var encoded = Uri.EscapeDataString(keyword);
        var total = rows[0].TotalRows;

        return new GlobalSearchGroup
        {
            Section = section,
            TitleKey = TitleKeyOf(section),
            IconClass = IconOf(section),
            Total = total,
            MoreUrl = total > rows.Count ? MoreUrl(section, encoded) : null,
            Rows = rows.Select(row => BuildResult(section, row)).ToList()
        };
    }

    private static string TitleKeyOf(string section) => section switch
    {
        WorkConstants.Search.Sections.Customer => "Search_Group_Customer",
        WorkConstants.Search.Sections.Contract => "Search_Group_Contract",
        WorkConstants.Search.Sections.Feedback => "Search_Group_Feedback",
        _ => "Search_Group_Care"
    };

    private static string IconOf(string section) => section switch
    {
        WorkConstants.Search.Sections.Customer => "fa-user-group",
        WorkConstants.Search.Sections.Contract => "fa-file-signature",
        WorkConstants.Search.Sections.Feedback => "fa-comment-dots",
        _ => "fa-heart-pulse"
    };

    private GlobalSearchResult BuildResult(string section, GlobalSearchRow row)
    {
        var title = string.IsNullOrWhiteSpace(row.Title)
            ? localizer["Search_NoContent"].Value
            : row.Title.Trim();

        return section switch
        {
            WorkConstants.Search.Sections.Customer => new GlobalSearchResult
            {
                RefId = row.RefId,
                Title = title,
                Subtitle = Join(row.Line1, row.Line2, Utils.FormatDate(row.EventDate)),
                Code = row.Code,
                CodeGroup = row.CodeGroup ?? "CustomerType",
                BadgeClass = "b-neutral",
                Url = $"/customers/{row.RefId}"
            },
            WorkConstants.Search.Sections.Contract => new GlobalSearchResult
            {
                RefId = row.RefId,
                RefLabel = string.Format(localizer["Search_ContractRef"].Value, row.RefId),
                Title = title,
                Subtitle = Join(row.Line2, localizer["Search_EndDate", Utils.FormatDate(row.EventDate)].Value),
                Code = row.Code,
                CodeGroup = row.CodeGroup ?? "Contract_Status",
                BadgeClass = Badges.ForContractStatus(row.Code),
                Url = $"/contracts/{row.RefId}"
            },
            WorkConstants.Search.Sections.Feedback => new GlobalSearchResult
            {
                RefId = row.RefId,
                Title = title,
                Subtitle = Join(row.Line1, row.Line2,
                    Due(row.EventDate, localizer["Search_DueDate"].Value)),
                Code = row.Code,
                CodeGroup = row.CodeGroup ?? "FeedbackStatus",
                BadgeClass = Badges.ForFeedbackStatus(row.Code),
                Url = $"/feedbacks/{row.RefId}"
            },
            _ => new GlobalSearchResult
            {
                RefId = row.RefId,
                Title = title,
                Subtitle = Join(row.Line1, row.Line2,
                    Due(row.EventDate, localizer["Search_DueDate"].Value)),
                Code = row.Code,
                CodeGroup = row.CodeGroup ?? "Care_Status",
                BadgeClass = Badges.ForCareStatus(row.Code),
                Url = $"/care/{row.RefId}"
            }
        };
    }

    /// <summary>"Xem tất cả" keeps the keyword, so the list opens on exactly the rows counted here.</summary>
    private static string MoreUrl(string section, string encodedKeyword) => section switch
    {
        // A search is meant to find a customer that was put aside too, so the list opens with the
        // inactive ones included.
        WorkConstants.Search.Sections.Customer => $"/customers?q={encodedKeyword}&inactive=true",
        WorkConstants.Search.Sections.Contract => $"/contracts?q={encodedKeyword}",
        WorkConstants.Search.Sections.Feedback => $"/feedbacks?q={encodedKeyword}",
        // The log shows Done tasks by default; status=All so a planned task found in the search is in
        // the list as well.
        _ => $"/care?tab=log&q={encodedKeyword}&status={WorkConstants.CareStatus.FilterAll}"
    };

    /// <summary>A date with its label, or nothing when the row carries no date.</summary>
    private static string Due(DateTime? value, string label) =>
        value is null ? string.Empty : $"{label} {Utils.FormatDate(value)}";

    private static string Join(params string?[] parts)
    {
        var builder = new StringBuilder();

        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part))
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(part.Trim());
        }

        return builder.ToString();
    }
}

/// <summary>
/// One row of <c>sp_GlobalSearch</c>. A plain class with settable properties is what the raw query can
/// materialise; the columns are documented in <c>database/09_GlobalSearch.sql</c>.
/// </summary>
public sealed class GlobalSearchRow
{
    public string Section { get; set; } = string.Empty;

    public int RefId { get; set; }

    public string? Title { get; set; }

    /// <summary>Customer name, phone or staff name, depending on the section.</summary>
    public string? Line1 { get; set; }

    /// <summary>Email, staff name or a formatted end date, depending on the section.</summary>
    public string? Line2 { get; set; }

    public string? Code { get; set; }

    public string? CodeGroup { get; set; }

    public DateTime? EventDate { get; set; }

    /// <summary>Every match of the section, counted before the procedure caps the rows.</summary>
    public int TotalRows { get; set; }
}
