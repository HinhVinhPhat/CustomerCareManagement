using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>One page of the customer list plus the total number of matches.</summary>
public sealed record CustomerSearchResult(IReadOnlyList<CustomerListRow> Rows, int TotalRows);

/// <summary>
/// Everything the customer screens do with the database. Filtering, sorting and paging happen inside
/// <c>sp_SearchCustomer</c>; the status change goes through <c>sp_SetCustomerStatus</c>; a customer is
/// never deleted (AGENTS.md 4). The detail tabs read the views of file 02.
/// </summary>
public interface ICustomerService
{
    /// <summary>
    /// One page of customers. <paramref name="ownerEmployeeId"/> is the resolved owner ("only my
    /// customers" passes the employee from the claim); null means every owner.
    /// </summary>
    Task<CustomerSearchResult> SearchAsync(
        CustomerFilter filter, int? ownerEmployeeId, CancellationToken ct = default);

    /// <summary>The whole detail page; null when the customer does not exist.</summary>
    Task<CustomerDetailViewModel?> GetDetailAsync(int customerId, CancellationToken ct = default);

    /// <summary>The form filled in with the stored values; null when the customer does not exist.</summary>
    Task<CustomerFormViewModel?> GetForEditAsync(int customerId, CancellationToken ct = default);

    /// <summary>Creates the customer and returns its new id.</summary>
    Task<int> CreateAsync(CustomerFormViewModel form, CancellationToken ct = default);

    /// <summary>Saves the form over an existing customer.</summary>
    Task UpdateAsync(int customerId, CustomerFormViewModel form, CancellationToken ct = default);

    /// <summary>Deactivates or reactivates through <c>sp_SetCustomerStatus</c>; never a delete.</summary>
    Task SetStatusAsync(int customerId, bool isActive, CancellationToken ct = default);

    /// <summary>
    /// Applies one action to up to <c>WorkConstants.Customers.BulkMax</c> customers in a single
    /// transaction and returns how many rows actually changed. Unknown ids are skipped; a bad action
    /// or owner is a business error.
    /// </summary>
    Task<int> BulkAsync(
        string action, IReadOnlyList<int> ids, int? ownerId, CancellationToken ct = default);

    /// <summary>
    /// Validates every row the way the add form does, then inserts the valid ones in one save. A bad
    /// row never stops the others; it comes back with its line number and a resource key.
    /// </summary>
    Task<CustomerImportResult> ImportAsync(
        IReadOnlyList<CustomerImportRow> rows, int? defaultOwnerId, CancellationToken ct = default);

    /// <summary>The employees the owner filter and the owner dropdown offer.</summary>
    Task<IReadOnlyList<EmployeeOption>> GetOwnersAsync(CancellationToken ct = default);

    /// <summary>The active provinces/cities, ordered by the name shown on screen.</summary>
    Task<IReadOnlyList<AddressOption>> GetProvincesAsync(CancellationToken ct = default);

    /// <summary>The active wards of one province, ordered by name.</summary>
    Task<IReadOnlyList<AddressOption>> GetWardsAsync(int provinceCode, CancellationToken ct = default);

    /// <summary>
    /// Fills the two address dropdowns on the form. Called again after a failed POST so the user's
    /// chosen province still shows its wards without a second round trip to the browser.
    /// </summary>
    Task PopulateAddressAsync(CustomerFormViewModel form, CancellationToken ct = default);

    /// <summary>
    /// Gợi ý cho ô tìm nhanh trên thanh trên cùng: tối đa <paramref name="count"/> khách hàng đang
    /// hoạt động, chỉ mã, tên và loại. Từ khóa ngắn hơn 2 ký tự trả về danh sách rỗng mà không hỏi
    /// cơ sở dữ liệu.
    /// </summary>
    Task<IReadOnlyList<CustomerSuggestion>> SuggestAsync(
        string? keyword, int count, CancellationToken ct = default);
}
