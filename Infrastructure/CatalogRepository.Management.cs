using System.Text.Json;
using BlackLaceResin.Domain;
using Microsoft.Data.Sqlite;

namespace BlackLaceResin.Infrastructure;

public sealed partial class CatalogRepository
{
    public void Upgrade()
    {
        using var connection = OpenConnection();
        using var version = connection.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        if (Convert.ToInt32(version.ExecuteScalar()) >= 1) return;

        using var transaction = connection.BeginTransaction();
        using var schema = connection.CreateCommand();
        schema.Transaction = transaction;
        schema.CommandText = """
            ALTER TABLE Products ADD COLUMN Quantity INTEGER NOT NULL DEFAULT 1 CHECK (Quantity >= 0);
            ALTER TABLE Products ADD COLUMN Archived INTEGER NOT NULL DEFAULT 0 CHECK (Archived IN (0, 1));
            CREATE TABLE ImageMetadata (Id INTEGER PRIMARY KEY, FileName TEXT NOT NULL, ContentType TEXT NOT NULL, Width INTEGER NOT NULL, Height INTEGER NOT NULL, SizeBytes INTEGER NOT NULL, Description TEXT NOT NULL);
            CREATE TABLE ImageData (ImageId INTEGER PRIMARY KEY REFERENCES ImageMetadata(Id), Data BLOB NOT NULL, Thumbnail BLOB NOT NULL);
            CREATE TABLE ProductImages (ProductId INTEGER NOT NULL REFERENCES Products(Id), ImageId INTEGER NOT NULL REFERENCES ImageMetadata(Id), Position INTEGER NOT NULL, PRIMARY KEY(ProductId, ImageId));
            CREATE TABLE SiteContent (Key TEXT PRIMARY KEY, Title TEXT NOT NULL, Body TEXT NOT NULL, ImageId INTEGER REFERENCES ImageMetadata(Id));
            CREATE TABLE CustomerRequests (Id INTEGER PRIMARY KEY, ProductId INTEGER NOT NULL REFERENCES Products(Id), ProductTitle TEXT NOT NULL, Name TEXT NOT NULL, Email TEXT NOT NULL, Message TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
            """;
        schema.ExecuteNonQuery();
        using var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = "SELECT Id, Title, Photos FROM Products ORDER BY Id";
        var legacy = new List<(int Id, string Title, string[] Photos)>();
        using (var reader = select.ExecuteReader())
            while (reader.Read()) legacy.Add((reader.GetInt32(0), reader.GetString(1), JsonSerializer.Deserialize<string[]>(reader.GetString(2)) ?? throw new InvalidDataException("Invalid legacy photo list.")));
        int? hero = null;
        foreach (var item in legacy)
        {
            var position = 0;
            foreach (var photo in item.Photos)
            {
                var path = Path.Combine(environment.ContentRootPath, "portfolio", Path.GetFileName(photo));
                if (!File.Exists(path)) { logger.LogWarning("Product {Id}: missing image {Photo}", item.Id, photo); continue; }
                using var input = File.OpenRead(path);
                var image = imageProcessor.Process(input, photo, item.Title);
                var imageId = InsertImage(connection, transaction, image);
                using var link = connection.CreateCommand();
                link.Transaction = transaction;
                link.CommandText = "INSERT INTO ProductImages (ProductId,ImageId,Position) VALUES ($product,$image,$position)";
                link.Parameters.AddWithValue("$product", item.Id);
                link.Parameters.AddWithValue("$image", imageId);
                link.Parameters.AddWithValue("$position", position++);
                link.ExecuteNonQuery();
                if (item.Id == 1 && hero is null) hero = imageId;
            }
        }
        using var content = connection.CreateCommand();
        content.Transaction = transaction;
        content.CommandText = "INSERT INTO SiteContent VALUES ($key,$title,$body,$image)";
        content.Parameters.Add("$key", SqliteType.Text);
        content.Parameters.Add("$title", SqliteType.Text);
        content.Parameters.Add("$body", SqliteType.Text);
        content.Parameters.Add("$image", SqliteType.Integer);
        void AddContent(string key, string title, string body, int? image)
        {
            content.Parameters["$key"].Value = key;
            content.Parameters["$title"].Value = title;
            content.Parameters["$body"].Value = body;
            content.Parameters["$image"].Value = (object?)image ?? DBNull.Value;
            content.ExecuteNonQuery();
        }
        AddContent("home", "Beautiful things have a little darkness.", "Welcome to Black Lace Resin, where a little imagination and a lot of love become something beautifully one of a kind.", hero);
        AddContent("about", "Made with love, and a little magic.", "Welcome to Black Lace Resin. From whimsical creatures to keepsake boxes and gothic curiosities, each piece begins with a little imagination and is poured by hand in our Ohio craft room.\n\nWe love the details: shimmering color, tiny flowers, a jeweled butterfly, or an unexpected touch that makes a piece feel like yours. No two pieces are exactly alike.\n\nSlight variations in color and pattern are part of what makes each piece unique. Tiny micro-bubbles may be present; they are a natural characteristic of hand-poured resin.", null);
        AddContent("privacy", "Privacy", "When you request a piece, we store the name, email address, message, requested piece, and date you submit so the artist can respond. The artist can delete requests from the administration area. Please do not include sensitive information in your message.\n\nThe hosting provider or web server may process technical information such as IP addresses and request logs. This site uses essential cookies for administration and form security, but does not use advertising or analytics cookies.\n\nBefore publishing, the owner should update this notice with contact details, retention practices, and hosting information appropriate to the business and applicable law.", null);
        using var finish = connection.CreateCommand();
        finish.Transaction = transaction;
        finish.CommandText = "PRAGMA user_version = 1";
        finish.ExecuteNonQuery();
        transaction.Commit();
    }

