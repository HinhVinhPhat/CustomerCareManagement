namespace CcmWeb.Models.ViewModels;

/// <summary>One attachment of a contract, without the bytes (the list never loads the file data).</summary>
public sealed record ContractFileRow(
    int FileId,
    string FileName,
    string ContentType,
    int FileSize,
    string? UploadedByName,
    DateTime UploadedTime);

/// <summary>The bytes of one attachment plus what the response needs.</summary>
public sealed record ContractFileContent(string FileName, string ContentType, byte[] Data);
