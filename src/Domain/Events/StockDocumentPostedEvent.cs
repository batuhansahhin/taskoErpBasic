namespace Tasko.Domain.Events;

public class StockDocumentPostedEvent : BaseEvent
{
    public StockDocumentPostedEvent(StockDocument document)
    {
        Document = document;
    }

    public StockDocument Document { get; }
}
