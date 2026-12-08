namespace Tasko.Application.Parties;

public class PartyCardDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
}

public class PartyFormDto
{
    public string NextCode { get; init; } = string.Empty;
}
