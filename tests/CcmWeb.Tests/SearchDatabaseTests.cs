using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CcmWeb.Tests;

/// <summary>
/// <c>sp_GlobalSearch</c> (M16) on the real SQL Server test database: the four sections, the role
/// filter inside the procedure, the per-section cap and the short-keyword guard.
/// </summary>
[Collection("database")]
public class SearchDatabaseTests
{
    [Fact]
    public async Task A_keyword_that_matches_returns_the_sections_the_role_may_see()
    {
        var rows = await SearchAsync("ABC", WorkConstants.Roles.Manager);

        Assert.Contains(rows, row => row.Section == WorkConstants.Search.Sections.Customer);
        Assert.Contains(rows, row => row.Section == WorkConstants.Search.Sections.Contract);
        Assert.Contains(rows, row => row.Section == WorkConstants.Search.Sections.Feedback);
        Assert.Contains(rows, row => row.Section == WorkConstants.Search.Sections.Care);
        Assert.All(rows, row => Assert.True(row.TotalRows >= 1));
    }

    [Fact]
    public async Task Support_never_receives_a_contract_row()
    {
        var rows = await SearchAsync("ABC", WorkConstants.Roles.Support);

        Assert.DoesNotContain(rows, row => row.Section == WorkConstants.Search.Sections.Contract);
        Assert.Contains(rows, row => row.Section == WorkConstants.Search.Sections.Customer);
    }

    [Fact]
    public async Task Sales_receives_contracts_as_well()
    {
        var rows = await SearchAsync("ABC", WorkConstants.Roles.Sales);

        Assert.Contains(rows, row => row.Section == WorkConstants.Search.Sections.Contract);
    }

    [Fact]
    public async Task The_take_caps_rows_per_section_but_total_rows_stays_the_real_count()
    {
        var wide = await SearchAsync("ABC", WorkConstants.Roles.Manager, take: 5);
        var narrow = await SearchAsync("ABC", WorkConstants.Roles.Manager, take: 2);

        foreach (var section in wide.GroupBy(row => row.Section))
        {
            var expectedTotal = section.First().TotalRows;
            var capped = narrow.Where(row => row.Section == section.Key).ToList();

            Assert.True(capped.Count <= 2);
            Assert.All(capped, row => Assert.Equal(expectedTotal, row.TotalRows));
        }
    }

    [Fact]
    public async Task A_keyword_shorter_than_the_minimum_returns_no_row()
    {
        var rows = await SearchAsync("A", WorkConstants.Roles.Manager);

        Assert.Empty(rows);
    }

    [Fact]
    public async Task Care_rows_are_not_limited_to_done_tasks()
    {
        // The schedule view only holds Planned rows and the log normally filters Done; the search
        // reads the table so both a planned and a done task can be found.
        var rows = await SearchAsync("ABC", WorkConstants.Roles.Manager);
        var care = rows.Where(row => row.Section == WorkConstants.Search.Sections.Care).ToList();

        Assert.Contains(care, row => row.Code == WorkConstants.CareStatus.Planned);
    }

    [Fact]
    public async Task A_short_keyword_never_reaches_the_database_through_the_service()
    {
        // A connection that cannot be opened proves the guard runs before any query.
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=(local);Database=DoesNotExist;Connect Timeout=1;TrustServerCertificate=True")
            .Options;
        await using var db = new ApplicationDbContext(options);
        var service = new SearchService(db, null!, NullLogger<SearchService>.Instance);

        var model = await service.SearchAsync("A", WorkConstants.Roles.Manager);

        Assert.True(model.TooShort);
        Assert.False(model.HasResults);
    }

    private static async Task<List<SearchRow>> SearchAsync(string keyword, string role, int take = 5)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "EXEC dbo.sp_GlobalSearch @Keyword = @Keyword, @Role = @Role, @Take = @Take";
        command.Parameters.AddWithValue("@Keyword", keyword);
        command.Parameters.AddWithValue("@Role", role);
        command.Parameters.AddWithValue("@Take", take);

        var rows = new List<SearchRow>();
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rows.Add(new SearchRow(
                reader.GetString(0),
                reader.GetInt32(1),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetInt32(8)));
        }

        return rows;
    }

    private sealed record SearchRow(string Section, int RefId, string? Code, int TotalRows);
}
