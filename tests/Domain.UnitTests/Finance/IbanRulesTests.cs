using NUnit.Framework;
using Shouldly;
using Tasko.Domain.Finance;

namespace Tasko.Domain.UnitTests.Finance;

public class IbanRulesTests
{
    [Test]
    public void ValidTurkishIbanIsAcceptedWhateverTheSpacingOrCase()
    {
        IbanRules.IsValid("TR330006100519786457841326").ShouldBeTrue();
        IbanRules.IsValid("tr33 0006 1005 1978 6457 8413 26").ShouldBeTrue();
        IbanRules.Normalize(" tr33 0006 1005 ").ShouldBe("TR3300061005");
    }

    [Test]
    public void WrongCheckDigitsAreRejected()
    {
        IbanRules.IsValid("TR330006100519786457841327").ShouldBeFalse();
    }

    [Test]
    public void WrongLengthOrCountryOrNonDigitBodyIsRejected()
    {
        IbanRules.IsValid("TR33000610051978645784132").ShouldBeFalse();
        IbanRules.IsValid("DE330006100519786457841326").ShouldBeFalse();
        IbanRules.IsValid("TR33000610051978645784132X").ShouldBeFalse();
        IbanRules.IsValid(null).ShouldBeFalse();
    }
}
