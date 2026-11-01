using HotelRental.Domain.Documents;

namespace HotelRental.Application.Abstractions;

public sealed record DocumentContent(Stream Content, string ContentType, string FileName);

public interface IDocumentStorage
{
    /// <summary>Validates and stores an uploaded file and stages its document record; the caller saves.</summary>
    Task<StoredDocument> SaveAsync(
        Stream content,
        string originalFileName,
        DocumentCategory category,
        string? relatedEntityType,
        Guid? relatedEntityId,
        CancellationToken cancellationToken);

    DocumentContent Open(string storageKey, string fileName);

    void DeleteFile(string storageKey);

    /// <summary>Writes a short-lived file under Temp/ (exports, import previews) and returns its storage key.</summary>
    Task<string> SaveTemporaryAsync(byte[] content, string extension, CancellationToken cancellationToken);

    /// <summary>Deletes temporary files older than the cutoff; returns the number removed.</summary>
    int CleanTemporaryFiles(DateTimeOffset olderThanUtc);
}
