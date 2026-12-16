namespace BlackLaceResin.Domain;

public sealed record ProductPhoto(int Id, string FileName, string Description);

public sealed record Product(int Id, string Title, int PriceCents, string Materials, string Dimensions, string Description, int Quantity, bool Archived, IReadOnlyList<ProductPhoto> Photos)
{
    public string Price => (PriceCents / 100m).ToString("C", System.Globalization.CultureInfo.GetCultureInfo("en-US"));
}

public sealed record SiteContent(string Key, string Title, string Body, int? ImageId);
public sealed record CustomerRequest(int Id, string ProductTitle, string Name, string Email, string Message, string CreatedUtc);
