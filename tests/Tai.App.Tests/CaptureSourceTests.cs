using System.Buffers.Binary;
using Tai.App.Input;

namespace Tai.App.Tests;

public class CaptureSourceTests
{
    [Fact]
    public void Reads_the_size_of_a_png_from_its_header()
    {
        var header = new byte[40];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(header, 0);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(16), 1185);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(20), 433);

        Assert.Equal((1185, 433), ImageHeader.TryReadSize(header));
    }

    [Fact]
    public void Reads_the_size_of_a_gif()
    {
        var header = new byte[40];
        "GIF89a"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(6), 640);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(8), 480);

        Assert.Equal((640, 480), ImageHeader.TryReadSize(header));
    }

    [Fact]
    public void Reads_the_size_of_a_bmp_even_stored_upside_down()
    {
        var header = new byte[60];
        "BM"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(18), 800);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(22), -600);

        Assert.Equal((800, 600), ImageHeader.TryReadSize(header));
    }

    [Fact]
    public void Reads_the_size_of_a_jpeg_from_its_first_frame_segment()
    {
        var data = new byte[64];
        data[0] = 0xFF;
        data[1] = 0xD8;
        // Un segmento APP0 de 16 bytes y después el SOF0 con alto y ancho.
        data[2] = 0xFF;
        data[3] = 0xE0;
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(4), 16);
        var sof = 2 + 2 + 16;
        data[sof] = 0xFF;
        data[sof + 1] = 0xC0;
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(sof + 2), 17);
        data[sof + 4] = 8;
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(sof + 5), 433);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(sof + 7), 1185);

        Assert.Equal((1185, 433), ImageHeader.TryReadSize(data));
    }

    [Fact]
    public void Reads_the_size_of_a_lossless_webp()
    {
        var data = new byte[40];
        "RIFF"u8.CopyTo(data);
        "WEBP"u8.CopyTo(data.AsSpan(8));
        "VP8L"u8.CopyTo(data.AsSpan(12));
        data[20] = 0x2F;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(21), (1185 - 1) | ((433 - 1) << 14));

        Assert.Equal((1185, 433), ImageHeader.TryReadSize(data));
    }

    [Fact]
    public void Does_not_guess_the_size_of_unknown_data()
    {
        Assert.Null(ImageHeader.TryReadSize(new byte[40]));
        Assert.Null(ImageHeader.TryReadSize("hola"u8));
    }

    [Theory]
    [InlineData(1185, 433)]
    [InlineData(3840, 2160)]
    public void Accepts_the_size_of_a_normal_capture(int width, int height) =>
        CaptureSource.CheckSize(width, height);

    [Theory]
    [InlineData(10_000, 10)]
    [InlineData(7_000, 7_000)]
    [InlineData(0, 100)]
    public void Rejects_huge_or_very_elongated_images(int width, int height) =>
        Assert.Throws<InvalidCaptureException>(() => CaptureSource.CheckSize(width, height));

    [Theory]
    [InlineData("ficha.png", true)]
    [InlineData("ficha.JPG", true)]
    [InlineData("ficha.webp", true)]
    [InlineData("ficha.tiff", false)]
    [InlineData("ficha.txt", false)]
    public void Knows_which_files_it_can_open(string name, bool supported) =>
        Assert.Equal(supported, CaptureSource.IsSupportedFile(name));

    [Fact]
    public void Explains_when_a_file_is_not_an_image()
    {
        var error = Assert.Throws<InvalidCaptureException>(() => CaptureSource.FromFile("notas.txt"));

        Assert.Contains("PNG, JPG, BMP, GIF o WEBP", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Explains_when_the_file_does_not_exist()
    {
        var error = Assert.Throws<InvalidCaptureException>(() => CaptureSource.FromFile(Path.Combine(Path.GetTempPath(), "no-existe-" + Guid.NewGuid().ToString("N") + ".png")));

        Assert.NotEmpty(error.Message);
    }
}
