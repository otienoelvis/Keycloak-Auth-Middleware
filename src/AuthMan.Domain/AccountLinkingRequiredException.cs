namespace AuthMan.Domain;

public sealed class AccountLinkingRequiredException(Guid existingUserId, string email, string sub)
    : Exception($"An account already exists for email '{email}'. Linking requires explicit confirmation.")
{
    public Guid ExistingUserId { get; } = existingUserId;
    public string Email { get; } = email;
    public string Sub { get; } = sub;
}