    public void UpgradeBranding()
    {
        using var connection = OpenConnection();
        using var version = connection.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        if (Convert.ToInt32(version.ExecuteScalar()) >= 2) return;
        using var input = File.OpenRead(Path.Combine(environment.ContentRootPath, "banner.png"));
        var image = imageProcessor.Process(input, "banner.png", "Black Lace Resin Collection logo");
        using var transaction = connection.BeginTransaction();
        var imageId = InsertImage(connection, transaction, image);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO SiteContent VALUES ('branding','Black Lace Resin Collection','',$image); PRAGMA user_version = 2;";
        command.Parameters.AddWithValue("$image", imageId);
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private static int InsertImage(SqliteConnection connection, SqliteTransaction transaction, ProcessedImage image)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO ImageMetadata (FileName,ContentType,Width,Height,SizeBytes,Description) VALUES ($name,$type,$width,$height,$size,$description); SELECT last_insert_rowid();";
        command.Parameters.AddWithValue("$name", image.FileName);
        command.Parameters.AddWithValue("$type", image.ContentType);
        command.Parameters.AddWithValue("$width", image.Width);
        command.Parameters.AddWithValue("$height", image.Height);
        command.Parameters.AddWithValue("$size", image.SizeBytes);
        command.Parameters.AddWithValue("$description", image.Description);
        var id = Convert.ToInt32(command.ExecuteScalar());
        using var data = connection.CreateCommand();
        data.Transaction = transaction;
        data.CommandText = "INSERT INTO ImageData VALUES ($id,$data,$thumbnail)";
        data.Parameters.AddWithValue("$id", id);
        data.Parameters.AddWithValue("$data", image.Data);
        data.Parameters.AddWithValue("$thumbnail", image.Thumbnail);
        data.ExecuteNonQuery();
        return id;
    }

