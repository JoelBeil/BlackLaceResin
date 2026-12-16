using BlackLaceResin.Infrastructure;
using SixLabors.ImageSharp;

namespace BlackLaceResin.Pages.Admin;

internal static class AdminImageUpload
{
    private const long MaxBytes = 15 * 1024 * 1024;

    public static ProcessedImage Process(ImageProcessor processor, IFormFile file, string description)
    {
        if (file.Length <= 0 || file.Length > MaxBytes)
            throw new InvalidDataException("Choose a non-empty image no larger than 15 MB.");

        using var stream = file.OpenReadStream();
        return processor.Process(stream, file.FileName, description);
    }

    public static bool IsInvalidImage(Exception exception) =>
        exception is InvalidDataException || exception is ImageFormatException ||
        exception is UnknownImageFormatException || exception is InvalidImageContentException;
}
