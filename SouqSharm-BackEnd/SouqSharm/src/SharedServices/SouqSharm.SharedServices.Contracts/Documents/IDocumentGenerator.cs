using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;

namespace SouqSharm.SharedServices.Contracts.Documents;

/// <summary>Renders invoices, booking vouchers and reports from a template in the requested language.</summary>
public interface IDocumentGenerator : IProvider
{
    Task<Result<GeneratedDocument>> GenerateAsync(DocumentRequest request, CancellationToken cancellationToken = default);
}

/// <param name="TemplateKey">e.g. "invoice", "booking-voucher".</param>
/// <param name="Model">Data the template renders.</param>
public sealed record DocumentRequest(string TemplateKey, LanguageCode Language, object Model, DocumentFormat Format = DocumentFormat.Pdf);

public sealed record GeneratedDocument(string FileName, string ContentType, byte[] Content);

public enum DocumentFormat
{
    Pdf = 0,
    Excel = 1,
    Csv = 2,
}
