namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>One-way password hashing (salted, slow). The plain password never leaves the handler that received it.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    PasswordCheck Verify(string passwordHash, string password);
}

public enum PasswordCheck
{
    Failed = 0,
    Success = 1,

    /// <summary>Correct, but hashed with old settings: store a new hash.</summary>
    SuccessRehashNeeded = 2,
}
