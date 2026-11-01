using System.Globalization;
using HotelRental.Application.Invoices;
using HotelRental.Domain.Billing;
using HotelRental.Domain.Invoices;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HotelRental.Infrastructure.Documents;

internal sealed class QrCodeGenerator : IQrCodeGenerator
{
    public byte[] GeneratePng(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(10);
    }
}

internal sealed class QuestPdfInvoiceRenderer : IInvoiceDocumentRenderer
{
    private const string Accent = "#1F3A5F";
    private const string Border = "#C9D3E0";
    private const string Muted = "#5B6B7F";
    private const string HeaderFill = "#EEF2F7";

    public byte[] Render(InvoiceDocumentModel model) =>
        Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style.FontSize(8.5f).FontColor("#1B2430"));
                page.Header().Element(c => ComposeHeader(c, model));
                page.Content().PaddingTop(10).Element(c => ComposeContent(c, model));
                page.Footer().Element(c => ComposeFooter(c, model));
            }))
            .WithMetadata(new DocumentMetadata
            {
                Title = $"{model.Title} {model.InvoiceNumber}",
                Author = model.Snapshot.Hotel.LegalName,
                Subject = $"{model.CategoryLabel} - {model.BillingMonthLabel}",
                Creator = "Hotel Rental Invoice Management System",
            })
            .GeneratePdf();

    private static void ComposeHeader(IContainer container, InvoiceDocumentModel model)
    {
        var hotel = model.Snapshot.Hotel;
        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                if (model.LogoImage is { } logo)
                {
                    row.ConstantItem(64).Height(64).Image(logo).FitArea();
                    row.ConstantItem(10);
                }

                row.RelativeItem().Column(info =>
                {
                    info.Item().Text(hotel.LegalName).FontSize(13).SemiBold().FontColor(Accent);
                    if (!string.Equals(hotel.DisplayName, hotel.LegalName, StringComparison.OrdinalIgnoreCase))
                    {
                        info.Item().Text(hotel.DisplayName).FontSize(9.5f).FontColor(Muted);
                    }

                    info.Item().PaddingTop(2).Text(FormatAddress(hotel.Address));
                    info.Item().Text(JoinNonEmpty(" | ", $"Phone: {hotel.Phone}", hotel.AlternatePhone, $"Email: {hotel.Email}"));
                    if (!string.IsNullOrWhiteSpace(hotel.Website))
                    {
                        info.Item().Text(hotel.Website);
                    }
                    info.Item().Text(text =>
                    {
                        text.Span("GSTIN: ").SemiBold();
                        text.Span(hotel.GstNumber);
                        text.Span("   PAN: ").SemiBold();
                        text.Span(hotel.PanNumber);
                        if (!string.IsNullOrWhiteSpace(hotel.CinNumber))
                        {
                            text.Span("   CIN: ").SemiBold();
                            text.Span(hotel.CinNumber);
                        }
                    });
                });

                row.ConstantItem(190).AlignRight().Column(title =>
                {
                    title.Item().AlignRight().Text(model.Title.ToUpperInvariant()).FontSize(17).Bold().FontColor(Accent);
                    title.Item().AlignRight().Text(model.CategoryLabel).FontSize(9).FontColor(Muted);
                    if (model.StatusStamp is { } stamp)
                    {
                        title.Item().AlignRight().PaddingTop(4).Border(1.5f).BorderColor(Colors.Red.Medium).PaddingHorizontal(6).PaddingVertical(2)
                            .Text(stamp).FontSize(11).Bold().FontColor(Colors.Red.Medium);
                    }
                });
            });

            column.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor(Accent);
        });
    }

    private static void ComposeContent(IContainer container, InvoiceDocumentModel model)
    {
        container.Column(column =>
        {
            column.Spacing(10);
            column.Item().Element(c => ComposeParties(c, model));
            column.Item().Element(c => ComposeLines(c, model));
            column.Item().Row(row =>
            {
                row.RelativeItem().PaddingRight(12).Column(words =>
                {
                    words.Item().Text("Amount in words").SemiBold().FontColor(Muted);
                    words.Item().Text(model.AmountInWords).SemiBold();
                    if (model.OriginalInvoiceNumber is { } original)
                    {
                        words.Item().PaddingTop(6).Text($"Issued against invoice {original}.").Italic();
                    }
                });
                row.ConstantItem(220).Element(c => ComposeTotals(c, model));
            });
            column.Item().Element(c => ComposePayment(c, model));
            column.Item().Element(c => ComposeTermsAndSignature(c, model));
        });
    }

    private static void ComposeParties(IContainer container, InvoiceDocumentModel model)
    {
        var tenant = model.Snapshot.Tenant;
        var agreement = model.Snapshot.Agreement;
        container.Row(row =>
        {
            row.RelativeItem().Element(Box).Column(bill =>
            {
                bill.Item().Text("BILL TO").FontSize(7.5f).SemiBold().FontColor(Muted);
                bill.Item().Text(tenant.LegalName).FontSize(10).SemiBold();
                if (!string.IsNullOrWhiteSpace(tenant.ContactPersonName))
                {
                    bill.Item().Text($"Attn: {tenant.ContactPersonName}");
                }

                bill.Item().Text(FormatAddress(tenant.Address));
                bill.Item().Text(text =>
                {
                    text.Span("GSTIN: ").SemiBold();
                    text.Span(tenant.GstNumber ?? "Unregistered");
                    if (!string.IsNullOrWhiteSpace(tenant.PanNumber))
                    {
                        text.Span("   PAN: ").SemiBold();
                        text.Span(tenant.PanNumber);
                    }
                });
                bill.Item().Text($"Place of supply: {model.PlaceOfSupply}");
            });

            row.ConstantItem(10);

            row.ConstantItem(230).Element(Box).Column(details =>
            {
                Detail(details, "Invoice No.", model.InvoiceNumber, bold: true);
                Detail(details, "Invoice Date", FormatDate(model.InvoiceDate));
                Detail(details, "Billing Month", model.BillingMonthLabel);
                Detail(details, "Billing Period", $"{FormatDate(model.PeriodStart)} to {FormatDate(model.PeriodEnd)}");
                Detail(details, "Due Date", FormatDate(model.DueDate), bold: true);
                if (agreement is not null)
                {
                    Detail(details, "Rental Unit", JoinNonEmpty(", ", agreement.ShopOrUnitNumber, agreement.RentalLocationName, agreement.Floor));
                    Detail(details, "Agreement Ref.", agreement.AgreementNumber);
                }
            });
        });
    }

    private static void ComposeLines(IContainer container, InvoiceDocumentModel model)
    {
        var interState = model.TaxMode == nameof(TaxMode.InterState);
        var taxed = model.TaxMode != nameof(TaxMode.NotApplicable);
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(20);
                columns.RelativeColumn(4);
                columns.ConstantColumn(48);
                columns.ConstantColumn(62);
                columns.ConstantColumn(70);
                if (taxed && interState)
                {
                    columns.ConstantColumn(72);
                }
                else if (taxed)
                {
                    columns.ConstantColumn(62);
                    columns.ConstantColumn(62);
                }

                columns.ConstantColumn(74);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderCell).Text("#");
                header.Cell().Element(HeaderCell).Text("Description");
                header.Cell().Element(HeaderCell).AlignRight().Text("Qty");
                header.Cell().Element(HeaderCell).AlignRight().Text("Rate");
                header.Cell().Element(HeaderCell).AlignRight().Text("Taxable");
                if (taxed && interState)
                {
                    header.Cell().Element(HeaderCell).AlignRight().Text("IGST");
                }
                else if (taxed)
                {
                    header.Cell().Element(HeaderCell).AlignRight().Text("CGST");
                    header.Cell().Element(HeaderCell).AlignRight().Text("SGST");
                }

                header.Cell().Element(HeaderCell).AlignRight().Text("Amount");
            });

            foreach (var line in model.Lines)
            {
                table.Cell().Element(BodyCell).Text(line.Number.ToString(CultureInfo.InvariantCulture));
                table.Cell().Element(BodyCell).Column(description =>
                {
                    description.Item().Text(line.Description);
                    if (!string.IsNullOrWhiteSpace(line.SacCode))
                    {
                        description.Item().Text($"SAC {line.SacCode}").FontSize(7).FontColor(Muted);
                    }
                });
                table.Cell().Element(BodyCell).AlignRight().Text($"{line.Quantity.ToString("0.###", CultureInfo.InvariantCulture)} {line.Unit}");
                table.Cell().Element(BodyCell).AlignRight().Text(IndianCurrency.Format(line.Rate, includeSymbol: false));
                table.Cell().Element(BodyCell).AlignRight().Text(IndianCurrency.Format(line.TaxableAmount, includeSymbol: false));
                if (taxed && interState)
                {
                    table.Cell().Element(BodyCell).AlignRight().Element(c => TaxCell(c, line.IgstRate, line.IgstAmount));
                }
                else if (taxed)
                {
                    table.Cell().Element(BodyCell).AlignRight().Element(c => TaxCell(c, line.CgstRate, line.CgstAmount));
                    table.Cell().Element(BodyCell).AlignRight().Element(c => TaxCell(c, line.SgstRate, line.SgstAmount));
                }

                table.Cell().Element(BodyCell).AlignRight().Text(IndianCurrency.Format(line.TotalAmount, includeSymbol: false)).SemiBold();
            }
        });
    }

    private static void ComposeTotals(IContainer container, InvoiceDocumentModel model)
    {
        container.Element(Box).Column(totals =>
        {
            Total(totals, "Taxable Amount", model.TaxableAmount);
            if (model.TaxMode == nameof(TaxMode.InterState))
            {
                Total(totals, "IGST", model.IgstAmount);
            }
            else if (model.TaxMode == nameof(TaxMode.IntraState))
            {
                Total(totals, "CGST", model.CgstAmount);
                Total(totals, "SGST", model.SgstAmount);
            }

            Total(totals, "Rounding Adjustment", model.RoundingAdjustment);
            totals.Item().PaddingVertical(3).LineHorizontal(0.75f).LineColor(Border);
            totals.Item().Row(row =>
            {
                row.RelativeItem().Text("Total Amount").FontSize(10.5f).Bold().FontColor(Accent);
                row.AutoItem().Text(IndianCurrency.Format(model.TotalAmount)).FontSize(10.5f).Bold().FontColor(Accent);
            });
        });
    }

    private static void ComposePayment(IContainer container, InvoiceDocumentModel model)
    {
        var bank = model.Snapshot.Bank;
        var showBank = bank is { IncludeBankDetailsOnInvoice: true } && model.Title == "Tax Invoice";
        if (!showBank && model.UpiQrCode is null && string.IsNullOrWhiteSpace(model.Snapshot.Hotel.PaymentInstructions))
        {
            return;
        }

        container.Element(Box).Row(row =>
        {
            row.RelativeItem().Column(payment =>
            {
                payment.Item().Text("PAYMENT DETAILS").FontSize(7.5f).SemiBold().FontColor(Muted);
                if (showBank)
                {
                    Detail(payment, "Account Name", bank!.AccountHolderName);
                    Detail(payment, "Bank / Branch", JoinNonEmpty(", ", bank.BankName, bank.BranchName));
                    Detail(payment, "Account No.", bank.AccountNumber, bold: true);
                    Detail(payment, "IFSC", bank.IfscCode, bold: true);
                    Detail(payment, "Account Type", bank.AccountType);
                }

                if (!string.IsNullOrWhiteSpace(model.Snapshot.Hotel.PaymentInstructions))
                {
                    payment.Item().PaddingTop(4).Text(model.Snapshot.Hotel.PaymentInstructions);
                }
            });

            if (model.UpiQrCode is { } qr)
            {
                row.ConstantItem(12);
                row.ConstantItem(120).Column(upi =>
                {
                    upi.Item().AlignCenter().Text("Scan to pay with UPI").FontSize(7.5f).SemiBold();
                    upi.Item().AlignCenter().Width(92).Height(92).Image(qr).FitArea();
                    upi.Item().AlignCenter().Text(model.UpiId ?? string.Empty).FontSize(7.5f);
                    upi.Item().AlignCenter().Text(InvoiceDocumentModel.ReconciliationNotice).FontSize(6.5f).FontColor(Muted).AlignCenter();
                });
            }
        });
    }

    private static void ComposeTermsAndSignature(IContainer container, InvoiceDocumentModel model)
    {
        var hotel = model.Snapshot.Hotel;
        container.ShowEntire().Row(row =>
        {
            row.RelativeItem().Column(terms =>
            {
                terms.Item().Text("TERMS & CONDITIONS").FontSize(7.5f).SemiBold().FontColor(Muted);
                terms.Item().Text(hotel.InvoiceTerms ?? model.Snapshot.PaymentTerms ?? "Payment is due by the due date shown above.");
                if (model.Snapshot.PaymentTerms is { } paymentTerms && hotel.InvoiceTerms is not null)
                {
                    terms.Item().Text(paymentTerms);
                }
            });

            row.ConstantItem(16);
            row.ConstantItem(190).Column(signature =>
            {
                signature.Item().AlignRight().Text($"For {hotel.LegalName}").SemiBold();
                if (model.SignatureImage is { } image)
                {
                    signature.Item().AlignRight().Height(42).Width(130).Image(image).FitArea();
                }
                else
                {
                    signature.Item().Height(42);
                }

                signature.Item().AlignRight().Text(hotel.AuthorizedSignatoryName);
                signature.Item().AlignRight().Text("Authorised Signatory").FontColor(Muted);
            });
        });
    }

    private static void ComposeFooter(IContainer container, InvoiceDocumentModel model)
    {
        container.Column(column =>
        {
            column.Item().LineHorizontal(0.75f).LineColor(Border);
            column.Item().PaddingTop(4).Row(row =>
            {
                row.RelativeItem().Text("This is a system-generated invoice and is valid without a physical signature.").FontSize(7).FontColor(Muted);
                row.AutoItem().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(7).FontColor(Muted));
                    text.Span($"{model.InvoiceNumber}  |  Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        });
    }

    private static IContainer Box(IContainer container) => container.Border(0.75f).BorderColor(Border).Padding(8);

    private static IContainer HeaderCell(IContainer container) =>
        container.Background(HeaderFill).BorderBottom(0.75f).BorderColor(Border).PaddingVertical(5).PaddingHorizontal(4)
            .DefaultTextStyle(style => style.SemiBold().FontColor(Accent));

    private static IContainer BodyCell(IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(Border).PaddingVertical(5).PaddingHorizontal(4);

    private static void TaxCell(IContainer container, decimal rate, decimal amount) =>
        container.Column(column =>
        {
            column.Item().AlignRight().Text(IndianCurrency.Format(amount, includeSymbol: false));
            column.Item().AlignRight().Text($"@ {rate.ToString("0.##", CultureInfo.InvariantCulture)}%").FontSize(7).FontColor(Muted);
        });

    private static void Detail(ColumnDescriptor column, string label, string value, bool bold = false) =>
        column.Item().Row(row =>
        {
            row.ConstantItem(82).Text(label).FontColor(Muted);
            var text = row.RelativeItem().Text(value);
            if (bold)
            {
                text.SemiBold();
            }
        });

    private static void Total(ColumnDescriptor column, string label, decimal amount) =>
        column.Item().Row(row =>
        {
            row.RelativeItem().Text(label).FontColor(Muted);
            row.AutoItem().Text(IndianCurrency.Format(amount));
        });

    private static string FormatAddress(AddressSnapshot address) =>
        JoinNonEmpty(", ", address.Line1, address.Line2, address.Landmark, address.City, address.District,
            $"{address.State} - {address.PostalCode}", $"State Code: {address.StateCode}");

    private static string JoinNonEmpty(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string FormatDate(DateOnly date) => date.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
}
