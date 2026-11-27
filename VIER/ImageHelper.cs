using SkiaSharp;

namespace VIER;

// shrinks uploaded photos before saving, so the website sends less data
// (used by the homepage banners and the service photos)
public static class ImageHelper
{
    // photo rules
    public const int MaxSide = 1920;     // longest side in pixels
    public const int JpegQuality = 85;   // 0 to 100

    // shrink the photo and save it in the folder with a random name
    // returns the new file name, e.g. "3f2a9c1e5b7d4e8a9c217d4e5f6a8b90.jpg"
    public static string SavePhoto(IFormFile photo, string folder)
    {
        Directory.CreateDirectory(folder);

        // read the upload into memory (it is 5 MB at most)
        using var memory = new MemoryStream();
        photo.CopyTo(memory);
        memory.Position = 0;

        using var codec = SKCodec.Create(memory);

        // not a picture SkiaSharp can read: save the file as it is
        if (codec == null)
        {
            string ext = Path.GetExtension(photo.FileName).ToLower();
            string name = Guid.NewGuid().ToString("N") + ext;
            File.WriteAllBytes(Path.Combine(folder, name), memory.ToArray());
            return name;
        }

        // turn phone photos the right way up, then make them smaller
        using var original = SKBitmap.Decode(codec);
        using var upright = TurnUpright(original, codec.EncodedOrigin);
        using var small = Shrink(upright);

        // photos with see-through parts stay PNG, everything else becomes a smaller JPEG
        SKEncodedImageFormat format;
        string newExt;
        if (HasTransparency(small))
        {
            format = SKEncodedImageFormat.Png;
            newExt = ".png";
        }
        else
        {
            format = SKEncodedImageFormat.Jpeg;
            newExt = ".jpg";
        }

        string fileName = Guid.NewGuid().ToString("N") + newExt;

        using var image = SKImage.FromBitmap(small);
        using var data = image.Encode(format, JpegQuality);
        using var file = File.Create(Path.Combine(folder, fileName));
        data.SaveTo(file);

        return fileName;
    }

    // make the longest side at most MaxSide (small photos are never made bigger)
    private static SKBitmap Shrink(SKBitmap bitmap)
    {
        int longest = Math.Max(bitmap.Width, bitmap.Height);
        if (longest <= MaxSide)
        {
            return bitmap.Copy();
        }

        double scale = (double)MaxSide / longest;
        int width = (int)Math.Round(bitmap.Width * scale);
        int height = (int)Math.Round(bitmap.Height * scale);

        var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
        return bitmap.Resize(bitmap.Info.WithSize(width, height), sampling);
    }

    // phones save some photos sideways and only add a note saying which way is up
    private static SKBitmap TurnUpright(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.BottomRight)
        {
            return Rotate(bitmap, 180);
        }

        if (origin == SKEncodedOrigin.RightTop)
        {
            return Rotate(bitmap, 90);
        }

        if (origin == SKEncodedOrigin.LeftBottom)
        {
            return Rotate(bitmap, 270);
        }

        // already upright (mirrored photos are very rare, they stay as they are)
        return bitmap.Copy();
    }

    // turn the photo clockwise by 90, 180 or 270 degrees
    private static SKBitmap Rotate(SKBitmap bitmap, int degrees)
    {
        bool sideways = degrees == 90 || degrees == 270;
        int width = sideways ? bitmap.Height : bitmap.Width;
        int height = sideways ? bitmap.Width : bitmap.Height;

        var result = new SKBitmap(bitmap.Info.WithSize(width, height));

        using (var canvas = new SKCanvas(result))
        using (var image = SKImage.FromBitmap(bitmap))
        {
            // turn around the middle of the new picture
            canvas.Translate(width / 2f, height / 2f);
            canvas.RotateDegrees(degrees);
            canvas.Translate(-bitmap.Width / 2f, -bitmap.Height / 2f);
            canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        }

        return result;
    }

    // true if any pixel is see-through
    private static bool HasTransparency(SKBitmap bitmap)
    {
        if (bitmap.AlphaType == SKAlphaType.Opaque)
        {
            return false;
        }

        using var pixels = bitmap.PeekPixels();
        return !pixels.ComputeIsOpaque();
    }
}
