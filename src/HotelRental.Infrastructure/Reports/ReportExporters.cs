using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using HotelRental.Application.Reports;
using HotelRental.Contracts.Reports;
using HotelRental.Domain.Billing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Color = DocumentFormat.OpenXml.Spreadsheet.Color;
using Column = DocumentFormat.OpenXml.Spreadsheet.Column;
using Columns = DocumentFormat.OpenXml.Spreadsheet.Columns;
using Fonts = DocumentFormat.OpenXml.Spreadsheet.Fonts;

namespace HotelRental.Infrastructure.Reports;

internal static class ReportValues
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(ReportPeriods.TimeZone);

    public static DateTime Local(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, Zone).DateTime;

    public static string Display(object? value, string type) => value switch
    {
        null => string.Empty,
        decimal amount when type == ReportColumnTypes.Money => IndianCurrency.Format(amount, includeSymbol: false),
        decimal number => number.ToString("0.###", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
        DateTimeOffset moment => Local(moment).ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture),
        bool flag => flag ? "Yes" : "No",
        string text when type == ReportColumnTypes.Status => System.Text.RegularExpressions.Regex.Replace(text, "([a-z])([A-Z])", "$1 $2"),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    public static bool IsNumeric(string type) => type is ReportColumnTypes.Money or ReportColumnTypes.Number;
}

/// <summary>Excel workbook built with the MIT-licensed Open XML SDK (no third-party licence obligations).</summary>
internal sealed class XlsxReportExporter : IReportExporter
{
    private const uint HeaderStyle = 1, MoneyStyle = 2, DateStyle = 3, DateTimeStyle = 4, TitleStyle = 5, SubtitleStyle = 6,
        TotalLabelStyle = 7, TotalMoneyStyle = 8, HeaderRightStyle = 9;

    private const int HeaderRow = 4;

    public string Format => "xlsx";
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public string Extension => "xlsx";

    public byte[] Export(ReportResult result)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();
            workbookPart.AddNewPart<WorkbookStylesPart>().Stylesheet = Styles();
            var sheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            var columns = result.Columns;

            data.Append(TextRow(1, result.Title, TitleStyle));
            data.Append(TextRow(2, $"{result.Subtitle} · generated {ReportValues.Local(result.GeneratedAt):dd-MMM-yyyy HH:mm}", SubtitleStyle));
            var header = new Row { RowIndex = HeaderRow };
            for (var index = 0; index < columns.Count; index++)
            {
                header.Append(Text(index, HeaderRow, columns[index].Title, ReportValues.IsNumeric(columns[index].Type) ? HeaderRightStyle : HeaderStyle));
            }

            data.Append(header);
            uint rowIndex = HeaderRow;
            foreach (var values in result.Rows)
            {
                var row = new Row { RowIndex = ++rowIndex };
                for (var index = 0; index < columns.Count; index++)
                {
                    if (ValueCell(index, rowIndex, values.GetValueOrDefault(columns[index].Key), columns[index].Type) is { } cell)
                    {
                        row.Append(cell);
                    }
                }

                data.Append(row);
            }

            if (result.Totals.Count > 0)
            {
                var totals = new Row { RowIndex = ++rowIndex };
                totals.Append(Text(0, rowIndex, "Total", TotalLabelStyle));
                for (var index = 1; index < columns.Count; index++)
                {
                    totals.Append(result.Totals.TryGetValue(columns[index].Key, out var total)
                        ? Number(index, rowIndex, total, TotalMoneyStyle)
                        : Text(index, rowIndex, string.Empty, TotalLabelStyle));
                }

                data.Append(totals);
            }

            var widths = new Columns();
            for (var index = 0; index < columns.Count; index++)
            {
                var longest = result.Rows.Take(500)
                    .Select(r => ReportValues.Display(r.GetValueOrDefault(columns[index].Key), columns[index].Type).Length)
                    .DefaultIfEmpty(0)
                    .Max();
                var width = Math.Clamp(Math.Max(longest, columns[index].Title.Length) + 3, 8, 60);
                widths.Append(new Column { Min = (uint)index + 1, Max = (uint)index + 1, Width = width, CustomWidth = true });
            }

