using Tasko.Domain.Enums;

namespace Tasko.Domain.Entities;

public class PartyContact
{
    public PartyContactType ContactType { get; set; } = PartyContactType.Mobile;

    public string Value { get; set; } = string.Empty;
}
