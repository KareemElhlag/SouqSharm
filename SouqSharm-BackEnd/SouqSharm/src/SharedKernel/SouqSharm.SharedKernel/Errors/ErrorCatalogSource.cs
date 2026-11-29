namespace SouqSharm.SharedKernel.Errors;

/// <summary>Raw JSON of one catalog file. <see cref="Name"/> is used in violation messages.</summary>
public sealed record ErrorCatalogSource(string Name, string Json);
