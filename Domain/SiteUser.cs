namespace BlackLaceResin.Domain;

public sealed record SiteUser(long Id, string Username, string PasswordHash, bool IsAdmin);
