using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BankAccountType
{
    Checking = 1,

    Savings = 2,

    Credit = 3
}
