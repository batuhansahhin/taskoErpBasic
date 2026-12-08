using System.Text.Json.Serialization;

namespace Tasko.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BankTransactionType
{
    Opening = 1,

    IncomingTransfer = 2,

    OutgoingTransfer = 3
}
