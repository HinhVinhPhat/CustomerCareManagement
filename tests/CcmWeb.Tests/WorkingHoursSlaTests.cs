using Microsoft.Data.SqlClient;

namespace CcmWeb.Tests;

/// <summary>
/// M18: the SLA clock counts working hours only. The timetable is Monday-Friday 08:00-17:00 and
/// 02/09/2026 is a seeded holiday. All dates are fixed, so the result never depends on the day the
/// test runs.
/// </summary>
[Collection("database")]
public class WorkingHoursSlaTests
{
    [Fact]
    public async Task Hours_inside_one_day_are_added_directly()
    {
        var result = await AddAsync("2026-12-07 09:00", 4);

        Assert.Equal(new DateTime(2026, 12, 7, 13, 0, 0), result);
    }

    [Fact]
    public async Task The_end_of_a_working_day_continues_on_the_next_morning()
    {
        var result = await AddAsync("2026-12-07 16:00", 4);

        Assert.Equal(new DateTime(2026, 12, 8, 11, 0, 0), result);
    }

    [Fact]
    public async Task A_weekend_is_skipped()
    {
        var result = await AddAsync("2026-12-04 16:00", 4);

        Assert.Equal(new DateTime(2026, 12, 7, 11, 0, 0), result);
    }

    [Fact]
    public async Task A_holiday_is_skipped()
    {
        // 01/09/2026 is a Tuesday, 02/09/2026 is National Day.
        var result = await AddAsync("2026-09-01 16:00", 4);

        Assert.Equal(new DateTime(2026, 9, 3, 11, 0, 0), result);
    }

    [Fact]
    public async Task A_start_before_opening_waits_for_the_door_to_open()
    {
        var result = await AddAsync("2026-12-07 07:00", 1);

        Assert.Equal(new DateTime(2026, 12, 7, 9, 0, 0), result);
    }

    [Fact]
    public async Task A_start_after_closing_moves_to_the_next_working_day()
    {
        var result = await AddAsync("2026-12-07 18:00", 1);

        Assert.Equal(new DateTime(2026, 12, 8, 9, 0, 0), result);
    }

    [Fact]
    public async Task Zero_hours_returns_the_start_unchanged()
    {
        var result = await AddAsync("2026-12-07 09:00", 0);

        Assert.Equal(new DateTime(2026, 12, 7, 9, 0, 0), result);
    }

    [Fact]
    public async Task The_trigger_sets_the_due_date_in_working_hours_and_the_view_reports_the_deadline()
    {
        // Priority 1 = first response 4 hours, resolve 24 hours (SLA_POLICY).
        // Friday 16:00 + 4 working hours = Monday 11:00; + 24 working hours = Wednesday 15:00.
        int feedbackId = 0;

        try
        {
            await using var connection = new SqlConnection(TestDatabase.ConnectionString);
            await connection.OpenAsync();

            await using (var insert = connection.CreateCommand())
            {
                insert.CommandText = """
                    INSERT INTO FEEDBACK (CustomerID, CreatedTime, FeedbackType, Content, Priority, FeedbackStatus)
                    VALUES (1, '2026-12-04 16:00', N'Complaint', N'M18 test', 1, N'New');
                    SELECT CAST(SCOPE_IDENTITY() AS INT);
                    """;
                feedbackId = (int)(await insert.ExecuteScalarAsync())!;
            }

            await using (var due = connection.CreateCommand())
            {
                due.CommandText = "SELECT DueDate FROM FEEDBACK WHERE FeedbackID = @id";
                due.Parameters.AddWithValue("@id", feedbackId);

                var value = await due.ExecuteScalarAsync();
                Assert.Equal(new DateTime(2026, 12, 9), Assert.IsType<DateTime>(value));
            }

            await using (var view = connection.CreateCommand())
            {
                view.CommandText = "SELECT FirstResponseDueTime FROM vw_FeedbackSla WHERE FeedbackID = @id";
                view.Parameters.AddWithValue("@id", feedbackId);

                var value = await view.ExecuteScalarAsync();
                Assert.Equal(new DateTime(2026, 12, 7, 11, 0, 0), Assert.IsType<DateTime>(value));
            }
        }
        finally
        {
            if (feedbackId > 0)
            {
                await using var connection = new SqlConnection(TestDatabase.ConnectionString);
                await connection.OpenAsync();
                await using var delete = connection.CreateCommand();
                delete.CommandText = "DELETE FROM FEEDBACK WHERE FeedbackID = @id";
                delete.Parameters.AddWithValue("@id", feedbackId);
                await delete.ExecuteNonQueryAsync();
            }
        }
    }

    private static async Task<DateTime> AddAsync(string start, int hours)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT dbo.fn_AddWorkingHours(@start, @hours)";
        command.Parameters.AddWithValue("@start", DateTime.Parse(start, System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("@hours", hours);

        var value = await command.ExecuteScalarAsync();
        return Assert.IsType<DateTime>(value);
    }
}
