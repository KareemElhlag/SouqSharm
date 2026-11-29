namespace SouqSharm.Identity.Api.Contracts;

/// <summary>Body of the confirm endpoints: {"code": "123456"}.</summary>
public sealed record CodeRequest(string? Code);