            var view = new SheetView { WorkbookViewId = 0 };
            view.Append(new Pane
            {
                VerticalSplit = HeaderRow,
                TopLeftCell = $"A{HeaderRow + 1}",
                ActivePane = PaneValues.BottomLeft,
                State = PaneStateValues.Frozen,
            });
            sheetPart.Worksheet = new Worksheet(new SheetViews(view), widths, data,
                new AutoFilter { Reference = $"A{HeaderRow}:{ColumnName(columns.Count - 1)}{Math.Max(HeaderRow, rowIndex)}" });
            workbookPart.Workbook.AppendChild(new Sheets(new Sheet
            {
                Id = workbookPart.GetIdOfPart(sheetPart),
                SheetId = 1,
                Name = SheetName(result.Title),
            }));
        }

        return stream.ToArray();
    }

    private static Cell? ValueCell(int column, uint row, object? value, string type) => value switch
    {
        null => null,
        decimal amount => Number(column, row, amount, type == ReportColumnTypes.Money ? MoneyStyle : 0),
        int number => Number(column, row, number, 0),
        DateOnly date => Number(column, row, date.DayNumber - new DateOnly(1899, 12, 30).DayNumber, DateStyle),
        DateTimeOffset moment => Number(column, row, (decimal)ReportValues.Local(moment).ToOADate(), DateTimeStyle),
        _ => Text(column, row, ReportValues.Display(value, type), 0),
    };

    // Inline strings are never evaluated as formulas, so text needs no formula-injection escaping here.
    private static Cell Text(int column, uint row, string value, uint style) => new()
    {
        CellReference = $"{ColumnName(column)}{row}",
        DataType = CellValues.InlineString,
        StyleIndex = style,
        InlineString = new InlineString(new Text(value) { Space = SpaceProcessingModeValues.Preserve }),
    };

    private static Cell Number(int column, uint row, decimal value, uint style) => new()
    {
        CellReference = $"{ColumnName(column)}{row}",
        DataType = CellValues.Number,
        StyleIndex = style,
        CellValue = new CellValue(value.ToString(CultureInfo.InvariantCulture)),
    };

    private static Row TextRow(uint index, string text, uint style)
    {
        var row = new Row { RowIndex = index };
        row.Append(Text(0, index, text, style));
        return row;
    }

    private static string ColumnName(int index)
    {
        var name = string.Empty;
        for (var value = index + 1; value > 0; value = (value - 1) / 26)
        {
            name = (char)('A' + (value - 1) % 26) + name;
        }

        return name;
    }

    private static string SheetName(string title)
    {
        var clean = new string(title.Where(c => c is not ('[' or ']' or ':' or '*' or '?' or '/' or '\\')).ToArray()).Trim();
        return clean.Length > 31 ? clean[..31] : clean.Length == 0 ? "Report" : clean;
    }

    private static Stylesheet Styles()
    {
        var fonts = new Fonts(
            new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 14 }, new Color { Rgb = "FF1F3A5F" }, new FontName { Val = "Calibri" }),
            new Font(new Italic(), new FontSize { Val = 10 }, new Color { Rgb = "FF5B6B7F" }, new FontName { Val = "Calibri" }));
        var fills = new Fills(
            new Fill(new PatternFill { PatternType = PatternValues.None }),
            new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
            new Fill(new PatternFill(new ForegroundColor { Rgb = "FFEEF2F7" }) { PatternType = PatternValues.Solid }));
        var borders = new Borders(
            new Border(),
            new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(new Color { Rgb = "FF9AA8BA" }) { Style = BorderStyleValues.Thin }, new DiagonalBorder()),
            new Border(new LeftBorder(), new RightBorder(), new TopBorder(new Color { Rgb = "FF1F3A5F" }) { Style = BorderStyleValues.Thin }, new BottomBorder(), new DiagonalBorder()));
        var formats = new NumberingFormats(
            new NumberingFormat { NumberFormatId = 164, FormatCode = "dd-mmm-yyyy" },
            new NumberingFormat { NumberFormatId = 165, FormatCode = "dd-mmm-yyyy hh:mm" });
        var right = new Alignment { Horizontal = HorizontalAlignmentValues.Right };
        var cellFormats = new CellFormats(
            new CellFormat(),
            new CellFormat { FontId = 1, FillId = 2, BorderId = 1, ApplyFont = true, ApplyFill = true, ApplyBorder = true },
            new CellFormat { NumberFormatId = 4, ApplyNumberFormat = true },
            new CellFormat { NumberFormatId = 164, ApplyNumberFormat = true },
            new CellFormat { NumberFormatId = 165, ApplyNumberFormat = true },
            new CellFormat { FontId = 2, ApplyFont = true },
            new CellFormat { FontId = 3, ApplyFont = true },
            new CellFormat { FontId = 1, BorderId = 2, ApplyFont = true, ApplyBorder = true },
            new CellFormat { FontId = 1, BorderId = 2, NumberFormatId = 4, ApplyFont = true, ApplyBorder = true, ApplyNumberFormat = true },
            new CellFormat(right.CloneNode(true)) { FontId = 1, FillId = 2, BorderId = 1, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true });
        return new Stylesheet(formats, fonts, fills, borders, cellFormats);
    }
}

