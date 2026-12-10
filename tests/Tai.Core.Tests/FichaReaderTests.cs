using Tai.Core.Fichas;
using Tai.Core.Ocr;

namespace Tai.Core.Tests;

public class FichaReaderTests
{
    [Fact]
    public void Reads_every_field_of_a_clean_capture()
    {
        var reading = FichaReader.Read(new MdcCapture().ToPage());

        var expected = new Ficha
        {
            Name = "Iker Soto",
            Code = "#KQRT",
            Sex = Sex.Male,
            Age = 23,
            Ethnicity = "Afroamericano",
            Residence = "Chamber",
            ActiveByC = 1,
            Bolos = 0,
            Arrests = 2,
            PhotoLoaded = true,
        };
        Assert.Equal(expected, reading.Ficha);
        Assert.Empty(reading.Notes);
    }

    [Fact]
    public void Keeps_values_of_several_words()
    {
        var capture = new MdcCapture { Name = "Hugo Ferrer", Residence = "Torre Davis", Ethnicity = "Hispana" };

        var ficha = FichaReader.Read(capture.ToPage()).Ficha;

        Assert.Equal("Hugo Ferrer", ficha.Name);
        Assert.Equal("Torre Davis", ficha.Residence);
        Assert.Equal("Hispana", ficha.Ethnicity);
    }

    [Fact]
    public void Knows_roughly_where_the_photo_is()
    {
        // En la captura medida, la foto va de (88, 130) a (318, 360).
        var photo = FichaReader.Read(new MdcCapture().ToPage()).Photo;

        Assert.NotNull(photo);
        Assert.InRange(photo.Value.CenterX, 190, 220);
        Assert.InRange(photo.Value.Bottom, 345, 370);
        Assert.InRange(photo.Value.Width, 200, 320);
    }

    [Fact]
    public void Has_no_photo_when_the_ficha_does_not_load_it() =>
        Assert.Null(FichaReader.Read(new MdcCapture { BrokenPhoto = true }.ToPage()).Photo);

    [Fact]
    public void Notices_when_the_photo_does_not_load()
    {
        var capture = new MdcCapture { Name = "Marta Vidal", Gender = "Femenino", BrokenPhoto = true };

        var ficha = FichaReader.Read(capture.ToPage()).Ficha;

        Assert.False(ficha.PhotoLoaded);
        Assert.Equal(Sex.Female, ficha.Sex);
        Assert.Equal("Marta Vidal", ficha.Name);
    }

    [Fact]
    public void Understands_labels_read_without_accents()
    {
        var capture = new MdcCapture
        {
            IdentificationLabel = "Identificacion",
            PhoneLabel = "Telefono",
            GenderLabel = "Genero",
            ArrestsLabel = "N° de arrestos",
            Ethnicity = "Caucasica",
        };

        var reading = FichaReader.Read(capture.ToPage());

        Assert.True(reading.IsComplete);
        Assert.Equal("Caucásica", reading.Ficha.Ethnicity);
    }

    [Fact]
    public void Reads_numbers_next_to_the_alert_icon()
    {
        var capture = new MdcCapture { AlertIcons = true, ActiveByC = "1", Bolos = "O" };

        var ficha = FichaReader.Read(capture.ToPage()).Ficha;

        Assert.Equal(1, ficha.ActiveByC);
        Assert.Equal(0, ficha.Bolos);
    }

    [Fact]
    public void Warns_when_the_two_codes_disagree()
    {
        var capture = new MdcCapture { Identification = "#PLMX", Caption = "#PLNX" };

        var reading = FichaReader.Read(capture.ToPage());

        Assert.Equal("#PLMX", reading.Ficha.Code);
        Assert.Contains(FichaField.Code, reading.FieldsToReview);
    }

    [Fact]
    public void Takes_the_code_under_the_photo_when_the_table_one_is_missing()
    {
        var capture = new MdcCapture { Identification = null, Caption = "#WRTE" };

        Assert.Equal("#WRTE", FichaReader.Read(capture.ToPage()).Ficha.Code);
    }

