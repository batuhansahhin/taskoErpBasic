using NUnit.Framework;
using Shouldly;
using Tasko.Domain.Finance;

namespace Tasko.Domain.UnitTests.Finance;

public class SwiftRulesTests
{
    [Test]
    public void EightAndElevenCharacterCodesAreAcceptedWhateverTheCaseOrSpacing()
    {
        SwiftRules.IsValid("TGBATRIS").ShouldBeTrue();
        SwiftRules.IsValid("tgba tris 100").ShouldBeTrue();
        SwiftRules.Normalize(" tgba tris ").ShouldBe("TGBATRIS");
    }

    [Test]
    public void WrongLengthOrCharactersAreRejected()
    {
        SwiftRules.IsValid("TGBATRI").ShouldBeFalse();
        SwiftRules.IsValid("TGBATRIS1").ShouldBeFalse();
        SwiftRules.IsValid("1234TRIS").ShouldBeFalse();
        SwiftRules.IsValid("TGBA-RIS").ShouldBeFalse();
        SwiftRules.IsValid(null).ShouldBeFalse();
    }
}
