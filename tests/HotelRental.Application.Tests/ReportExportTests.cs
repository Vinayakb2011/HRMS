using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using FluentAssertions;
using HotelRental.Application.Reports;
using HotelRental.Contracts.Reports;
using HotelRental.Infrastructure.Reports;

namespace HotelRental.Application.Tests;

public sealed class ReportExportTests
{
    private static ReportResult Sample() => new(
        "invoice-register",
        "Monthly invoice register",
        "November 2026",
        [
            new ReportColumn("name", "Tenant"),
            new ReportColumn("date", "Date", ReportColumnTypes.Date),
            new ReportColumn("amount", "Amount", ReportColumnTypes.Money, Total: true),
        ],
        [
            new Dictionary<string, object?> { ["name"] = "=HYPERLINK(\"http://evil\",\"x\")", ["date"] = new DateOnly(2026, 11, 1), ["amount"] = 88500m },
            new Dictionary<string, object?> { ["name"] = "Sunrise, Retail", ["date"] = null, ["amount"] = -1180m },
        ],
        new Dictionary<string, decimal> { ["amount"] = 87320m },
        2,
        false,
        new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("=SUM(A1:A9)", "'=SUM(A1:A9)")]
    [InlineData("+91 98765 43210", "'+91 98765 43210")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("-1180.00", "-1180.00")]
    [InlineData("Plain text", "Plain text")]
    [InlineData("A, B", "\"A, B\"")]
    [InlineData("Say \"hi\"", "\"Say \"\"hi\"\"\"")]
    public void Csv_NeutralisesFormulas_AndQuotesSeparators(string value, string expected) =>
        CsvReportExporter.Escape(value).Should().Be(expected);

    [Fact]
    public void Csv_HasBom_Header_FormattedValues_AndTotals()
    {
        var bytes = new CsvReportExporter().Export(Sample());
        bytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        lines.Should().Equal(
            "Tenant,Date,Amount",
            "\"'=HYPERLINK(\"\"http://evil\"\",\"\"x\"\")\",2026-11-01,88500.00",
            "\"Sunrise, Retail\",,-1180.00",
            "Total,,87320.00");
    }

    [Fact]
    public void Xlsx_StoresTextAsInlineStrings_AndNumbersAndDatesAsValues()
    {
        using var workbook = SpreadsheetDocument.Open(new MemoryStream(new XlsxReportExporter().Export(Sample())), false);
        var sheet = workbook.WorkbookPart!.WorksheetParts.Single().Worksheet!;

        sheet.Descendants<CellFormula>().Should().BeEmpty("cell text must never become a formula");
        var cells = sheet.Descendants<Cell>().ToDictionary(c => c.CellReference!.Value!);
        cells["A1"].InnerText.Should().Be("Monthly invoice register");
        cells["A5"].InlineString!.InnerText.Should().StartWith("=HYPERLINK");
        cells["B5"].CellValue!.Text.Should().Be("46327", "1-Nov-2026 as an Excel serial date");
        cells["C5"].CellValue!.Text.Should().Be("88500");
        cells["C7"].CellValue!.Text.Should().Be("87320");
        workbook.WorkbookPart.Workbook!.Sheets!.Elements<Sheet>().Single().Name!.Value.Should().Be("Monthly invoice register");
    }

    [Fact]
    public void Pdf_RendersTheReport()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var bytes = new PdfReportExporter().Export(Sample());
        Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");
    }
}