    [Fact]
    public void Marks_the_code_when_only_the_caption_gives_it()
    {
        var capture = new MdcCapture { Identification = "HOOQBE", Caption = "#OOBE" };

        var reading = FichaReader.Read(capture.ToPage());

        Assert.Equal("#OOBE", reading.Ficha.Code);
        Assert.Contains(FichaField.Code, reading.FieldsToReview);
    }

    [Fact]
    public void Trusts_the_code_of_the_table_when_the_caption_is_unreadable()
    {
        var capture = new MdcCapture { Identification = "#WVRR", Caption = "FPNVRR" };

        var reading = FichaReader.Read(capture.ToPage());

        Assert.Equal("#WVRR", reading.Ficha.Code);
        Assert.Empty(reading.Notes);
    }

    [Fact]
    public void Finds_the_name_without_the_code_under_it()
    {
        var capture = new MdcCapture { Caption = null, Name = "Dario Fuentes" };

        Assert.Equal("Dario Fuentes", FichaReader.Read(capture.ToPage()).Ficha.Name);
    }

    [Fact]
    public void Does_not_mistake_a_name_for_a_label()
    {
        var capture = new MdcCapture { Name = "Marco Polo", Bolos = "3" };

        var ficha = FichaReader.Read(capture.ToPage()).Ficha;

        Assert.Equal("Marco Polo", ficha.Name);
        Assert.Equal(3, ficha.Bolos);
    }

    [Fact]
    public void Joins_a_value_the_ocr_split_in_two()
    {
        var page = new MdcCapture { Residence = "Davis" }.ToPage();
        var split = new PageBuilder().Text("Torre", 900, 236, 13);

        var ficha = FichaReader.Read(Merge(page, split)).Ficha;

        Assert.Equal("Torre Davis", ficha.Residence);
    }

    [Fact]
    public void Ignores_label_lookalikes_outside_the_table()
    {
        var withoutAgeLabel = new MdcCapture().ToPage();
        var page = new OcrPage(withoutAgeLabel.Words.Where(w => w.Text != "Edad"), withoutAgeLabel.Width, withoutAgeLabel.Height);
        var stray = new PageBuilder().Text("Edad", 100, 300, 13).Text("40", 160, 300, 13);

        var ficha = FichaReader.Read(Merge(page, stray)).Ficha;

        Assert.Null(ficha.Age);
        Assert.Equal("Iker Soto", ficha.Name);
    }

    [Fact]
    public void Rejects_an_age_nobody_has()
    {
        var reading = FichaReader.Read(new MdcCapture { Age = "230" }.ToPage());

        Assert.Null(reading.Ficha.Age);
        Assert.Contains(FichaField.Age, reading.FieldsToReview);
    }

    [Fact]
    public void Flags_a_gender_it_does_not_recognise()
    {
        var reading = FichaReader.Read(new MdcCapture { Gender = "Xyz" }.ToPage());

        Assert.Equal(Sex.Unknown, reading.Ficha.Sex);
        Assert.Contains(reading.Notes, n => n.Field == FichaField.Sex && n.Message.Contains("Xyz"));
    }

    [Fact]
    public void Points_at_where_a_lost_number_should_be()
    {
        var reading = FichaReader.Read(new MdcCapture { Arrests = null }.ToPage());

        var row = Assert.Single(reading.RowsToRetry);
        Assert.Equal(FichaField.Arrests, row.Field);
        Assert.InRange(row.Value.Right, 1072, 1080);
        Assert.InRange(row.Value.CenterY, 390, 403);
    }

    [Fact]
    public void An_unreadable_capture_lists_every_field_as_missing()
    {
        var reading = FichaReader.Read(OcrPage.Empty);

        Assert.Equal(FichaFields.All, reading.MissingFields);
        Assert.True(reading.Ficha.PhotoLoaded);
    }

    private static OcrPage Merge(OcrPage page, PageBuilder extra) =>
        new(page.Words.Concat(extra.Build(page.Width, page.Height).Words), page.Width, page.Height);
}
