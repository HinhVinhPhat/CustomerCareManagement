using CcmWeb.Models.ViewModels;

namespace CcmWeb.Services;

/// <summary>
/// Attachments of a contract (file 08, <c>CONTRACT_FILE</c>). The table has no trigger, so EF writes
/// it directly. A portal request always passes the signed-in customer id, so the file is served only
/// when the contract really belongs to that customer.
/// </summary>
public interface IContractFileService
{
    Task<IReadOnlyList<ContractFileRow>> ListAsync(int contractId, CancellationToken ct = default);

    /// <summary>The bytes, or <c>null</c> when the file or the contract is not there (or not the customer's).</summary>
    Task<ContractFileContent?> GetAsync(
        int contractId, int fileId, int? customerId = null, CancellationToken ct = default);

    Task UploadAsync(
        int contractId, IFormFile file, int? employeeId, CancellationToken ct = default);

    Task DeleteAsync(int contractId, int fileId, CancellationToken ct = default);
}