internal sealed class PdfReportExporter : IReportExporter
{
    private const string Accent = "#1F3A5F";
    private const string Border = "#C9D3E0";
    private const string Muted = "#5B6B7F";
    private const string HeaderFill = "#EEF2F7";

    public string Format => "pdf";
    public string ContentType => "application/pdf";
    public string Extension => "pdf";

    public byte[] Export(ReportResult result)
    {
        var columns = result.Columns.Where(c => c.InPdf).ToList();
        return Document.Create(container => container.Page(page =>
            {
                page.Size(columns.Count > 6 ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(24);
                page.PageColor(QuestPDF.Helpers.Colors.White);
                page.DefaultTextStyle(style => style.FontSize(7.5f).FontColor("#1B2430"));
                page.Header().PaddingBottom(8).Column(header =>
                {
                    header.Item().Text(result.Title).FontSize(13).SemiBold().FontColor(Accent);
                    header.Item().Text(result.Subtitle).FontColor(Muted);
                    if (result.Truncated)
                    {
                        header.Item().Text($"Only the first {result.RowCount:N0} rows are included. Narrow the filters to see all rows.")
                            .FontColor("#B42318");
                    }
                });
                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(definition =>
                    {
                        foreach (var column in columns)
                        {
                            if (ReportValues.IsNumeric(column.Type) || column.Type is ReportColumnTypes.Date)
                            {
                                definition.ConstantColumn(column.Type == ReportColumnTypes.Money ? 68 : 52);
                            }
                            else
                            {
                                definition.RelativeColumn();
                            }
                        }
                    });
                    table.Header(header =>
                    {
                        foreach (var column in columns)
                        {
                            var cell = header.Cell().Background(HeaderFill).BorderBottom(0.8f).BorderColor(Border).Padding(3);
                            (ReportValues.IsNumeric(column.Type) ? cell.AlignRight() : cell).Text(column.Title).SemiBold();
                        }
                    });
                    foreach (var row in result.Rows)
                    {
                        foreach (var column in columns)
                        {
                            var cell = table.Cell().BorderBottom(0.4f).BorderColor(Border).Padding(3);
                            var text = ReportValues.Display(row.GetValueOrDefault(column.Key), column.Type);
                            (ReportValues.IsNumeric(column.Type) ? cell.AlignRight() : cell).Text(text);
                        }
                    }

                    if (result.Totals.Count > 0)
                    {
                        for (var index = 0; index < columns.Count; index++)
                        {
                            var column = columns[index];
                            var cell = table.Cell().BorderTop(0.8f).BorderColor(Accent).Padding(3);
                            if (result.Totals.TryGetValue(column.Key, out var total))
                            {
                                cell.AlignRight().Text(ReportValues.Display(total, column.Type)).SemiBold();
                            }
                            else
                            {
                                cell.Text(index == 0 ? "Total" : string.Empty).SemiBold();
                            }
                        }
                    }
                });
                page.Footer().Row(footer =>
                {
                    footer.RelativeItem().Text($"Generated {ReportValues.Local(result.GeneratedAt):dd-MMM-yyyy HH:mm} IST · Hotel Rental Invoice Management")
                        .FontColor(Muted);
                    footer.RelativeItem().AlignRight().Text(text =>
                    {
                        text.Span("Page ").FontColor(Muted);
                        text.CurrentPageNumber().FontColor(Muted);
                        text.Span(" of ").FontColor(Muted);
                        text.TotalPages().FontColor(Muted);
                    });
                });
            }))
            .WithMetadata(new DocumentMetadata { Title = result.Title, Subject = result.Subtitle, Creator = "Hotel Rental Invoice Management System" })
            .GeneratePdf();
    }
}
