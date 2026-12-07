using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;

namespace CcmWeb.Tests;

/// <summary>
/// The pure rules behind the global search (M16): the section names the procedure returns, the
/// "see all" filter the care log receives, and the constants the page and the procedure share.
/// </summary>
public class SearchRulesTests
{
    [Fact]
    public void The_sections_are_the_four_names_the_procedure_returns() =>
        Assert.Equal(
            ["Customer", "Contract", "Feedback", "Care"],
            new[]
            {
                WorkConstants.Search.Sections.Customer,
                WorkConstants.Search.Sections.Contract,
                WorkConstants.Search.Sections.Feedback,
                WorkConstants.Search.Sections.Care
            });

    [Fact]
    public void The_search_page_and_the_procedure_share_the_same_minimum_and_cap()
    {
        Assert.Equal(2, WorkConstants.Search.MinKeywordLength);
        Assert.Equal(5, WorkConstants.Search.PerSectionRows);
    }

    [Fact]
    public void The_care_log_accepts_the_all_status_link_of_the_search()
    {
        var filter = new CareFilter { Status = WorkConstants.CareStatus.FilterAll };

        Assert.True(filter.HasFilters);
        Assert.Contains("status=All", filter.PageQuery(1));
    }

    [Fact]
    public void A_plain_care_log_filter_keeps_the_default_query_unchanged()
    {
        var filter = new CareFilter();

        Assert.False(filter.HasFilters);
        Assert.DoesNotContain("status=", filter.PageQuery(1));
    }
}
