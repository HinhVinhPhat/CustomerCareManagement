using System.Security.Claims;
using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CcmWeb.Tests;

/// <summary>
/// Thao tác hàng loạt và import (M17) trên SQL Server thật. Mỗi test dùng email có tiền tố riêng để
/// không đụng dữ liệu của nhau; không test nào ghi vào CSDL đang chạy.
/// </summary>
[Collection("database")]
public class CustomerBulkDatabaseTests
{
    [Fact]
    public async Task Bulk_assign_changes_the_owner_of_every_selected_customer()
    {
        await using var db = CreateContext();
        var ids = await db.Customers.AsNoTracking()
            .OrderBy(customer => customer.CustomerId)
            .Select(customer => customer.CustomerId)
            .Take(2)
            .ToListAsync();
        var service = Service(db);

        var affected = await service.BulkAsync(
            WorkConstants.Customers.BulkActions.Assign, ids, ownerId: 2);

        Assert.Equal(ids.Count, affected);
        Assert.All(
            await db.Customers.AsNoTracking().Where(c => ids.Contains(c.CustomerId)).ToListAsync(),
            customer => Assert.Equal(2, customer.OwnerEmployeeId));
    }

    [Fact]
    public async Task Bulk_deactivate_then_activate_restores_the_customers()
    {
        await using var db = CreateContext();
        var ids = await db.Customers.AsNoTracking()
            .Where(customer => customer.IsActive)
            .OrderBy(customer => customer.CustomerId)
            .Select(customer => customer.CustomerId)
            .Take(2)
            .ToListAsync();
        var service = Service(db);

        await service.BulkAsync(WorkConstants.Customers.BulkActions.Deactivate, ids, null);

        Assert.All(
            await db.Customers.AsNoTracking().Where(c => ids.Contains(c.CustomerId)).ToListAsync(),
            customer => Assert.False(customer.IsActive));

        await service.BulkAsync(WorkConstants.Customers.BulkActions.Activate, ids, null);

        Assert.All(
            await db.Customers.AsNoTracking().Where(c => ids.Contains(c.CustomerId)).ToListAsync(),
            customer => Assert.True(customer.IsActive));
    }

    [Fact]
    public async Task Bulk_without_an_id_is_a_business_error()
    {
        await using var db = CreateContext();

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service(db).BulkAsync(WorkConstants.Customers.BulkActions.Assign, [], 2));

        Assert.Equal("Customer_BulkNothing", error.MessageKey);
    }

    [Fact]
    public async Task Import_adds_the_good_rows_and_reports_the_duplicate_line()
    {
        await using var db = CreateContext();
        var tag = Guid.NewGuid().ToString("N");
        var rows = new List<CustomerImportRow>
        {
            Row(2, $"Công ty {tag}", $"a-{tag}@example.com"),
            Row(3, $"Cá nhân {tag}", $"b-{tag}@example.com"),
            Row(4, $"Trùng {tag}", $"a-{tag}@example.com")
        };

        var result = await Service(db).ImportAsync(rows, defaultOwnerId: 1);

        Assert.Equal(2, result.Imported);
        var error = Assert.Single(result.Errors);
        Assert.Equal(4, error.LineNumber);
        Assert.Equal("Error_ImportDuplicateEmail", error.ErrorKey);
        Assert.Equal(2, await db.Customers.CountAsync(c => c.Email!.Contains(tag)));
    }

    [Fact]
    public async Task Import_accepts_vietnamese_type_labels_and_rejects_a_bad_date()
    {
        await using var db = CreateContext();
        var tag = Guid.NewGuid().ToString("N");
        var rows = new List<CustomerImportRow>
        {
            Row(2, $"Doanh nghiệp {tag}", $"c-{tag}@example.com") with
            {
                CustomerType = "Doanh nghiệp",
                Gender = "Nam",
                DateOfBirth = "20/05/1992"
            },
            Row(3, $"Ngày sai {tag}", $"d-{tag}@example.com") with { DateOfBirth = "31/02/2020" }
        };

        var result = await Service(db).ImportAsync(rows, defaultOwnerId: 1);

        Assert.Equal(1, result.Imported);
        Assert.Equal("Error_ImportDateInvalid", Assert.Single(result.Errors).ErrorKey);

        var saved = await db.Customers.AsNoTracking()
            .SingleAsync(c => c.Email == $"c-{tag}@example.com");
        Assert.Equal(WorkConstants.CustomerTypes.Business, saved.CustomerType);
        // A business customer loses gender and date of birth, exactly like the form (CHK_Customer_Business).
        Assert.Null(saved.Gender);
        Assert.Null(saved.DateOfBirth);
    }

    [Fact]
    public async Task Import_reports_an_unknown_owner_username()
    {
        await using var db = CreateContext();
        var tag = Guid.NewGuid().ToString("N");
        var rows = new List<CustomerImportRow>
        {
            Row(2, $"Chủ lạ {tag}", $"e-{tag}@example.com") with { OwnerUsername = "khong-ton-tai" }
        };

        var result = await Service(db).ImportAsync(rows, defaultOwnerId: 1);

        Assert.Equal(0, result.Imported);
        Assert.Equal("Error_ImportOwnerUnknown", Assert.Single(result.Errors).ErrorKey);
    }

    private static CustomerImportRow Row(int line, string name, string email) =>
        new(line, name, "Individual", email, "0901234567", null, null, null, null, null);

    private static CustomerService Service(ApplicationDbContext db) =>
        new(db, null!, NullLogger<CustomerService>.Instance);

    private static ApplicationDbContext CreateContext()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(Utils.EmployeeIdClaim, "1")], "test"))
        };

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(TestDatabase.ConnectionString)
            .AddInterceptors(new SessionContextInterceptor(
                new HttpContextAccessor { HttpContext = httpContext }))
            .Options;

        return new ApplicationDbContext(options);
    }
}