    public byte[]? GetImage(int id, bool thumbnail)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = thumbnail ? "SELECT Thumbnail FROM ImageData WHERE ImageId = $id" : "SELECT Data FROM ImageData WHERE ImageId = $id";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteScalar() as byte[];
    }

    public int SaveProduct(int? id, string title, int priceCents, string materials, string dimensions, string description, int quantity)
    {
        if (string.IsNullOrWhiteSpace(title) || priceCents < 0 || quantity < 0) throw new ArgumentException("Invalid product data.");
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = id is null
            ? "INSERT INTO Products (Title,PriceCents,Materials,Dimensions,Description,Photos,Quantity,Archived) VALUES ($title,$price,$materials,$dimensions,$description,'[]',$quantity,0); SELECT last_insert_rowid();"
            : "UPDATE Products SET Title=$title, PriceCents=$price, Materials=$materials, Dimensions=$dimensions, Description=$description, Quantity=$quantity WHERE Id=$id RETURNING Id";
        command.Parameters.AddWithValue("$id", (object?)id ?? DBNull.Value);
        command.Parameters.AddWithValue("$title", title.Trim());
        command.Parameters.AddWithValue("$price", priceCents);
        command.Parameters.AddWithValue("$materials", materials ?? "");
        command.Parameters.AddWithValue("$dimensions", dimensions ?? "");
        command.Parameters.AddWithValue("$description", description ?? "");
        command.Parameters.AddWithValue("$quantity", quantity);
        return Convert.ToInt32(command.ExecuteScalar() ?? throw new InvalidOperationException("Product not found."));
    }

    public void SetArchived(int id, bool archived)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Products SET Archived=$archived WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$archived", archived ? 1 : 0);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Product not found.");
    }

    public void AddProductImage(int productId, ProcessedImage image)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        var id = InsertImage(connection, transaction, image);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO ProductImages VALUES ($product,$image,COALESCE((SELECT MAX(Position)+1 FROM ProductImages WHERE ProductId=$product),0))";
        command.Parameters.AddWithValue("$product", productId);
        command.Parameters.AddWithValue("$image", id);
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public void RemoveProductImage(int productId, int imageId)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM ProductImages WHERE ProductId=$product AND ImageId=$image";
        command.Parameters.AddWithValue("$product", productId);
        command.Parameters.AddWithValue("$image", imageId);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Product photo not found.");
        RemoveUnreferencedImage(connection, transaction, imageId);
        transaction.Commit();
    }

    private static void RemoveUnreferencedImage(SqliteConnection connection, SqliteTransaction transaction, int imageId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM ImageData WHERE ImageId=$id AND NOT EXISTS (SELECT 1 FROM ProductImages WHERE ImageId=$id) AND NOT EXISTS (SELECT 1 FROM SiteContent WHERE ImageId=$id);
            DELETE FROM ImageMetadata WHERE Id=$id AND NOT EXISTS (SELECT 1 FROM ProductImages WHERE ImageId=$id) AND NOT EXISTS (SELECT 1 FROM SiteContent WHERE ImageId=$id);
            """;
        command.Parameters.AddWithValue("$id", imageId);
        command.ExecuteNonQuery();
    }

    public void SetFeaturedImage(int productId, int imageId)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE ProductImages SET Position=(SELECT COALESCE(MIN(Position),0)-1 FROM ProductImages WHERE ProductId=$product) WHERE ProductId=$product AND ImageId=$image";
        command.Parameters.AddWithValue("$product", productId);
        command.Parameters.AddWithValue("$image", imageId);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Product photo not found.");
        transaction.Commit();
    }

    public int AddSiteImage(ProcessedImage image)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        var id = InsertImage(connection, transaction, image);
        transaction.Commit();
        return id;
    }

    public SiteContent GetContent(string key)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Key,Title,Body,ImageId FROM SiteContent WHERE Key=$key";
        command.Parameters.AddWithValue("$key", key);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt32(3)) : throw new InvalidOperationException("Page not found.");
    }

    public void SaveContent(string key, string title, string body, int? imageId)
    {
        if (key is not ("home" or "about" or "privacy") || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body)) throw new ArgumentException("Invalid page content.");
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var previous = connection.CreateCommand();
        previous.Transaction = transaction;
        previous.CommandText = "SELECT ImageId FROM SiteContent WHERE Key=$key";
        previous.Parameters.AddWithValue("$key", key);
        var oldImage = previous.ExecuteScalar();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE SiteContent SET Title=$title,Body=$body,ImageId=$image WHERE Key=$key";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$title", title.Trim());
        command.Parameters.AddWithValue("$body", body.Trim());
        command.Parameters.AddWithValue("$image", (object?)imageId ?? DBNull.Value);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Page not found.");
        if (oldImage is long oldId && oldId != imageId) RemoveUnreferencedImage(connection, transaction, checked((int)oldId));
        transaction.Commit();
    }

    public bool AddRequest(int productId, string name, string email, string message)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO CustomerRequests (ProductId,ProductTitle,Name,Email,Message,CreatedUtc) SELECT Id,Title,$name,$email,$message,$date FROM Products WHERE Id=$id AND Quantity=0 AND Archived=0";
        command.Parameters.AddWithValue("$id", productId);
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$email", email.Trim());
        command.Parameters.AddWithValue("$message", message.Trim());
        command.Parameters.AddWithValue("$date", DateTime.UtcNow.ToString("O"));
        return command.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<CustomerRequest> GetRequests()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,ProductTitle,Name,Email,Message,CreatedUtc FROM CustomerRequests ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        var requests = new List<CustomerRequest>();
        while (reader.Read()) requests.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5)));
        return requests;
    }

    public void DeleteRequest(int id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM CustomerRequests WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Request not found.");
    }
}
