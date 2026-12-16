using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace BlackLaceResin.Infrastructure;

public sealed class ImageProcessor
{
    private const int MaxInputBytes = 15 * 1024 * 1024;
    private const int MaxDimension = 20_000;
    private const long MaxPixelCount = 40_000_000;
    private const int ThumbnailDimension = 600;
    private const int JpegQuality = 85;

    public ProcessedImage Process(Stream input, string originalFileName, string description)
    {
        ArgumentNullException.ThrowIfNull(input);

        var inputData = ReadBoundedInput(input);
        ImageInfo imageInfo;
        try
        {
            using var identificationStream = new MemoryStream(inputData, writable: false);
            imageInfo = Image.Identify(identificationStream)
                ?? throw new InvalidDataException("The uploaded file is not a supported image.");
        }
        catch (Exception exception) when (exception is UnknownImageFormatException or InvalidImageContentException)
        {
            throw new InvalidDataException("The uploaded file is not a valid or supported image.", exception);
        }

        ValidateDimensions(imageInfo.Width, imageInfo.Height, Math.Max(1, imageInfo.FrameCount));

        Image<Rgba32> decodedImage;
        try
        {
            decodedImage = Image.Load<Rgba32>(inputData);
        }
        catch (Exception exception) when (exception is UnknownImageFormatException or InvalidImageContentException)
        {
            throw new InvalidDataException("The uploaded file is not a valid or supported image.", exception);
        }

        using var source = decodedImage;
        source.Mutate(context => context.AutoOrient());

        using var flattened = FlattenAgainstBlack(source);
        var data = EncodeJpeg(flattened, JpegQuality);

        using var thumbnail = flattened.Clone(context => context.Resize(new ResizeOptions
        {
            Size = new Size(ThumbnailDimension, ThumbnailDimension),
            Mode = ResizeMode.Max
        }));
        var thumbnailData = EncodeJpeg(thumbnail, JpegQuality);

        return new ProcessedImage(
            BuildSafeFileName(originalFileName),
            "image/jpeg",
            flattened.Width,
            flattened.Height,
            data.Length,
            description ?? string.Empty,
            data,
            thumbnailData);
    }

    private static byte[] ReadBoundedInput(Stream input)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];

        while (true)
        {
            var bytesRead = input.Read(chunk, 0, chunk.Length);
            if (bytesRead == 0)
            {
                break;
            }

            if (buffer.Length + bytesRead > MaxInputBytes)
            {
                throw new InvalidDataException("The uploaded file exceeds the 15 MB size limit.");
            }

            buffer.Write(chunk, 0, bytesRead);
        }

        if (buffer.Length == 0)
        {
            throw new InvalidDataException("The uploaded file is empty.");
        }

        return buffer.ToArray();
    }

    private static void ValidateDimensions(int width, int height, int frameCount)
    {
        var pixelCount = (long)width * height;
        if (width <= 0 || height <= 0 || width > MaxDimension || height > MaxDimension ||
            pixelCount > MaxPixelCount / frameCount)
        {
            throw new InvalidDataException("The uploaded image dimensions or total pixel count are too large to process safely.");
        }
    }

    private static Image<Rgb24> FlattenAgainstBlack(Image<Rgba32> source)
    {
        var flattened = new Image<Rgb24>(source.Width, source.Height);
        flattened.Mutate(context => context.DrawImage(source, 1f));
        return flattened;
    }

    private static byte[] EncodeJpeg(Image image, int quality)
    {
        using var output = new MemoryStream();
        image.Save(output, new JpegEncoder { Quality = quality });
        return output.ToArray();
    }

    private static string BuildSafeFileName(string originalFileName)
    {
        var basename = (originalFileName ?? string.Empty).Replace('\\', '/').Split('/').LastOrDefault() ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(basename);
        var safeStem = new string(stem
            .Where(character => char.IsLetterOrDigit(character) || character is ' ' or '-' or '_' or '.')
            .ToArray())
            .Trim(' ', '.');

        if (safeStem.Length == 0)
        {
            safeStem = "image";
        }
        else if (safeStem.Length > 120)
        {
            safeStem = safeStem[..120].TrimEnd(' ', '.');
        }

        if (IsReservedWindowsName(safeStem))
        {
            safeStem = $"_{safeStem}";
        }

        return $"{safeStem}.jpg";
    }

    private static bool IsReservedWindowsName(string name)
    {
        var deviceName = name.Split('.')[0];
        return deviceName.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
               deviceName.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
               deviceName.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
               deviceName.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
               (deviceName.Length == 4 &&
                (deviceName.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                 deviceName.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
                deviceName[3] is >= '1' and <= '9');
    }
}

public sealed record ProcessedImage(
    string FileName,
    string ContentType,
    int Width,
    int Height,
    int SizeBytes,
    string Description,
    byte[] Data,
    byte[] Thumbnail);
