using System;

namespace CcmWeb.Models.Entities;

/// <summary>
/// A file attached to a contract (file 08): the signed scan, an appendix... The bytes live in the
/// database. There is no trigger, so EF Core writes the table directly.
/// </summary>
public partial class ContractFile
{
    public int FileId { get; set; }

    public int ContractId { get; set; }

    public string FileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public int FileSize { get; set; }

    public byte[] FileData { get; set; } = null!;

    public int? UploadedByEmployeeId { get; set; }

    public DateTime UploadedTime { get; set; }

    public virtual Contract Contract { get; set; } = null!;

    public virtual Employee? UploadedByEmployee { get; set; }
}
