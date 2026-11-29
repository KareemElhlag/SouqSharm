namespace SouqSharm.Identity.Domain.Sessions;

/// <summary>How the client keeps its tokens: web → HttpOnly cookies; mobile → response body + Bearer header.</summary>
public enum ClientType
{
    Web = 1,
    Mobile = 2,
}
