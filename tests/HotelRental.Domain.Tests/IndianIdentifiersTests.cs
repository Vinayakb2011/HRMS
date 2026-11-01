using FluentAssertions;
using HotelRental.Domain.Payments;
using HotelRental.Domain.Validation;

namespace HotelRental.Domain.Tests;

public sealed class IndianIdentifiersTests
{
    [Theory]
    [InlineData("27AAPFU0939F1ZV")]
    [InlineData("29AAGCB7383J1Z4")]
    public void Gstin_WithCorrectCheckDigit_IsValid(string gstin) => IndianIdentifiers.IsValidGstin(gstin).Should().BeTrue();

    [Theory]
    [InlineData("27AAPFU0939F1ZA")] // wrong check digit
    [InlineData("27AAPFU0939F1Z")] // too short
    [InlineData("27aapfu0939f1zv")] // lowercase
    [InlineData("40AAPFU0939F1ZV")] // unknown state code
    [InlineData("")]
    [InlineData(null)]
    public void Gstin_Invalid_IsRejected(string? gstin) => IndianIdentifiers.IsValidGstin(gstin).Should().BeFalse();

    [Fact]
    public void Gstin_ExposesStateCodeAndPan()
    {
        IndianIdentifiers.GstinStateCode("27AAPFU0939F1ZV").Should().Be("27");
        IndianIdentifiers.GstinPan("27AAPFU0939F1ZV").Should().Be("AAPFU0939F");
    }

    [Theory]
    [InlineData("AAPFU0939F", true)]
    [InlineData("AAPFU0939", false)]
    [InlineData("1APFU0939F", false)]
    public void Pan_Validation(string pan, bool expected) => IndianIdentifiers.IsValidPan(pan).Should().Be(expected);

    [Theory]
    [InlineData("SBIN0001234", true)]
    [InlineData("HDFC0ABC123", true)]
    [InlineData("SBIN1001234", false)]
    [InlineData("SBI0001234", false)]
    public void Ifsc_Validation(string ifsc, bool expected) => IndianIdentifiers.IsValidIfsc(ifsc).Should().Be(expected);

    [Theory]
    [InlineData("hotel.rent@okhdfcbank", true)]
    [InlineData("9876543210@ybl", true)]
    [InlineData("no-handle", false)]
    [InlineData("a@1bank", false)]
    public void UpiId_Validation(string upi, bool expected) => IndianIdentifiers.IsValidUpiId(upi).Should().Be(expected);

    [Theory]
    [InlineData("01", true)]
    [InlineData("38", true)]
    [InlineData("97", true)]
    [InlineData("00", false)]
    [InlineData("39", false)]
    public void StateCode_Validation(string code, bool expected) => IndianIdentifiers.IsValidStateCode(code).Should().Be(expected);

    [Theory]
    [InlineData("560001", true)]
    [InlineData("060001", false)]
    [InlineData("56001", false)]
    public void PinCode_Validation(string pin, bool expected) => IndianIdentifiers.IsValidPinCode(pin).Should().Be(expected);
}

public sealed class UpiPaymentUriTests
{
    [Fact]
    public void Build_EncodesEveryValue()
    {
        var uri = UpiPaymentUri.Build("hotel.rent@okhdfcbank", "Grand & Co Hotels", 826000m, "RENT/2026-27/000001");

        uri.Should().Be("upi://pay?pa=hotel.rent%40okhdfcbank&pn=Grand%20%26%20Co%20Hotels&am=826000.00&cu=INR&tn=RENT%2F2026-27%2F000001");
    }

    [Fact]
    public void Build_RoundsAmountToTwoDecimals()
    {
        UpiPaymentUri.Build("a@okaxis", "Payee", 10.005m, "N").Should().Contain("am=10.01");
    }

    [Fact]
    public void Build_RejectsNonPositiveAmount()
    {
        var act = () => UpiPaymentUri.Build("a@okaxis", "Payee", 0m, "N");
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
