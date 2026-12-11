using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tai.Ocr.Tesseract;

/// <summary>Un TessBaseAPI. Se libera solo si nadie lo hace.</summary>
internal sealed class TesseractHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public TesseractHandle()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle()
    {
        NativeMethods.TessBaseAPIDelete(handle);
        return true;
    }
}

/// <summary>Lo poco de la API en C de Tesseract que usa Tai.</summary>
internal static partial class NativeMethods
{
    // libtesseract.so en Linux y tesseract.dll en Windows, junto al ejecutable.
    private const string Library = "tesseract";

    public const int LstmOnly = 1;

    public const int WordLevel = 3;

    [LibraryImport(Library)]
    public static partial TesseractHandle TessBaseAPICreate();

    [LibraryImport(Library)]
    public static partial void TessBaseAPIDelete(IntPtr handle);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int TessBaseAPIInit5(
        TesseractHandle handle, ReadOnlySpan<byte> data, int dataSize, string language, int mode,
        IntPtr configs, int configsSize, IntPtr varsVec, IntPtr varsValues, nuint varsVecSize, int setOnlyNonDebugParams);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int TessBaseAPISetVariable(TesseractHandle handle, string name, string value);

    [LibraryImport(Library)]
    public static partial void TessBaseAPISetPageSegMode(TesseractHandle handle, int mode);

    [LibraryImport(Library)]
    public static partial void TessBaseAPISetImage(
        TesseractHandle handle, byte[] imageData, int width, int height, int bytesPerPixel, int bytesPerLine);

    [LibraryImport(Library)]
    public static partial int TessBaseAPIRecognize(TesseractHandle handle, IntPtr monitor);

    [LibraryImport(Library)]
    public static partial IntPtr TessBaseAPIGetIterator(TesseractHandle handle);

    [LibraryImport(Library)]
    public static partial void TessBaseAPIClear(TesseractHandle handle);

    [LibraryImport(Library)]
    public static partial void TessResultIteratorDelete(IntPtr iterator);

    [LibraryImport(Library)]
    public static partial IntPtr TessResultIteratorGetPageIterator(IntPtr iterator);

    [LibraryImport(Library)]
    public static partial IntPtr TessResultIteratorGetUTF8Text(IntPtr iterator, int level);

    [LibraryImport(Library)]
    public static partial void TessDeleteText(IntPtr text);

    [LibraryImport(Library)]
    public static partial int TessPageIteratorBoundingBox(
        IntPtr iterator, int level, out int left, out int top, out int right, out int bottom);

    [LibraryImport(Library)]
    public static partial int TessPageIteratorNext(IntPtr iterator, int level);
}
