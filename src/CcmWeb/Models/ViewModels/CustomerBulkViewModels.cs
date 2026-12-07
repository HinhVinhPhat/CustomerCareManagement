namespace CcmWeb.Models.ViewModels;

/// <summary>
/// Một dòng dữ liệu đọc từ tệp CSV, chưa kiểm tra. Mọi giá trị còn là chuỗi thô của người dùng.
/// </summary>
public sealed record CustomerImportRow(
    int LineNumber,
    string CustomerName,
    string? CustomerType,
    string? Email,
    string? Phone,
    string? Gender,
    string? DateOfBirth,
    string? Address,
    string? Source,
    string? OwnerUsername);

/// <summary>Một dòng không nhập được: dòng nào, khách nào và lý do (resource key).</summary>
public sealed record CustomerImportError(int LineNumber, string? CustomerName, string ErrorKey);

/// <summary>Kết quả một lần import: số khách đã thêm và các dòng bị từ chối.</summary>
public sealed class CustomerImportResult
{
    public int Imported { get; init; }

    public IReadOnlyList<CustomerImportError> Errors { get; init; } = [];

    public bool HasErrors => Errors.Count > 0;
}

/// <summary>Trang import: các lựa chọn của form, lỗi ở mức tệp và kết quả của lần nhập gần nhất.</summary>
public sealed class CustomerImportViewModel
{
    public IReadOnlyList<EmployeeOption> Owners { get; init; } = [];

    public int? OwnerEmployeeId { get; init; }

    /// <summary>Lỗi ở mức cả tệp (sai tiêu đề, quá lớn, sai đuôi); lỗi từng dòng nằm trong <see cref="Result"/>.</summary>
    public string? ErrorKey { get; init; }

    public CustomerImportResult? Result { get; init; }
}
