using CcmWeb.Helpers;
using CcmWeb.Models.EF;
using CcmWeb.Models.Entities;
using CcmWeb.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CcmWeb.Services;

/// <summary>
/// Reads and writes <c>CONTRACT_FILE</c> (file 08). The web layer checks the extension and the size
/// first, the table repeats the size limit with <c>CHK_ContractFile_Size</c>. The response type is
/// derived from the extension instead of trusting the browser's Content-Type.
/// </summary>
public sealed class ContractFileService(
    ApplicationDbContext db,
    ILogger<ContractFileService> logger) : IContractFileService
{
    /// <summary>Keep in step with <c>CHK_ContractFile_Size</c> in file 08.</summary>
    public const long MaxBytes = 10 * 1024 * 1024;

    private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    };

    public async Task<IReadOnlyList<ContractFileRow>> ListAsync(
        int contractId, CancellationToken ct = default) =>
        await db.ContractFiles.AsNoTracking()
            .Where(f => f.ContractId == contractId)
            .OrderByDescending(f => f.UploadedTime)
            .ThenByDescending(f => f.FileId)
            .Select(f => new ContractFileRow(
                f.FileId,
                f.FileName,
                f.ContentType,
                f.FileSize,
                f.UploadedByEmployee != null ? f.UploadedByEmployee.FullName : null,
                f.UploadedTime))
            .ToListAsync(ct);

    public async Task<ContractFileContent?> GetAsync(
        int contractId, int fileId, int? customerId = null, CancellationToken ct = default)
    {
        // A portal customer may read only a contract of their own; the controller turns null into 404.
        if (customerId is { } owner
            && !await db.Contracts.AsNoTracking()
                .AnyAsync(c => c.ContractId == contractId && c.CustomerId == owner, ct))
        {
            return null;
        }

        var file = await db.ContractFiles.AsNoTracking()
            .Where(f => f.ContractId == contractId && f.FileId == fileId)
            .Select(f => new ContractFileContent(f.FileName, f.ContentType, f.FileData))
            .FirstOrDefaultAsync(ct);

        return file;
    }

    public async Task UploadAsync(
        int contractId, IFormFile file, int? employeeId, CancellationToken ct = default)
    {
        if (!await db.Contracts.AsNoTracking().AnyAsync(c => c.ContractId == contractId, ct))
        {
            throw new BusinessException("Error_ContractNotFound");
        }

        var name = Path.GetFileName(file.FileName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw new BusinessException("Error_ContractFileRequired");
        }

        var extension = Path.GetExtension(name);
        if (!AllowedTypes.TryGetValue(extension, out var contentType))
        {
            throw new BusinessException("Error_ContractFileType");
        }

        if (file.Length <= 0)
        {
            throw new BusinessException("Error_ContractFileRequired");
        }

        if (file.Length > MaxBytes)
        {
            throw new BusinessException("Error_ContractFileTooLarge");
        }

        // With the extension kept, the stored name stays readable but can never leave the column size.
        if (name.Length > 255)
        {
            name = string.Concat(name.AsSpan(0, 255 - extension.Length), extension);
        }

        await using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);

        db.ContractFiles.Add(new ContractFile
        {
            ContractId = contractId,
            FileName = name,
            ContentType = contentType,
            FileSize = (int)file.Length,
            FileData = stream.ToArray(),
            UploadedByEmployeeId = employeeId,
            UploadedTime = DateTime.Now,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Saving an attachment of contract {ContractID} failed.", contractId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }

    public async Task DeleteAsync(int contractId, int fileId, CancellationToken ct = default)
    {
        var file = await db.ContractFiles
            .FirstOrDefaultAsync(f => f.ContractId == contractId && f.FileId == fileId, ct)
            ?? throw new BusinessException("Error_ContractFileNotFound");

        db.ContractFiles.Remove(file);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Deleting attachment {FileID} of contract {ContractID} failed.",
                fileId, contractId);
            throw new BusinessException(Utils.TranslateSqlError(ex) ?? "Error_Unexpected", inner: ex);
        }
    }
}
