using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlackLaceResin.Domain;
using Microsoft.Data.Sqlite;

namespace BlackLaceResin.Infrastructure;

public sealed partial class CatalogRepository(IWebHostEnvironment environment, ILogger<CatalogRepository> logger, ImageProcessor imageProcessor)
{
    private string DatabasePath => Path.Combine(environment.ContentRootPath, "App_Data", "catalog.db");
    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, ForeignKeys = true }.ToString());
        connection.Open();
        return connection;
    }

    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        using var connection = OpenConnection();
        using var create = connection.CreateCommand();
        create.CommandText = """
            CREATE TABLE IF NOT EXISTS Products (
                Id INTEGER PRIMARY KEY, Title TEXT NOT NULL, PriceCents INTEGER NOT NULL,
                Materials TEXT NOT NULL, Dimensions TEXT NOT NULL, Description TEXT NOT NULL, Photos TEXT NOT NULL
            );
            """;
        create.ExecuteNonQuery();
        using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM Products";
        if (Convert.ToInt64(count.ExecuteScalar(), CultureInfo.InvariantCulture) != 0) return;

        var source = File.ReadAllText(Path.Combine(environment.ContentRootPath, "docs", "black-lace-resin-website-content-txt-20KB.txt"));
        var listings = Regex.Matches(source, @"(?ms)^(?<id>\d+)\. (?<title>[^\r\n]+)\r?\n(?<body>.*?)(?=^\d+\. |\z)");
        if (listings.Count != 27) throw new InvalidDataException($"Expected 27 listings, found {listings.Count}.");
        using var transaction = connection.BeginTransaction();
        foreach (Match listing in listings)
        {
            var body = listing.Groups["body"].Value;
            string Required(string pattern)
            {
                var match = Regex.Match(body, pattern, RegexOptions.Multiline);
                return match.Success ? match.Groups[1].Value.Trim() : throw new InvalidDataException($"Listing {listing.Groups["id"].Value} is missing required content.");
            }
            var price = decimal.Parse(Required(@"^Price: \$(\d+\.\d{2})"), CultureInfo.InvariantCulture);
            var dimensions = Regex.Match(body, @"^Dimensions: (.+)$", RegexOptions.Multiline).Groups[1].Value.Trim();
            var photos = Regex.Matches(body, @"photos/([a-z0-9-]+\.jpg)").Select(m => m.Groups[1].Value).ToArray();
            var availablePhotos = photos.Where(photo => File.Exists(Path.Combine(environment.ContentRootPath, "portfolio", photo))).ToArray();
            foreach (var missing in photos.Except(availablePhotos)) logger.LogWarning("Listing {Id}: missing photo {Photo}", listing.Groups["id"].Value, missing);
            var description = Required(@"(?s)Description:\s*(.*?)(?:\r?\n-{10,}|\r?\n={10,}|\z)");
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO Products VALUES ($id, $title, $price, $materials, $dimensions, $description, $photos)";
            insert.Parameters.AddWithValue("$id", int.Parse(listing.Groups["id"].Value, CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$title", listing.Groups["title"].Value.Trim());
            insert.Parameters.AddWithValue("$price", decimal.ToInt32(price * 100));
            insert.Parameters.AddWithValue("$materials", Required(@"^Materials: (.+)$"));
            insert.Parameters.AddWithValue("$dimensions", dimensions);
            insert.Parameters.AddWithValue("$description", description);
            insert.Parameters.AddWithValue("$photos", JsonSerializer.Serialize(availablePhotos));
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public IReadOnlyList<Product> GetAll(bool includeArchived = false)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Title, PriceCents, Materials, Dimensions, Description, Quantity, Archived FROM Products WHERE ($archived = 1 OR Archived = 0) ORDER BY Id";
        command.Parameters.AddWithValue("$archived", includeArchived ? 1 : 0);
        using var reader = command.ExecuteReader();
        var products = new List<Product>();
        while (reader.Read()) products.Add(ReadProduct(connection, reader));
        return products;
    }

    public Product? GetById(int id, bool includeArchived = false)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Title, PriceCents, Materials, Dimensions, Description, Quantity, Archived FROM Products WHERE Id = $id AND ($archived = 1 OR Archived = 0)";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$archived", includeArchived ? 1 : 0);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadProduct(connection, reader) : null;
    }

    private static Product ReadProduct(SqliteConnection connection, SqliteDataReader reader)
    {
        var id = reader.GetInt32(0);
        using var photos = connection.CreateCommand();
        photos.CommandText = "SELECT m.Id, m.FileName, m.Description FROM ProductImages p JOIN ImageMetadata m ON m.Id = p.ImageId WHERE p.ProductId = $id ORDER BY p.Position, m.Id";
        photos.Parameters.AddWithValue("$id", id);
        using var imageReader = photos.ExecuteReader();
        var images = new List<ProductPhoto>();
        while (imageReader.Read()) images.Add(new(imageReader.GetInt32(0), imageReader.GetString(1), imageReader.GetString(2)));
        return new Product(id, reader.GetString(1), reader.GetInt32(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetInt32(6), reader.GetInt64(7) != 0, images);
    }
}
